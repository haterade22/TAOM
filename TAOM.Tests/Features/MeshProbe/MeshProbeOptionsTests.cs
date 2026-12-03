using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Core.Logging;
using TAOM.Features.MeshProbe;

namespace TAOM.Tests.Features.MeshProbe;

/// <summary>The two name lists of the mesh_probe step in the trial's arm file (#1676): the keys <c>mesh_probe</c> and <c>mesh_probe_absent</c>.</summary>
[TestClass]
public class MeshProbeOptionsTests
{
    private const string ArmPath = @"E:\Temp\command-trial-runs\20261201-100000\arm.txt";

    private IModLogger _logger = null!;

    [TestInitialize]
    public void Setup() => _logger = Substitute.For<IModLogger>();

    private CommandTrialOptions? Parse(params string[] lines) => CommandTrialOptions.Parse(ArmPath, _ => true, _ => lines, _logger);

    [TestMethod]
    public void Parse_BothKeys_GiveTheNamesOfEachList()
    {
        var options = Parse("out=E:/x", "steps=enter,mesh_probe", "mesh_probe = a_mesh,b_mesh ", "MESH_PROBE_ABSENT=gone_mesh");

        CollectionAssert.AreEqual(new[] { "a_mesh", "b_mesh" }, options!.MeshProbe!.Present.ToArray());
        CollectionAssert.AreEqual(new[] { "gone_mesh" }, options.MeshProbe.Absent.ToArray());
        Assert.IsNull(options.MeshProbeProblem);
        _logger.DidNotReceiveWithAnyArgs().LogWarning(default!);
    }

    [TestMethod]
    public void Parse_NoAbsentKey_IsAnEmptyAbsentList()
    {
        var options = Parse("out=E:/x", "mesh_probe=a_mesh");

        Assert.AreEqual(0, options!.MeshProbe!.Absent.Count);
    }

    [TestMethod]
    public void Parse_NoProbeKey_IsNoNames_AndNoWarning()
    {
        var options = Parse("out=E:/x", "steps=enter,fly");

        Assert.IsNull(options!.MeshProbe);
        Assert.AreEqual(MeshProbeTrialRules.NoNames, options.MeshProbeProblem);
        _logger.DidNotReceiveWithAnyArgs().LogWarning(default!);
    }

    [TestMethod]
    public void Parse_AnEmptyProbeKey_IsNoNames_StillArms_AndWarns()
    {
        var options = Parse("out=E:/x", "mesh_probe=");

        Assert.IsNotNull(options, "the run still arms: the step fails with its own line");
        Assert.IsNull(options!.MeshProbe);
        Assert.AreEqual(MeshProbeTrialRules.NoNames, options.MeshProbeProblem);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(MeshProbeTrialRules.NoNames)));
    }

    [TestMethod]
    public void Parse_ANameInBothLists_IsNoNames_AndTheProblemSaysSo()
    {
        var options = Parse("out=E:/x", "mesh_probe=a_mesh,b_mesh", "mesh_probe_absent=b_mesh");

        Assert.IsNull(options!.MeshProbe);
        Assert.AreEqual(MeshProbeTrialRules.NameInBothLists, options.MeshProbeProblem);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(MeshProbeTrialRules.NameInBothLists)));
    }

    [TestMethod]
    public void Parse_ABadNameInTheAbsentList_IsTheBadNameProblem()
    {
        var options = Parse("out=E:/x", "mesh_probe=a_mesh", "mesh_probe_absent=a b");

        Assert.IsNull(options!.MeshProbe);
        Assert.AreEqual(MeshProbeTrialRules.BadName, options.MeshProbeProblem);
    }

    [TestMethod]
    public void Parse_BothLevelKeys_GiveTheAsk()
    {
        var options = Parse("out=E:/x", "mesh_probe=a_mesh", "mesh_probe_levels = 6", "MESH_PROBE_MIN_LEVELS=3");

        Assert.AreEqual(new MeshProbeLevelAsk(6, 3), options!.MeshProbeLevels);
        Assert.IsNotNull(options.MeshProbe);
        Assert.IsNull(options.MeshProbeProblem);
        _logger.DidNotReceiveWithAnyArgs().LogWarning(default!);
    }

    [TestMethod]
    public void Parse_NoLevelKey_IsTheInactiveAsk()
    {
        var options = Parse("out=E:/x", "mesh_probe=a_mesh");

        Assert.IsFalse(options!.MeshProbeLevels.Active);
    }

    [TestMethod]
    public void Parse_ALevelValueOutOfRange_IsBadLevels_TheNamesAreNotArmed_AndItWarns()
    {
        foreach (var bad in new[] { "mesh_probe_levels=9", "mesh_probe_levels=x", "mesh_probe_min_levels=9", "mesh_probe_levels=-1" })
        {
            Setup();

            var options = Parse("out=E:/x", "mesh_probe=a_mesh", bad);

            Assert.IsNull(options!.MeshProbe, bad);
            Assert.AreEqual(MeshProbeTrialRules.BadLevels, options.MeshProbeProblem, bad);
            Assert.IsFalse(options.MeshProbeLevels.Active, bad);
            _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(MeshProbeTrialRules.BadLevels)));
        }
    }

    [TestMethod]
    public void Parse_TheAllowDefaultKey_GivesTheNames_AndABadNameIsBadName()
    {
        var options = Parse("out=E:/x", "mesh_probe=a_mesh,b_mesh", "mesh_probe_allow_default = b_mesh ");

        CollectionAssert.AreEqual(new[] { "b_mesh" }, options!.MeshProbe!.AllowDefault!.ToArray());
        Assert.AreEqual(0, Parse("out=E:/x", "mesh_probe=a_mesh")!.MeshProbe!.AllowDefault!.Count);
        var bad = Parse("out=E:/x", "mesh_probe=a_mesh", "mesh_probe_allow_default=a b");
        Assert.IsNull(bad!.MeshProbe);
        Assert.AreEqual(MeshProbeTrialRules.BadName, bad.MeshProbeProblem);
    }

    [TestMethod]
    public void Parse_BadNamesAndBadLevels_ReportTheNamesFirst()
    {
        var options = Parse("out=E:/x", "mesh_probe=a b", "mesh_probe_levels=9");

        Assert.AreEqual(MeshProbeTrialRules.BadName, options!.MeshProbeProblem);
    }
}
