using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>Paths into Native's <c>SPScoreboard.xml</c> used by the battle board role report extensions.</summary>
internal static class ScoreboardRoleReportPaths
{
    public const string Movie = "SPScoreboard";

    public const string ControlButtonsChildren = "descendant::Widget[@Id='ControlButtonsPanel']/Children";

    public const string MainContentsChildren = "descendant::Widget[@Id='MainContents']/Children";
}

/// <summary>
/// Adds the "Roles" / "Troops" toggle button as the last child of <c>ControlButtonsPanel</c>, clear of the engine's four control buttons. The engine shows that panel without the board
/// too, while the player is down (<c>ScoreboardScreenWidget.UpdateControlButtonsPanel</c>), so the button asks for the board.
/// </summary>
[PrefabExtension(ScoreboardRoleReportPaths.Movie, ScoreboardRoleReportPaths.ControlButtonsChildren)]
internal sealed class ScoreboardRoleReportButtonPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml(
            "<Widget WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"170\" SuggestedHeight=\"50\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\""
            + " PositionXOffset=\"330\" IsVisible=\"@ShowScoreboard\"><Children>"
            + "<ButtonWidget Id=\"TaomRoleReportButton\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" Brush=\"ScoreboardControlButtonBrush\""
            + " IsVisible=\"@TaomRoleReportAvailable\" Command.Click=\"ExecuteTaomToggleRoleReport\" DoNotPassEventsToChildren=\"true\""
            + " UpdateChildrenStates=\"true\" GamepadNavigationIndex=\"5\">"
            + "<Children>"
            + "<TextWidget WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\""
            + " Brush=\"ScoreboardDefaultFontBrush\" Text=\"@TaomRoleReportButtonText\" DoNotAcceptEvents=\"true\" />"
            + "</Children>"
            + "</ButtonWidget></Children></Widget>");
        return doc;
    }
}

/// <summary>Adds the role report overlay as the last child of <c>MainContents</c> so it covers the two troop lists and captures mouse input.</summary>
[PrefabExtension(ScoreboardRoleReportPaths.Movie, ScoreboardRoleReportPaths.MainContentsChildren)]
internal sealed class ScoreboardRoleReportPanelPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<Widget Id=\"TaomRoleReportPanel\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" DoNotAcceptEvents=\"true\" IsVisible=\"@TaomRoleReportOpen\">"
            + "<Children><TaomRoleReport DataSource=\"{TaomRoleReport}\" /></Children></Widget>");
        return doc;
    }
}
