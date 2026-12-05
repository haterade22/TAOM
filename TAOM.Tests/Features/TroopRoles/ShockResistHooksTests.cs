using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The resistance hooks of #1652 slice 4: what the two agent stat models, the two damage models and the dread pulse ask of the roles. Each
// public hook takes an Agent, which a test cannot build, and hands the agent's character to the internal one; these test the internal
// ones. They build characters, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class ShockResistHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore()
    {
        TroopRoleHooks.Runtime = _previous;
        CareerTroopHooks.VictimFearFactor = null;
    }

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    private static TroopRoleRuntime NewRuntime(bool live = true)
    {
        var config = OneTroop("steady", TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet
        {
            Resist = new ResistRow { KnockdownPercent = 100f, KnockbackPercent = 50f, DismountPercent = 25f, StaggerPercent = 50f, FearPercent = 40f },
        };
        config.Functions[TroopRoleFunction.Line] = Ward(0.1f);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        return runtime;
    }

    [TestMethod]
    public void Hooks_RuntimeNullOrNotLive_ReturnTheInputUnchanged()
    {
        foreach (var runtime in new[] { null, NewRuntime(live: false) })
        {
            TroopRoleHooks.Runtime = runtime;
            var steady = Troop("steady");

            Assert.AreEqual(0.5f, TroopRoleHooks.KnockDownOf(steady, 0.5f));
            Assert.AreEqual(0.5f, TroopRoleHooks.KnockBackOf(steady, 0.5f));
            Assert.AreEqual(0.5f, TroopRoleHooks.DismountOf(steady, 0.5f));
            Assert.AreEqual(10f, TroopRoleHooks.StaggerOf(steady, 10f));
            Assert.AreEqual(1f, TroopRoleHooks.FearFactor(steady));
        }
    }

    [TestMethod]
    public void Hooks_ATroopWithTheResistances_AnswersEachByItsOwnPercent()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var steady = Troop("steady");

        Assert.AreEqual(1.0f, TroopRoleHooks.KnockDownOf(steady, 0.5f), Delta);
        Assert.AreEqual(0.75f, TroopRoleHooks.KnockBackOf(steady, 0.5f), Delta);
        Assert.AreEqual(0.5f, TroopRoleHooks.DismountOf(steady, 0.4f), Delta);
        Assert.AreEqual(15f, TroopRoleHooks.StaggerOf(steady, 10f), Delta);
        Assert.AreEqual(0.6f, TroopRoleHooks.FearFactor(steady), Delta);
    }

    [TestMethod]
    public void Hooks_CountEachChange_KnockKindsTogether_StaggerAndFearEachOwnCount()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var steady = Troop("steady");

        TroopRoleHooks.KnockDownOf(steady, 0.5f);
        TroopRoleHooks.KnockBackOf(steady, 0.5f);
        TroopRoleHooks.DismountOf(steady, 0.5f);
        TroopRoleHooks.KnockDownOf(steady, 0.5f);
        TroopRoleHooks.StaggerOf(steady, 10f);
        TroopRoleHooks.FearFactor(steady);
        TroopRoleHooks.FearFactor(steady);
        TroopRoleHooks.FearFactor(steady);

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(4, s.KnockResisted);
        Assert.AreEqual(1, s.StaggerResisted);
        Assert.AreEqual(3, s.FearResisted);
    }

    [TestMethod]
    public void Hooks_ATroopWithNoResistance_AnswersUnchanged_AndCountsNothing()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var plain = Troop("plain");

        Assert.AreEqual(0.5f, TroopRoleHooks.KnockDownOf(plain, 0.5f));
        Assert.AreEqual(0.5f, TroopRoleHooks.KnockBackOf(plain, 0.5f));
        Assert.AreEqual(0.5f, TroopRoleHooks.DismountOf(plain, 0.5f));
        Assert.AreEqual(10f, TroopRoleHooks.StaggerOf(plain, 10f));
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor(plain));
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor(Troop("nobody")));

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(0, s.KnockResisted + s.StaggerResisted + s.FearResisted);
    }

    [TestMethod]
    public void Hooks_ACharacterThatIsNotThere_AMount_AnswersUnchanged()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        Assert.AreEqual(0.5f, TroopRoleHooks.KnockDownOf(null, 0.5f));
        Assert.AreEqual(10f, TroopRoleHooks.StaggerOf(null, 10f));
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor((BasicCharacterObject?)null));
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor((Agent?)null));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().KnockResisted);
    }

    [TestMethod]
    public void Hooks_TheEnginesAnswerForANonHuman_FloatMaxValue_StaysAsItIs_AndIsNotCounted()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var steady = Troop("steady");

        Assert.AreEqual(float.MaxValue, TroopRoleHooks.KnockDownOf(steady, float.MaxValue));
        Assert.AreEqual(float.MaxValue, TroopRoleHooks.KnockBackOf(steady, float.MaxValue));
        Assert.AreEqual(float.MaxValue, TroopRoleHooks.DismountOf(steady, float.MaxValue));
        Assert.AreEqual(float.MaxValue, TroopRoleHooks.StaggerOf(steady, float.MaxValue));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().KnockResisted + runtime.Telemetry.Snapshot().StaggerResisted);
    }

    [TestMethod]
    public void Hooks_AValueThatIsNotANumber_StaysNotANumber_AndIsNotCounted()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var steady = Troop("steady");

        Assert.IsTrue(float.IsNaN(TroopRoleHooks.KnockDownOf(steady, float.NaN)));
        Assert.IsTrue(float.IsNaN(TroopRoleHooks.StaggerOf(steady, float.NaN)));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().KnockResisted + runtime.Telemetry.Snapshot().StaggerResisted);
    }

    [TestMethod]
    public void FearFactor_ATroopWithNoFearResist_IsOne_AndTheFactorOfOneIsNotCounted()
    {
        var config = OneTroop("brave", TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { Resist = new ResistRow { KnockdownPercent = 20f } };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = true;
        TroopRoleHooks.Runtime = runtime;

        Assert.AreEqual(1f, TroopRoleHooks.FearFactor(Troop("brave")));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().FearResisted);
    }

    private static Agent BareMan(BasicCharacterObject character, int index)
    {
        var agent = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
        Set(agent, "_character", character);
        Set(agent, "<Index>k__BackingField", index);
        return agent;
    }

    private static void Set(Agent agent, string name, object value)
    {
        var field = typeof(Agent).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "Agent." + name);
        var setter = new DynamicMethod("Set" + name, null, new[] { typeof(Agent), typeof(object) }, typeof(ShockResistHooksTests).Module, skipVisibility: true);
        var il = setter.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Unbox_Any, field!.FieldType);
        il.Emit(OpCodes.Stfld, field);
        il.Emit(OpCodes.Ret);
        ((Action<Agent, object>)setter.CreateDelegate(typeof(Action<Agent, object>)))(agent, value);
    }

    private sealed class OpenWorld : IRoleEffectWorld<Agent>
    {
        public bool CanAffect(Agent agent) => true;
        public bool AreEnemies(Agent attacker, Agent victim) => true;
        public bool IsPlayer(Agent agent) => false;
        public bool CanUnsteady(Agent agent) => true;
        public float HealthOf(Agent agent) => 100f;
        public void SetHealth(Agent agent, float health) { }
        public float WoundShareOf(Agent agent) => 1f;
        public float PoisonPercentOf(Agent agent) => 0f;
        public float MoraleOf(Agent agent) => 50f;
        public float MoraleLossOf(Agent agent, float fear) => fear;
        public void LowerMorale(Agent agent, float by) { }
        public bool BehindShieldWall(Agent man, bool shieldStoppedIt) => false;
        public bool CanSlow(Agent mount) => true;
        public bool CanRebuild(Agent mount) => true;
        public void RebuildSpeed(Agent mount) { }
        public void CountUse(Agent attacker, EffectMark mark) { }
        public void EffectStarted(Agent attacker, EffectMark mark) { }
    }

    [TestMethod]
    public void FearFactor_Agent_MultipliesRoleFactorByUnsteady_AndPassesThroughScaleFearDrain()
    {
        var config = OneTroop("fearless", TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Troops["coward"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["steady"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { Resist = new ResistRow { FearPercent = 100f } };
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Resist = new ResistRow { FearPercent = -50f } };
        config.Functions[TroopRoleFunction.Spear] = new TraitSet { Resist = new ResistRow { FearPercent = 40f } };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = true;
        runtime.EffectsLive = true;
        TroopRoleHooks.Runtime = runtime;
        CareerTroopHooks.VictimFearFactor = TroopRoleHooks.FearFactor;

        var fearless = BareMan(Troop("fearless"), 1);
        var coward = BareMan(Troop("coward"), 2);
        var steady = BareMan(Troop("steady"), 3);
        var rider = BareMan(Troop("steady"), 4);

        Assert.AreEqual(0.25f, TroopRoleHooks.FearFactor(fearless), Delta, "fear resistance 100 is capped at 75 and gives 0.25");
        Assert.AreEqual(1.5f, TroopRoleHooks.FearFactor(coward), Delta, "fear resistance -50 gives 1.5");
        Assert.AreEqual(2.5f, CareerTroopHooks.ScaleFearDrain(null, fearless, 10f), Delta);
        Assert.AreEqual(15f, CareerTroopHooks.ScaleFearDrain(null, coward, 10f), Delta);

        var world = new OpenWorld();
        runtime.Effects.Post(rider, fearless, 1, null, null, null, null, null, -1, EffectHitKind.Melee, new UnsteadyTrait(0.25f, 5f, 25f, 10f, 6f));
        runtime.Effects.Post(rider, coward, 2, null, null, null, null, null, -1, EffectHitKind.Melee, new UnsteadyTrait(0.25f, 5f, 50f, 10f, 6f));
        runtime.Effects.Post(rider, steady, 3, null, null, null, null, null, -1, EffectHitKind.Melee, new UnsteadyTrait(0.25f, 5f, 25f, 10f, 6f));
        runtime.Effects.Frame(1f, world);

        Assert.AreEqual(0.3125f, TroopRoleHooks.FearFactor(fearless), Delta, "0.25 times 1.25 is 0.3125");
        Assert.AreEqual(2.25f, TroopRoleHooks.FearFactor(coward), Delta, "1.5 times 1.5 is 2.25, inside the 0 to 4 seam");
        Assert.AreEqual(0.75f, TroopRoleHooks.FearFactor(steady), Delta, "0.6 times 1.25 is 0.75");
        Assert.AreEqual(22.5f, CareerTroopHooks.ScaleFearDrain(null, coward, 10f), Delta);
        Assert.AreEqual(7.5f, CareerTroopHooks.ScaleFearDrain(null, steady, 10f), Delta);

        runtime.EffectsLive = false;
        Assert.AreEqual(0.6f, TroopRoleHooks.FearFactor(steady), Delta, "effects off: role factor alone");

        runtime.Live = false;
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor(steady), Delta, "roles off: one");
        Assert.AreEqual(10f, CareerTroopHooks.ScaleFearDrain(null, steady, 10f), Delta);

        TroopRoleHooks.Runtime = null;
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor(steady), Delta);
    }
}
