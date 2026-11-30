using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TAOM.Features.MarshalsWord.Domain;
using TAOM.Features.SeatOfSeeing;

namespace TAOM.Client.Features.MarshalsWord.UI;

/// <summary>
/// A zero-size child of an order set's column of entries (OrderSetBar.xml:15-16) that keeps the column on the screen. Vanilla anchors the column to the top of its
/// set's row, so a set low in the list, as Marshal's Word is, ran its lower entries off the bottom of the page. Every frame this reads where the parent column
/// would sit without its own offset and moves the parent up by <see cref="MarshalPanelRules.ColumnShift"/>. The shift is zero while the column fits, so only a set whose column would leave the screen moves, vanilla or ours. It can show one frame at the old place when a set is first selected, because the widget reads the layout after it is made.
/// While the company cards strip shows, its height is added to the bottom margin, so the column stays above the strip.
/// Named with the Taom prefix because widget types are keyed on the simple name across every loaded assembly.
/// </summary>
public class TaomOrderColumnClampWidget : Widget
{
    private const float BottomMargin = 20f;

    public TaomOrderColumnClampWidget(UIContext context)
        : base(context)
    {
    }

    protected override void OnLateUpdate(float dt)
    {
        base.OnLateUpdate(dt);
        var column = ParentWidget;
        if (column == null || EventManager == null)
            return;

        var offset = column.ScaledPositionYOffset;
        var naturalTop = column.GlobalPosition.Y - offset;
        var shift = MarshalPanelRules.ColumnShift(naturalTop, column.Size.Y, EventManager.PageSize.Y, BottomMargin * _scaleToUse, (BottomMargin + SeatPresence.CardsBottomReserve) * _scaleToUse);
        column.ScaledPositionYOffset = shift;
    }
}
