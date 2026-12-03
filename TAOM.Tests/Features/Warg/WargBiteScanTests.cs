using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.Warg;
using TAOM.Features.Warg.BehaviorTreeElements;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.Warg;

/// <summary>
/// The reach that the two bite decorators scan for (#1717). A scan that asks only about enemies the bite can reach must never turn away one
/// that <c>AgentAdapter.IsAttackLikelyToHit</c> would accept, so the reach is that method's own rule with a margin, and a pin
/// keeps the two together.
/// </summary>
[TestClass]
public class WargBiteScanTests
{
    private static float Reach(float squared) => (float)System.Math.Sqrt(squared);

    [TestMethod]
    public void ReachSquared_StandingWarg_IsTheBiteRangeAndTheMargin()
    {
        Assert.AreEqual(1.01f * 1.01f, WargBiteScan.ReachSquared(0f), 1e-5f);
    }

    [TestMethod]
    public void ReachSquared_ForwardSpeed_AddsToTheReach()
    {
        Assert.AreEqual(4.01f, Reach(WargBiteScan.ReachSquared(3f)), 1e-4f);
    }

    [DataTestMethod]
    [DataRow(-0.001f)]
    [DataRow(-5f)]
    [DataRow(float.NegativeInfinity)]
    public void ReachSquared_SpeedBelowZero_AddsNothing(float speed)
    {
        Assert.AreEqual(WargBiteScan.ReachSquared(0f), WargBiteScan.ReachSquared(speed));
    }

    [DataTestMethod]
    [DataRow(8.98f, 9.99f)]
    [DataRow(8.99f, 10f)]
    [DataRow(9f, 10f)]
    [DataRow(25f, 10f)]
    [DataRow(float.PositiveInfinity, 10f)]
    public void ReachSquared_ReachPastTheScanRange_IsTheScanRange(float speed, float expectedReach)
    {
        Assert.AreEqual(expectedReach, Reach(WargBiteScan.ReachSquared(speed)), 1e-3f);
    }

    [TestMethod]
    public void ReachSquared_SpeedThatIsNoNumber_KeepsTheWholeScanRange()
    {
        // A NaN fails every comparison, so the reach test is a positive requirement and a NaN reaches the fallback: the old 10 m.
        Assert.AreEqual(WargBiteScan.ScanRange * WargBiteScan.ScanRange, WargBiteScan.ReachSquared(float.NaN));
    }

    [TestMethod]
    public void ReachSquared_FollowsTheBiteRangeOfTheConfig()
    {
        float original = WargConfig.WargAttackRange;
        try
        {
            WargConfig.WargAttackRange = 2f;
            Assert.AreEqual(2.01f, Reach(WargBiteScan.ReachSquared(0f)), 1e-4f);
        }
        finally
        {
            WargConfig.WargAttackRange = original;
        }
    }

    // The scan turns away every enemy past the reach before it asks IsAttackLikelyToHit, which is right only while that method's first
    // test is this very distance against this very reach. A change there must come here too.
    [TestMethod]
    public void IsAttackLikelyToHit_FirstTest_StillIsTheDistanceAgainstRangePlusForwardSpeed()
    {
        string source = File.ReadAllText(RepoPaths.RepoPath("Main", "Adapters", "AgentAdapter.cs"));
        string method = source.Substring(source.IndexOf("public bool IsAttackLikelyToHit(", System.StringComparison.Ordinal));
        string head = method.Substring(0, method.IndexOf("var halfConeAngleRadians", System.StringComparison.Ordinal));

        StringAssert.Matches(head, new Regex(@"distanceToTarget\s*=\s*\(_agent\.Position\s*-\s*attackerAgent\.Position\)\.Length;"));
        StringAssert.Matches(head, new Regex(@"distanceForAttack\s*=\s*attackDistance\s*\+\s*Math\.Max\(attackerAgent\.MovementVelocity\.Y,\s*0\);"));
        StringAssert.Matches(head, new Regex(@"if\s*\(distanceToTarget\s*>\s*distanceForAttack\)\s*return false;"));
    }
}
