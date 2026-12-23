using System.Text;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>LECE client half for Domination: Alt+J opens a champion stats panel fed over HostRuleset 0xA0.</summary>
public sealed class DominationClient : IClientMod
{
    const string Path = "Metadata/UI/Mods/Domination/Champion.ui";
    const string Panel = "domination_champion";
    const int LabelCount = 12;
    const float ContentTop = 92f;
    const float ContentBottom = 452f; // bottom button row starts at y = 476
    const float CompactRowHeight = 28f;
    const float CompactRowStride = 29f;
    const float StatRowHeight = 58f;  // inherited-stat rows reserve two text lines
    const float StatRowStride = 60f;
    const float CompactBudget = 540f; // conservative width: compact rows always stay on one label line
    const float StatBudget = 1000f;   // inherited-stat rows fit at most two label lines inside 58 px
    const int MaxDisplayRows = 600;
    const uint Gold = 0xE0BC92FF;
    const uint Parchment = 0xE6D9C0FF;
    const uint Muted = 0xA89A84FF;
    const uint StatNameColor = 0x9CC8FFFF;  // inherited stat name (light blue)
    const uint StatValueColor = 0xFFD86BFF; // inherited stat value (bright gold)
    const uint NormalRarity = 0xF2F2F2FF;
    const uint MagicRarity = 0x88AAFFFF;
    const uint RareRarity = 0xFFD857FF;
    const uint UniqueRarity = 0xAF60FFFF;

    enum RowKind { Normal, InheritedStat }

    readonly record struct DisplayRow(string Text, RowKind Kind, int NameChars);

    IClientContext? context;
    IUiWindow? window;
    ILabel? title, subtitle, pageLabel;
    IButton? toggleButton;
    readonly ILabel?[] labels = new ILabel?[LabelCount];
    ChampionReport? report;
    DisplayRow[] displayRows = Array.Empty<DisplayRow>();
    readonly List<int> pageStarts = new();
    int page;
    float retryTimer;
    bool unloading;

    public void Load(IClientContext ctx)
    {
        context = ctx;
        unloading = false;
        ctx.TrackDisposable(ctx.Game.Files.RegisterVirtualTextFile(Path, Markup(), priority: 60));
        ctx.TrackDisposable(ctx.Game.Input.Keybinds.Register(
            "domination.toggle_panel", "Toggle champion panel", KeyChord.FromKey('J', KeyModifiers.Alt),
            () => OnThread(() => { if (window is null) Open(); else Close(); }),
            allowWhenTextInputFocused: false, suppressGameInput: true));
        ctx.TrackDisposable(ctx.Net.On<ChampionReport>(r => OnThread(() =>
        {
            report = r;
            RebuildLines();
            page = 0;
            retryTimer = 0;
            Render();
        })));
        ctx.Game.Lifecycle.AreaLeft += AreaLeft;
        ctx.Game.Lifecycle.Disconnected += Disconnected;
        ctx.Game.Lifecycle.Frame += OnFrame;
    }

    public void Unload()
    {
        unloading = true;
        if (context is { } ctx)
        {
            ctx.Game.Lifecycle.AreaLeft -= AreaLeft;
            ctx.Game.Lifecycle.Disconnected -= Disconnected;
            ctx.Game.Lifecycle.Frame -= OnFrame;
        }
        Close();
        context = null;
    }

    void OnThread(Action action)
    {
        if (unloading || context is not { } ctx) return;
        if (ctx.Scheduler.IsOnGameThread) action();
        else ctx.Scheduler.RunOnGameThread(() => { if (!unloading) action(); });
    }

    void AreaLeft(string _) => OnThread(() => { Close(); report = null; });
    void Disconnected(string? _) => OnThread(() => { Close(); report = null; });

    void OnFrame(float deltaSeconds)
    {
        if (unloading || window is null || report is not null) return;
        retryTimer -= deltaSeconds;
        if (retryTimer > 0) return;
        retryTimer = 1.5f;
        Send(new ChampionRequest());
    }

    void Open()
    {
        if (context is not { } ctx || !ctx.Game.Screens.IsInGame
            || ctx.Game.Screens.IsPanelOpen(GamePanel.EscapeMenu)) return;
        var hud = ctx.Game.Screens.GetPanelControl(GamePanel.Hud);
        IUiWindow w;
        try
        {
            w = hud is not null
                ? ctx.Game.Ui.CreateWindowInto(hud, Path, Panel)
                : ctx.Game.Ui.Load(Path, Panel);
            if (w.NativeHandle == 0 || !w.IsOpen || w.Find<ILabel>("champion_title") is null)
            {
                ctx.Logger.Error("[domination] champion panel did not build; leaving native window untouched");
                return;
            }
        }
        catch (Exception ex)
        {
            ctx.Logger.Error($"[domination] failed to create champion panel: {ex.Message}");
            return;
        }
        window = w;
        w.Closed += Detach;
        title = w.Find<ILabel>("champion_title");
        subtitle = w.Find<ILabel>("champion_subtitle");
        pageLabel = w.Find<ILabel>("page_label");
        toggleButton = w.Find<IButton>("capture");
        for (int i = 0; i < LabelCount; i++) labels[i] = w.Find<ILabel>($"line_{i}");
        Bind("close", Close);
        Bind("prev", () => { page = Math.Max(0, page - 1); Render(); });
        Bind("next", () => { page = Math.Min(PageCount - 1, page + 1); Render(); });
        Bind("refresh", () => { report = null; RebuildLines(); Render(); Send(new ChampionRequest()); });
        Bind("capture", ToggleCapture);
        report = null;
        page = 0;
        retryTimer = 1.5f;
        RebuildLines();
        Render();
        Send(new ChampionRequest());

        void Bind(string id, Action action)
        {
            if (w.Find<IButton>(id) is { } button) button.Clicked += action;
        }
    }

    void ToggleCapture()
    {
        report = null;
        retryTimer = 1.5f;
        RebuildLines();
        Render();
        Send(new ChampionToggleRequest());
    }

    void Send<T>(T message)
    {
        if (context is { } ctx && ctx.Game.Screens.IsInGame && ctx.Net.IsHandshakeComplete)
            ctx.Net.Send(message);
    }

    int PageCount => Math.Max(1, pageStarts.Count);

    /// <summary>
    /// Split report lines into compact rows or two-line inherited-stat rows, wrap them with a conservative
    /// per-glyph pixel estimate, and paginate by the real row heights used on screen.
    /// </summary>
    void RebuildLines()
    {
        pageStarts.Clear();
        if (report is null)
        {
            displayRows = Array.Empty<DisplayRow>();
            pageStarts.Add(0);
            return;
        }
        var rows = new List<DisplayRow>(report.Lines.Length);
        bool inherited = false;
        foreach (string raw in report.Lines)
        {
            bool separator = raw.StartsWith("──", StringComparison.Ordinal);
            if (separator)
                inherited = raw.Contains("Inherited stats", StringComparison.Ordinal);
            bool stat = inherited && !separator;
            int nameEnd = -1;
            if (stat)
            {
                int sep = raw.IndexOf(": ", StringComparison.Ordinal);
                if (sep >= 0) nameEnd = sep + 2;
            }
            foreach (var (start, end) in WrapSpans(raw, stat ? StatBudget : CompactBudget))
                rows.Add(MakeRow(raw, start, end, stat, nameEnd));
            if (rows.Count >= MaxDisplayRows) break;
        }
        if (rows.Count > MaxDisplayRows) rows.RemoveRange(MaxDisplayRows, rows.Count - MaxDisplayRows);
        displayRows = rows.ToArray();
        BuildPages();
        context?.Logger.Info($"panel {displayRows.Length} display rows in {PageCount} page(s)");
    }

    static DisplayRow MakeRow(string raw, int start, int end, bool stat, int rawNameEnd)
    {
        end = Math.Clamp(end, start, raw.Length);
        while (end > start && raw[end - 1] == ' ') end--;
        string text = raw[start..end];
        if (!stat) return new DisplayRow(text, RowKind.Normal, 0);
        int nameChars = rawNameEnd < 0 ? text.Length : Math.Clamp(rawNameEnd - start, 0, text.Length);
        return new DisplayRow(text, RowKind.InheritedStat, nameChars);
    }

    void BuildPages()
    {
        pageStarts.Clear();
        if (displayRows.Length == 0)
        {
            pageStarts.Add(0);
            return;
        }
        int i = 0;
        while (i < displayRows.Length)
        {
            pageStarts.Add(i);
            float y = ContentTop;
            int count = 0;
            while (i < displayRows.Length && count < LabelCount)
            {
                bool stat = displayRows[i].Kind == RowKind.InheritedStat;
                float height = stat ? StatRowHeight : CompactRowHeight;
                float stride = stat ? StatRowStride : CompactRowStride;
                if (count > 0 && y + height > ContentBottom) break;
                y += stride;
                i++;
                count++;
            }
            if (count == 0) i++; // guarantee progress
        }
    }

    static IEnumerable<(int Start, int End)> WrapSpans(string line, float budget)
    {
        if (line.Length == 0) { yield return (0, 0); yield break; }
        int start = 0;
        while (start < line.Length)
        {
            float width = 0f;
            int i = start, split = -1;
            while (i < line.Length)
            {
                float w = CharWidth(line[i]);
                if (width + w > budget) break;
                width += w;
                if (i > start && IsBreak(line[i])) split = i;
                i++;
            }
            if (i == line.Length)
            {
                yield return (start, line.Length);
                break;
            }
            int end = split > start ? split + 1 : i;
            if (end <= start) end = start + 1;
            yield return (start, end);
            start = end;
            while (start < line.Length && line[start] == ' ') start++;
        }
    }

    static bool IsBreak(char c) => c is ' ' or ',' or ';' or '，' or '、' or '；' or '：' or ')' or '）' or '·';

    /// <summary>Conservative per-glyph pixel estimate for Fonts.Small (probe: M ≈ 19 px), biased upward.</summary>
    static float CharWidth(char c) => c switch
    {
        >= '\u2E80' => 26f, // CJK ideographs and fullwidth punctuation
        '\u2500' => 24f,    // box-drawing section rule
        'M' or 'W' or 'm' or 'w' => 20f,
        >= 'A' and <= 'Z' => 18f,
        >= '0' and <= '9' => 13f,
        ' ' => 8f,
        _ => 12f,
    };

    void Render()
    {
        if (window is null) return;
        if (title is not null) title.Text = "";
        if (subtitle is not null)
        {
            subtitle.Text = report is null ? "正在读取冠军属性……"
                : report.Level == 0 ? "当前没有出战的冠军" : $"{report.Name}  ·  Lv {report.Level}  ·  {report.Rarity}";
            subtitle.SetForegroundColorRgba(report is null || report.Level == 0 ? Muted : RarityColor(report.Rarity));
        }
        if (toggleButton is not null)
            toggleButton.Text = report is null ? "Capture: ..." : report.CaptureEnabled ? "Capture: ON" : "Capture: OFF";

        int start = page < pageStarts.Count ? pageStarts[page] : 0;
        int end = page + 1 < pageStarts.Count ? pageStarts[page + 1] : displayRows.Length;
        float y = ContentTop;
        for (int i = 0; i < labels.Length; i++)
        {
            var label = labels[i];
            if (label is null) continue;
            int index = start + i;
            if (index >= end)
            {
                label.Visible = false;
                label.Text = "";
                continue;
            }
            var row = displayRows[index];
            bool stat = row.Kind == RowKind.InheritedStat;
            label.Visible = true;
            PlaceRow(label, y, stat ? StatRowHeight : CompactRowHeight);
            if (stat)
            {
                int nameLen = Math.Clamp(row.NameChars, 0, row.Text.Length);
                if (nameLen <= 0)
                {
                    label.Text = row.Text;
                    label.SetForegroundColorRgba(StatValueColor);
                }
                else if (nameLen >= row.Text.Length)
                {
                    label.Text = row.Text;
                    label.SetForegroundColorRgba(StatNameColor);
                }
                else
                {
                    label.SetRuns(new[]
                    {
                        new UiTextRun(row.Text[..nameLen], StatNameColor),
                        new UiTextRun(row.Text[nameLen..], StatValueColor),
                    });
                }
            }
            else
            {
                label.Text = row.Text;
                label.SetForegroundColorRgba(row.Text.StartsWith("──", StringComparison.Ordinal) ? Gold
                    : row.Text == "（无继承词缀）" || row.Text == "（无可用技能）" ? Muted
                    : Parchment);
            }
            y += stat ? StatRowStride : CompactRowStride;
        }
        if (pageLabel is not null) pageLabel.Text = $"{page + 1} / {PageCount}";
    }

    void PlaceRow(ILabel label, float y, float height)
    {
        label.SetSize(624f, height);
        if (window is not { } w || title is not { } t || t.Rect.Width <= 100f) return;
        // The title sits at (30, 20) inside the root frame, so its absolute rect reveals the frame origin.
        float rootX = t.Rect.X - 30f;
        float rootY = t.Rect.Y - 20f;
        label.MoveTo(rootX + 48f, rootY + y);
    }

    static uint RarityColor(string rarity) => rarity switch
    {
        "Magic" => MagicRarity,
        "Rare" => RareRarity,
        "Unique" => UniqueRarity,
        _ => NormalRarity,
    };

    void Close()
    {
        if (window is not { } w) return;
        w.Closed -= Detach;
        Detach();
        Discard(w);
    }

    static void Discard(IUiWindow window)
    {
        try
        {
            window.Visible = false;
            if (window.IsOpen) window.Close();
        }
        catch (Exception) { } // best effort: a half-built window must not keep receiving frames
    }

    void Detach()
    {
        window = null;
        title = subtitle = pageLabel = null;
        toggleButton = null;
        Array.Clear(labels);
        displayRows = Array.Empty<DisplayRow>();
        pageStarts.Clear();
        retryTimer = 0;
    }

    static string Markup()
    {
        var b = new StringBuilder();
        b.AppendLine("// Domination champion attributes panel (3.29.3d)");
        b.AppendLine("<DEFINITIONS>");
        b.AppendLine("begin Frame");
        b.AppendLine($"\tid = {Panel};");
        b.AppendLine("\taspect_mode = scaley;");
        b.AppendLine("\tsize = 720, 560;");
        b.AppendLine("\tauto_size = false, false;");
        b.AppendLine("\tvisible = true;");
        b.AppendLine("\tmouse_enabled = true;");
        b.AppendLine("\tpropagate_properties = false;");
        b.AppendLine("\tbackground = \"Art/2DArt/UIImages/Common/Background1\", tile;");
        b.AppendLine("\tborder = normal,");
        b.AppendLine("\t\t\"Art/2DArt/UIImages/Common/OrnateTopLeft\", \"Art/2DArt/UIImages/Common/OrnateTop\", \"Art/2DArt/UIImages/Common/OrnateTopRight\",");
        b.AppendLine("\t\t\"Art/2DArt/UIImages/Common/OrnateLeft\", \"Art/2DArt/UIImages/Common/OrnateRight\",");
        b.AppendLine("\t\t\"Art/2DArt/UIImages/Common/OrnateBottomLeft\", \"Art/2DArt/UIImages/Common/OrnateBottom\", \"Art/2DArt/UIImages/Common/OrnateBottomRight\";");
        b.AppendLine("\tborder_position = inside;");
        // Empty anchor kept at the frame origin (PlaceRow derives rootX/rootY from its rect).
        Label("champion_title", 30, 20, 660, 32, "MiddleCentre", "");
        Label("champion_subtitle", 30, 34, 660, 30, "MiddleCentre", "");
        // Compact defaults; inherited-stat rows are moved/resized at runtime to reserve two text lines.
        for (int i = 0; i < LabelCount; i++) Label($"line_{i}", 48, 92 + i * 29, 624, 28, "MiddleLeft", "");
        Button("prev", 48, 476, 90, "Previous");
        Button("next", 146, 476, 90, "Next");
        Label("page_label", 244, 476, 90, 32, "MiddleCentre", "1 / 1");
        Button("refresh", 342, 476, 90, "Refresh");
        Button("capture", 440, 476, 140, "Capture: ...");
        Button("close", 588, 476, 102, "Close");
        b.AppendLine("end");
        return b.ToString();

        void Label(string id, int x, int y, int w, int h, string align, string text)
        {
            b.AppendLine("\tbegin Label");
            b.AppendLine($"\t\tid = {id};");
            b.AppendLine($"\t\tlocation = {x}, {y};");
            b.AppendLine($"\t\tsize = {w}, {h};");
            b.AppendLine("\t\tauto_size = false;");
            b.AppendLine($"\t\ttext_align = {align};");
            b.AppendLine("\t\tfont = Fonts.Small;");
            b.AppendLine("\t\tforeground_colour = rgb( 224, 188, 146 );");
            b.AppendLine($"\t\ttext = \"{text}\";");
            b.AppendLine("\tend");
        }
        void Button(string id, int x, int y, int w, string text)
        {
            b.AppendLine("\tbegin Button");
            b.AppendLine($"\t\tid = {id};");
            b.AppendLine($"\t\tlocation = {x}, {y};");
            b.AppendLine($"\t\tsize = {w}, 32;");
            b.AppendLine("\t\tmouse_enabled = true;");
            b.AppendLine($"\t\ttext = \"{text}\";");
            b.AppendLine("\tend");
        }
    }
}
