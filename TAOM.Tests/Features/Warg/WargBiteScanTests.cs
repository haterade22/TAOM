using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.Warg;
using TAOM.Features.Warg.BehaviorTreeElements;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.Warg;

/// <summary>
/// The reach that the two bite decorators scan for (#1717). A scan that asks only about enemies the bite can reach must never turn away one
/// that <c>AgentAdapter.IsAttackLikelyToHit</c> would accept, so both share <see cref="AgentAdapter.AttackReach"/>, and a pin
/// keeps the two together.
/// </summary>
[TestClass]
public class WargBiteScanTests
{
    private static float Reach(float squared) => (float)System.Math.Sqrt(squared);

    [DataTestMethod]
    [DataRow(1f, 0f, 1f)]
    [DataRow(1f, 3f, 4f)]
    [DataRow(2.5f, 1.5f, 4f)]
    [DataRow(1f, -0.001f, 1f)]
    [DataRow(1f, -5f, 1f)]
    [DataRow(1f, float.NegativeInfinity, 1f)]
    public void AttackReach_IsAttackDistancePlusNonNegativeForwardSpeed(float attackDistance, float forwardSpeed, float expected)
    {
        Assert.AreEqual(expected, AgentAdapter.AttackReach(attackDistance, forwardSpeed), 1e-5f);
    }

    [TestMethod]
    public void AttackReach_SpeedThatIsNoNumber_ReturnsNaN()
    {
        Assert.IsTrue(float.IsNaN(AgentAdapter.AttackReach(1f, float.NaN)));
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(3f)]
    [DataRow(-4f)]
    public void ReachSquared_MatchesAttackReachBelowAtAndAboveTheReach(float forwardSpeed)
    {
        float reach = AgentAdapter.AttackReach(WargConfig.WargAttackRange, forwardSpeed);
        float reachSquared = WargBiteScan.ReachSquared(forwardSpeed);
        float below = reach - 0.01f;
        float above = reach + 0.02f;

        Assert.IsTrue(below * below <= reachSquared, "below reach must pass");
        Assert.IsTrue(reach * reach <= reachSquared, "at reach must pass");
        Assert.IsFalse(above * above <= reachSquared, "above reach plus margin must fail");
    }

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

    // Both AgentAdapter.IsAttackLikelyToHit and WargBiteScan.ReachSquared call AgentAdapter.AttackReach so the reach rule lives in one place.
    [TestMethod]
    public void IsAttackLikelyToHit_AndReachSquared_BothCallAttackReach()
    {
        string adapterSource = File.ReadAllText(RepoPaths.RepoPath("Main", "Adapters", "AgentAdapter.cs"));
        string hitMethod = adapterSource.Substring(adapterSource.IndexOf("public bool IsAttackLikelyToHit(", System.StringComparison.Ordinal));
        string hitHead = hitMethod.Substring(0, hitMethod.IndexOf("var halfConeAngleRadians", System.StringComparison.Ordinal));

        string scanSource = File.ReadAllText(RepoPaths.RepoPath("Main", "Features", "Warg", "BehaviorTreeElements", "WargBiteScan.cs"));
        string reachMethod = scanSource.Substring(scanSource.IndexOf("internal static float ReachSquared(", System.StringComparison.Ordinal));
        string reachBody = reachMethod.Substring(0, reachMethod.IndexOf('}'));

        StringAssert.Matches(hitHead, new Regex(@"\bAttackReach\s*\("));
        StringAssert.Matches(reachBody, new Regex(@"\bAgentAdapter\.AttackReach\s*\("));
    }
}
