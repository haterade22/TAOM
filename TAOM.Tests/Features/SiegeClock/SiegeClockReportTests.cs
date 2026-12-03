using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Library;
using TAOM.Features.SiegeClock.Cheats;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
public class SiegeClockReportTests
{
    private static SiegeClockRow Town(int market = 120, bool isTown = true, int store = 800) => new()
    {
        Name = "East Osgiliath",
        Owner = "Hurin",
        IsTown = isTown,
        SiegeDays = 12.34f,
        FoodStore = store,
        FoodLimit = 1500,
        FoodChange = -41.26f,
        MarketFood = market,
        DaysStarving = 0f,
        ClockHours = 0f,
        StrengthRatio = 1.2f,
        BesiegerFoodDays = 9,
        Cohesion = 55.55f,
    };

    [TestMethod]
    public void Line_HoldsEveryFieldInInvariantFormat()
    {
        var line = SiegeClockReport.Line(Town());

        Assert.AreEqual("East Osgiliath (Hurin) town: day 12.3, store 800/1500, change -41.3/day, market food 120, "
            + "starving 0.0 days, clock 0 h, strength 1.20, besieger food 9 days, cohesion 55.6", line);
    }

    [TestMethod]
    public void Line_NoArmyNoDefenderNoFood_ReadsNotAvailable()
    {
        var row = Town(isTown: false);
        row.Cohesion = float.NaN;
        row.StrengthRatio = float.NaN;
        row.BesiegerFoodDays = -1;

        var line = SiegeClockReport.Line(row);

        StringAssert.Contains(line, "castle");
        StringAssert.Contains(line, "strength n/a");
        StringAssert.Contains(line, "besieger food n/a");
        StringAssert.Contains(line, "cohesion n/a");
    }

    [TestMethod]
    public void Ratio_NoDefenderStrength_IsNaN()
    {
        Assert.IsTrue(float.IsNaN(SiegeClockReport.Ratio(100f, 0f)));
        Assert.AreEqual(2f, SiegeClockReport.Ratio(100f, 50f), 0.0001f);
    }

    [TestMethod]
    public void Median_OddEvenAndEmpty()
    {
        Assert.AreEqual(5f, SiegeClockReport.Median(new[] { 9, 1, 5 }), 0.0001f);
        Assert.AreEqual(6f, SiegeClockReport.Median(new[] { 10, 2, 4, 8 }), 0.0001f);
        Assert.IsTrue(float.IsNaN(SiegeClockReport.Median(new int[0])));
    }

    [TestMethod]
    public void Summary_TakesTheMedianOverTownsWithAnEmptyStoreOnly()
    {
        var rows = new List<SiegeClockRow> { Town(100, store: 0), Town(300, store: 0), Town(9000), Town(7000, isTown: false, store: 0) };

        var summary = SiegeClockReport.Summary(rows);

        Assert.AreEqual("Sieges: 4 (3 towns, 1 castles). Median market food of the 2 towns with an empty store: 200.", summary);
    }

    [TestMethod]
    public void Summary_NoSieges_SaysSo_AndCastlesOnlyHaveNoMedian()
    {
        Assert.AreEqual("No fort is under siege.", SiegeClockReport.Summary(new List<SiegeClockRow>()));
        StringAssert.Contains(SiegeClockReport.Summary(new List<SiegeClockRow> { Town(isTown: false, store: 0) }), "0 towns with an empty store: n/a");
    }

    [TestMethod]
    public void Report_OneLinePerSiegePlusTheSummary()
    {
        var text = SiegeClockReport.Report(new List<SiegeClockRow> { Town(), Town() });

        Assert.AreEqual(3, text.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Command_IsPrintSiegeClock_RoutesThroughTheCampaignGate_AndHasTheEngineShape()
    {
        GameAssemblies.EnsureLoaded();
        var type = typeof(SiegeClockReport).Assembly.GetType("TAOM.Features.SiegeClock.Cheats.SiegeClockCheats")!;
        var method = type.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(m =>
            m.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()?.Name == "print_siege_clock");

        Assert.AreEqual(typeof(string), method.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(List<string>) }, method.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual("taom", method.GetCustomAttribute<CommandLineFunctionality.CommandLineArgumentFunction>()!.GroupName);
        var source = Regex.Replace(RepoPaths.ReadSource("Main/Features/SiegeClock/Cheats/SiegeClockCheats.cs", stripComments: true), @"\s+", " ");
        StringAssert.Contains(source, "TaomConsole.RunInCampaign(");
    }
}
