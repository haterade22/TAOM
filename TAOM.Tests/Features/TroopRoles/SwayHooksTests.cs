using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The hooks of morale sway (#1652 slices 5 and 6): what the two TAOM morale models ask of the roles on a death, and what the damage hook asks for a
// rage. The public hooks take an Agent, which a test cannot build, and hand its character, its team index and its killer's character to an internal
// twin; these test the twin. They build characters, so they are tagged RequiresGame (tests.md "Test categories"). With the gate shut, or with
// no sway row for the soldier's culture, every hook answers its input unchanged and counts nothing.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class SwayHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string culture) =>
        new BasicCharacterObject { StringId = "t_" + culture, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = culture } };

    private static TroopRoleRuntime NewRuntime(bool live = true)
    {
        var config = new TroopRolesConfig();
        config.Sways["fearful"] = new SwayTrait(casualtyLoss: 0.5f, killGain: 2f, numbers: 1f, winning: 0f, leaderLoss: 10f, rageSeconds: 0f, rageMeleePercent: 0f);
        config.Sways["raging"] = new SwayTrait(1f, 1f, 0f, 0f, 0f, rageSeconds: 60f, rageMeleePercent: 25f);
        config.Sways["steady"] = new SwayTrait(1f, 1f, 0f, 1f, 0f, 0f, 0f);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        return runtime;
    }

    private static (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) Engine(float loss = 4f, float gain = 3f) => (loss, gain);

    [TestMethod]
    public void Incapacitated_RuntimeNullOrNotLive_ReturnsTheEngineTuple()
    {
        foreach (var runtime in new[] { null, NewRuntime(live: false) })
        {
            TroopRoleHooks.Runtime = runtime;

            var result = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, Troop("fearful"));

            Assert.AreEqual((4f, 3f), result);
        }
    }

    [TestMethod]
    public void Incapacitated_TheGateShut_CountsNothing_EvenForACultureWithARow()
    {
        var runtime = NewRuntime(live: false);
        TroopRoleHooks.Runtime = runtime;

        TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, Troop("fearful"));

        Assert.AreEqual(0, runtime.Telemetry.Snapshot().SwayDeaths);
    }

    [TestMethod]
    public void Loss_ScaledByDyingCultureAndNumbers_FromTheBoardRowOfTheDyingTeam()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        runtime.Board.Publish(1, 0.25f, 0f, 0f, winning: false);

        var result = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, Troop("plain"));

        Assert.AreEqual(1f, result.affectedSideMaxMoraleLoss, Delta, "4 x 0.5 x 0.5: four to one outnumbering");
        Assert.AreEqual(3f, result.affectorSideMaxMoraleGain, Delta, "a killer of a culture with no row gains what the engine says");
    }

    [TestMethod]
    public void Loss_ADyingTeamTheBoardHasNotRead_OrNoTeam_HasANumbersFactorOfOne()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        Assert.AreEqual(2f, TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 5, Troop("plain")).affectedSideMaxMoraleLoss, Delta, "unread");
        Assert.AreEqual(2f, TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), -1, Troop("plain")).affectedSideMaxMoraleLoss, Delta, "no team");
        runtime.Board.Publish(2, float.NaN, 0f, 0f, winning: false);
        Assert.AreEqual(2f, TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 2, Troop("plain")).affectedSideMaxMoraleLoss, Delta, "a row with no ratio");
    }

    [TestMethod]
    public void Loss_TheBoardIsReadForTheDyingSidesTeam_NotTheKillers()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        runtime.Board.Publish(1, 4f, 0f, 0f, winning: false);
        runtime.Board.Publish(2, 0.25f, 0f, 0f, winning: false);

        var dyingOutnumbered = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, Troop("plain"));
        var dyingOutnumbering = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 2, Troop("plain"));

        Assert.AreEqual(4f, dyingOutnumbered.affectedSideMaxMoraleLoss, Delta, "ratio 4: twice the factor");
        Assert.AreEqual(1f, dyingOutnumbering.affectedSideMaxMoraleLoss, Delta);
    }

    [TestMethod]
    public void Gain_ScaledByKillerCulture()
    {
        TroopRoleHooks.Runtime = NewRuntime();

        var result = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("plain"), 1, Troop("fearful"));

        Assert.AreEqual(6f, result.affectorSideMaxMoraleGain, Delta);
        Assert.AreEqual(4f, result.affectedSideMaxMoraleLoss, Delta, "a dying soldier of a culture with no row loses what the engine says");
    }

    [TestMethod]
    public void Gain_NullOrMountKiller_Unchanged()
    {
        TroopRoleHooks.Runtime = NewRuntime();

        var noKiller = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("plain"), 1, null);
        var killerWithNoRow = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("plain"), 1, Troop("plain"));

        Assert.AreEqual(3f, noKiller.affectorSideMaxMoraleGain);
        Assert.AreEqual(3f, killerWithNoRow.affectorSideMaxMoraleGain);
    }

    [TestMethod]
    public void Loss_ADyingSoldierWithNoCharacter_IsTheEnginesNumber_AndTheKillersGainStillScales()
    {
        TroopRoleHooks.Runtime = NewRuntime();

        var result = TroopRoleHooks.IncapacitatedOf(Engine(), null, -1, Troop("fearful"));

        Assert.AreEqual(4f, result.affectedSideMaxMoraleLoss);
        Assert.AreEqual(6f, result.affectorSideMaxMoraleGain, Delta);
    }

    [TestMethod]
    public void Incapacitated_BothCulturesWithARow_EachScalesItsOwnSide()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        var result = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, Troop("fearful"));

        Assert.AreEqual(2f, result.affectedSideMaxMoraleLoss, Delta);
        Assert.AreEqual(6f, result.affectorSideMaxMoraleGain, Delta);
    }

    [TestMethod]
    public void Incapacitated_ACultureWhoseRowChangesNothingHere_ReturnsTheEngineTuple_AndCountsNothing()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        var steady = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("steady"), 1, Troop("steady"));
        var raging = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("raging"), 1, Troop("raging"));
        var plain = TroopRoleHooks.IncapacitatedOf(Engine(), Troop("plain"), 1, Troop("plain"));

        Assert.AreEqual((4f, 3f), steady);
        Assert.AreEqual((4f, 3f), raging);
        Assert.AreEqual((4f, 3f), plain);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().SwayDeaths);
    }

    [TestMethod]
    public void Incapacitated_CountsEachCallThatChangedAnything_Once()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, Troop("fearful"));
        TroopRoleHooks.IncapacitatedOf(Engine(), Troop("plain"), 1, Troop("fearful"));
        TroopRoleHooks.IncapacitatedOf(Engine(), Troop("fearful"), 1, null);
        TroopRoleHooks.IncapacitatedOf(Engine(), Troop("plain"), 1, Troop("plain"));

        Assert.AreEqual(3, runtime.Telemetry.Snapshot().SwayDeaths);
    }

    [TestMethod]
    public void Incapacitated_AnEngineLossOfZero_IsLeftAlone_AndNotCounted()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;

        var result = TroopRoleHooks.IncapacitatedOf(Engine(loss: 0f, gain: 0f), Troop("fearful"), 1, Troop("fearful"));

        Assert.AreEqual((0f, 0f), result);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().SwayDeaths, "nothing changed, so nothing is counted");
    }

    // The rage.

    private static SwayTrait Raging(TroopRoleRuntime runtime) => runtime.ProfileOf(Troop("raging")).Sway!;

    [TestMethod]
    public void Rage_ATeamWhoseLeaderStands_IsNothing()
    {
        var runtime = NewRuntime();
        runtime.Board.SetNow(100f);

        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
    }

    [TestMethod]
    public void Rage_SetsUntil_AndExpires()
    {
        var runtime = NewRuntime();
        runtime.Board.RecordFall(1, 100f);

        runtime.Board.SetNow(100f);
        Assert.AreEqual(25f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
        runtime.Board.SetNow(159f);
        Assert.AreEqual(25f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
        runtime.Board.SetNow(160f);
        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
    }

    [TestMethod]
    public void Rage_IsPerTeam_TheOtherSidesSoldiersDoNotRage()
    {
        var runtime = NewRuntime();
        runtime.Board.RecordFall(1, 100f);
        runtime.Board.SetNow(110f);

        Assert.AreEqual(25f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 2));
        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), -1), "no team");
    }

    [TestMethod]
    public void Rage_OnlyForProfilesWhoseCultureRages()
    {
        var runtime = NewRuntime();
        runtime.Board.RecordFall(1, 100f);
        runtime.Board.SetNow(110f);

        Assert.IsNull(runtime.ProfileOf(Troop("plain")).Sway, "no row");
        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, runtime.ProfileOf(Troop("fearful")).Sway!, 1), "a row with no rage");
        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, runtime.ProfileOf(Troop("steady")).Sway!, 1));
        Assert.IsTrue(runtime.ProfileOf(Troop("raging")).Sway!.HasRage, "the flag the damage hook tests");
        Assert.IsFalse(runtime.ProfileOf(Troop("fearful")).Sway!.HasRage);
    }

    [TestMethod]
    public void Rage_BeforeTheFirstFrame_TheClockIsNotANumber_AndIsNothing()
    {
        var runtime = NewRuntime();
        runtime.Board.RecordFall(1, 100f);

        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
    }

    [TestMethod]
    public void Rage_AfterTheMissionClears_IsNothing()
    {
        var runtime = NewRuntime();
        runtime.Board.RecordFall(1, 100f);
        runtime.Board.SetNow(110f);

        runtime.Board.Clear();

        Assert.AreEqual(0f, TroopRoleHooks.RagePercentOf(runtime, Raging(runtime), 1));
    }
}
