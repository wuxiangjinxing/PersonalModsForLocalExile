using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;
using GameServer.Modules.Mercenary;

/// <summary>
/// Permanent Mercenary tuning for LocalExile 0.9.1-beta.
///
/// 1) Removes the Noble Blood damage penalty. LocalExile stores that drawback as a negative value on the player stat
///    Stat.PermanenetMercenaryDamagePlusPctFinalAndMinionDamagePlusPctFinalFromLuminary. Zeroing it makes the whole chain
///    resolve to full damage for permanent mercenaries and their minions.
///
/// 2) Sends the Luminary's reserve permanent mercenaries into battle. The core can field only one player.Companion, so
///    the other hired permanent mercenaries (roster keys 0..2, alive, not the invited follower) are mirrored as "shadow
///    mercenaries": real mercenary actors rebuilt from their roster record (same class, build, level, name, rolled skills
///    and supports) and from the gear actually equipped in their Mercenary1..3 inventory row (same looks, life, defences
///    and mods), with a combat kit built from their skills. They only appear while the player actually has a mercenary
///    companion in the area. They are spawned as instance-owned friendly actors, bound to the player with
///    Game.SetAllyLeader so the game's monster AI follows the player and engages nearby enemies with the kit. A shadow
///    left far behind and not catching up is teleported back beside the player like the native companion.
///
/// No reflection, runtime patching or client changes are used.
/// </summary>
public sealed class MercNoPenalty : IMod
{
    sealed record Choices(
        bool Enabled = true,
        bool ShadowAllies = true,
        int ShadowCount = 2);

    const uint PenaltyStat = Stat.PermanenetMercenaryDamagePlusPctFinalAndMinionDamagePlusPctFinalFromLuminary;
    const double CatchUpDistance = 70.0;

    sealed class Holder
    {
        public object? Instance;
        public bool Spawning;
        public readonly List<uint> Ids = [];
        public readonly Dictionary<uint, (double At, long DistSq)> Away = [];
        public readonly Dictionary<uint, PlayerMinions.Attack> SeenSwings = [];
    }

    sealed record ShadowLoadout(
        byte Key,
        MercenaryTables.Build Build,
        MonsterCatalog.Variety Variety,
        byte Level,
        string Name,
        IReadOnlyList<VisibleItem> Looks,
        IReadOnlyList<GrantedSkill> ActorSkills,
        IReadOnlyList<MonsterKitSkill> Kit,
        MercenaryEquipment.ComputedStats Computed,
        StateMachineData States);

    Choices choices = new();
    IDisposable? command;
    Action<string>? log;
    readonly ConditionalWeakTable<Player, Holder> holders = new();

    public void Load(IModContext mod)
    {
        choices = mod.Settings<Choices>();
        log = mod.Log;
        string id = mod.Manifest.Id;
        GameEvents.PlayerStatSources.Add(id, ApplyStats);
        GameEvents.AreaTick.Add(id, GameEvents.Always(OnAreaTick));
        GameEvents.CompanionTick.Add(id, OnCompanionTick);
        command = GameEvents.Command(id, "shadows",
            "/shadows (Mercenary Tuning: report the shadow mercenaries)",
            (player, _) =>
            {
                var holder = holders.GetValue(player, static _ => new Holder());
                lock (holder)
                {
                    int alive = holder.Ids.Count(id => player.Area.Monsters.TryGetValue(id, out var m) && !m.Dead);
                    return player.Commands!.Reply(choices.ShadowAllies
                        ? (player.Companion is null
                            ? "No mercenary follower active; shadow mercenaries only appear alongside your mercenary."
                            : $"Shadow mercenaries: {alive}/{holder.Ids.Count} alive.")
                        : "Shadow mercenaries are disabled.");
                }
            });
        mod.Log($"penalty {(choices.Enabled ? "removed" : "kept")}, " +
                $"shadow mercenaries {(choices.ShadowAllies ? choices.ShadowCount.ToString() : "off")}");
    }

    public void Unload()
    {
        command?.Dispose();
        command = null;
    }

    static int AreaLevel(Player player)
    {
        int level = player.Instance?.Map?.Area.Level
            ?? Game.Packs.For(player.Layout.Id)?.AreaLevel
            ?? player.Pools.Level;
        return Math.Clamp(level, 1, 100);
    }

    Dictionary<uint, int> ApplyStats(Player player, Dictionary<uint, int> sources)
    {
        if (!choices.Enabled) return sources;
        if (sources.TryGetValue(PenaltyStat, out int penalty) && penalty < 0)
            sources[PenaltyStat] = 0;
        return sources;
    }

    bool ShadowsEnabled => choices.Enabled && choices.ShadowAllies && choices.ShadowCount > 0;

    async Task OnAreaTick(Player player, double seconds)
    {
        if (!ShadowsEnabled) return;
        if (player.Closed || player.LeavingArea || player.Instance is null) return;
        if (MercenaryTables.IsTownOrHideout(player.Layout.Id)) return;
        // Shadow mercenaries only stand in for the roster's reserve while a mercenary actually follows the player.
        if (player.Companion is null) return;
        var instance = player.Instance;
        var holder = holders.GetValue(player, static _ => new Holder());
        bool spawning;
        lock (holder)
        {
            spawning = holder.Spawning;
            if (!spawning && !ReferenceEquals(holder.Instance, instance)) holder.Spawning = true;
        }
        if (spawning) return;
        if (!ReferenceEquals(holder.Instance, instance))
        {
            await SpawnShadows(player, instance, holder);
            return;
        }
        await KeepUp(player, instance, holder);
    }

    async Task SpawnShadows(Player player, object instance, Holder holder)
    {
        if (player.Closed || player.LeavingArea || !ReferenceEquals(player.Instance, instance))
        {
            lock (holder) holder.Spawning = false;
            return;
        }
        List<uint> spawned = [];
        List<string> labels = [];
        try
        {
            var roster = MercenaryModule.LoadRoster(player);
            // The invited permanent mercenary is the one the core already fields as player.Companion; the reserve is
            // every other permanent roster member (keys 0..2, alive). While a temporary recruit (key 3) is out, all
            // permanent members are in reserve.
            byte? active = roster.InvitedKey is byte invited and <= 2
                && roster.Slots.TryGetValue(invited, out var invitedRec) && invitedRec.IsPermanent
                ? invited
                : null;
            var reserve = roster.Slots.Values
                .Where(m => m.IsPermanent && !m.Dead && m.Key != active)
                .OrderBy(m => m.Key)
                .Take(Math.Clamp(choices.ShadowCount, 0, 6))
                .ToList();
            if (reserve.Count == 0)
            {
                log?.Invoke("no reserve permanent mercenaries on the roster; no shadows spawned");
                return;
            }
            double now = player.Clock.Elapsed.TotalSeconds;
            foreach (var merc in reserve)
            {
                if (player.Closed || player.LeavingArea || !ReferenceEquals(player.Instance, instance)) break;
                ShadowLoadout? loadout = null;
                try
                {
                    loadout = BuildLoadout(player, merc);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] shadow loadout failed (key {merc.Key}): {ex}");
                }
                if (loadout is null) continue;
                var (x, y) = player.SpawnNear(player.Walk.Position(now));
                uint id = await SpawnShadow(player, instance, loadout, x, y);
                if (id != 0)
                {
                    spawned.Add(id);
                    labels.Add($"{loadout.Name} (key {loadout.Key})");
                }
            }
            if (spawned.Count > 0)
                log?.Invoke($"spawned {spawned.Count} shadow mercenary(ies): {string.Join(", ", labels)}");
        }
        catch (Exception ex)
        {
            // A failed spawn must never break the area tick.
            System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] shadow spawn failed: {ex}");
        }
        finally
        {
            lock (holder)
            {
                holder.Spawning = false;
                // Mark the area handled even when nothing spawned (no reserve, failed variety, ...) so the tick does
                // not retry every frame and flood the log.
                holder.Instance = instance;
                holder.Ids.Clear();
                holder.Ids.AddRange(spawned);
                holder.Away.Clear();
                holder.SeenSwings.Clear();
            }
        }
    }

    static StateMachineData? HiredStates(MonsterCatalog.Variety variety)
    {
        var values = MercenaryWire.HiredStates;
        return variety.StateMachine is { } machine && machine.SharedStates.Count == values.Length
            ? machine with { SharedStates = values, Overridden = Enumerable.Range(0, values.Length).ToHashSet() }
            : null;
    }

    /// <summary>Rebuilds one reserve permanent mercenary from its roster record and its real gear: same class, build,
    /// level, name, rolled skills and supports, and the items equipped in its Mercenary1..3 inventory row, so looks,
    /// life, defences and mods match the roster member the core cannot field.</summary>
    ShadowLoadout? BuildLoadout(Player player, MercenaryModule.HiredMercenary merc)
    {
        if (MercenaryTables.ClassOf(merc.ClassRow) is not { } kind
            || MercenaryTables.BuildOf(merc.BuildRow) is not { } build) return null;
        if (Game.Monsters.Find(kind.AlliedPath) is not { Supported: true } variety) return null;
        if (HiredStates(variety) is not { } states) return null;

        IReadOnlyList<InventoryItem> items = [];
        if (PlayerInventories.MercenaryRowForKey(merc.Key) is byte row)
        {
            try { items = Game.ItemsOf(player).Items(row); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] gear read failed (key {merc.Key}): {ex.Message}");
            }
        }
        // Exact visuals of what the mercenary wears: the build's armour art plus weapon/jewellery from its gear.
        IReadOnlyList<VisibleItem> looks;
        try
        {
            looks = MercenaryEquipment.VisualsFromItems(kind, build, items);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] looks build failed (key {merc.Key}): {ex.Message}");
            looks = [];
        }
        if (looks.Count == 0)
        {
            try
            {
                looks = MercenaryGear.Of(kind, build, merc.Level,
                    new Random(unchecked(merc.Seed * 397 ^ build.Row)));
            }
            catch
            {
                looks = [];
            }
        }

        var computed = MercenaryEquipment.ComputeStats(player, kind, build, merc.Level, (byte)AreaLevel(player),
            items, merc.IsPermanent, merc.Skills);
        var kit = BuildKit(player, variety, merc.Level, merc.Skills);
        var actorSkills = MercenaryActorSkills.Build(player, variety, merc.Level, merc.Skills, encounter: false, kit);
        string name = MercenaryTables.FormatName(merc.FirstNameHash32, merc.SecondNameHash32) ?? build.Name;
        return new ShadowLoadout(merc.Key, build, variety, merc.Level, name, looks, actorSkills, kit, computed, states);
    }

    /// <summary>Builds the shadow's combat kit from its rolled skills the way the Mercenary module's companion does for
    /// the generic case: auras/blasphemy are left to the actor records, the rest go through BossKits.KitFromEffects
    /// (keepUnshaped, with the melee fallback when nothing direct is in the kit), then the kit ids are remapped to the
    /// rolled actor-skill slots. Only entries the minion swing path can resolve (damaging attacks) are kept for the AI.</summary>
    static IReadOnlyList<MonsterKitSkill> BuildKit(Player player, MonsterCatalog.Variety variety, byte level,
        IReadOnlyList<MercenaryTables.RolledSkill> rolled)
    {
        var skills = Game.SkillsFor(player);
        var effects = new List<int>();
        foreach (var r in rolled)
        {
            if (MercenaryTables.SkillOf(r.SkillRow) is not { } row) continue;
            int effect = row.GrantedEffect;
            if (effect < 0) continue;
            if (skills.EffectId(effect) is "AspectOfTheSpiderMercenary" or "PrideMercenary" or "SummonSkitterbotsMercenary")
                continue;
            if (MercenaryTables.FriendlyAuraFamily(skills, effect) is not null)
            {
                // An attack that grants an aura on hit (Smite) is still one of the build's attacks.
                if (skills.IsAttack(effect) && !effects.Contains(effect)) effects.Add(effect);
                continue;
            }
            if (MercenaryTables.IsBlasphemyCurse(skills, row)) continue;
            if (!effects.Contains(effect)) effects.Add(effect);
        }

        List<MonsterKitSkill> raw;
        try
        {
            raw = effects.Count > 0
                ? [.. BossKits.KitFromEffects(player, variety, level, effects, modifiers: null, keepUnshaped: true)]
                : [];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] kit build failed: {ex.Message}");
            raw = [];
        }

        if (!raw.Any(k => k.Attack.Use is null && k.TriggerThreshold == 0) && MercenaryTables.MeleeFallbackEffect >= 0)
        {
            try
            {
                var fallback = BossKits.KitFromEffects(player, variety, level,
                    [.. effects, MercenaryTables.MeleeFallbackEffect], modifiers: null, keepUnshaped: true);
                if (fallback.Count > 0) raw = [.. fallback];
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] fallback kit failed: {ex.Message}");
            }
        }

        raw = [.. MercenaryActorSkills.RemapKit(raw, rolled, encounter: false)];
        // The engine's minion swing path (PlanMonsterMinionTarget / MinionSwing) resolves damaging attacks only; utility
        // entries stay on the actor as granted skills but are not offered to the AI as swings.
        var usable = raw.Where(k => !k.ContinuationOnly && !k.Attack.Damage.IsZero).ToList();
        if (usable.Count == 0 && MercenaryTables.MeleeFallbackEffect >= 0)
        {
            try
            {
                int fallbackEffect = MercenaryTables.MeleeFallbackEffect;
                var attack = BossKits.AttackFor(player, variety, level, fallbackEffect, (ushort)(0x4000 + raw.Count))
                    with { Effect = fallbackEffect };
                usable.Add(new MonsterKitSkill(fallbackEffect, attack, 0));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] fallback attack failed: {ex.Message}");
            }
        }
        // SpawnMonster treats kit[0] as the actor's default attack: keep a direct skill there.
        int primary = usable.FindIndex(k => k.Attack.Use is null && k.Attack.Summon is null);
        if (primary > 0)
        {
            var entry = usable[primary];
            usable.RemoveAt(primary);
            usable.Insert(0, entry);
        }
        return usable;
    }

    async Task<uint> SpawnShadow(Player player, object instance, ShadowLoadout loadout, int x, int y)
    {
        uint maxEs = loadout.Computed.MaxEnergyShield;
        uint id;
        try
        {
            id = await Game.SpawnMonster(player, loadout.Variety, loadout.Level, MonsterRarity.Unique, x, y,
                animationSeedFromId: true,
                friendly: true, instanceOwned: true, unrisen: false, nonBlocking: true,
                mods: loadout.Computed.Mods,
                extraStats: loadout.Computed.ClientStats,
                owned: (spawnedId, monster) =>
                {
                    // Same markers the native mercenary companion carries (allied companion, reserve mercenary),
                    // plus the AlliedFighter flag the engine uses to let an instance ally fight for players.
                    monster.IsAlliedCompanion = true;
                    monster.IsPermanentCompanion = loadout.Key <= 2;
                    monster.AlliedFighter = true;
                    monster.Aggro = true;
                    monster.NoRewards = true;
                    monster.States = loadout.States;
                    monster.Mods = loadout.Computed.Mods;
                    Game.SetAllyLeader(monster, player);
                },
                ownedCurrent: () => !player.Closed && !player.LeavingArea
                    && ReferenceEquals(player.Instance, instance),
                ownedSkills: loadout.ActorSkills,
                ownedMaximumLife: loadout.Computed.MaxLife,
                ownedMaximumEnergyShield: maxEs,
                ownedEnergyShield: maxEs,
                ownedLooks: loadout.Looks,
                shape: m => m with
                {
                    Name = loadout.Name,
                    Team = MercenaryWire.AlliedTeam,
                    IsMinion = true,
                    StateMachine = loadout.States,
                    MercenaryBuild = loadout.Build.Hash16,
                    NpcFlags = 0,
                    Stats = loadout.Computed.ClientStats,
                },
                ownedKit: loadout.Kit,
                ownedBaseData: _ => MercenaryWire.AlliedBaseData(player.Id));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] shadow spawn failed: {ex}");
            return 0;
        }
        if (id == 0) return 0;
        if (player.Area.Monsters.TryGetValue(id, out var body))
        {
            body.States = loadout.States;
            body.Mods = loadout.Computed.Mods;
            body.Aggro = true;
            Game.SetAllyLeader(body, player);
        }
        try { player.Area.Stats.Created(id, loadout.Computed.ClientStats); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] shadow stats failed: {ex.Message}"); }
        return id;
    }

    /// <summary>Rotates the shadows' mercenary kit like a native companion: every swing an AI pass orders is consumed
    /// once, putting that skill on its cooldown so the next pass picks a different mercenary ability.</summary>
    Task OnCompanionTick(Player player, double now)
    {
        if (!ShadowsEnabled || player.Closed || player.LeavingArea || player.Instance is null) return Task.CompletedTask;
        var holder = holders.GetValue(player, static _ => new Holder());
        uint[] ids;
        lock (holder) ids = [.. holder.Ids];
        if (ids.Length == 0) return Task.CompletedTask;
        foreach (uint id in ids)
        {
            if (!player.Area.Monsters.TryGetValue(id, out var monster) || monster.Dead || monster.Life == 0) continue;
            if (!player.Minions.Attacks.TryGetValue(id, out var pending))
            {
                lock (holder) holder.SeenSwings.Remove(id);
                continue;
            }
            if (pending.AcceptedAttack is not { } used) continue;
            lock (holder)
            {
                if (holder.SeenSwings.TryGetValue(id, out var seen) && ReferenceEquals(seen, pending)) continue;
                holder.SeenSwings[id] = pending;
            }
            try
            {
                BossKits.Consume(monster, used, now);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] kit consume failed: {ex.Message}");
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>Native-companion style catch-up: a shadow that is left far behind and is not getting closer for a few
    /// seconds is placed beside the player. A shadow that is busy attacking or actively catching up is left alone.</summary>
    async Task KeepUp(Player player, object instance, Holder holder)
    {
        if (player.Closed || player.LeavingArea || !ReferenceEquals(player.Instance, instance)) return;
        uint[] ids;
        lock (holder) ids = [.. holder.Ids];
        if (ids.Length == 0) return;
        double now = player.Clock.Elapsed.TotalSeconds;
        var pos = player.Walk.Position(now);
        foreach (uint id in ids)
        {
            if (!player.Area.Monsters.TryGetValue(id, out var monster) || monster.Dead || monster.Life == 0) continue;
            var at = monster.Walk.Position(now);
            long dx = at.X - pos.X, dy = at.Y - pos.Y;
            long distSq = dx * dx + dy * dy;
            if (distSq <= (long)(CatchUpDistance * CatchUpDistance))
            {
                lock (holder) holder.Away.Remove(id);
                continue;
            }
            bool busy = now < monster.BusyUntil || player.Minions.Attacks.ContainsKey(id);
            if (busy)
            {
                lock (holder) holder.Away.Remove(id);
                continue;
            }
            bool teleport = false;
            lock (holder)
            {
                if (!holder.Away.TryGetValue(id, out var sample))
                    holder.Away[id] = (now, distSq);
                else if (now - sample.At < 3.0)
                    continue;
                else if (distSq < sample.DistSq)
                    holder.Away[id] = (now, distSq);
                else
                {
                    holder.Away.Remove(id);
                    teleport = true;
                }
            }
            if (!teleport) continue;
            var (tx, ty) = player.SpawnNear(pos);
            try
            {
                await Game.SendWorldRecord(player, id, () =>
                {
                    if (player.Closed || player.LeavingArea || !ReferenceEquals(player.Instance, instance)
                        || monster.Dead || monster.Life == 0) return null;
                    monster.LastTarget = null;
                    monster.Walk.Teleport(tx, ty, now);
                    return InstanceProtocol.Teleport(id, tx, ty, worldZ: InstanceProtocol.FollowTerrainZ);
                }, $"merc-no-penalty shadow 0x{id:x} catches up to ({tx}, {ty})");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[merc-no-penalty] catch-up failed: {ex.Message}");
            }
        }
    }
}
