using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// The layer of the Seat's time buttons, claiming the mouse as <see cref="CompanyCardsLayer"/> does: over a button by the plain hit test, and not in
/// mid-drag from the field (<see cref="SeatTimeButtonRules.Claims"/>), so the click shield keeps a box or a line drag that crosses the buttons.
/// </summary>
internal sealed class SeatTimeButtonsLayer : GauntletLayer
{
    private bool _buttonWasDown;
    private bool _pressBeganOnButtons;

    internal SeatTimeButtonsLayer(string name, int order)
        : base(name, order)
    {
    }

    /// <summary>Over a button by the plain hit test; a mouse button is read raw, because this layer's own input context reports one only while it holds the mouse.</summary>
    public override bool HitTest()
    {
        var over = base.HitTest();
        var down = TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.LeftMouseButton) || TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.RightMouseButton);
        if (down && !_buttonWasDown)
            _pressBeganOnButtons = over;
        var released = CompanyCardRules.FieldPressReleased(_buttonWasDown, down, _pressBeganOnButtons);
        if (!down)
            _pressBeganOnButtons = false;
        _buttonWasDown = down;

        SeatPresence.SetPointerOverTimeButtons(over);
        return SeatTimeButtonRules.Claims(over, down, _pressBeganOnButtons, released);
    }

    /// <summary>Forgets the press and the hover when the buttons go down.</summary>
    internal void Reset()
    {
        _buttonWasDown = false;
        _pressBeganOnButtons = false;
        SeatPresence.SetPointerOverTimeButtons(false);
    }
}
