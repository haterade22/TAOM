using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Attr = Bannerlord.UIExtenderEx.Prefabs2.PrefabExtensionSetAttributePatch.Attribute;

namespace TAOM.Features.BattleHudLook.UI;

/// <summary>
/// The TAOM look of the army power bar (top centre) and the Tab board (docs/features/battle-hud-look.md). Vanilla's
/// <c>SPScoreboard</c> is one movie for the in-battle power bar, the Tab board, the end-of-battle results and the troop
/// simulation, so each change shows on all four. The outer power bar box keeps its vanilla constant size (its width and height come
/// from the brush <c>Scoreboard.PowerLevelComparer.Background</c>, which TAOM does not override): the Seat's time buttons sit 22 px
/// under it and the Long Defeat HUD is top centre, so none of these extensions sets a size, margin or alignment on it. The power
/// side colours come from code (<c>SPScoreboardVM</c>) and are left alone. Pinned by <c>ScoreboardLookPinTests</c>.
/// </summary>
internal static class ScoreboardLookPaths
{
    public const string Movie = "SPScoreboard";

    /// <summary>The outer power bar box: the only widget bound to IsPowerComparerEnabled.</summary>
    public const string PowerBarBox = "descendant::Widget[@IsVisible='@IsPowerComparerEnabled']";

    public const string PowerBarFrame = "descendant::Widget[@Sprite='power_bar_frame_9']";

    public const string AttackerBannerBox = "descendant::Widget[@Color='#89762A99' and @HorizontalAlignment='Left']";

    public const string DefenderBannerBox = "descendant::Widget[@Color='#89762A99' and @HorizontalAlignment='Right']";

    public const string PowerBarChildren = PowerBarBox + "/Children";

    public const string BoardChildren = "descendant::Widget[@Id='MainContents']/Children";
}

/// <summary>The power bar box becomes a flat stone plate. A parent draws before its children, so the fill and the trim sit on it.</summary>
[PrefabExtension(ScoreboardLookPaths.Movie, ScoreboardLookPaths.PowerBarBox)]
internal sealed class ScoreboardBarPlatePrefab : PrefabExtensionSetAttributePatch
{
    public override List<Attr> Attributes => new()
    {
        new Attr("Sprite", "BlankWhiteSquare_9"),
        new Attr("Color", "#15110DE6"),
    };
}

/// <summary>The vanilla frame is a hollow metal border drawn over the fill; the plate and the gold trim replace it.</summary>
[PrefabExtension(ScoreboardLookPaths.Movie, ScoreboardLookPaths.PowerBarFrame)]
internal sealed class ScoreboardBarFrameHiddenPrefab : PrefabExtensionSetAttributePatch
{
    public override List<Attr> Attributes => new() { new Attr("IsVisible", "false") };
}

/// <summary>The attacker banner box: the olive square becomes a gold frame around the banner (the banner has a 2 px margin).</summary>
[PrefabExtension(ScoreboardLookPaths.Movie, ScoreboardLookPaths.AttackerBannerBox)]
internal sealed class ScoreboardAttackerBannerFramePrefab : PrefabExtensionSetAttributePatch
{
    public override List<Attr> Attributes => new()
    {
        new Attr("Color", "#D6B266FF"),
        new Attr("AlphaFactor", "1"),
    };
}

/// <summary>The defender banner box, the same gold frame.</summary>
[PrefabExtension(ScoreboardLookPaths.Movie, ScoreboardLookPaths.DefenderBannerBox)]
internal sealed class ScoreboardDefenderBannerFramePrefab : PrefabExtensionSetAttributePatch
{
    public override List<Attr> Attributes => new() { new Attr("Color", "#D6B266FF") };
}

/// <summary>
/// Gold rules above and below the bar and a lozenge at the centre. Inserted at index 1: after the comparer (index 0, so the trim is
/// drawn over its fill) and before the hidden frame. The children are not data bound and nothing refers to them by position.
/// </summary>
[PrefabExtension(ScoreboardLookPaths.Movie, ScoreboardLookPaths.PowerBarChildren)]
internal sealed class ScoreboardBarTrimPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => 1;

    [PrefabExtensionXmlNodes]
    public IEnumerable<XmlNode> GetNodes()
    {
        var doc = new XmlDocument();
        doc.LoadXml(
            "<Root>"
            + "<Widget Id=\"TaomPowerBarRuleTop\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\""
            + " SuggestedHeight=\"1\" VerticalAlignment=\"Top\" Sprite=\"BlankWhiteSquare_9\" Color=\"#D6B266FF\" />"
            + "<Widget Id=\"TaomPowerBarRuleBottom\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\""
            + " SuggestedHeight=\"1\" VerticalAlignment=\"Bottom\" Sprite=\"BlankWhiteSquare_9\" Color=\"#D6B266FF\" />"
            + "<Widget Id=\"TaomPowerBarLozenge\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\""
            + " SuggestedWidth=\"14\" SuggestedHeight=\"14\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\""
            + " Sprite=\"TAOM\\Encyclopedia\\clan_diamond_border_neutral\" Color=\"#F0CE80FF\" />"
            + "</Root>");
        return doc.DocumentElement!.ChildNodes.Cast<XmlNode>().ToList();
    }
}

/// <summary>
/// The parchment overlay of the Tab board, inside <c>MainContents</c> (so it exists only while the board is shown) at index 1:
/// above the dark highscore bar (index 0), below the time text and the contents. <c>ScoreboardScreenWidget</c> finds its parts by id path.
/// </summary>
[PrefabExtension(ScoreboardLookPaths.Movie, ScoreboardLookPaths.BoardChildren)]
internal sealed class ScoreboardBoardOverlayPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    public override int Index => 1;

    [PrefabExtensionXmlNodes]
    public IEnumerable<XmlNode> GetNodes()
    {
        var doc = new XmlDocument();
        doc.LoadXml(
            "<Root>"
            + "<Widget Id=\"TaomBoardOverlay\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\""
            + " Sprite=\"TAOM\\SPScoreboard\\background_overlay\" AlphaFactor=\"0.3\" />"
            + "</Root>");
        return doc.DocumentElement!.ChildNodes.Cast<XmlNode>().ToList();
    }
}
