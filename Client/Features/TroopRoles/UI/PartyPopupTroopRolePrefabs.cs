using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role letters and marks on the two popups of the party screen that show the same row (#1722): upgrade all and recruit all. Both bind
/// <c>PartyCharacterVM.TypeIconData</c>, which <see cref="PartyTroopRoleCodeMixin"/> empties, so without these two the popups would lose the weapon icon and
/// show nothing in its place. The portrait box is the row's own, so the same sub-prefab fits.
/// </summary>
internal static class PartyPopupTroopRole
{
    public const string Portrait = "descendant::BrushWidget[@Brush='Party.TroopBack']/Children";

    public static XmlDocument Include()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<TaomPartyTroopRole />");
        return doc;
    }
}

[PrefabExtension("PartyTroopUpgradeItem", PartyPopupTroopRole.Portrait)]
internal sealed class PartyUpgradeItemRolePrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument() => PartyPopupTroopRole.Include();
}

[PrefabExtension("PartyTroopRecruitItem", PartyPopupTroopRole.Portrait)]
internal sealed class PartyRecruitItemRolePrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument() => PartyPopupTroopRole.Include();
}

/// <summary>The recruitment screen (#1722): the volunteer's portrait button and the card in the cart. The buttons pass no event to their children, so the letters have no hover there; the engine's tooltip of the whole card names the role (<see cref="TroopTooltipRole"/>). A volunteer whom the player cannot recruit has another tooltip, the reason alone. The portrait stands 5 units inside its button, and so do the letters.</summary>
[PrefabExtension("RecruitTroopPanel", "descendant::RecruitTroopPanelButtonWidget/Children")]
internal sealed class RecruitPanelRolePrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" MarginLeft=\"5\" MarginRight=\"5\" MarginTop=\"5\" MarginBottom=\"5\"><Children><TaomPartyTroopRole /></Children></Widget>");
        return doc;
    }
}

[PrefabExtension("RecruitTroopPanelCart", "descendant::RecruitTroopPanelButtonWidget/Children")]
internal sealed class RecruitCartRolePrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument() => PartyPopupTroopRole.Include();
}

/// <summary>The window "choose your troops": the portrait there has its own data source, so the letters stand in a box of the same size and place right behind it.</summary>
[PrefabExtension("GameMenuTroopSelection", "descendant::GameMenuTroopSelectionItemButtonWidget/Children/ImageIdentifierWidget[@DataSource='{Visual}']")]
internal sealed class TroopSelectionRolePrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Append;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"100\" SuggestedHeight=\"67\" MarginLeft=\"20\" MarginTop=\"10\"><Children><TaomPartyTroopRole /></Children></Widget>");
        return doc;
    }
}
