using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Features.FortProduction.Cheats;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
public class VillageOutputReportTests
{
    private static VillageOutputRow Row(string id, bool castle, float factor, float baseValue, float total, string culture = "vlandia",
        string trade = "town_A", string bound = "castle_A", int garrison = 80, bool siege = false) =>
        new()
        {
            VillageId = id, VillageType = "wheat_farm", BoundId = castle ? bound : "town_B", BoundIsCastle = castle, Garrison = garrison,
            BoundUnderSiege = siege, TradeTownId = trade, OwnerCulture = culture, CastleFactor = factor, BaseValue = baseValue, TotalValue = total,
        };

    private static string Report(IReadOnlyList<VillageOutputRow> rows, string? filter = null, bool enabled = true) =>
        VillageOutputReport.Report(new VillageOutputSnapshot { Day = 85, Rows = rows, Enabled = enabled, MinGarrison = 50, Filter = filter });

    private static string Line(string text, string starts) =>
        text.Split('\n').First(l => l.StartsWith(starts, System.StringComparison.Ordinal));

    [TestMethod]
    public void Report_CastleVillages_CountsTheBonusAndEachReasonItIsOff()
    {
        var text = Report(new[]
        {
            Row("v1", true, 0.25f, 100f, 125f),
            Row("v2", true, 0f, 100f, 100f, garrison: 20),
            Row("v3", true, 0f, 100f, 100f, siege: true),
            Row("v4", false, 0f, 100f, 100f),
        });

        StringAssert.Contains(Line(text, "[VillageOutput] day=85"),
            "villages=4 town_villages=1 castle_villages=3 castle_bonus_on=1 off: garrison_under_50=1 besieged=1 disabled=0 other=0");
    }

    [TestMethod]
    public void Report_FeatureDisabled_CountsEveryCastleVillageAsDisabled()
    {
        var text = Report(new[] { Row("v1", true, 0f, 100f, 100f), Row("v2", true, 0f, 100f, 100f, garrison: 10) }, enabled: false);

        StringAssert.Contains(text, "castle_bonus_on=0 off: garrison_under_50=0 besieged=0 disabled=2 other=0");
    }

    [TestMethod]
    public void Report_DailyValue_SplitsTownAndCastleAndNamesTheBonusShare()
    {
        var text = Report(new[] { Row("v1", true, 0.25f, 400f, 500f), Row("v2", false, 0f, 1500f, 1500f) });

        StringAssert.Contains(text, "[VillageOutput] daily output at base item value: all=2,000 town_villages=1,500 castle_villages=500; castle bonus +100 (5.0 pct of all)");
    }

    [TestMethod]
    public void Report_OverBase_GivesTheMedianRatioOfEachGroup()
    {
        var text = Report(new[]
        {
            Row("v1", true, 0.25f, 100f, 125f), Row("v2", true, 0.25f, 100f, 140f), Row("v3", true, 0.25f, 100f, 130f),
            Row("v4", true, 0f, 100f, 100f, garrison: 0),
            Row("v5", false, 0f, 100f, 110f), Row("v6", false, 0f, 0f, 0f),
        });

        StringAssert.Contains(text, "[VillageOutput] output over base, median: town villages x1.10 (n=1), castle villages with the bonus x1.30 (n=3), castle villages without it x1.00 (n=1)");
    }

    [TestMethod]
    public void Report_ByCulture_SortsByOutputAndShowsBothExtras()
    {
        var text = Report(new[]
        {
            Row("v1", true, 0.25f, 100f, 140f, culture: "gondor"),
            Row("v2", false, 0f, 1000f, 1000f, culture: "mordor"),
        });

        var lines = text.Split('\n').Where(l => l.StartsWith("[VillageOutput] culture=", System.StringComparison.Ordinal)).ToList();
        Assert.AreEqual("[VillageOutput] culture=mordor villages=1 output=1,000 other_factors=+0 castle_bonus=+0", lines[0]);
        Assert.AreEqual("[VillageOutput] culture=gondor villages=1 output=140 other_factors=+15 castle_bonus=+25", lines[1]);
    }

    [TestMethod]
    public void Report_TradeTowns_ListsTheCastleBonusEachReceives()
    {
        var text = Report(new[]
        {
            Row("v1", true, 0.25f, 400f, 500f, trade: "town_X"), Row("v2", true, 0.25f, 40f, 50f, trade: "town_X"),
            Row("v3", true, 0.25f, 800f, 1000f, trade: "town_Y"), Row("v4", true, 0.25f, 100f, 125f, trade: "-"),
        });

        var lines = text.Split('\n').Where(l => l.StartsWith("[VillageOutput] trade town", System.StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[]
        {
            "[VillageOutput] trade town town_Y: castle bonus +200 a day from 1 village(s)",
            "[VillageOutput] trade town town_X: castle bonus +110 a day from 2 village(s)",
        }, lines);
    }

    [TestMethod]
    public void Report_Filter_PrintsOnlyTheMatchingVillages()
    {
        var rows = new[] { Row("v1", true, 0.25f, 100f, 125f, bound: "castle_Q"), Row("v2", false, 0f, 100f, 100f, trade: "town_Z") };

        var text = Report(rows, filter: "castle_Q");

        StringAssert.Contains(text, "[VillageOutput] village v1 (wheat_farm) bound=castle_Q castle=1 garrison=80 siege=0 trade=town_A owner=vlandia base=100 total=125 castle_factor=0.25");
        Assert.IsFalse(text.Contains("[VillageOutput] village v2"));
    }

    [TestMethod]
    public void Report_FilterThatMatchesNothing_SaysSo()
    {
        StringAssert.Contains(Report(new[] { Row("v1", false, 0f, 1f, 1f) }, filter: "nowhere"), "no village matches 'nowhere'");
    }

    // Lens 5 and Gemini F1: a castle village off for no named reason (an enabled feature with a factor of 0) still counts, so the counts sum.
    [TestMethod]
    public void Report_CastleVillageOffWithNoReason_CountsAsOther()
    {
        var text = Report(new[] { Row("v1", true, 0f, 100f, 100f), Row("v2", true, 0.25f, 100f, 125f) });

        StringAssert.Contains(text, "castle_villages=2 castle_bonus_on=1 off: garrison_under_50=0 besieged=0 disabled=0 other=1");
    }

    [TestMethod]
    public void Report_NegativeOtherFactors_PrintsOneSign()
    {
        var text = Report(new[] { Row("v1", false, 0f, 100f, 90f, culture: "gondor") });

        StringAssert.Contains(text, "[VillageOutput] culture=gondor villages=1 output=90 other_factors=-10 castle_bonus=+0");
    }

    [TestMethod]
    public void Report_NonFiniteValues_PrintNotAvailable()
    {
        var text = Report(new[] { Row("v1", true, 0.25f, float.NaN, float.NaN), Row("v2", false, 0f, 100f, float.PositiveInfinity) });

        StringAssert.Contains(text, "all=n/a");
        StringAssert.Contains(text, "(n/a pct of all)");
        StringAssert.Contains(text, "town villages n/a (n=0)");
        Assert.IsFalse(text.Contains("NaN") || text.Contains("Infinity"));
    }

    [DataTestMethod]
    [DataRow("V1")]
    [DataRow("Town_A")]
    public void Report_Filter_MatchesAVillageOrATradeTownInAnyCase(string filter)
    {
        StringAssert.Contains(Report(new[] { Row("v1", true, 0.25f, 100f, 125f) }, filter: filter), "[VillageOutput] village v1 ");
    }

    [TestMethod]
    public void Report_OverBaseOfAnEvenCount_IsTheMeanOfTheTwoMiddle()
    {
        var text = Report(new[] { Row("v1", false, 0f, 100f, 100f), Row("v2", false, 0f, 100f, 120f) });

        StringAssert.Contains(text, "town villages x1.10 (n=2)");
    }

    [TestMethod]
    public void Report_MoreThanTenTradeTowns_ShowsTenAndSaysHowMany()
    {
        var rows = Enumerable.Range(0, 12).Select(i => Row("v" + i, true, 0.25f, 100f + i, 125f + i, trade: "town_" + i)).ToArray();

        var text = Report(rows);

        Assert.AreEqual(10, text.Split('\n').Count(l => l.StartsWith("[VillageOutput] trade town ", System.StringComparison.Ordinal)));
        StringAssert.Contains(text, "[VillageOutput] trade towns: the top 10 of 12 shown");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Command_IsPrintVillageOutput_RoutesThroughTheCampaignGate_AndReadsTheModel()
    {
        GameAssemblies.EnsureLoaded();
        var type = typeof(VillageOutputReport).Assembly.GetType("TAOM.Features.FortProduction.Cheats.VillageOutputCheats")!;
        var method = type.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(m =>
            m.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()?.Name == "print_village_output");

        Assert.AreEqual(typeof(string), method.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(List<string>) }, method.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual("taom", method.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()!.GroupName);
        var source = Regex.Replace(RepoPaths.ReadSource("Main/Features/FortProduction/Cheats/VillageOutputCheats.cs", stripComments: true), @"\s+", " ");
        StringAssert.Contains(source, "TaomConsole.RunInCampaign(");
        StringAssert.Contains(source, "Campaign.Current.Models.VillageProductionCalculatorModel");
        StringAssert.Contains(source, "model.CalculateDailyProductionAmount(village, item)");
        StringAssert.Contains(source, "CastleFactor = fortProduction.CastleBonusFactor(fort)");
        StringAssert.Contains(source, "Enabled = config.Enabled && config.CastleVillageBonus > 0f");
    }

    [TestMethod]
    public void Report_NoVillages_SaysSo()
    {
        StringAssert.Contains(Report(new VillageOutputRow[0]), "no villages to read");
    }
}
