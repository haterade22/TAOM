using TAOM.Features.FactionUI.Resources;

namespace TAOM.Features.CareerSystem.UI;

/// <summary>
/// Holds the banner-icon sheet of the battle HUD's career sigil (#1712). Held when the HUD is built, behind the
/// loading screen; a sigil that goes away keeps its sheet so that its return loads nothing in the fight, and a
/// different sigil swaps to its sheet.
/// </summary>
public sealed class CareerSigilSheetHold
{
    private readonly SpriteSheetHolds _sheets;
    private readonly object _holder;
    private string _held = "";

    public CareerSigilSheetHold(SpriteSheetHolds sheets, object holder)
    {
        _sheets = sheets;
        _holder = holder;
    }

    public void Show(string? glyph)
    {
        if (string.IsNullOrEmpty(glyph) || glyph == _held)
            return;
        _held = glyph!;
        _sheets.HoldSheetOf(_holder, SpriteSheetHolds.BannerIcons, _held);
    }

    public void Release()
    {
        if (_held.Length == 0)
            return;
        _held = "";
        _sheets.Release(_holder, SpriteSheetHolds.BannerIcons);
    }
}
