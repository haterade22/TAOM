using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// The layer of the company cards strip. <c>ScreenManager.EarlyUpdate</c> asks every active layer, top first, whether the mouse is over it and gives
/// the buttons to the first whose mask names them (ScreenManager.cs:642-662); the click shield yields to any such layer
/// (<c>SeatPanelYieldRule.LayerMayClaim</c>). The plain hit test of a <c>GauntletLayer</c> is true only over a widget that accepts events
/// (GauntletLayer.cs:249-260), so the strip claims the mouse over a card and nowhere else. A drag that began in the field and crosses the strip
/// is not claimed (<see cref="CompanyCardRules.Claims"/>): the shield would otherwise drop in the middle of a box or a line drag.
/// </summary>
internal sealed class CompanyCardsLayer : GauntletLayer
{
    private bool _buttonWasDown;
    private bool _pressBeganOnStrip;

    internal CompanyCardsLayer(string name, int order)
        : base(name, order)
    {
    }

    /// <summary>
    /// Over a card by the plain hit test; a button is read raw from the keyboard and mouse, because this layer's own input context reports a
    /// button only on a frame the layer holds the mouse.
    /// </summary>
    public override bool HitTest()
    {
        var over = base.HitTest();
        var down = TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.LeftMouseButton) || TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.RightMouseButton);
        if (down && !_buttonWasDown)
            _pressBeganOnStrip = over;
        var released = CompanyCardRules.FieldPressReleased(_buttonWasDown, down, _pressBeganOnStrip);
        if (!down)
            _pressBeganOnStrip = false;
        _buttonWasDown = down;

        SeatPresence.SetPointerOverCard(over);
        return CompanyCardRules.Claims(over, down, _pressBeganOnStrip, released);
    }

    /// <summary>Forgets the press and the hover when the strip goes down.</summary>
    internal void Reset()
    {
        _buttonWasDown = false;
        _pressBeganOnStrip = false;
        SeatPresence.SetPointerOverCard(false);
    }
}
