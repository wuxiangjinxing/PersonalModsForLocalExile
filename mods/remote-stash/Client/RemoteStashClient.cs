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
    const float GapAboveIdentify = 4f;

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

    /// <summary>Align the button horizontally with the stock Identify button and place it directly above it,
    /// searching only the inventory panel's own subtree so tooltips and HUD labels can never be matched.</summary>
    void AlignToIdentify()
    {
        if (unloading || context is not { } ctx) return;
        if (!ctx.Game.Screens.IsPanelOpen(GamePanel.Inventory)) return;
        if (openButton is not { IsAttached: true, Control: { } control }) return;

        IUiControl? panel = ctx.Game.Screens.GetPanelControl(GamePanel.Inventory);
        UiRect? anchor = FindIdentifyRect(panel);
        if (anchor is not { } rect) return;

        float x = rect.X + Math.Max(0f, (rect.Width - ButtonWidth) / 2f);
        float y = rect.Y - GapAboveIdentify - ButtonHeight;
        if (Math.Abs(control.Rect.X - x) <= 1f && Math.Abs(control.Rect.Y - y) <= 1f) return;
        control.MoveTo(x, y);
    }

    static UiRect? FindIdentifyRect(IUiControl? panel)
    {
        if (panel is null) return null;
        return Search(panel, 0);
    }

    static UiRect? Search(IUiControl node, int depth)
    {
        if (depth > 10) return null;
        string text = (node.Text ?? string.Empty).Trim();
        bool isIdentify = text is "鉴定" or "Identify" or "鉴定物品";
        if (isIdentify && node.Visible &&
            node.ControlType.Contains("Button", StringComparison.OrdinalIgnoreCase))
        {
            UiRect r = node.Rect;
            if (r.Width >= 70f && r.Width <= 220f && r.Height >= 20f && r.Height <= 64f)
                return r;
        }
        foreach (IUiControl child in node.GetChildren())
        {
            if (Search(child, depth + 1) is { } hit) return hit;
        }
        return null;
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
