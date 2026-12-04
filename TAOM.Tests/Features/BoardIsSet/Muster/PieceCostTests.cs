using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Muster;

/// <summary>Squad pricing: stronger squads of the same kind cost more, with a positive floor.</summary>
[TestClass]
public class PieceCostTests
{
    [TestMethod]
    public void Of_StrongerOffence_CostsMore()
    {
        var plain = BoardTestData.Stats();
        var sharper = plain with { Attack = plain.Attack + 4 };
        var harder = plain with { Melee = BoardTestData.LightMelee(damage: 9) };

        Assert.IsTrue(PieceCost.Of(sharper) > PieceCost.Of(plain));
        Assert.IsTrue(PieceCost.Of(harder) > PieceCost.Of(plain));
    }

    [TestMethod]
    public void Of_StrongerDurability_CostsMore()
    {
        var plain = BoardTestData.Stats();
        var tougher = plain with { HpPerFigure = plain.HpPerFigure + 6 };
        var guarded = plain with { Defence = plain.Defence + 4 };
        var armoured = plain with { Armour = plain.Armour + 4 };

        Assert.IsTrue(PieceCost.Of(tougher) > PieceCost.Of(plain));
        Assert.IsTrue(PieceCost.Of(guarded) > PieceCost.Of(plain));
        Assert.IsTrue(PieceCost.Of(armoured) > PieceCost.Of(plain));
    }

    [TestMethod]
    public void Of_GreaterMobilityRangeOrStrikeBacks_CostsMore()
    {
        var plain = BoardTestData.Stats() with { Move = 3 };
        var faster = plain with { Move = 7 };
        var moreAnswers = plain with { StrikeBacks = 3 };
        var shortBow = BoardTestData.ArcherStats() with { Missile = BoardTestData.Bow(range: 5) };
        var longBow = shortBow with { Missile = BoardTestData.Bow(range: 9) };

        Assert.IsTrue(PieceCost.Of(faster) > PieceCost.Of(plain));
        Assert.IsTrue(PieceCost.Of(moreAnswers) > PieceCost.Of(plain));
        Assert.IsTrue(PieceCost.Of(longBow) > PieceCost.Of(shortBow));
    }

    [TestMethod]
    public void Of_VeryWeakSquad_NeverFallsBelowMinimumFloor()
    {
        var weak = BoardTestData.Stats() with
        {
            Figures = 1,
            HpPerFigure = 1,
            Attack = 0,
            Defence = 5,
            Armour = 0,
            Move = 1,
            Melee = BoardTestData.UnarmedMelee(1),
            StrikeBacks = 0,
        };

        Assert.IsTrue(PieceCost.Of(weak) >= 10);
    }

    [TestMethod]
    public void Of_TheSameSquadInAStrongAndAWeakKingdom_CostsMoreInTheStrongOne()
    {
        var plain = BoardTestData.Stats() with { Tier = 5, Figures = 5, HpPerFigure = 13, Attack = 8, Defence = 18, Armour = 4, Move = 3 };

        Assert.IsTrue(PieceCost.Of(plain) >= 60, "a squad far above the floor of 10, so the share shows after the rounding to 5");
        Assert.IsTrue(PieceCost.Of(plain, "goblin") > PieceCost.Of(plain), "the goblins won 76 percent at one price");
        Assert.IsTrue(PieceCost.Of(plain, "eredluin") < PieceCost.Of(plain), "Ered Luin won 26 percent");
        Assert.AreEqual(PieceCost.Of(plain), PieceCost.Of(plain, "no_such_kingdom"));
    }
}
