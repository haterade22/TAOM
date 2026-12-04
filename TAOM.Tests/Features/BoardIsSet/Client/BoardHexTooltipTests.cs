using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>
/// When the popup over a hex may show, and how its rule row is laid out. The text itself needs the game's text manager, so these tests read the decisions, and a run's pictures show the result.
/// The class holds engine colours, so it needs the game's assemblies.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BoardHexTooltipTests
{
    private static readonly Hex Aimed = new(6, 4);

    [TestMethod]
    public void Shown_TheCameraNearABlow_ShowsNoPopup()
    {
        var match = Match();

        Assert.AreEqual(Aimed, BoardHexTooltip.Shown(match, Aimed, cameraNear: false));
        Assert.IsNull(BoardHexTooltip.Shown(match, Aimed, cameraNear: true), "the strike camera shows the blow; a popup over the hex the pointer left would cover it");
    }

    [TestMethod]
    public void Shown_AMatchThatIsOver_ShowsNoPopup()
    {
        var match = Match(BoardTestData.Rules with { RoundLimit = 1 });
        BoardTestData.EndRound(match);

        Assert.IsTrue(match.IsOver);
        Assert.IsNull(BoardHexTooltip.Shown(match, Aimed, cameraNear: false), "the end dialog opens over the field; the popup must not stand over it");
    }

    [TestMethod]
    public void RuleWraps_OnlyWhenOtherRowsGiveThePopupItsWidth()
    {
        var squad = BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4));

        Assert.IsFalse(BoardHexTooltip.RuleWraps(HexKind.Open, squad, null), "a field has no group rows and no squad rows: a wrapped rule is as narrow as the word Field");
        Assert.IsFalse(BoardHexTooltip.RuleWraps(HexKind.Blocked, null, squad));
        Assert.IsTrue(BoardHexTooltip.RuleWraps(HexKind.Stony, null, null), "stony ground has group rows, and the rule wraps to their width");
    }

    private static BoardMatch Match(BoardRules? rules = null) => BoardTestData.Match(
        new[] { BoardTestData.Piece(1, BoardSide.West, new Hex(4, 4)), BoardTestData.Piece(2, BoardSide.East, Aimed) },
        rules: rules);
}
