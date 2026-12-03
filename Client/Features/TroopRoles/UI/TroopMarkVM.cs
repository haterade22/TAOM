using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// One effect mark of a troop (#1722) on its page or on a card of the troop tree: the picture id that <c>FactionImageWidget</c> draws, and on the page the one line that explains it.
/// A card passes no text: it has one hover for the whole row, so it makes no hint. Built when the page refreshes or the card is built, and never changed, so it needs no notification.
/// </summary>
internal sealed class TroopMarkVM : ViewModel
{
    public TroopMarkVM(string imageId, TextObject? hintText)
    {
        ImageId = imageId;
        Hint = hintText == null ? null : new HintViewModel(hintText);
    }

    /// <summary>The picture file's name in GUI/SpriteData/FactionMap, for example <c>effect_bleed</c>.</summary>
    [DataSourceProperty]
    public string ImageId { get; }

    /// <summary>The mark's one line, bound to the page's own hover; null on a card.</summary>
    [DataSourceProperty]
    public HintViewModel? Hint { get; }
}
