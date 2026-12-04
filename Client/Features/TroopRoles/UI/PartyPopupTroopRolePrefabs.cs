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
