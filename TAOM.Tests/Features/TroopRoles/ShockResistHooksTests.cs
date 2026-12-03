using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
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
    public void Restore() => TroopRoleHooks.Runtime = _previous;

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
        Assert.AreEqual(1f, TroopRoleHooks.FearFactor(null));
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
}
