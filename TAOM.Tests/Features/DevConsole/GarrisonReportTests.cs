using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Features.DevConsole.Cheats;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.DevConsole;

[TestClass]
public class GarrisonReportTests
{
    private static GarrisonFortRow FixedTown() => new()
    {
        Id = "town_EW1",
        Name = "Minas Tirith",
        IsTown = true,
        Realm = "gondor",
        Owner = "clan_gondor_1",
        Culture = "gondor",
        RealmCulture = "gondor",
        FortCulture = "gondor",
        Rank = "Crown",
        Men = 320,
        EnforcedLimit = 740,
        SizeLimit = new GarrisonSection
        {
            Result = 740f,
            Lines = new[]
            {
                new GarrisonLine { Name = "Base", Value = 200f },
                new GarrisonLine { Name = "Crown of the realm", Value = 340f },
            },
        },
        Wage = new GarrisonSection
        {
            Result = 550.5f,
            Lines = new[]
            {
                new GarrisonLine { Name = "Base", Value = 1000f },
                new GarrisonLine { Name = "Garrison quarters", Value = -449.5f },
            },
        },
        DailyChange = new GarrisonSection
        {
            Result = 2.25f,
            Lines = new[]
            {
                new GarrisonLine { Name = "Local levy", Value = 2f },
            },
        },
        Food = new GarrisonSection
        {
            Result = 12.5f,
            Lines = new[]
            {
                new GarrisonLine { Name = "Base", Value = 12.5f },
            },
        },
    };

    private static GarrisonFortRow CastleWithoutGarrison() => new()
    {
        Id = "castle_EW1",
        Name = "Cair Andros",
        IsTown = false,
        Realm = "gondor",
        Owner = "clan_gondor_2",
        Culture = "gondor",
        RealmCulture = "gondor",
        FortCulture = "gondor",
        Rank = "Standard",
        Men = 0,
        SizeLimit = new GarrisonSection
        {
            Result = 260f,
            Lines = new[] { new GarrisonLine { Name = "Fortress garrison", Value = 60f } },
        },
        Wage = null,
        DailyChange = new GarrisonSection
        {
            Result = 1f,
            Lines = new[] { new GarrisonLine { Name = "Local levy", Value = 1f } },
        },
        Food = new GarrisonSection
        {
            Result = 4f,
            Lines = new[] { new GarrisonLine { Name = "Base", Value = 4f } },
        },
    };

    [TestMethod]
    public void Header_FixedTownRow_MatchesWholeString()
    {
        Assert.AreEqual(
            "town_EW1 Minas Tirith (town) realm=gondor owner=clan_gondor_1 culture=gondor realm_culture=gondor fort_culture=gondor rank=Crown men=320",
            GarrisonReport.Header(FixedTown()));
    }

    [TestMethod]
    public void Header_CastleWithMissingMetadata_PrintsCastleAndNone()
    {
        var row = CastleWithoutGarrison();
        row.Realm = null;
        row.Owner = "";
        row.Culture = null;
        row.RealmCulture = null;
        row.FortCulture = "";

        Assert.AreEqual(
            "castle_EW1 Cair Andros (castle) realm=none owner=none culture=none realm_culture=none fort_culture=none rank=Standard men=0",
            GarrisonReport.Header(row));
    }

    [TestMethod]
    public void MachineLine_FixedTownRow_MatchesWholeString()
    {
        Assert.AreEqual(
            "[Garrison] f=town_EW1 realm=gondor culture=gondor realm_culture=gondor fort_culture=gondor rank=Crown men=320 limit=740 enforced=740 wage=550.5 change=2.25 food=12.5",
            GarrisonReport.MachineLine(FixedTown()));
    }

    [TestMethod]
    public void Report_FixedTownRow_PrintsHeaderSectionsLinesAndMachineLine()
    {
        var row = FixedTown();
        var lines = GarrisonReport.Report(new[] { row })
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        CollectionAssert.AreEqual(
            new[]
            {
                "town_EW1 Minas Tirith (town) realm=gondor owner=clan_gondor_1 culture=gondor realm_culture=gondor fort_culture=gondor rank=Crown men=320",
                "  Size limit: 740",
                "    Base: 200",
                "    Crown of the realm: 340",
                "  Wage: 550.5",
                "    Base: 1000",
                "    Garrison quarters: -449.5",
                "  Daily change: 2.25",
                "    Local levy: 2",
                "  Food: 12.5",
                "    Base: 12.5",
                "[Garrison] f=town_EW1 realm=gondor culture=gondor realm_culture=gondor fort_culture=gondor rank=Crown men=320 limit=740 enforced=740 wage=550.5 change=2.25 food=12.5",
            },
            lines);
    }

    [TestMethod]
    public void Report_NoGarrison_PrintsNoGarrisonSectionAndWageNone()
    {
        var row = CastleWithoutGarrison();
        var text = GarrisonReport.Report(new[] { row });

        StringAssert.Contains(text, "  Wage: no garrison");
        StringAssert.Contains(text, GarrisonReport.MachineLine(row));
        Assert.AreEqual(
            "[Garrison] f=castle_EW1 realm=gondor culture=gondor realm_culture=gondor fort_culture=gondor rank=Standard men=0 limit=260 enforced=none wage=none change=1 food=4",
            GarrisonReport.MachineLine(row));
    }

    [TestMethod]
    public void Report_NonFiniteNumbers_PrintNotAvailable()
    {
        var row = FixedTown();
        row.SizeLimit = new GarrisonSection
        {
            Result = float.NaN,
            Lines = new[]
            {
                new GarrisonLine { Name = "NaN line", Value = float.NaN },
                new GarrisonLine { Name = "PosInf line", Value = float.PositiveInfinity },
                new GarrisonLine { Name = "NegInf line", Value = float.NegativeInfinity },
            },
        };
        row.Wage = new GarrisonSection { Result = float.PositiveInfinity };
        row.DailyChange = new GarrisonSection { Result = float.NegativeInfinity };
        row.Food = new GarrisonSection { Result = float.NaN };

        var text = GarrisonReport.Report(new[] { row });

        StringAssert.Contains(text, "  Size limit: n/a");
        StringAssert.Contains(text, "    NaN line: n/a");
        StringAssert.Contains(text, "    PosInf line: n/a");
        StringAssert.Contains(text, "    NegInf line: n/a");
        StringAssert.Contains(text, "  Wage: n/a");
        StringAssert.Contains(text, "  Daily change: n/a");
        StringAssert.Contains(text, "  Food: n/a");
        Assert.AreEqual(
            "[Garrison] f=town_EW1 realm=gondor culture=gondor realm_culture=gondor fort_culture=gondor rank=Crown men=320 limit=n/a enforced=740 wage=n/a change=n/a food=n/a",
            GarrisonReport.MachineLine(row));
    }

    [TestMethod]
    public void Report_NullOrEmptyLineName_PrintsNoNamePlaceholder()
    {
        var row = FixedTown();
        row.Food = new GarrisonSection
        {
            Result = -0.833f,
            Lines = new[]
            {
                new GarrisonLine { Name = null, Value = 1.25f },
                new GarrisonLine { Name = "", Value = -2.083f },
            },
        };

        var text = GarrisonReport.Report(new[] { row });

        StringAssert.Contains(text, "    (no name): 1.25");
        StringAssert.Contains(text, "    (no name): -2.08");
        StringAssert.Contains(text, "  Food: -0.83");
    }

    [TestMethod]
    public void Report_UnderGermanCulture_UsesInvariantDecimalPoint()
    {
        var row = FixedTown();
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var text = GarrisonReport.Report(new[] { row });
            var machine = GarrisonReport.MachineLine(row);

            StringAssert.Contains(text, "  Wage: 550.5");
            StringAssert.Contains(text, "    Garrison quarters: -449.5");
            StringAssert.Contains(text, "  Daily change: 2.25");
            StringAssert.Contains(text, "  Food: 12.5");
            Assert.AreEqual(
                "[Garrison] f=town_EW1 realm=gondor culture=gondor realm_culture=gondor fort_culture=gondor rank=Crown men=320 limit=740 enforced=740 wage=550.5 change=2.25 food=12.5",
                machine);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void Report_UnknownIdBetweenTwoForts_PreservesArgumentOrder()
    {
        var lines = GarrisonReport.Report(new[]
        {
            FixedTown(),
            GarrisonReport.Unknown("village_EW1_1"),
            CastleWithoutGarrison(),
        }).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        int firstFort = Array.IndexOf(lines, GarrisonReport.MachineLine(FixedTown()));
        int unknown = Array.IndexOf(lines, "unknown fort: village_EW1_1");
        int secondFort = Array.IndexOf(lines, GarrisonReport.Header(CastleWithoutGarrison()));

        Assert.IsTrue(firstFort >= 0, "first fort machine line missing");
        Assert.IsTrue(unknown > firstFort, "unknown line must follow the first fort");
        Assert.IsTrue(secondFort > unknown, "second fort must follow the unknown line");
    }

    [TestMethod]
    public void TargetIds_NoArguments_ReturnsDefaultFortList()
    {
        var expected = new[]
        {
            "town_EW1",
            "town_EW2",
            "castle_EW1",
            "town_EW3",
            "town_M1",
            "town_U1",
            "town_ES1",
            "castle_ES1",
            "town_R1",
            "town_GBC1",
        };

        CollectionAssert.AreEqual(expected, GarrisonReport.TargetIds(null).ToArray());
        CollectionAssert.AreEqual(expected, GarrisonReport.TargetIds(new List<string>()).ToArray());
    }

    [TestMethod]
    public void TargetIds_WithArguments_ReturnsGivenIdsInOrder()
    {
        var actual = GarrisonReport.TargetIds(new[] { "town_M1", "unknown_1", "castle_ES1" }).ToArray();

        CollectionAssert.AreEqual(new[] { "town_M1", "unknown_1", "castle_ES1" }, actual);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Command_IsPrintGarrison_RoutesThroughTheCampaignGate_AndHasTheEngineShape()
    {
        GameAssemblies.EnsureLoaded();
        var type = typeof(GarrisonReport).Assembly.GetType("TAOM.Features.DevConsole.Cheats.GarrisonCheats")!;
        var method = type.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(m =>
            m.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()?.Name == "print_garrison");

        Assert.AreEqual(typeof(string), method.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(List<string>) }, method.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual("taom", method.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()!.GroupName);
        var source = Regex.Replace(RepoPaths.ReadSource("Main/Features/DevConsole/Cheats/GarrisonCheats.cs", stripComments: true), @"\s+", " ");
        StringAssert.Contains(source, "TaomConsole.RunInCampaign(");
        StringAssert.Contains(source, "GetLines()");
        StringAssert.Contains(source, "IoC.Resolve<GarrisonRankReader>()");
        StringAssert.Contains(source, "Section(garrison.Party.PartySizeLimitExplainer)");
        StringAssert.Contains(source, "EnforcedLimit = garrison?.Party.PartySizeLimit");
        StringAssert.Contains(source, "CalculateGarrisonPartySizeLimit(settlement, includeDescriptions: true)");
        StringAssert.Contains(source, "GetTotalWage(garrison, garrison.MemberRoster, includeDescriptions: true)");
        StringAssert.Contains(source, "Section(SettlementHelper.GetGarrisonChangeExplainedNumber(town))");
        StringAssert.Contains(source, "CalculateTownFoodStocksChange(town, includeMarketStocks: true, includeDescriptions: true)");
    }
}
