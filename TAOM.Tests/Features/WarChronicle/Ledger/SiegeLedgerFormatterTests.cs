using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.WarChronicle.Ledger;

namespace TAOM.Tests.Features.WarChronicle.Ledger;

/// <summary>
/// The <c>t=siege</c> lines (docs/features/war-chronicle.md "The war ledger"). The golden lines are also in the shared
/// fixture, which <see cref="WarLedgerFormatterTests.Fixture_IsExactlyWhatTheFormatterWrites"/> pins and the analyzer parses.
/// </summary>
[TestClass]
public class SiegeLedgerFormatterTests
{
    internal static ArmyLedgerFacts Army() => new ArmyLedgerFacts
    {
        Kingdom = "empire_s",
        Reason = "CohesionDepleted",
        Parties = 4,
        Cohesion = 30.6f,
        LeaderClanInfluence = -120.4f,
        FortId = "town_EW1",
        SiegeDays = 12.34f,
    };

    internal static SiegeLedgerFacts Full() => new SiegeLedgerFacts
    {
        FortId = "town_EW1",
        Kind = SiegeFortKind.Town,
        Besieger = "empire_s",
        Holder = "empire_w",
        CampStrength = 1800.4f,
        DefenderStrength = 1190.4f,
        ReliefStrength = 1950.4f,
        Defenders = 620,
        GarrisonMen = 400,
        GarrisonCap = 450,
        Food = 1499.6f,
        LengthDays = 42.54f,
        DaysStarving = 3.04f,
        WallsLeft = 0.376f,
    };

    [TestMethod]
    public void Start_AllFieldsKnown_IsTheGoldenLine()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=30 ev=start f=town_EW1 kind=town by=empire_s of=empire_w "
            + "camp=1800 def=620 men=400 cap=450 food=1500 dstr=1190 walls=0.38",
            SiegeLedgerFormatter.Start("c1", 30, Full()));
    }

    [TestMethod]
    public void Battle_AssaultTheBesiegersWon_IsTheGoldenLine()
    {
        var facts = Full();
        facts.Battle = SiegeBattleKind.Assault;
        facts.BesiegerWon = true;

        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=71 ev=battle f=town_EW1 kind=town by=empire_s of=empire_w type=assault win=att walls=0.38",
            SiegeLedgerFormatter.Battle("c1", 71, facts));
    }

    [DataTestMethod]
    [DataRow(SiegeBattleKind.Sally, false, "type=sally win=def walls=0.38")]
    [DataRow(SiegeBattleKind.Relief, true, "type=relief win=att walls=0.38")]
    [DataRow(SiegeBattleKind.Relief, false, "type=relief win=def walls=0.38")]
    public void Battle_TypeAndWinner_AreTheWordsOfTheBrief(SiegeBattleKind type, bool besiegerWon, string tail)
    {
        var facts = Full();
        facts.Battle = type;
        facts.BesiegerWon = besiegerWon;

        StringAssert.EndsWith(SiegeLedgerFormatter.Battle("c1", 1, facts), tail);
    }

    [TestMethod]
    public void Start_WallsOutOfRange_AreNa()
    {
        var facts = Full();
        facts.WallsLeft = 1.5f;
        facts.DefenderStrength = -3f;

        StringAssert.EndsWith(SiegeLedgerFormatter.Start("c1", 1, facts), " dstr=na walls=na");
    }

    [TestMethod]
    public void Storm_AllFieldsKnown_IsTheGoldenLine()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=70 ev=storm f=town_EW1 kind=town by=empire_s of=empire_w "
            + "days=42.5 camp=1800 dstr=1190 men=400 food=1500 walls=0.38 rel=1950",
            SiegeLedgerFormatter.Storm("c1", 70, Full()));
    }

    [TestMethod]
    public void Storm_WithNothingKnown_WritesNa()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=1 ev=storm f=na kind=na by=na of=na days=na camp=na dstr=na men=na food=na walls=na rel=na",
            SiegeLedgerFormatter.Storm("c1", 1, new SiegeLedgerFacts()));
    }

    [TestMethod]
    public void Storm_NumbersNotFiniteOrNegative_AreNaOrZero()
    {
        var facts = Full();
        facts.LengthDays = float.NaN;
        facts.CampStrength = float.PositiveInfinity;
        facts.DefenderStrength = float.NaN;
        facts.GarrisonMen = -2;
        facts.Food = float.NegativeInfinity;
        facts.WallsLeft = float.NaN;
        facts.ReliefStrength = float.NaN;

        StringAssert.EndsWith(SiegeLedgerFormatter.Storm("c1", 1, facts), " days=na camp=na dstr=na men=0 food=na walls=na rel=na");

        facts.ReliefStrength = float.PositiveInfinity;
        StringAssert.EndsWith(SiegeLedgerFormatter.Storm("c1", 1, facts), " rel=na");

        facts.ReliefStrength = float.NegativeInfinity;
        StringAssert.EndsWith(SiegeLedgerFormatter.Storm("c1", 1, facts), " rel=na");

        facts.ReliefStrength = -1f;
        StringAssert.EndsWith(SiegeLedgerFormatter.Storm("c1", 1, facts), " rel=na");
    }

    [TestMethod]
    public void Army_AllFieldsKnown_IsTheGoldenLine()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=army cid=c1 day=55 ev=end k=empire_s reason=CohesionDepleted n=4 coh=31 infl=-120 f=town_EW1 days=12.3",
            SiegeLedgerFormatter.Army("c1", 55, Army()));
    }

    [TestMethod]
    public void Army_WithNothingKnown_WritesNa()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=army cid=c1 day=1 ev=end k=na reason=na n=na coh=na infl=na f=na days=na",
            SiegeLedgerFormatter.Army("c1", 1, new ArmyLedgerFacts()));
    }

    [TestMethod]
    public void Army_NumbersNotFiniteOrNegative_AreNaOrZero()
    {
        var facts = Army();
        facts.Parties = -1;
        facts.Cohesion = float.NaN;
        facts.LeaderClanInfluence = float.PositiveInfinity;
        facts.SiegeDays = -2f;

        StringAssert.EndsWith(SiegeLedgerFormatter.Army("c1", 1, facts), " n=0 coh=na infl=na f=town_EW1 days=na");
    }

    [TestMethod]
    public void Army_PositiveInfluenceAndAnIdWithSpaces_StayOneToken()
    {
        var facts = Army();
        facts.LeaderClanInfluence = 99.5f;
        facts.Kingdom = "a b";

        StringAssert.Contains(SiegeLedgerFormatter.Army("c1", 1, facts), " k=a_b reason=CohesionDepleted n=4 coh=31 infl=100 ");
    }

    [TestMethod]
    public void End_Taken_IsTheGoldenLine()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=72 ev=end f=town_EW1 kind=town by=empire_s of=empire_w "
            + "days=42.5 out=taken men=400 food=1500 starved=3.0 walls=0.38",
            SiegeLedgerFormatter.End("c1", 72, Full(), taken: true));
    }

    [TestMethod]
    public void End_Lifted_WritesOutLifted()
    {
        StringAssert.Contains(SiegeLedgerFormatter.End("c1", 72, Full(), taken: false), " out=lifted ");
    }

    [TestMethod]
    public void EveryLine_WithNothingKnown_WritesNaAndDoesNotThrow()
    {
        var empty = new SiegeLedgerFacts { Battle = SiegeBattleKind.Assault };

        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=1 ev=start f=na kind=na by=na of=na camp=na def=na men=na cap=na food=na dstr=na walls=na",
            SiegeLedgerFormatter.Start("c1", 1, empty));
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=1 ev=end f=na kind=na by=na of=na days=na out=lifted men=na food=na starved=na walls=na",
            SiegeLedgerFormatter.End("c1", 1, empty, taken: false));
        StringAssert.EndsWith(SiegeLedgerFormatter.Battle("c1", 1, empty), "type=assault win=na walls=na");
    }

    [TestMethod]
    public void Numbers_NotFiniteOrNegative_AreNaOrZero()
    {
        var facts = Full();
        facts.CampStrength = float.NaN;
        facts.DefenderStrength = float.NegativeInfinity;
        facts.Food = float.PositiveInfinity;
        facts.LengthDays = float.NegativeInfinity;
        facts.DaysStarving = float.NaN;
        facts.WallsLeft = float.NaN;
        facts.GarrisonMen = -4;
        facts.GarrisonCap = -1;

        var start = SiegeLedgerFormatter.Start("c1", 1, facts);
        var end = SiegeLedgerFormatter.End("c1", 1, facts, taken: false);

        StringAssert.Contains(start, " camp=na def=620 men=0 cap=0 food=na dstr=na walls=na");
        StringAssert.EndsWith(end, "days=na out=lifted men=0 food=na starved=na walls=na");
    }

    [TestMethod]
    public void Ids_WithSpacesOrEquals_StayOneToken()
    {
        var facts = Full();
        facts.FortId = "a b=c";
        facts.Besieger = "x y";

        StringAssert.Contains(SiegeLedgerFormatter.Start("c1", 1, facts), " f=a_b_c kind=town by=x_y of=empire_w ");
    }

    [TestMethod]
    public void Castle_WritesKindCastle()
    {
        var facts = Full();
        facts.Kind = SiegeFortKind.Castle;

        StringAssert.Contains(SiegeLedgerFormatter.Start("c1", 1, facts), " kind=castle ");
    }

    [TestMethod]
    public void EveryLine_UnderAGermanThreadCulture_StillUsesInvariantNumbers()
    {
        var saved = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            StringAssert.EndsWith(SiegeLedgerFormatter.End("c1", 1, Full(), taken: true), "days=42.5 out=taken men=400 food=1500 starved=3.0 walls=0.38");
            StringAssert.EndsWith(SiegeLedgerFormatter.Storm("c1", 1, Full()), "days=42.5 camp=1800 dstr=1190 men=400 food=1500 walls=0.38 rel=1950");
            StringAssert.EndsWith(SiegeLedgerFormatter.Army("c1", 1, Army()), "infl=-120 f=town_EW1 days=12.3");
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = saved;
        }
    }
}
