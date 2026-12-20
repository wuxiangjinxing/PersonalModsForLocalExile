using GameServer.Core;
using GameServer.Modding;

/// <summary>
/// Lets every class pick every skill gem a quest offers, grouped by gem colour.
///
/// Class filter: LocalExile filters quest reward choices by the QuestRewards.Characters column in
/// QuestRewardCatalog.Choices(row, classRow): a choice is kept when its class list is empty or contains the current
/// class row. Clearing that column to [] makes every choice available to everyone.
///
/// Order: the reward window lays choices out in the order QuestRewardCatalog.Choices returns them, which is the
/// QuestRewards row order within a RewardOffer. The overlay therefore groups each offer's choices by gem colour,
/// read from SkillGems.GemColour: red (strength), green (dexterity), blue (intelligence), white (no attribute);
/// gems of one colour follow their name. Every other reward (flasks, gear, books, ...) stays after the gems in its
/// original order.
///
/// The filter reads the in-memory ClientTables "QuestRewards" table, so the override publishes an
/// ApplyOverlay copy of that one table with Characters emptied and cross-class duplicates removed.
/// All other tables, and an existing overlay identity (e.g. merged content), are preserved, because
/// ApplyOverlay replaces the whole overlay set. The override lives in process memory and is
/// re-applied by Load() on every gateway start and /mod_reload.
/// </summary>
public sealed class QuestGemsAllClasses : IMod
{
    sealed record Choices(bool Enabled = true);

    Choices choices = new();

    /// <summary>Catalogue GemColour values in display order: 1 red (strength), 2 green (dexterity), 3 blue
    /// (intelligence), 4 white (no attribute). Everything else is not a gem (or an unknown colour) and sorts after
    /// the gems.</summary>
    const int NonGem = 4;

    public void Load(IModContext mod)
    {
        choices = mod.Settings<Choices>();
        if (!choices.Enabled)
        {
            mod.Log("all-class quest gems disabled in settings; stock class filtering kept");
            return;
        }

        var source = ClientTables.Table("QuestRewards");
        var patched = BuildTable(source);

        // ApplyOverlay replaces the entire overlay set. Rebuild it from the current one so other
        // overlays (merged game content, another mod's tables) keep working, and keep its identity
        // so MergedContentSnapshot.Current and the LECE handshake still report the same content.
        var identity = ClientTables.OverlayIdentity;
        var tables = new Dictionary<string, ClientTable>(StringComparer.Ordinal);
        if (MergedContentSnapshot.Current is { } snapshot)
            foreach (var (name, table) in snapshot.Tables)
                tables[name] = table;
        tables["QuestRewards"] = patched;
        ClientTables.ApplyOverlay(tables, identity);

        mod.Log($"quest rewards: {source.Count} rows -> {patched.Count} choices, class filter removed, sorted by gem colour");
    }

    static int CategoryOf(int colour) => colour switch
    {
        1 => 0, // red, strength
        2 => 1, // green, dexterity
        3 => 2, // blue, intelligence
        4 => 3, // white, no attribute
        _ => NonGem,
    };

    /// <summary>Maps a reward's BaseItemTypes row to its colour category and name, from SkillGems.GemColour and the
    /// base item's Name. Rows that are not gems (or carry no known colour) are left out.</summary>
    static Dictionary<int, (int Category, string Name)> GemColours()
    {
        var names = new Dictionary<int, string>();
        foreach (var row in ClientTables.Table("BaseItemTypes"))
            names[row.Index] = row.TextOrNull("Name") ?? "";
        var gems = new Dictionary<int, (int Category, string Name)>();
        foreach (var row in ClientTables.Table("SkillGems"))
        {
            int category = CategoryOf(row.IntOrNull("GemColour") ?? 0);
            if (category == NonGem) continue;
            int reward = row.Int("BaseItemTypesKey");
            gems.TryAdd(reward, (category, names.GetValueOrDefault(reward, "")));
        }
        return gems;
    }

    static ClientTable BuildTable(ClientTable source)
    {
        var columns = source.Columns.ToArray();
        var gems = GemColours();
        var rows = new List<(int Offer, int Category, string Name, int Order, Dictionary<string, object?> Values)>(source.Count);
        var seen = new HashSet<(int Offer, int Reward, int Mode)>();

        foreach (var row in source)
        {
            // Copy every column's stored value, then clear only the class list.
            var values = new Dictionary<string, object?>(columns.Length, StringComparer.Ordinal);
            foreach (var column in columns)
                values[column] = ReadCell(row, column);
            values["Characters"] = Array.Empty<int>();

            // Each gem appears once per class in the stock table. Collapse the copies that now
            // describe the same choice. Mode (__col16) is kept separate: 0 shared, 1 normal, 2 ruthless.
            int offer = row.Int("RewardOffer");
            int reward = row.Int("Reward");
            int mode = row.IntOrNull("__col16") ?? 0;
            if (!seen.Add((offer, reward, mode))) continue;
            rows.Add(gems.TryGetValue(reward, out var gem)
                ? (offer, gem.Category, gem.Name, rows.Count, values)
                : (offer, NonGem, "", rows.Count, values));
        }

        // Offers keep their table order. Inside an offer the gems come first grouped red, green, blue, white and
        // ordered by name within a colour; non-gem choices follow in their original order. OrderBy is stable, and
        // Order is the tie-breaker for equal names.
        var ordered = rows
            .GroupBy(r => r.Offer)
            .SelectMany(g => g
                .OrderBy(r => r.Category)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Order))
            .Select(r => r.Values);
        return ClientTable.FromRows(source.Name, [.. ordered]);
    }

    /// <summary>
    /// A cell's stored value, or null when the generic <see cref="ClientRow.Get"/> cannot read it: some JSON list
    /// columns (QuestRewards.__col12 holds [null] in a few rows) throw InvalidCastException there, and the rows this
    /// mod keeps never read that column. Treating an unreadable cell as null lets the rest of the table copy intact.
    /// </summary>
    static object? ReadCell(ClientRow row, string column)
    {
        try { return row.Get(column); }
        catch (InvalidCastException) { return null; }
    }
}
