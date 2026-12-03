using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.MapTour;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.MapTour;

[TestClass]
public class MapTourPlanParserTests
{
    private const string Good =
        "{\"measure_seconds\":8,\"settle_seconds\":4.5,\"heights\":[15,120],"
        + "\"stops\":[{\"name\":\"dale\",\"x\":970.5,\"y\":1153.6},{\"name\":\"empty\",\"x\":900,\"y\":1400}]}";

    private static MapTourPlan Parse(string json)
    {
        Assert.IsTrue(MapTourPlanParser.TryParse(json, out var plan, out var problem), problem);
        return plan!;
    }

    private static string Refusal(string json)
    {
        Assert.IsFalse(MapTourPlanParser.TryParse(json, out var plan, out var problem), "the plan was taken");
        Assert.IsNull(plan);
        return problem;
    }

    [TestMethod]
    public void TryParse_GoodPlan_KeepsEveryValueInOrder()
    {
        var plan = Parse(Good);

        Assert.AreEqual(8.0, plan.MeasureSeconds);
        Assert.AreEqual(4.5, plan.SettleSeconds);
        CollectionAssert.AreEqual(new[] { 15f, 120f }, plan.Heights.ToArray());
        CollectionAssert.AreEqual(new[] { "dale", "empty" }, plan.Stops.Select(s => s.Name).ToArray());
        Assert.AreEqual(970.5f, plan.Stops[0].X);
        Assert.AreEqual(1153.6f, plan.Stops[0].Y);
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("[1]")]
    [DataRow("{\"stops\":")]
    public void TryParse_NotAnObject_SaysSo(string json)
    {
        StringAssert.Contains(Refusal(json), "not a JSON object");
    }

    [DataTestMethod]
    [DataRow("\"measure_seconds\":8", "\"measure_seconds\":0.5", "measure_seconds")]
    [DataRow("\"measure_seconds\":8", "\"measure_seconds\":121", "measure_seconds")]
    [DataRow("\"measure_seconds\":8", "\"measure_seconds\":NaN", "measure_seconds")]
    [DataRow("\"measure_seconds\":8", "\"measure_seconds\":\"8\"", "measure_seconds")]
    [DataRow("\"measure_seconds\":8,", "", "measure_seconds")]
    [DataRow("\"settle_seconds\":4.5", "\"settle_seconds\":0.1", "settle_seconds")]
    [DataRow("\"settle_seconds\":4.5", "\"settle_seconds\":Infinity", "settle_seconds")]
    [DataRow("\"heights\":[15,120]", "\"heights\":[]", "heights")]
    [DataRow("\"heights\":[15,120]", "\"heights\":15", "heights")]
    [DataRow("\"heights\":[15,120]", "\"heights\":[15,2.4]", "heights")]
    [DataRow("\"heights\":[15,120]", "\"heights\":[15,NaN]", "heights")]
    [DataRow("\"heights\":[15,120]", "\"heights\":[15,15]", "heights")]
    [DataRow("\"heights\":[15,120]", "\"heights\":[15.01,15.02]", "one decimal")]
    [DataRow("\"name\":\"dale\"", "\"name\":\"\"", "name")]
    [DataRow("\"name\":\"dale\"", "\"name\":\"two words\"", "name")]
    [DataRow("\"name\":\"dale\"", "\"name\":7", "name")]
    [DataRow("\"name\":\"dale\"", "\"name\":\"dale\\n\"", "name")]
    [DataRow("\"name\":\"dale\"", "\"name\":\"empty\"", "empty")]
    [DataRow("\"x\":970.5", "\"x\":Infinity", "dale")]
    [DataRow("\"x\":970.5,", "", "dale")]
    [DataRow("\"y\":1153.6", "\"y\":null", "dale")]
    [DataRow("{\"name\":\"dale\",\"x\":970.5,\"y\":1153.6}", "3", "stops")]
    public void TryParse_BadValue_IsRefusedByName(string from, string to, string expected)
    {
        Assert.IsTrue(Good.Contains(from), "the row edits nothing");

        StringAssert.Contains(Refusal(Good.Replace(from, to)), expected);
    }

    [TestMethod]
    public void TryParse_NoStops_IsRefused()
    {
        StringAssert.Contains(Refusal("{\"measure_seconds\":8,\"settle_seconds\":4,\"heights\":[15],\"stops\":[]}"), "stops");
    }

    [DataTestMethod]
    [DataRow(62f, 0f, 1700f, 1550f, 646f, null)]
    [DataRow(62f, 0f, 1700f, 1399f, 646f, "empty")]
    [DataRow(901f, 0f, 1700f, 1550f, 646f, "empty")]
    [DataRow(62f, 0f, 960f, 1550f, 646f, "dale")]
    [DataRow(62f, 1154f, 1700f, 1550f, 646f, "dale")]
    [DataRow(62f, 0f, 1700f, 1550f, 119f, "120")]
    [DataRow(float.NaN, 0f, 1700f, 1550f, 646f, "dale")]
    [DataRow(62f, 0f, 1700f, 1550f, float.NaN, "15")]
    public void OutsideOf_NamesWhatTheMapCannotShow(float minX, float minY, float maxX, float maxY, float maxHeight, string? expected)
    {
        var problem = Parse(Good).OutsideOf(new MapTourLimits(minX, minY, maxX, maxY, maxHeight));

        if (expected == null)
            Assert.IsNull(problem);
        else
            StringAssert.Contains(problem, expected);
    }

    [TestMethod]
    public void Here_IsOnePlaceAtTwoHeights()
    {
        var plan = MapTourPlan.Here(10f, 20f);

        Assert.AreEqual(1, plan.Stops.Count);
        Assert.AreEqual(20f, plan.Stops[0].Y);
        Assert.AreEqual(2, plan.Heights.Count);
    }

    [TestMethod]
    public void EveryPlan_InTheRepo_IsTakenByTheGamesParser()
    {
        var plans = Directory.GetFiles(RepoPaths.RepoPath("tools", "map_tours"), "*.json");

        Assert.IsTrue(plans.Length >= 2, "icons.json and lods.json");
        foreach (var file in plans)
        {
            var plan = Parse(File.ReadAllText(file));
            Assert.IsTrue(plan.Stops.Any(s => s.Name.StartsWith("empty", System.StringComparison.Ordinal)), file + " has no empty place to read the noise from");
            Assert.IsTrue(plan.MeasureSeconds >= 8.0, file + ": a shorter window makes the processor clock's 15.6 ms steps count");
        }
    }

    [TestMethod]
    public void LodsPlan_VisitsEachPlaceFiveTimes()
    {
        var plan = Parse(File.ReadAllText(RepoPaths.RepoPath("tools", "map_tours", "lods.json")));

        CollectionAssert.AreEquivalent(new[] { "moria:5", "rivendell:5", "empty:5" },
            plan.Stops.GroupBy(s => s.Name.Split('_')[0]).Select(g => g.Key + ":" + g.Count()).ToArray());
    }

    [TestMethod]
    public void IconsPlan_HasTheNineRegionsAndTheEmptyPlace()
    {
        var plan = Parse(File.ReadAllText(RepoPaths.RepoPath("tools", "map_tours", "icons.json")));

        CollectionAssert.AreEquivalent(
            new[] { "dale", "dorwinion", "arthedain", "rhun", "dunland", "gondor", "mordor", "lindon", "harad", "empty" },
            plan.Stops.Select(s => s.Name).ToArray());
        Assert.AreEqual(2, plan.Heights.Count);
    }
}
