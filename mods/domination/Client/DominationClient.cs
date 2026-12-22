using System.Text;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>LECE client half for Domination: Alt+J opens a champion stats panel fed over HostRuleset 0xA0.</summary>
public sealed class DominationClient : IClientMod
{
    const string Path = "Metadata/UI/Mods/Domination/Champion.ui";
    const string Panel = "domination_champion";
    const int Rows = 6; // each row reserves two text lines so native wrapping never overlaps the next row
    const float MaxLineWidth = 480f; // wrap to roughly one row; even underestimated widths only wrap to two lines
    const int MaxDisplayLines = 600;
    const int FallbackColumns = 40;
    const uint Gold = 0xE0BC92FF;
    const uint Parchment = 0xE6D9C0FF;
    const uint Muted = 0xA89A84FF;
    const uint NormalRarity = 0xF2F2F2FF;
    const uint MagicRarity = 0x88AAFFFF;
    const uint RareRarity = 0xFFD857FF;
    const uint UniqueRarity = 0xAF60FFFF;

    IClientContext? context;
    IUiWindow? window;
    ILabel? title, subtitle, pageLabel;
    IButton? toggleButton;
    readonly ILabel?[] labels = new ILabel?[Rows];
    ChampionReport? report;
    string[] displayLines = Array.Empty<string>();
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
        for (int i = 0; i < Rows; i++) labels[i] = w.Find<ILabel>($"line_{i}");
        Bind("close", Close);
        Bind("prev", () => { page = Math.Max(0, page - 1); Render(); });
        Bind("next", () => { page = Math.Min(PageCount - 1, page + 1); Render(); });
        Bind("refresh", () => { report = null; Render(); Send(new ChampionRequest()); });
        Bind("capture", ToggleCapture);
        report = null;
        page = 0;
        retryTimer = 1.5f;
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
        Render();
        Send(new ChampionToggleRequest());
    }

    void Send<T>(T message)
    {
        if (context is { } ctx && ctx.Game.Screens.IsInGame && ctx.Net.IsHandshakeComplete)
            ctx.Net.Send(message);
    }

    int PageCount => Math.Max(1, (displayLines.Length + Rows - 1) / Rows);

    /// <summary>Wrap report lines against the real Fonts.Small metrics instead of guessing character widths.</summary>
    void RebuildLines()
    {
        if (report is null)
        {
            displayLines = Array.Empty<string>();
            return;
        }
        var sample = labels[0];
        float probe = sample is not null ? SafeMeasure(sample, "MMMMMMMMMM") : 0f;
        float maxWidth = sample is not null && sample.Rect.Width > 100f
            ? Math.Min(sample.Rect.Width - 24f, MaxLineWidth)
            : MaxLineWidth;
        var list = new List<string>(report.Lines.Length);
        foreach (string raw in report.Lines)
        {
            if (sample is not null && probe > 0f)
                list.AddRange(WrapMeasured(raw, s => SafeMeasure(sample, s), maxWidth));
            else
                list.AddRange(WrapFallback(raw, FallbackColumns));
            if (list.Count >= MaxDisplayLines) break;
        }
        if (list.Count > MaxDisplayLines) list.RemoveRange(MaxDisplayLines, list.Count - MaxDisplayLines);
        displayLines = list.ToArray();
        context?.Logger.Info($"panel {displayLines.Length} display lines (font probe {probe:0.0}px, max {maxWidth:0.0}px)");
    }

    static float SafeMeasure(ILabel label, string text)
    {
        try { return label.MeasureText(text).Width; }
        catch (Exception) { return 0f; }
    }

    static IEnumerable<string> WrapMeasured(string line, Func<string, float> measure, float maxWidth)
    {
        if (line.Length == 0) { yield return ""; yield break; }
        if (measure(line) <= maxWidth) { yield return line; yield break; }
        int start = 0;
        while (start < line.Length)
        {
            int lo = 1, hi = line.Length - start;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (measure(line.Substring(start, mid)) <= maxWidth) lo = mid;
                else hi = mid - 1;
            }
            int end = start + lo;
            for (int i = end - 1; i > start + 1; i--)
            {
                if (IsBreak(line[i])) { end = i + 1; break; }
            }
            yield return line[start..end].TrimEnd();
            start = end;
            while (start < line.Length && line[start] == ' ') start++;
        }
    }

    static IEnumerable<string> WrapFallback(string line, int maxColumns)
    {
        int start = 0;
        while (start < line.Length)
        {
            int width = 0, i = start, split = -1;
            while (i < line.Length)
            {
                int w = CharColumns(line[i]);
                if (width + w > maxColumns) break;
                width += w;
                if (IsBreak(line[i])) split = i;
                i++;
            }
            if (i == line.Length)
            {
                yield return line[start..].TrimEnd();
                break;
            }
            int end = split > start + 1 ? split + 1 : i;
            yield return line[start..end].TrimEnd();
            start = end;
            while (start < line.Length && line[start] == ' ') start++;
        }
    }

    static bool IsBreak(char c) => c is ' ' or ',' or ';' or '，' or '、' or '；' or '：' or ')' or '）';
    static int CharColumns(char c) => c >= 0x2E80 ? 2 : 1;

    void Render()
    {
        if (window is null) return;
        if (title is not null) title.Text = "Domination Champion";
        if (subtitle is not null)
        {
            subtitle.Text = report is null ? "正在读取冠军属性……"
                : report.Level == 0 ? "当前没有出战的冠军" : $"{report.Name}  ·  Lv {report.Level}  ·  {report.Rarity}";
            subtitle.SetForegroundColorRgba(report is null || report.Level == 0 ? Muted : RarityColor(report.Rarity));
        }
        if (toggleButton is not null)
            toggleButton.Text = report is null ? "Capture: ..." : report.CaptureEnabled ? "Capture: ON" : "Capture: OFF";
        for (int i = 0; i < Rows; i++)
        {
            int index = page * Rows + i;
            string line = displayLines.ElementAtOrDefault(index) ?? "";
            if (labels[i] is { } label)
            {
                label.Text = line;
                label.SetForegroundColorRgba(line.StartsWith("──", StringComparison.Ordinal) ? Gold
                    : line == "（无继承词缀）" || line == "（无可用技能）" ? Muted
                    : Parchment);
            }
        }
        if (pageLabel is not null) pageLabel.Text = $"{page + 1} / {PageCount}";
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
        displayLines = Array.Empty<string>();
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
        Label("champion_title", 30, 20, 660, 32, "MiddleCentre", "Domination Champion");
        Label("champion_subtitle", 30, 56, 660, 30, "MiddleCentre", "");
        for (int i = 0; i < Rows; i++) Label($"line_{i}", 48, 92 + i * 60, 624, 58, "MiddleLeft", "");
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
