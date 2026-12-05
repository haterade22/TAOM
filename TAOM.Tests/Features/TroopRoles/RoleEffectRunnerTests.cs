using System;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// RoleEffectRunner.Tick (#1690) as far as a test without a mission reaches: there is no Mission.Current, so the runner's own victim test refuses every agent before it
// makes an engine call. The rules are RoleEffectStoreTests'; the source pins are RoleEffectWiringTests'.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class RoleEffectRunnerTests
{
    private static readonly StackTrait Sunder = new StackTrait(5f, 25f, 8f);

    private sealed class World : IRoleEffectWorld<Agent>
    {
        public bool CanAffect(Agent agent) => true;

        public bool AreEnemies(Agent attacker, Agent victim) => true;

        public bool IsPlayer(Agent agent) => false;

        public bool CanUnsteady(Agent agent) => true;

        public float HealthOf(Agent agent) => 100f;

        public void SetHealth(Agent agent, float health)
        {
        }

        public float WoundShareOf(Agent agent) => 1f;

        public float PoisonPercentOf(Agent agent) => 0f;

        public float MoraleOf(Agent agent) => 50f;

        public float MoraleLossOf(Agent agent, float fear) => fear;

        public void LowerMorale(Agent agent, float by)
        {
        }

        public bool BehindShieldWall(Agent man, bool shieldStoppedIt) => false;

        public bool CanSlow(Agent mount) => true;

        public bool CanRebuild(Agent mount) => true;

        public void RebuildSpeed(Agent mount)
        {
        }

        public void CountUse(Agent attacker, EffectMark mark)
        {
        }

        public void EffectStarted(Agent attacker, EffectMark mark)
        {
        }
    }

    private static Agent Bare() => (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));

    private static TroopRoleRuntime Armed()
    {
        var config = OneTroop("shock", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = new TraitSet { Sunder = new StackRow { Step = 5f, Cap = 25f, Seconds = 8f } };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.GoLive();
        return runtime;
    }

    [TestMethod]
    public void Tick_WithTheEffectsOff_LeavesTheWaitingHitsAlone()
    {
        var runtime = Armed();
        runtime.Effects.Post(Bare(), Bare(), 5, null, Sunder);
        runtime.EffectsLive = false;

        new RoleEffectRunner(runtime).Tick(1f);

        Assert.IsTrue(runtime.Effects.HasWork);
    }

    [TestMethod]
    public void Tick_WithNothingToDo_StillMovesTheClock_SoADentRunsOut()
    {
        var runtime = Armed();
        var victim = Bare();
        runtime.Effects.Post(Bare(), victim, 5, null, Sunder);
        runtime.Effects.Frame(1f, new World());
        Assert.AreEqual(5f, runtime.Effects.SunderOf(5, victim));
        Assert.IsFalse(runtime.Effects.HasWork, "a dent needs no tick");
        var runner = new RoleEffectRunner(runtime);

        runner.Tick(8.9f);
        Assert.AreEqual(5f, runtime.Effects.SunderOf(5, victim));
        runner.Tick(9f);

        Assert.AreEqual(0f, runtime.Effects.SunderOf(5, victim));
        Assert.AreEqual(0d, runtime.Telemetry.Snapshot().EffectTotalMs, "a frame with no work is not timed");
    }

    [TestMethod]
    public void Tick_AWaitingHitOnAnAgentOfNoMission_IsTakenAndRefused()
    {
        var runtime = Armed();
        var victim = Bare();
        runtime.Effects.Post(Bare(), victim, 5, null, Sunder);

        new RoleEffectRunner(runtime).Tick(1f);

        Assert.IsTrue(runtime.EffectsLive, "a refusal is no failure");
        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.AreEqual(0f, runtime.Effects.SunderOf(5, victim));
        Assert.IsTrue(runtime.Telemetry.Snapshot().EffectTotalMs > 0d, "a frame with a hit is timed");
    }

    [TestMethod]
    public void Tick_AThrow_StandsTheEffectsDown_AfterOneLine()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/RoleEffectRunner.cs", stripComments: true);
        var handler = source.Substring(source.IndexOf("catch (Exception ex)"));

        var flag = handler.IndexOf("_runtime.EffectsLive = false;");
        var store = handler.IndexOf("store.StandDown();");
        var line = handler.IndexOf("_runtime.Logger.LogError(");
        Assert.IsTrue(flag >= 0 && store > flag && line > store, "the flag first: the hit callback reads it on another thread");
    }

    [DataTestMethod]
    [DataRow(true, true, false, true, WallState.Mounted, DisplayName = "a rider, whatever else holds")]
    [DataRow(false, false, false, true, WallState.Open, DisplayName = "his company stands in another order")]
    [DataRow(false, true, true, true, WallState.Detached, DisplayName = "in the wall's order but sent away")]
    [DataRow(false, true, false, false, WallState.NoShield, DisplayName = "in the wall with no shield in hand")]
    [DataRow(false, true, false, true, WallState.Walled, DisplayName = "on foot, in the wall, with a shield")]
    public void WallStateOf_TheFirstConditionThatFails_NamesIt(bool mounted, bool inWall, bool detached, bool wields, WallState expected)
    {
        Assert.AreEqual(expected, RoleEffectRunner.WallStateOf(new object(), shieldStoppedIt: false, _ => mounted, _ => inWall, _ => detached, _ => wields));
        Assert.AreEqual(expected == WallState.Walled, RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: false, _ => mounted, _ => inWall, _ => detached, _ => wields));
    }

    [TestMethod]
    public void WallRead_ByTheEffectWorld_CountsEachManLetThroughByWhy_AndNoneShutOut()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/RoleEffectRunner.cs", stripComments: true);

        StringAssert.Contains(source, "var state = WallStateOf(man, shieldStoppedIt, HasMount, InShieldWall, IsDetached, WieldsShield);");
        StringAssert.Contains(source, "_runtime.Telemetry.CountWallMiss(state);");
        StringAssert.Contains(source, "return state == WallState.Walled;");
        var telemetry = new TroopRoleTelemetry();
        foreach (WallState state in Enum.GetValues(typeof(WallState)))
            for (var i = 0; i <= (int)state; i++)
                telemetry.CountWallMiss(state);
        var s = telemetry.Snapshot();
        Assert.AreEqual((3L, 4L, 5L, 2L), (s.WallOpen, s.WallDetached, s.WallNoShield, s.WallMounted), "each miss its own count (its place plus one); the shut-out missile is the store's walled count");
    }

    private static readonly Func<object, bool> No = _ => false;
    private static readonly Func<object, bool> Yes = _ => true;

    [TestMethod]
    public void WallStateOf_AndItsCount_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var telemetry = new TroopRoleTelemetry();
        var man = new object();
        telemetry.CountWallMiss(RoleEffectRunner.WallStateOf(man, false, No, No, No, No));
        telemetry.CountWallMiss(RoleEffectRunner.WallStateOf(man, true, No, Yes, No, No));

        const int batch = 200;
        var allocated = long.MaxValue;
        for (var run = 0; run < 5 && allocated != 0; run++)
        {
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < batch; i++)
            {
                telemetry.CountWallMiss(RoleEffectRunner.WallStateOf(man, false, No, No, No, No));
                telemetry.CountWallMiss(RoleEffectRunner.WallStateOf(man, true, No, Yes, No, No));
            }
            allocated = System.Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 200 open and 200 walled reads");
        Assert.IsTrue(telemetry.Snapshot().WallOpen > batch, "the open read was counted");
    }

    [TestMethod]
    public void BehindShieldWall_AllFourConditionsHold_ReturnsTrue_AndStoppedShieldSkipsWieldCheck()
    {
        var wieldAsks = 0;
        bool Wields(object _)
        {
            wieldAsks++;
            return true;
        }

        Assert.IsTrue(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: true, _ => false, _ => true, _ => false, Wields));
        Assert.AreEqual(0, wieldAsks, "when a shield stopped the missile, WieldsShield is not called");
        Assert.IsTrue(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: false, _ => false, _ => true, _ => false, Wields));
        Assert.AreEqual(1, wieldAsks);
    }

    [TestMethod]
    public void BehindShieldWall_MountedMan_ReturnsFalse_AndSkipsLaterChecks()
    {
        var laterAsks = 0;
        bool Later(object _)
        {
            laterAsks++;
            return true;
        }

        Assert.IsFalse(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: true, _ => true, Later, _ => false, Later));
        Assert.AreEqual(0, laterAsks, "cheap facts first: a rider never asks formation or shield");
    }

    [TestMethod]
    public void BehindShieldWall_FormationNotInShieldWall_ReturnsFalse_AndSkipsLaterChecks()
    {
        var laterAsks = 0;
        bool Later(object _)
        {
            laterAsks++;
            return false;
        }

        Assert.IsFalse(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: true, _ => false, _ => false, Later, Later));
        Assert.AreEqual(0, laterAsks);
    }

    [TestMethod]
    public void BehindShieldWall_DetachedFromFormation_ReturnsFalse_AndSkipsShieldCheck()
    {
        var wieldAsks = 0;
        bool Wields(object _)
        {
            wieldAsks++;
            return true;
        }

        Assert.IsFalse(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: false, _ => false, _ => true, _ => true, Wields));
        Assert.IsFalse(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: true, _ => false, _ => true, _ => true, Wields));
        Assert.AreEqual(0, wieldAsks);
    }

    [TestMethod]
    public void BehindShieldWall_NotStoppedByShieldAndNoShieldInHand_ReturnsFalse()
    {
        Assert.IsFalse(RoleEffectRunner.BehindShieldWall(new object(), shieldStoppedIt: false, _ => false, _ => true, _ => false, _ => false));
    }
}
