using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// The layer of the Seat's time buttons, claiming the mouse as <see cref="CompanyCardsLayer"/> does: over a button by the plain hit test, and not in
/// mid-drag from the field (<see cref="CompanyCardRules.Claims"/>), so the click shield keeps a box or a line drag that crosses the buttons.
/// </summary>
internal sealed class SeatTimeButtonsLayer : GauntletLayer
{
    private readonly CompanyCardPressTracker _press = new();

    internal SeatTimeButtonsLayer(string name, int order)
        : base(name, order)
    {
    }

    /// <summary>
    /// Over the strip by the plain hit test; a mouse button is read raw, because this layer's own input context reports one only while it holds the mouse.
    /// The answer is kept per frame (<c>Utilities.EngineFrameNo</c>) by the shared press tracker: the click shield asks again in the same frame.
    /// </summary>
    public override bool HitTest()
    {
        var over = base.HitTest();
        var down = TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.LeftMouseButton) || TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.RightMouseButton);
        SeatPresence.SetPointerOverTimeButtons(over);
        return _press.Claims(Utilities.EngineFrameNo, over, down);
    }

    /// <summary>Forgets the press and the hover when the buttons go down.</summary>
    internal void Reset()
    {
        _press.Reset();
        SeatPresence.SetPointerOverTimeButtons(false);
    }
}
