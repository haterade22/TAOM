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
    internal static SiegeLedgerFacts Full() => new SiegeLedgerFacts
    {
        FortId = "town_EW1",
        Kind = SiegeFortKind.Town,
        Besieger = "empire_s",
        Holder = "empire_w",
        CampStrength = 1800.4f,
        Defenders = 620,
        GarrisonMen = 400,
        GarrisonCap = 450,
        Food = 1499.6f,
        LengthDays = 42.54f,
        DaysStarving = 3.04f,
    };

    [TestMethod]
    public void Start_AllFieldsKnown_IsTheGoldenLine()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=30 ev=start f=town_EW1 kind=town by=empire_s of=empire_w "
            + "camp=1800 def=620 men=400 cap=450 food=1500",
            SiegeLedgerFormatter.Start("c1", 30, Full()));
    }

    [TestMethod]
    public void Battle_AssaultTheBesiegersWon_IsTheGoldenLine()
    {
        var facts = Full();
        facts.Battle = SiegeBattleKind.Assault;
        facts.BesiegerWon = true;

        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=71 ev=battle f=town_EW1 kind=town by=empire_s of=empire_w type=assault win=att",
            SiegeLedgerFormatter.Battle("c1", 71, facts));
    }

    [DataTestMethod]
    [DataRow(SiegeBattleKind.Sally, false, "type=sally win=def")]
    [DataRow(SiegeBattleKind.Relief, true, "type=relief win=att")]
    [DataRow(SiegeBattleKind.Relief, false, "type=relief win=def")]
    public void Battle_TypeAndWinner_AreTheWordsOfTheBrief(SiegeBattleKind type, bool besiegerWon, string tail)
    {
        var facts = Full();
        facts.Battle = type;
        facts.BesiegerWon = besiegerWon;

        StringAssert.EndsWith(SiegeLedgerFormatter.Battle("c1", 1, facts), tail);
    }

    [TestMethod]
    public void End_Taken_IsTheGoldenLine()
    {
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=72 ev=end f=town_EW1 kind=town by=empire_s of=empire_w "
            + "days=42.5 out=taken men=400 food=1500 starved=3.0",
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
            "[WarLedger] v=1 t=siege cid=c1 day=1 ev=start f=na kind=na by=na of=na camp=na def=na men=na cap=na food=na",
            SiegeLedgerFormatter.Start("c1", 1, empty));
        Assert.AreEqual(
            "[WarLedger] v=1 t=siege cid=c1 day=1 ev=end f=na kind=na by=na of=na days=na out=lifted men=na food=na starved=na",
            SiegeLedgerFormatter.End("c1", 1, empty, taken: false));
        StringAssert.EndsWith(SiegeLedgerFormatter.Battle("c1", 1, empty), "type=assault win=na");
    }

    [TestMethod]
    public void Numbers_NotFiniteOrNegative_AreNaOrZero()
    {
        var facts = Full();
        facts.CampStrength = float.NaN;
        facts.Food = float.PositiveInfinity;
        facts.LengthDays = float.NegativeInfinity;
        facts.DaysStarving = float.NaN;
        facts.GarrisonMen = -4;
        facts.GarrisonCap = -1;

        var start = SiegeLedgerFormatter.Start("c1", 1, facts);
        var end = SiegeLedgerFormatter.End("c1", 1, facts, taken: false);

        StringAssert.Contains(start, " camp=na def=620 men=0 cap=0 food=na");
        StringAssert.EndsWith(end, "days=na out=lifted men=0 food=na starved=na");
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
            StringAssert.EndsWith(SiegeLedgerFormatter.End("c1", 1, Full(), taken: true), "days=42.5 out=taken men=400 food=1500 starved=3.0");
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = saved;
        }
    }
}
