using System.Globalization;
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

    /// <summary>PoE 支持的非英文语言目录名；英文表即回退名，无需查表。</summary>
    static readonly string[] LocalizedLanguages =
    {
        "French", "German", "Spanish", "Portuguese",
        "Russian", "Thai", "Korean", "Traditional Chinese", "Japanese",
    };

    enum RowKind { Normal, InheritedStat }

    readonly record struct DisplayRow(string Text, RowKind Kind, int NameChars);

    IClientContext? context;
    string? activeLanguage; // null = 英文（直接用服务端下发的英文名，不查表）
    /// <summary>按钮是否显示中文：ini 语言含 Chinese，或英文/未指定时按 Windows 界面语言兜底，
    /// 以覆盖「汉化客户端 + language=en」的中文环境。</summary>
    bool ChineseButtons => activeLanguage is null
        ? FallbackLanguage() is not null
        : activeLanguage.Contains("Chinese", StringComparison.OrdinalIgnoreCase);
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
        activeLanguage = DetectLanguage();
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
        activeLanguage = DetectLanguage(); // 打开面板时重读一次，覆盖运行中改 ini 的情况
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
            if (w.Find<IButton>(id) is not { } button) return;
            button.Text = ButtonLabel(id, ChineseButtons);
            button.Clicked += action;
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
    /// Build the panel rows: localized affix/skill names (dat-table lookup, no description parsing), then the
    /// server's tail lines (combat + inherited stats). Long lines are wrapped with a conservative per-glyph
    /// pixel estimate and paginated by the real row heights used on screen.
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

        // Raw lines carry their row kind and, for affix/inherited-stat rows, the index where the name part ends.
        var raw = new List<(string Text, RowKind Kind, int NameEnd)>(MaxDisplayRows);

        raw.Add(("── 词缀 · Affixes ──", RowKind.Normal, -1));
        if (report.Affixes.Length == 0)
            raw.Add(("（无继承词缀）", RowKind.Normal, -1));
        else
            foreach (var affix in report.Affixes)
            {
                // Only the localized affix name: the stat detail lives in the Inherited-stats section.
                raw.Add((LocalizeMod(affix.ModId, affix.EnglishName), RowKind.Normal, -1));
            }
        raw.Add(("── 技能 · Skills ──", RowKind.Normal, -1));
        if (report.Skills.Length == 0)
            raw.Add(("（无可用技能）", RowKind.Normal, -1));
        else
            foreach (var skill in report.Skills)
            {
                string name = LocalizeSkill(skill.ActiveSkillId, skill.EnglishName);
                if (skill.CooldownSeconds is { } cd && cd > 0) name += $" (CD {cd:0.#}s)";
                raw.Add((name, RowKind.Normal, -1));
            }

        bool inherited = false;
        foreach (string line in report.TailLines)
        {
            bool separator = line.StartsWith("──", StringComparison.Ordinal);
            if (separator) inherited = line.Contains("Inherited stats", StringComparison.Ordinal);
            raw.Add((line, separator ? RowKind.Normal : inherited ? RowKind.InheritedStat : RowKind.Normal, -1));
        }

        var rows = new List<DisplayRow>(MaxDisplayRows);
        foreach (var (text, kind, _) in raw)
        {
            int rawNameEnd = -1;
            if (kind == RowKind.InheritedStat)
            {
                int sep = text.IndexOf(": ", StringComparison.Ordinal);
                if (sep >= 0) rawNameEnd = sep + 2;
            }
            bool compact = kind != RowKind.InheritedStat;
            foreach (var (start, end) in WrapSpans(text, compact ? CompactBudget : StatBudget))
                rows.Add(MakeRow(text, start, end, kind, rawNameEnd));
            if (rows.Count >= MaxDisplayRows) break;
        }
        if (rows.Count > MaxDisplayRows) rows.RemoveRange(MaxDisplayRows, rows.Count - MaxDisplayRows);
        displayRows = rows.ToArray();
        BuildPages();
        context?.Logger.Info($"panel {displayRows.Length} display rows in {PageCount} page(s)");
    }

    /// <summary>
    /// 读取游戏自己的 production_Config.ini 的 [LANGUAGE] language=，得到当前客户端语言目录名。
    /// 有效完整名直接返回；无效值按 Windows 界面语言兜底（中文→繁体中文表，其余→英文/不查表）。
    /// </summary>
    static string? DetectLanguage()
    {
        try
        {
            string ini = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "My Games", "Path of Exile", "LocalExile", "production_Config.ini");
            if (!File.Exists(ini)) return FallbackLanguage();
            foreach (string raw in File.ReadLines(ini))
            {
                string line = raw.Trim();
                if (!line.StartsWith("language=", StringComparison.OrdinalIgnoreCase)) continue;
                string value = line["language=".Length..].Trim();
                if (string.IsNullOrWhiteSpace(value)) return FallbackLanguage();
                if (string.Equals(value, "English", StringComparison.OrdinalIgnoreCase)) return null;
                foreach (string known in LocalizedLanguages)
                    if (string.Equals(value, known, StringComparison.OrdinalIgnoreCase))
                        return known;
                return FallbackLanguage(); // 非完整语言名（如 fr）：按游戏 fallback 行为处理
            }
        }
        catch (Exception) { }
        return FallbackLanguage();
    }

    static string? FallbackLanguage()
    {
        try
        {
            string ui = CultureInfo.InstalledUICulture.Name; // 如 zh-CN
            return ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "Traditional Chinese" : null;
        }
        catch (Exception) { return null; }
    }

    string LocalizeMonster(string varietyId, string fallback)
    {
        if (context is not { } ctx || string.IsNullOrEmpty(varietyId) || activeLanguage is null) return fallback;
        try
        {
            var row = ctx.Game.DatTables.FindRowById("MonsterVarieties", varietyId, activeLanguage);
            var name = row?.GetString("Name", "");
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch (Exception) { }
        return fallback;
    }

    string LocalizeMod(string modId, string fallback)
    {
        if (context is not { } ctx || string.IsNullOrEmpty(modId) || activeLanguage is null) return fallback;
        try
        {
            var row = ctx.Game.DatTables.FindRowById("Mods", modId, activeLanguage);
            var name = row?.GetString("Name", "");
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch (Exception) { }
        return fallback;
    }

    string LocalizeSkill(string activeSkillId, string fallback)
    {
        if (context is not { } ctx || string.IsNullOrEmpty(activeSkillId) || activeLanguage is null) return fallback;
        try
        {
            var row = ctx.Game.DatTables.FindRowById("ActiveSkills", activeSkillId, activeLanguage);
            var name = row?.GetString("DisplayedName", "");
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch (Exception) { }
        return fallback;
    }

    /// <summary>Panel button labels; Chinese environment uses Simplified Chinese (including the
    /// localized client with language=en running on a Chinese Windows UI).</summary>
    static string ButtonLabel(string id, bool chinese, bool? captureEnabled = null) => (id, chinese) switch
    {
        ("prev", true) => "上一页",
        ("next", true) => "下一页",
        ("refresh", true) => "刷新",
        ("close", true) => "关闭",
        ("capture", true) => captureEnabled is null ? "捕获：…" : captureEnabled == true ? "捕获：开" : "捕获：关",
        ("prev", false) => "Previous",
        ("next", false) => "Next",
        ("refresh", false) => "Refresh",
        ("close", false) => "Close",
        ("capture", false) => captureEnabled is null ? "Capture: ..." : captureEnabled == true ? "Capture: ON" : "Capture: OFF",
        _ => "",
    };

    static DisplayRow MakeRow(string raw, int start, int end, RowKind kind, int rawNameEnd)
    {
        end = Math.Clamp(end, start, raw.Length);
        while (end > start && raw[end - 1] == ' ') end--;
        string text = raw[start..end];
        if (kind == RowKind.Normal) return new DisplayRow(text, RowKind.Normal, 0);
        int nameChars = rawNameEnd < 0 ? text.Length : Math.Clamp(rawNameEnd - start, 0, text.Length);
        return new DisplayRow(text, kind, nameChars);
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
            string title = report is null ? "正在读取冠军属性……"
                : report.Level == 0 ? "当前没有出战的冠军"
                : $"{LocalizeMonster(report.VarietyId, report.VarietyName)}  ·  Lv {report.Level}  ·  {report.Rarity}";
            subtitle.Text = title;
            subtitle.SetForegroundColorRgba(report is null || report.Level == 0 ? Muted : RarityColor(report.Rarity));
        }
        if (toggleButton is not null)
            toggleButton.Text = ButtonLabel("capture", ChineseButtons, report?.CaptureEnabled);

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

    string Markup()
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
        Button("prev", 48, 476, 90);
        Button("next", 146, 476, 90);
        Label("page_label", 244, 476, 90, 32, "MiddleCentre", "1 / 1");
        Button("refresh", 342, 476, 90);
        Button("capture", 440, 476, 140);
        Button("close", 588, 476, 102);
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
        void Button(string id, int x, int y, int w)
        {
            b.AppendLine("\tbegin Button");
            b.AppendLine($"\t\tid = {id};");
            b.AppendLine($"\t\tlocation = {x}, {y};");
            b.AppendLine($"\t\tsize = {w}, 32;");
            b.AppendLine("\t\tmouse_enabled = true;");
            b.AppendLine($"\t\ttext = \"{ButtonLabel(id, ChineseButtons)}\";");
            b.AppendLine("\tend");
        }
    }
}
