using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Features.FortProduction.Cheats;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
public class ClanIncomeReportTests
{
    private static ClanIncomeRow Row(string kind, int income, int fiefIncome = 0) => new()
    {
        Kind = kind,
        Income = income,
        FiefIncome = fiefIncome,
    };

    private static ClanIncomeSnapshot FixedSnapshot() => new()
    {
        Day = 200,
        Rows = new[]
        {
            Row(ClanIncomeReport.TownKind, 1200, 600),
            Row(ClanIncomeReport.TownKind, 800, 400),
            Row(ClanIncomeReport.TownKind, 1000, 500),
            Row(ClanIncomeReport.CastleKind, 700, 350),
            Row(ClanIncomeReport.CastleKind, 801, 450),
            Row(ClanIncomeReport.NoFiefKind, -50),
        },
        UnreadableClans = 2,
        TownsAtZeroGold = 3,
        TotalTowns = 100,
        CastleVillagesNoTrade = 4,
        TotalCastleVillages = 200,
    };

    [TestMethod]
    public void Kind_DecidesGroupFromTownFlagAndFiefCount()
    {
        Assert.AreEqual("town", ClanIncomeReport.Kind(ownsTown: true, fiefCount: 1));
        Assert.AreEqual("castle", ClanIncomeReport.Kind(ownsTown: false, fiefCount: 2));
        Assert.AreEqual("none", ClanIncomeReport.Kind(ownsTown: false, fiefCount: 0));
    }

    [TestMethod]
    public void Medians_OddCounts_FormatWholeNumbersForEveryGroup()
    {
        var snapshot = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new[]
            {
                Row(ClanIncomeReport.TownKind, 1200),
                Row(ClanIncomeReport.TownKind, 800),
                Row(ClanIncomeReport.TownKind, 1000),
                Row(ClanIncomeReport.CastleKind, 900),
                Row(ClanIncomeReport.CastleKind, 500),
                Row(ClanIncomeReport.CastleKind, 700),
                Row(ClanIncomeReport.NoFiefKind, -100),
                Row(ClanIncomeReport.NoFiefKind, -300),
                Row(ClanIncomeReport.NoFiefKind, -200),
            },
        };

        var line = ClanIncomeReport.MachineLine(snapshot);

        StringAssert.Contains(line, "town_clans=3 town_median=1000 castle_clans=3 castle_median=700 ratio=0.70 nofief_clans=3 nofief_median=-200");
    }

    [TestMethod]
    public void Medians_EvenCounts_FormatWholeAndHalfValuesInInvariantCulture()
    {
        var snapshot = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new[]
            {
                Row(ClanIncomeReport.TownKind, 1000),
                Row(ClanIncomeReport.TownKind, 1001),
                Row(ClanIncomeReport.CastleKind, 600),
                Row(ClanIncomeReport.CastleKind, 601),
                Row(ClanIncomeReport.NoFiefKind, -100),
                Row(ClanIncomeReport.NoFiefKind, -200),
            },
            TownsAtZeroGold = 1,
            TotalTowns = 50,
            CastleVillagesNoTrade = 2,
            TotalCastleVillages = 100,
        };

        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var line = ClanIncomeReport.MachineLine(snapshot);
            Assert.AreEqual(
                "[ClanIncome] day=200 town_clans=2 town_median=1000.5 castle_clans=2 castle_median=600.5 ratio=0.60 nofief_clans=2 nofief_median=-150 towns_zero_gold=1/50 castle_villages_no_trade=2/100 town_fief_median=0 castle_fief_median=0 fief_ratio=n/a unreadable_clans=0",
                line);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void EmptyGroups_PrintNotAvailable()
    {
        var onlyTown = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new[] { Row(ClanIncomeReport.TownKind, 1000) },
        };
        var empty = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new ClanIncomeRow[0],
        };

        StringAssert.Contains(ClanIncomeReport.MachineLine(onlyTown), "castle_clans=0 castle_median=n/a ratio=n/a nofief_clans=0 nofief_median=n/a");
        StringAssert.Contains(ClanIncomeReport.MachineLine(empty), "town_clans=0 town_median=n/a castle_clans=0 castle_median=n/a ratio=n/a nofief_clans=0 nofief_median=n/a");
    }

    [TestMethod]
    public void Ratio_WithBothGroups_ReturnsCastleOverTown()
    {
        Assert.AreEqual(0.75f, ClanIncomeReport.Ratio(750f, 1000f), 0.0001f);
    }

    [TestMethod]
    public void Ratio_WhenTownEmptyOrMedianNotPositive_IsNotAvailable()
    {
        Assert.IsTrue(float.IsNaN(ClanIncomeReport.Ratio(500f, float.NaN)));
        Assert.IsTrue(float.IsNaN(ClanIncomeReport.Ratio(float.NaN, 1000f)));
        Assert.IsTrue(float.IsNaN(ClanIncomeReport.Ratio(500f, 0f)));
        Assert.IsTrue(float.IsNaN(ClanIncomeReport.Ratio(500f, -100f)));

        var noTowns = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new[] { Row(ClanIncomeReport.CastleKind, 500) },
        };
        var zeroTownMedian = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new[]
            {
                Row(ClanIncomeReport.TownKind, -100),
                Row(ClanIncomeReport.TownKind, 100),
                Row(ClanIncomeReport.CastleKind, 500),
            },
        };

        StringAssert.Contains(ClanIncomeReport.MachineLine(noTowns), "town_clans=0 town_median=n/a castle_clans=1 castle_median=500 ratio=n/a");
        StringAssert.Contains(ClanIncomeReport.MachineLine(zeroTownMedian), "town_clans=2 town_median=0 castle_clans=1 castle_median=500 ratio=n/a");
    }

    [TestMethod]
    public void MachineLine_FixedInput_MatchesWholeStringIncludingZeroGoldAndNoTradeCounts()
    {
        var line = ClanIncomeReport.MachineLine(FixedSnapshot());

        Assert.AreEqual(
            "[ClanIncome] day=200 town_clans=3 town_median=1000 castle_clans=2 castle_median=750.5 ratio=0.75 nofief_clans=1 nofief_median=-50 towns_zero_gold=3/100 castle_villages_no_trade=4/200 town_fief_median=500 castle_fief_median=400 fief_ratio=0.80 unreadable_clans=2",
            line);
    }

    [TestMethod]
    public void FitsInt_NonFiniteOrOutOfRange_IsFalseAndOrdinaryIncomeIsTrue()
    {
        Assert.IsFalse(ClanIncomeReport.FitsInt(float.NaN));
        Assert.IsFalse(ClanIncomeReport.FitsInt(float.PositiveInfinity));
        Assert.IsFalse(ClanIncomeReport.FitsInt(float.NegativeInfinity));
        Assert.IsFalse(ClanIncomeReport.FitsInt(3e9f));
        Assert.IsFalse(ClanIncomeReport.FitsInt(-3e9f));
        Assert.IsTrue(ClanIncomeReport.FitsInt(1234.7f));
        Assert.IsTrue(ClanIncomeReport.FitsInt(-5f));
    }

    [TestMethod]
    public void MachineLine_FiefIncomeDiffersFromIncome_FiefRatioUsesFiefMedians()
    {
        var snapshot = new ClanIncomeSnapshot
        {
            Day = 200,
            Rows = new[]
            {
                Row(ClanIncomeReport.TownKind, 1000, 800),
                Row(ClanIncomeReport.CastleKind, 1000, 200),
            },
        };

        StringAssert.Contains(ClanIncomeReport.MachineLine(snapshot), "ratio=1.00 ");
        StringAssert.Contains(ClanIncomeReport.MachineLine(snapshot), "town_fief_median=800 castle_fief_median=200 fief_ratio=0.25 ");
    }

    [TestMethod]
    public void Report_PrintsReadableSummaryWithHealthyBandAndSharesAboveMachineLine()
    {
        var snapshot = FixedSnapshot();
        var text = ClanIncomeReport.Report(snapshot);
        var lines = text.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);

        StringAssert.Contains(text, "Town clans (3): median 1000");
        StringAssert.Contains(text, "Castle-only clans (2): median 750.5");
        StringAssert.Contains(text, "No-fief clans (1): median -50");
        StringAssert.Contains(text, "0.75 (healthy 0.50 to 0.90, overshoot above 1.10)");
        StringAssert.Contains(text, "3/100 (3.0%)");
        StringAssert.Contains(text, "4/200 (2.0%)");
        StringAssert.Contains(text, "Castle/town fief income ratio: 0.80");
        StringAssert.Contains(text, "income not a whole number in range: 2");
        Assert.AreEqual(ClanIncomeReport.MachineLine(snapshot), lines[lines.Length - 1]);
    }

    [TestMethod]
    public void Report_ZeroTotals_FormatsSharesAsNotAvailable()
    {
        var snapshot = new ClanIncomeSnapshot
        {
            Day = 0,
            Rows = new ClanIncomeRow[0],
        };

        var text = ClanIncomeReport.Report(snapshot);

        StringAssert.Contains(text, "0/0 (n/a)");
        StringAssert.Contains(text, "towns_zero_gold=0/0 castle_villages_no_trade=0/0");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Command_IsPrintClanIncome_RoutesThroughTheCampaignGate_AndHasTheEngineShape()
    {
        GameAssemblies.EnsureLoaded();
        var type = typeof(ClanIncomeReport).Assembly.GetType("TAOM.Features.FortProduction.Cheats.ClanIncomeCheats")!;
        var method = type.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(m =>
            m.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()?.Name == "print_clan_income");

        Assert.AreEqual(typeof(string), method.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(List<string>) }, method.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual("taom", method.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()!.GroupName);
        var source = Regex.Replace(RepoPaths.ReadSource("Main/Features/FortProduction/Cheats/ClanIncomeCheats.cs", stripComments: true), @"\s+", " ");
        StringAssert.Contains(source, "TaomConsole.RunInCampaign(");
        StringAssert.Contains(source, "applyWithdrawals: false");
        StringAssert.Contains(source, "var financeModel = Campaign.Current.Models.ClanFinanceModel;");
        StringAssert.Contains(source, "financeModel.CalculateClanIncome(");
        StringAssert.Contains(source, "RealmsCampaign.FiefIncome(clan)");
        StringAssert.Contains(source, "clan.IsUnderMercenaryService");
        StringAssert.Contains(source, "PlayerClanCheck.IsAPlayersClan(clan, players)");
    }
}
