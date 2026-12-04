using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// The marks beside the engine's formation marker (#1722). FormationMarkerListPanel finds its parts by id path (<c>PlacementList\TeamTypeWidget\FormationTypeMarker</c>), never
/// by place, so one more child of the team symbol breaks nothing. The engine changes the symbol's size with the distance: the anchor is one unit wide at its right edge, so the
/// strip keeps its gap, and the marker, which is centred on its own size, does not move.
/// </summary>
[PrefabExtension("FormationMarker", "descendant::BrushWidget[@Id='TeamTypeWidget']/Children")]
internal sealed class FormationMarkerMarksPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml(
            "<Widget Id=\"TaomMarksAnchor\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"StretchToParent\" SuggestedWidth=\"1\" HorizontalAlignment=\"Right\""
            + " DoNotAcceptEvents=\"true\" DoNotPassEventsToChildren=\"true\"><Children><TaomCompanyMarksStrip DataSource=\"{TaomMarks}\" /></Children></Widget>");
        return doc;
    }
}

/// <summary>
/// The marks on the engine's order card, in both layouts (OrderBar and OrderRadial load the same OrderTroopItem). OrderTroopItemBrushWidget reads none of its children. The
/// right edge is free from the top: the classes and the captain stand left, and the filters grow up from the foot.
/// </summary>
[PrefabExtension("OrderTroopItem", "descendant::OrderTroopItemBrushWidget[@FormationClass='@OrderOfBattleFormationClass']/Children")]
internal sealed class OrderTroopItemMarksPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml(
            "<Widget Id=\"TaomMarksPlace\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"CoverChildren\" HorizontalAlignment=\"Right\" VerticalAlignment=\"Top\" MarginTop=\"36\""
            + " MarginRight=\"12\" DoNotAcceptEvents=\"true\" DoNotPassEventsToChildren=\"true\"><Children><TaomCompanyMarksColumn DataSource=\"{TaomMarks}\" /></Children></Widget>");
        return doc;
    }
}
