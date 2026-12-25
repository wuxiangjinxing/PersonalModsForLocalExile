using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using GameServer.Core;
using GameServer.Core.Protocol.Instance;
using GameServer.Core.World;
using static Game;

// LECE's host ruleset (0xA0) carries the panel request, capture toggle and the current champion report.
// The client half (Client/DominationClient.cs) uses the same channel ("domination") and
// message types ("ChampionRequest" / "ChampionToggleRequest" / "ChampionReport") through LocalExile.Client.Sdk.
internal static class ChampionPanel
{
    const string Channel = "domination";
    const byte Ruleset = 0xA0;
    const string RequestType = "ChampionRequest";
    const string ToggleType = "ChampionToggleRequest";
    const string ReportType = "ChampionReport";
    const int MaxLines = 240;
    static long sequence;
    static Func<Player, bool>? captureEnabled;
    static Func<Player, bool?, bool>? setCapture;

    public static void Register(string owner, Func<Player, bool> getCapture, Func<Player, bool?, bool> toggleCapture)
    {
        captureEnabled = getCapture;
        setCapture = toggleCapture;
        GameEvents.RulesetAction(Ruleset).Add(owner, Handle);
        GameEvents.Command(owner, "champion", "/champion shows your champion's stats (LECE panel: Alt+J)",
            async (player, _) => await ReplySummary(player));
    }

    static async Task<bool> Handle(Player player, ReadOnlyMemory<byte> payload)
    {
        if (player.Closed || player.LeavingArea || !Decode(payload.Span, out var channel, out var type)) return false;
        if (channel != Channel || type is not (RequestType or ToggleType)) return false;
        if (type == ToggleType) setCapture?.Invoke(player, null);
        string json = Report(player);
        if (!player.Closed && !player.LeavingArea)
            await Program.Send(player, InstanceRulesets.Data(Ruleset, Encode(json)), "Domination champion report");
        return true;
    }

    static GolemState.Golem? Champion(Player player) =>
        player.Summons.Fighters.Values.FirstOrDefault(g =>
            player.Summons.Definitions.GetValueOrDefault(g.Id)?.KeepsRaisedLevel == true);

    static async Task ReplySummary(Player player)
    {
        using var scope = ProjectileMutation(player, advance: false);
        var champion = Champion(player);
        if (champion is null)
        {
            await player.Commands!.Reply("You have no active Domination champion.");
            return;
        }
        var m = champion.Monster;
        var affixes = champion.InheritedMods.Affixes.Select(DescribeAffix).Take(6).ToArray();
        await player.Commands!.Reply($"Champion: {m.Variety?.Name ?? "Champion"} (Lv {m.Level}, {m.Rarity}) — "
            + $"生命 {m.Life:N0}/{m.MaxLife:N0}");
        foreach (string line in affixes) await player.Commands!.Reply(line);
        var skills = ChampionSkills(player, m);
        var skillNames = skills.Select(SkillDisplayName).Where(n => n.Length > 0).Take(8).ToArray();
        if (skillNames.Length > 0) await player.Commands!.Reply("Skills: " + string.Join(", ", skillNames));
        await player.Commands!.Reply($"Domination capture: {(captureEnabled?.Invoke(player) == true ? "on" : "off")}.");
        await player.Commands!.Reply("Full stats: Alt+J (LECE champion panel).");
    }

    static string Report(Player player)
    {
        using var scope = ProjectileMutation(player, advance: false);
        var champion = Champion(player);
        bool enabled = captureEnabled?.Invoke(player) == true;
        if (champion is null)
            return Json(new ChampionReport("", "", 0, "", enabled, [], [], []));

        var m = champion.Monster;
        var e = m.Effects;

        // The client resolves the localized affix name from ModId. The panel shows only the affix name: the per-affix
        // stat detail is the Inherited-stats section below, so the same bonus is never displayed twice.
        var affixes = champion.InheritedMods.Affixes
            .Select(a =>
            {
                var row = Program.Items.Mods.ByHash(a.Hash);
                return row is null
                    ? new ChampionAffix("", Program.Items.Mods.Describe(a), "")
                    : new ChampionAffix(row.Id, DisplayedModName(row), "");
            })
            .ToArray();

        var skills = ChampionSkills(player, m).ToArray();

        var tail = new List<string> { "── 战斗属性 · Combat ──" };
        tail.Add($"生命 {m.Life:N0} / {m.MaxLife:N0}");
        tail.Add($"能量护盾 {champion.Shield:N0} / {champion.MaximumShield:N0}");
        tail.Add($"伤害提高 {e[Stat.DamagePlusPct]:+0;-0;0}%");
        tail.Add($"攻击速度提高 {e[Stat.AttackSpeedPlusPct] + e[Stat.AttackAndCastSpeedPlusPct]:+0;-0;0}%");
        tail.Add($"施法速度提高 {e[Stat.BaseCastSpeedPlusPct] + e[Stat.AttackAndCastSpeedPlusPct]:+0;-0;0}%");
        tail.Add($"移动速度提高 {e.MovementPct:+0;-0;0}%");
        tail.Add($"物理减伤 {e.PhysicalReduction}%");
        tail.Add($"火焰抗性 {e.Resistance(DamageType.Fire):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Fire)}%)");
        tail.Add($"冰霜抗性 {e.Resistance(DamageType.Cold):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Cold)}%)");
        tail.Add($"闪电抗性 {e.Resistance(DamageType.Lightning):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Lightning)}%)");
        tail.Add($"混沌抗性 {e.Resistance(DamageType.Chaos):+0;-0;0}% (上限 {e.MaximumResistance(DamageType.Chaos)}%)");
        tail.Add($"隐藏生命加成 {champion.InheritedMods.Effects[MonsterModCatalog.MapHiddenLifeStat]:+0;-0;0}%");
        tail.Add($"隐藏伤害加成 {champion.InheritedMods.Effects[MonsterModCatalog.MapHiddenDamageStat]:+0;-0;0}%");
        tail.Add($"神龛数量 {champion.InheritedMods.ShrineBuffRows?.Count ?? 0}");

        var effects = champion.InheritedMods.Effects.Stats
            .Where(p => p.Value != 0)
            .OrderBy(p => Program.Stats.Name(p.Key))
            .Select(p => $"{Program.Stats.Name(p.Key)}: {p.Value:+0;-0;0}")
            .ToArray();
        if (effects.Length > 0)
        {
            tail.Add("── 继承效果 · Inherited stats ──");
            tail.AddRange(effects);
        }

        return Json(new ChampionReport(
            m.Variety?.Id ?? "",
            m.Variety?.Name ?? "",
            m.Level,
            m.Rarity.ToString(),
            enabled,
            affixes,
            skills,
            tail.Take(MaxLines).ToArray()));
    }

    static string Json(ChampionReport report)
    {
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("VarietyId", report.VarietyId);
            w.WriteString("VarietyName", report.VarietyName);
            w.WriteNumber("Level", report.Level);
            w.WriteString("Rarity", report.Rarity);
            w.WriteBoolean("CaptureEnabled", report.CaptureEnabled);

            w.WriteStartArray("Affixes");
            foreach (var affix in report.Affixes)
            {
                w.WriteStartObject();
                w.WriteString("ModId", affix.ModId);
                w.WriteString("EnglishName", affix.EnglishName);
                w.WriteString("Description", affix.Description);
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("Skills");
            foreach (var skill in report.Skills)
            {
                w.WriteStartObject();
                w.WriteString("ActiveSkillId", skill.ActiveSkillId);
                w.WriteString("EnglishName", skill.EnglishName);
                if (skill.CooldownSeconds is { } cooldown) w.WriteNumber("CooldownSeconds", cooldown);
                else w.WriteNull("CooldownSeconds");
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("TailLines");
            foreach (var line in report.TailLines) w.WriteStringValue(line);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>The champion's usable skills, as ActiveSkills.dat ids (plus kit cooldown) for the client to name.</summary>
    static List<ChampionSkill> ChampionSkills(Player player, SpawnedMonster m)
    {
        var catalog = SkillsFor(player);
        var effects = new List<int>();
        void Add(int effect) { if (effect >= 0 && !effects.Contains(effect)) effects.Add(effect); }
        foreach (var entry in m.Kit) Add(entry.Effect);
        if (m.KitSource is { Effect: >= 0 }) Add(m.KitSource.Effect);
        foreach (var (effect, _) in m.SkillIds) Add(effect);
        if (effects.Count == 0 && m.Variety is { } variety)
            foreach (int effect in BossKits.Effects(catalog, variety, forSummon: true)) Add(effect);
        var result = new List<ChampionSkill>(effects.Count);
        foreach (int effect in effects)
        {
            if (ResolveActiveSkill(effect, out string activeSkillId) is not { Length: > 0 } englishName) continue;
            double? cooldown = m.Kit.FirstOrDefault(k => k.Effect == effect) is { CooldownSeconds: > 0 } timed
                ? timed.CooldownSeconds : null;
            result.Add(new ChampionSkill(activeSkillId, englishName, cooldown));
        }
        return result;
    }

    /// <summary>Resolve a granted effect to its ActiveSkills.dat id; returns the server-side English display name for chat fallback.</summary>
    static string? ResolveActiveSkill(int effect, out string activeSkillId)
    {
        activeSkillId = "";
        var granted = ClientTables.TableOrNull("GrantedEffects");
        var active = ClientTables.TableOrNull("ActiveSkills");
        if (granted is null || active is null || effect < 0 || effect >= granted.Count
            || granted[effect].IntOrNull("ActiveSkill") is not int a || a < 0 || a >= active.Count) return null;
        if (active[a].TextOrNull("Id") is not { Length: > 0 } id) return null;
        // ActiveSkills.Id "melee" is the basic Default Attack every monster gets; not a real usable skill.
        if (id is "melee" or "main_hand_attack" or "off_hand_attack") return null;
        activeSkillId = id;
        if (active[a].TextOrNull("DisplayedName") is not { Length: > 0 } shown) return null;
        return string.Equals(shown, "Default Attack", StringComparison.OrdinalIgnoreCase) ? null : shown;
    }

    /// <summary>Chat fallback: the server's English skill name plus its cooldown.</summary>
    static string SkillDisplayName(ChampionSkill skill)
    {
        if (skill.EnglishName.Length == 0) return "";
        return skill.CooldownSeconds is { } cd && cd > 0 ? $"{skill.EnglishName} (CD {cd:0.#}s)" : skill.EnglishName;
    }

    // stat_descriptions from client.db (Metadata/StatDescriptions): the same wording the client uses under a
    // monster's health bar and on item tooltips, so affixes can be shown as readable lines instead of stat ids.
    static StatDescriptions? statTextDescriptions;
    static StatDescriptions? localizedTextDescriptions;

    static StatDescriptions TextDescriptions()
    {
        if (statTextDescriptions is null)
        {
            try { statTextDescriptions = StatDescriptions.Load(); }
            catch { statTextDescriptions = StatDescriptions.Parse([]); }
        }
        return statTextDescriptions;
    }

    /// <summary>zh-Hant stat_descriptions blocks extracted from the game's GGPK, matching the wording shown
    /// under a monster's health bar in the localized client. Falls back to empty if parsing ever fails.</summary>
    static StatDescriptions LocalizedDescriptions()
    {
        if (localizedTextDescriptions is null)
        {
            try
            {
                localizedTextDescriptions = StatDescriptions.Parse(
                    AffixText.StatDescriptionsText.Replace("\r\n", "\n").Split('\n'));
            }
            catch { localizedTextDescriptions = StatDescriptions.Parse([]); }
        }
        return localizedTextDescriptions;
    }

    /// <summary>Human-readable affix line: the mod's displayed name plus the client's stat descriptions for its rolled stats.</summary>
    static string DescribeAffix(ItemMod mod)
    {
        var row = Program.Items.Mods.ByHash(mod.Hash);
        if (row is null) return Program.Items.Mods.Describe(mod);
        string name = DisplayedModName(row);
        var effects = DescribeEffects(row, mod.Values);
        if (effects.Count == 0) return name.Length > 0 ? name : row.Id;
        string text = string.Join("；", effects);
        return name.Length > 0 && name != row.Id ? $"{name}：{text}" : text;
    }

    /// <summary>The mod's localized display name (zh-Hant Mods.dat Name), falling back to the server's
    /// English display name or a spaced form of its id when no localized entry exists.</summary>
    static string DisplayedModName(ModCatalog.Mod row)
    {
        if (AffixText.ModNames.TryGetValue(row.Id, out string? localized) && localized.Length > 0)
            return localized;
        string name = row.Name.Trim();
        if (name.Length > 0 && !string.Equals(name, row.Id, StringComparison.Ordinal)) return name;
        string id = row.Id;
        if (id.StartsWith("MonsterMod", StringComparison.Ordinal)) id = id["MonsterMod".Length..];
        id = System.Text.RegularExpressions.Regex.Replace(id, @"(?<=[a-z0-9])(?=[A-Z])", " ");
        return id.Trim();
    }

    /// <summary>Turn a mod's rolled stats into readable description lines, preferring zh-Hant wording
    /// (matching the localized monster health-bar text) and falling back to the English client.db text.</summary>
    static List<string> DescribeEffects(ModCatalog.Mod row, IReadOnlyList<int> values)
    {
        var lines = DescribeEffectsWith(LocalizedDescriptions(), row, values);
        return lines.Count > 0 ? lines : DescribeEffectsWith(TextDescriptions(), row, values);
    }

    static List<string> DescribeEffectsWith(StatDescriptions descriptions, ModCatalog.Mod row, IReadOnlyList<int> values)
    {
        var lines = new List<string>();
        if (row.Stats.Count == 0 || descriptions.All.Count == 0) return lines;
        var byStat = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < row.Stats.Count && i < values.Count; i++)
        {
            string stat = row.Stats[i].Name;
            if (stat.Length == 0) continue;
            byStat[stat] = byStat.TryGetValue(stat, out int prior) ? prior + values[i] : values[i];
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < row.Stats.Count; i++)
        {
            string stat = row.Stats[i].Name;
            if (stat.Length == 0 || used.Contains(stat)) continue;
            var description = descriptions.For(stat);
            if (description is null) continue;
            if (TryDescribe(description, byStat, out string text) && text.Length > 0 && seen.Add(text))
                lines.Add(text);
            foreach (string covered in description.Stats) used.Add(covered);
        }
        return lines;
    }

    /// <summary>Pick the first stat_descriptions variant whose conditions hold, then apply its handlers and format it.</summary>
    static bool TryDescribe(StatDescriptions.Description description, IReadOnlyDictionary<string, int> byStat, out string text)
    {
        text = "";
        var values = new double[description.Stats.Count];
        for (int i = 0; i < values.Length; i++)
            values[i] = byStat.TryGetValue(description.Stats[i], out int value) ? value : 0;
        foreach (var variant in description.Variants)
        {
            bool matches = true;
            for (int i = 0; i < description.Stats.Count; i++)
            {
                string condition = i < variant.Conditions.Count ? variant.Conditions[i] : "#";
                if (!ConditionMatches(condition, values[i])) { matches = false; break; }
            }
            if (!matches) continue;
            var shown = (double[])values.Clone();
            int[] precision = new int[shown.Length];
            Array.Fill(precision, 2); // trimmed decimals; integer values still print as integers
            foreach (var (handler, statIndex) in variant.Handlers)
                ApplyHandler(handler, statIndex, shown, precision);
            text = FormatDescription(variant.Text, shown, precision);
            return true;
        }
        return false;
    }

    /// <summary>stat_descriptions condition: "#" any, "!0" non-zero, "A|B" inclusive bounds ("#" open), or an exact value.</summary>
    static bool ConditionMatches(string condition, double value)
    {
        if (condition.Length == 0 || condition == "#") return true;
        if (condition == "!0") return value != 0;
        int bar = condition.IndexOf('|');
        if (bar >= 0)
        {
            string lo = condition[..bar], hi = condition[(bar + 1)..];
            if (lo.Length > 0 && lo != "#"
                && (!double.TryParse(lo, NumberStyles.Float, CultureInfo.InvariantCulture, out double min) || value < min)) return false;
            if (hi.Length > 0 && hi != "#"
                && (!double.TryParse(hi, NumberStyles.Float, CultureInfo.InvariantCulture, out double max) || value > max)) return false;
            return true;
        }
        return double.TryParse(condition, NumberStyles.Float, CultureInfo.InvariantCulture, out double exact) && value == exact;
    }

    /// <summary>Apply a stat_descriptions value handler ("negate", "divide_by_one_hundred", ...) to one stat value.</summary>
    static void ApplyHandler(string handler, int statIndex, double[] values, int[] precision)
    {
        int index = statIndex - 1;
        if (index < 0 || index >= values.Length) return;
        double v = values[index];
        switch (handler)
        {
            case "negate": v = -v; break;
            case "double": v *= 2; break;
            case "negate_and_double": v = -2 * v; break;
            case "times_twenty": v *= 20; break;
            case "times_one_point_five": v *= 1.5; break;
            case "plus_two_hundred": v += 200; break;
            case "divide_by_one_hundred":
            case "divide_by_one_hundred_1dp":
            case "divide_by_one_hundred_2dp":
            case "divide_by_one_hundred_2dp_if_required": v /= 100; break;
            case "divide_by_one_hundred_0dp": v /= 100; precision[index] = 0; break;
            case "divide_by_one_hundred_and_negate": v = -v / 100; break;
            case "divide_by_ten_0dp": v /= 10; precision[index] = 0; break;
            case "divide_by_ten_1dp":
            case "divide_by_ten_1dp_if_required": v /= 10; precision[index] = 1; break;
            case "divide_by_two_0dp": v /= 2; precision[index] = 0; break;
            case "divide_by_three": v /= 3; break;
            case "divide_by_four": v /= 4; break;
            case "divide_by_five": v /= 5; break;
            case "divide_by_six": v /= 6; break;
            case "divide_by_twelve": v /= 12; break;
            case "divide_by_fifteen_0dp": v /= 15; precision[index] = 0; break;
            case "divide_by_twenty": v /= 20; break;
            case "divide_by_twenty_then_double_0dp": v = v / 20 * 2; precision[index] = 0; break;
            case "divide_by_one_thousand": v /= 1000; break;
            case "milliseconds_to_seconds":
            case "milliseconds_to_seconds_2dp":
            case "milliseconds_to_seconds_2dp_if_required": v /= 1000; break;
            case "milliseconds_to_seconds_0dp": v /= 1000; precision[index] = 0; break;
            case "milliseconds_to_seconds_1dp": v /= 1000; precision[index] = 1; break;
            case "deciseconds_to_seconds": v /= 10; break;
            case "per_minute_to_per_second":
            case "per_minute_to_per_second_2dp":
            case "per_minute_to_per_second_2dp_if_required": v /= 60; break;
            case "per_minute_to_per_second_0dp": v /= 60; precision[index] = 0; break;
            case "per_minute_to_per_second_1dp": v /= 60; precision[index] = 1; break;
            case "permyriad_per_minute_to_%_per_second": v /= 6000; break;
            case "60%_of_value": v *= 0.6; break;
            case "30%_of_value": v *= 0.3; break;
            default: return; // canonical_stat, passive_hash, ...: no numeric change
        }
        values[index] = v;
    }

    /// <summary>Fill "{0}"/"{1}"/"{0:+d}" placeholders and turn the literal "\n" stat_descriptions line break into a space.</summary>
    static string FormatDescription(string text, double[] values, int[] precision)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = text.Replace("\\n", " ");
        var sb = new StringBuilder(text.Length + 16);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c != '{') { sb.Append(c); continue; }
            int close = text.IndexOf('}', i + 1);
            if (close < 0) { sb.Append(c); continue; }
            string token = text.Substring(i + 1, close - i - 1);
            string indexPart = token;
            string spec = "";
            int colon = token.IndexOf(':');
            if (colon >= 0) { indexPart = token[..colon]; spec = token[(colon + 1)..]; }
            if (!int.TryParse(indexPart, out int index) || index < 0 || index >= values.Length)
            {
                sb.Append(text, i, close - i + 1);
                i = close;
                continue;
            }
            sb.Append(FormatNumber(values[index], precision[index], spec.Contains('+')));
            i = close;
        }
        return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    static string FormatNumber(double value, int precision, bool forceSign)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        int decimals = Math.Clamp(precision < 0 ? 2 : precision, 0, 6);
        double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        string text = rounded == Math.Truncate(rounded)
            ? ((long)rounded).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString(decimals <= 1 ? "0.#" : "0.##", CultureInfo.InvariantCulture);
        return forceSign && rounded >= 0 ? "+" + text : text;
    }

    static bool Decode(ReadOnlySpan<byte> data, out string channel, out string type)
    {
        channel = type = "";
        if (data.Length < 22 || BinaryPrimitives.ReadUInt32BigEndian(data) != 0x4E4D4F44
            || BinaryPrimitives.ReadUInt16BigEndian(data[4..]) != 1) return false;
        int pos = 6;
        int n = BinaryPrimitives.ReadUInt16BigEndian(data[pos..]); pos += 2;
        if (n is < 1 or > 128 || pos + n + 2 > data.Length) return false;
        channel = Encoding.UTF8.GetString(data.Slice(pos, n)); pos += n;
        n = BinaryPrimitives.ReadUInt16BigEndian(data[pos..]); pos += 2;
        if (n is < 1 or > 128 || pos + n + 4 > data.Length) return false;
        type = Encoding.UTF8.GetString(data.Slice(pos, n)); pos += n;
        uint size = BinaryPrimitives.ReadUInt32BigEndian(data[pos..]); pos += 4;
        return pos + (long)size + 8 == data.Length;
    }

    static byte[] Encode(string json)
    {
        byte[] channel = Encoding.UTF8.GetBytes(Channel);
        byte[] type = Encoding.UTF8.GetBytes(ReportType);
        byte[] body = Encoding.UTF8.GetBytes(json);
        byte[] result = new byte[22 + channel.Length + type.Length + body.Length];
        Span<byte> span = result;
        BinaryPrimitives.WriteUInt32BigEndian(span, 0x4E4D4F44);
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], 1);
        int pos = 6;
        BinaryPrimitives.WriteUInt16BigEndian(span[pos..], (ushort)channel.Length); pos += 2;
        channel.CopyTo(span[pos..]); pos += channel.Length;
        BinaryPrimitives.WriteUInt16BigEndian(span[pos..], (ushort)type.Length); pos += 2;
        type.CopyTo(span[pos..]); pos += type.Length;
        BinaryPrimitives.WriteUInt32BigEndian(span[pos..], (uint)body.Length); pos += 4;
        body.CopyTo(span[pos..]); pos += body.Length;
        BinaryPrimitives.WriteInt64BigEndian(span[pos..], Interlocked.Increment(ref sequence));
        return result;
    }
}
