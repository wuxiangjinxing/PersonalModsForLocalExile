using System;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>LECE client half for Remote Stash: a single compact "打开仓库" button in the inventory toolbar
/// that opens the personal stash from any area. Closing is left to the stock UI (Escape / native close),
/// so pressing the button while the stash is already open sends nothing and cannot disturb other controls.
/// Reports real stash-panel state to Server/RemoteStash.cs over HostRuleset 0xA0 so server state never
/// drifts from the client's own open/close actions (Escape, walking out of range, clicking a physical stash).
/// The button is aligned above the native Identify button once per panel open using the panel's own control
/// subtree; no recurring timer or forced relayout fights the host's slot flow engine.</summary>
public sealed class RemoteStashClient : IClientMod
{
    const float ButtonWidth = 104f;
    const float ButtonHeight = 30f;
    const float FallbackGap = 8f; // 找不到「整理」按钮时的兜底间距（与「鉴定 / 整理」实测间隙一致）
    /// <summary>qol「鉴定 / 整理」按钮的橙金文字色 rgb(235, 184, 134)，SDK 0xRRGGBBAA；
    /// 运行时若能从「鉴定」按钮读到 foreground_colour 则优先使用读到的值。</summary>
    const uint IdentifyTextRgba = 0xEBB886FF;

    IClientContext? context;
    ISlotAttachment? openButton;
    bool unloading;

    public void Load(IClientContext ctx)
    {
        context = ctx;
        unloading = false;
        openButton = ctx.Game.Screens.RegisterSlotButton(
            ScreenSlot.InventoryToolbar,
            id: "remote-stash.open",
            text: "打开仓库",
            onClick: () => OnThread(OnButtonClicked),
            options: new SlotAttachmentOptions(Order: 10, Width: ButtonWidth, Height: ButtonHeight));
        ctx.TrackDisposable(openButton);
        openButton.Mounted += _ => OnThread(AlignToIdentify);

        ctx.Game.Screens.ScreenChanged += OnScreenChanged;
    }

    public void Unload()
    {
        unloading = true;
        if (context is { } ctx) ctx.Game.Screens.ScreenChanged -= OnScreenChanged;
        openButton = null;
        context = null;
    }

    /// <summary>Open-only button: do nothing when the stash is already open, avoiding duplicate 0x007b toggles.</summary>
    void OnButtonClicked()
    {
        if (unloading || context is not { } ctx) return;
        if (ctx.Game.Screens.IsPanelOpen(GamePanel.Stash)) return;
        Send(new ToggleStashRequest());
    }

    void OnScreenChanged(ScreenChangedEventArgs args)
    {
        if (unloading) return;
        if (args.Panel == GamePanel.Stash)
        {
            if (args.IsOpen) Send(new StashOpenedReport());
            else Send(new StashClosedReport());
        }
        else if (args.Panel == GamePanel.Inventory && args.IsOpen)
            OnThread(() => context?.Scheduler.RunAfter(TimeSpan.FromMilliseconds(120), AlignToIdentify));
    }

    /// <summary>Align the button horizontally with the stock Identify button and place it above it with the
    /// same vertical gap as the Identify / Sort button pair, using the Identify button's text colour.
    /// Searches only the inventory panel's own subtree so tooltips and HUD labels can never be matched.</summary>
    void AlignToIdentify()
    {
        if (unloading || context is not { } ctx) return;
        if (!ctx.Game.Screens.IsPanelOpen(GamePanel.Inventory)) return;
        if (openButton is not { IsAttached: true, Control: { } control }) return;

        IUiControl? panel = ctx.Game.Screens.GetPanelControl(GamePanel.Inventory);
        var layout = new IdentifyLayout();
        Search(panel, 0, layout);
        if (layout.Identify is not { } rect) return;

        ApplyTextColor(control, layout.Colour ?? IdentifyTextRgba);

        // 「鉴定」与「整理」两个原生按钮之间的 y 间隙；找不到「整理」时用兜底值。
        float gap = layout.Sort is { } sort ? sort.Y - (rect.Y + rect.Height) : FallbackGap;
        if (gap < 2f || gap > 40f) gap = FallbackGap;

        float x = rect.X + Math.Max(0f, (rect.Width - ButtonWidth) / 2f);
        float y = rect.Y - gap - ButtonHeight;
        if (Math.Abs(control.Rect.X - x) <= 1f && Math.Abs(control.Rect.Y - y) <= 1f) return;
        control.MoveTo(x, y);
    }

    sealed class IdentifyLayout
    {
        public UiRect? Identify;
        public UiRect? Sort;
        public uint? Colour;
    }

    static void Search(IUiControl? node, int depth, IdentifyLayout found)
    {
        if (node is null || depth > 10) return;
        string text = (node.Text ?? string.Empty).Trim();
        if (node.Visible && node.ControlType.Contains("Button", StringComparison.OrdinalIgnoreCase))
        {
            UiRect r = node.Rect;
            bool sized = r.Width >= 70f && r.Width <= 220f && r.Height >= 20f && r.Height <= 64f;
            if (sized && found.Identify is null && text is "鉴定" or "Identify" or "鉴定物品")
            {
                found.Identify = r;
                found.Colour = FindColour(node, depth + 1);
            }
            else if (sized && found.Sort is null && text is "整理" or "Sort" or "整理物品")
                found.Sort = r;
        }
        foreach (IUiControl child in node.GetChildren())
            Search(child, depth + 1, found);
    }

    /// <summary>Read the identify button's own foreground_colour expression (or its child label's),
    /// converting rgb(r, g, b) / argb(a, r, g, b) into the SDK's 0xRRGGBBAA form.</summary>
    static uint? FindColour(IUiControl node, int depth)
    {
        if (depth > 12) return null;
        if (node.Properties is not null
            && node.Properties.TryGetValue("foreground_colour", out string? expr)
            && TryParseColour(expr, out uint rgba)) return rgba;
        foreach (IUiControl child in node.GetChildren())
            if (FindColour(child, depth + 1) is { } hit) return hit;
        return null;
    }

    static bool TryParseColour(string? expr, out uint rgba)
    {
        rgba = 0;
        if (string.IsNullOrWhiteSpace(expr)) return false;
        string lower = expr.ToLowerInvariant();
        string[] parts = lower.StartsWith("argb") ? SplitArgs(lower, "argb")
            : lower.StartsWith("rgb") ? SplitArgs(lower, "rgb") : Array.Empty<string>();
        if (parts.Length == 3)
        {
            if (!byte.TryParse(parts[0], out byte r) || !byte.TryParse(parts[1], out byte g)
                || !byte.TryParse(parts[2], out byte b)) return false;
            rgba = ((uint)r << 24) | ((uint)g << 16) | ((uint)b << 8) | 0xFF;
            return true;
        }
        if (parts.Length == 4)
        {
            if (!byte.TryParse(parts[0], out byte a) || !byte.TryParse(parts[1], out byte r)
                || !byte.TryParse(parts[2], out byte g) || !byte.TryParse(parts[3], out byte b)) return false;
            rgba = ((uint)r << 24) | ((uint)g << 16) | ((uint)b << 8) | a;
            return true;
        }
        return false;
    }

    static string[] SplitArgs(string expr, string prefix)
    {
        int open = expr.IndexOf('('), close = expr.IndexOf(')', open + 1);
        if (open < 0 || close < 0 || !expr.TrimStart().StartsWith(prefix, StringComparison.Ordinal)) return Array.Empty<string>();
        return expr[(open + 1)..close].Split(',', StringSplitOptions.TrimEntries);
    }

    static void ApplyTextColor(IUiControl control, uint rgba)
    {
        control.SetForegroundColorRgba(rgba);
        foreach (IUiControl child in control.GetChildren())
        {
            if (child.ControlType.Contains("Button", StringComparison.OrdinalIgnoreCase)
                || child.Id == "btn")
                child.SetForegroundColorRgba(rgba);
        }
    }

    void OnThread(Action action)
    {
        if (unloading || context is not { } ctx) return;
        if (ctx.Scheduler.IsOnGameThread) action();
        else ctx.Scheduler.RunOnGameThread(() => { if (!unloading) action(); });
    }

    void Send<T>(T message)
    {
        if (context is { } ctx && ctx.Game.Screens.IsInGame && ctx.Net.IsHandshakeComplete)
            ctx.Net.Send(message);
    }
}
