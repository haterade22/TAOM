using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Attr = Bannerlord.UIExtenderEx.Prefabs2.PrefabExtensionSetAttributePatch.Attribute;

namespace TAOM.Features.BattleHudLook.UI;

/// <summary>
/// The battle kill feed row becomes a stone plate (docs/features/battle-hud-look.md). Vanilla's row background is one widget,
/// <c>BackgroundWidget</c> in SingleplayerKillfeed, coloured by the binding <c>@BackgroundColor</c> (friend or foe). The plate
/// replaces that binding with stone, so the side colour moves to a 4 px edge on the right (<see cref="KillFeedEdgePrefab"/>)
/// bound to the same property. The item widget finds its parts by id path (<c>BackgroundWidget\ItemContainer\...</c>), never by
/// position, so one more child of the background breaks nothing. Pinned by <c>KillFeedLookPinTests</c>.
/// </summary>
[PrefabExtension("SingleplayerKillfeed", "descendant::Widget[@Id='BackgroundWidget']")]
internal sealed class KillFeedPlatePrefab : PrefabExtensionSetAttributePatch
{
    public override List<Attr> Attributes => new()
    {
        new Attr("Sprite", "BlankWhiteSquare_9"),
        new Attr("Color", "#15110DFF"),
        new Attr("AlphaFactor", "0.8"),
    };
}

/// <summary>The friend or foe edge of a kill feed row: the vanilla <c>@BackgroundColor</c> binding on a 4 px strip, drawn first.</summary>
[PrefabExtension("SingleplayerKillfeed", "descendant::Widget[@Id='BackgroundWidget']/Children")]
internal sealed class KillFeedEdgePrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => 0;

    [PrefabExtensionXmlNodes]
    public IEnumerable<XmlNode> GetNodes()
    {
        var doc = new XmlDocument();
        doc.LoadXml(
            "<Root>"
            + "<Widget Id=\"TaomKillFeedEdge\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" SuggestedWidth=\"4\""
            + " HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Right\" Sprite=\"BlankWhiteSquare\" Color=\"@BackgroundColor\" />"
            + "</Root>");
        return doc.DocumentElement!.ChildNodes.Cast<XmlNode>().ToList();
    }
}
