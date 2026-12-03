using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The roles_slow probe (#1690) writes agents and a static flag, and the engine reads both. The arithmetic is SlowTrialRulesTests', the run against the stand-in is CommandTrialSlowStepsTests'; these pin the engine calls the stand-in cannot see.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SlowTrialWiringTests
{
    private const string HostPath = "Client/Features/TroopRoles/Trial/CommandTrialHost.Slow.cs";
    private const string ScriptPath = "Client/Features/TroopRoles/Trial/CommandTrialScript.RolesSlow.cs";

    private static string Body(string code, string signature)
    {
        var start = code.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "no " + signature);
        var next = Regex.Match(code.Substring(start + signature.Length), @"\n    (?:public|private|internal) ");
        return Regex.Replace(next.Success ? code.Substring(start, signature.Length + next.Index) : code.Substring(start), @"\s+", " ");
    }

    [TestMethod]
    public void TheWrite_MultipliesMountSpeedOnce_PushesItWithoutRebuildingTheStats_AndNeverWritesAMountTwice()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);
        var write = Body(host, "public int SlowWrite(");

        StringAssert.Contains(write, "properties.MountSpeed *= SlowTrialRules.Factor(percent);");
        StringAssert.Contains(write, "mount.UpdateCustomDrivenProperties();");
        StringAssert.Contains(write, "!_slowWritten.Add(mount)");
        StringAssert.Contains(write, "_slowSpeedHeld[mount] = properties.MountSpeed;", "what a later reading compares with");
        Assert.AreEqual(1, Regex.Matches(host, @"MountSpeed\s*\*?=(?!=)").Count, "one write of the property in the host");
        Assert.AreEqual(1, Regex.Matches(host, @"\.UpdateCustomDrivenProperties\(").Count);
    }

    [TestMethod]
    public void TheRefreshTiming_IsTheOnlyCallOfUpdateAgentProperties_AndStopwatchesEachMountOnce()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);
        var refresh = Body(host, "public IReadOnlyList<double> SlowRefreshTimes(");

        Assert.AreEqual(1, Regex.Matches(host, @"\.UpdateAgentProperties\(").Count);
        StringAssert.Contains(refresh, "mount.UpdateAgentProperties();");
        StringAssert.Contains(refresh, "Stopwatch.GetTimestamp()");
        StringAssert.Contains(refresh, "foreach (var (_, mount) in _slowPairs)");
    }

    [TestMethod]
    public void TheLimiter_IsTheEnginesStaticFlag()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "public void SlowLimiter(bool on) => HumanAIComponent.FormationSpeedAdjustmentEnabled = on;");
        Assert.AreEqual(1, Regex.Matches(host, @"FormationSpeedAdjustmentEnabled\s*=").Count);
    }

    [TestMethod]
    public void TheHostsReaders_KeyOnTheAgentObject_NeverItsIndexAsAKey()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "Dictionary<Agent, Vec3> _slowStart");
        StringAssert.Contains(host, "HashSet<Agent> _slowWritten");
        StringAssert.Contains(host, "IsLive(rider)");
        StringAssert.Contains(host, "agent.IsHuman && !agent.IsMainAgent && IsLive(agent)", "the hero stands still and is no measured rider");
        StringAssert.Contains(host, "mount.RiderAgent != rider");
    }

    [TestMethod]
    public void TheScript_PutsTheLimiterBackInAFinallyBlock_AndTurnsItOffOnlyInsideTheTry()
    {
        var script = RepoPaths.ReadSource(ScriptPath, stripComments: true);

        var tryAt = Regex.Match(script, @"\btry\b").Index;
        var finallyAt = Regex.Match(script, @"\bfinally\b").Index;
        var off = script.IndexOf("_host.SlowLimiter(false)", System.StringComparison.Ordinal);
        Assert.IsTrue(tryAt >= 0 && finallyAt > tryAt && off > tryAt && off < finallyAt, "the flag goes off inside the try");
        Assert.AreEqual(1, Regex.Matches(script, @"SlowLimiter\(false\)").Count);
        StringAssert.Contains(script.Substring(finallyAt), "if (limiterOff)");
        StringAssert.Contains(script.Substring(finallyAt), "_host.SlowLimiter(true);");
        var setBeforeOff = script.IndexOf("limiterOff = true;", System.StringComparison.Ordinal);
        Assert.IsTrue(setBeforeOff >= 0 && setBeforeOff < off, "the bookkeeping is set before the flag is, so a throw in between still restores it");
    }

    [TestMethod]
    public void TheScript_CallsEveryWriteRightAfterTheInMissionTickMarker()
    {
        var script = RepoPaths.ReadSource(ScriptPath, stripComments: true);
        var offenders = new System.Collections.Generic.List<string>();
        foreach (Match step in Regex.Matches(script, @"IEnumerable<Verdict> (\w+)\([^)]*\)\s*\{"))
        {
            var body = script.Substring(step.Index);
            var next = Regex.Match(body.Substring(step.Length), @"\n    (?:private|internal|public) ");
            body = next.Success ? body.Substring(0, step.Length + next.Index) : body;
            foreach (Match call in Regex.Matches(body, @"_host\.(SlowWrite|SlowRefreshTimes|HoldAll|ChargeAll)\("))
            {
                var yields = Regex.Matches(body.Substring(0, call.Index), @"yield return (?!Verdict\.(?:Failed|Passed)\()([^;]*);");
                if (yields.Count == 0 || yields[yields.Count - 1].Groups[1].Value.Trim() != "Verdict.InMissionTick")
                    offenders.Add(step.Groups[1].Value + ": " + call.Groups[1].Value);
            }
        }

        Assert.AreEqual(0, offenders.Count, string.Join(", ", offenders));
        Assert.IsTrue(Regex.Matches(script, @"_host\.(SlowWrite|SlowRefreshTimes|HoldAll|ChargeAll)\(").Count >= 5, "the scan saw the calls");
    }
}
