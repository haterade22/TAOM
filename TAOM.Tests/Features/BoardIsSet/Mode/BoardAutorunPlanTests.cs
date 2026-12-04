using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>Parsing unattended autorun configuration files and building match setups.</summary>
[TestClass]
public class BoardAutorunPlanTests
{
    [TestMethod]
    public void Resolve_NullOrWhitespacePath_ReturnsUnarmedWithoutReading()
    {
        var called = false;
        foreach (var path in new[] { null, "", "   " })
        {
            var plan = BoardAutorunPlan.Resolve(path, _ =>
            {
                called = true;
                return "";
            });

            Assert.IsFalse(plan.Armed);
            Assert.IsNull(plan.Problem);
        }

        Assert.IsFalse(called);
    }

    [TestMethod]
    public void Resolve_CompleteConfigFile_ParsesAllValuesCaseInsensitively()
    {
        const string content = "WEST = gondor \r\nEast=mordor\nScene = osgiliath\r\nSEED=42\nOUT=C:/runs/out\nPictures=25\nwall_limit_seconds=900.5\n";

        var plan = BoardAutorunPlan.Resolve("  arm.txt  ", path =>
        {
            Assert.AreEqual("arm.txt", path);
            return content;
        });

        Assert.IsTrue(plan.Armed);
        Assert.IsNull(plan.Problem);
        Assert.AreEqual("gondor", plan.West);
        Assert.AreEqual("mordor", plan.East);
        Assert.AreEqual("osgiliath", plan.Scene);
        Assert.AreEqual(42u, plan.Seed);
        Assert.AreEqual("C:/runs/out", plan.OutFolder);
        Assert.AreEqual(25, plan.Pictures);
        Assert.AreEqual(900.5, plan.WallLimitSeconds, 1e-6);
    }

    [TestMethod]
    public void Resolve_OnlyRequiredFields_UsesDefaultOptionalValues()
    {
        const string content = "west=rohan\neast=isengard\nout=C:/out\n";

        var plan = BoardAutorunPlan.Resolve("arm.txt", _ => content);

        Assert.IsTrue(plan.Armed);
        Assert.IsNull(plan.Problem);
        Assert.IsNull(plan.Scene);
        Assert.AreEqual(1u, plan.Seed);
        Assert.AreEqual(0, plan.Pictures);
        Assert.AreEqual(1500.0, plan.WallLimitSeconds, 1e-6);
    }

    [TestMethod]
    public void Resolve_MissingRequiredField_ReturnsUnarmedWithProblem()
    {
        var incomplete = new[]
        {
            "east=mordor\nout=C:/out",
            "west=gondor\nout=C:/out",
            "west=gondor\neast=mordor",
        };

        foreach (var content in incomplete)
        {
            var plan = BoardAutorunPlan.Resolve("arm.txt", _ => content);

            Assert.IsFalse(plan.Armed);
            Assert.IsFalse(string.IsNullOrWhiteSpace(plan.Problem));
        }
    }

    [TestMethod]
    public void Resolve_ReaderThrows_NeverThrowsAndReturnsUnarmedWithProblem()
    {
        var plan = BoardAutorunPlan.Resolve("missing.txt", _ => throw new FileNotFoundException("no file"));

        Assert.IsFalse(plan.Armed);
        Assert.IsNotNull(plan.Problem);
        StringAssert.Contains(plan.Problem, nameof(FileNotFoundException));
    }

    [TestMethod]
    public void Resolve_InvalidOrExcessiveNumbers_CapsPicturesAndUsesFallbacks()
    {
        const string content = "west=gondor\neast=mordor\nout=C:/out\nseed=-5\npictures=999\nwall_limit_seconds=not_a_number\n";

        var plan = BoardAutorunPlan.Resolve("arm.txt", _ => content);

        Assert.IsTrue(plan.Armed);
        Assert.AreEqual(1u, plan.Seed);
        Assert.AreEqual(400, plan.Pictures);
        Assert.AreEqual(1500.0, plan.WallLimitSeconds, 1e-6);
    }

    [TestMethod]
    public void Setup_WithAndWithoutExplicitScene_BuildsBothAiCaptainSetup()
    {
        var withScene = BoardAutorunPlan.Resolve("arm.txt", _ => "west=gondor\neast=mordor\nout=C:/out\nscene=pelennor\nseed=17\n");
        var withoutScene = BoardAutorunPlan.Resolve("arm.txt", _ => "west=gondor\neast=mordor\nout=C:/out\nseed=17\n");

        var explicitSetup = withScene.Setup("fallback_scene");
        var fallbackSetup = withoutScene.Setup("fallback_scene");

        Assert.AreEqual("pelennor", explicitSetup.Scene);
        Assert.AreEqual("fallback_scene", fallbackSetup.Scene);
        Assert.AreEqual("gondor", explicitSetup.WestCulture);
        Assert.AreEqual("mordor", explicitSetup.EastCulture);
        Assert.AreEqual(BoardAiLevel.Captain, explicitSetup.Level);
        Assert.AreEqual(17u, explicitSetup.Seed);
        Assert.IsTrue(explicitSetup.WestAi);
        Assert.IsTrue(fallbackSetup.WestAi);
    }

    [TestMethod]
    public void Steps_LooksWithAndWithoutTheMatch_CountEveryStartFromTheMenu()
    {
        BoardAutorunPlan Plan(string more) => BoardAutorunPlan.Resolve("arm.txt", _ => "west=gondor\neast=mordor\nout=C:/out\n" + more);

        Assert.AreEqual(1, Plan("").Steps);
        Assert.AreEqual(2, Plan("looks=pelennor,fords\n").Steps);
        Assert.AreEqual(3, Plan("looks=pelennor,fords\nthen_match=1\n").Steps);
        Assert.IsTrue(Plan("then_match=1\n").ThenMatch);
    }

    [TestMethod]
    public void Setup_LooksThenTheMatch_GivesTheWestToNobodyInALookAndToTheHandInTheMatch()
    {
        var plan = BoardAutorunPlan.Resolve("arm.txt", _ => "west=gondor\neast=mordor\nout=C:/out\nscene=pelennor\nlooks=harondor,mordor2\nthen_match=1\nby_hand=1\n");

        var looks = new[] { plan.Setup("fallback", 0), plan.Setup("fallback", 1) };
        var match = plan.Setup("fallback", 2);

        CollectionAssert.AreEqual(new[] { "harondor True False", "mordor2 True False" }, looks.Select(s => $"{s.Scene} {s.Look} {s.WestAi}").ToArray());
        Assert.AreEqual("pelennor False False", $"{match.Scene} {match.Look} {match.WestAi}");
        Assert.IsTrue(BoardAutorunPlan.Resolve("arm.txt", _ => "west=gondor\neast=mordor\nout=C:/out\nlooks=harondor\nthen_match=1\n").Setup("fallback", 1).WestAi, "without the hand the AI plays the West");
    }
}
