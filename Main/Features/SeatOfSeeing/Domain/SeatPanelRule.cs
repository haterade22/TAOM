namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>The player's own ways to close the order panel that one frame showed (build-spec 6.2).</summary>
internal readonly record struct SeatCloseSignals(bool Escape, bool RightMouse, bool ViewOrders, bool HoldOrder)
{
    internal bool Any => Escape || RightMouse || ViewOrders || HoldOrder;
}

/// <summary>Whether the panel is reopened after a close (build-spec 6.2).</summary>
internal static class SeatPanelRule
{
    /// <summary>The frame the panel that was open is found closed.</summary>
    internal static bool ClosingEdge(bool wasOpen, bool isOpen) => wasOpen && !isOpen;

    /// <summary>
    /// True on a closing edge unless a close route of the player was seen on this frame or the previous one (an Escape close runs after the
    /// views tick, and view order is not fixed), or the troop transfer menu is open: the Transfer order closes the panel on purpose, and
    /// reopening it clears <c>IsTransferActive</c> and cancels the transfer.
    /// </summary>
    internal static bool ShouldReopen(SeatCloseSignals now, SeatCloseSignals previous, bool transferOpen) =>
        !now.Any && !previous.Any && !transferOpen;

    /// <summary>
    /// The panel is held open: with the command mouse live always (unless the interface is hidden, which wins), and the setting <c>Keep the order panel open</c>
    /// does nothing then; with the command mouse off the setting decides. The hold exists because
    /// the mouse orders by clicking and vanilla closes the panel after every order (<c>MissionOrderTroopControllerVM.OrderController_OnTroopOrderIssued</c>,
    /// v1.5.7 :826-828), which would hide the troop list and the selection a moment after each click.
    /// </summary>
    internal static bool KeepWanted(bool setting, bool commandMouseLive, bool interfaceHidden) =>
        commandMouseLive ? !interfaceHidden : setting;

    /// <summary>
    /// The close signals as the Seat reads them: with the command mouse live a right click is an order, never a way to close the panel, so the right
    /// button is no signal. Escape, the view-orders key and the hold key stay the player's own closes.
    /// </summary>
    internal static SeatCloseSignals Signals(SeatCloseSignals read, bool commandMouseLive) =>
        commandMouseLive ? read with { RightMouse = false } : read;

    /// <summary>
    /// The panel is owed an opening: the command mouse went live, or the hidden interface came back, and the panel is shut. Never while the interface is
    /// hidden, because hiding wins over the held panel.
    /// </summary>
    internal static bool OpenOwed(bool owed, bool commandMouseLive, bool interfaceHidden) => owed && commandMouseLive && !interfaceHidden;
}
