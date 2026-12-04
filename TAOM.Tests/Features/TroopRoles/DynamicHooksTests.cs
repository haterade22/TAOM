using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The damage hook with dynamic rules (#1652 slice 3): the inputs a rule reads come out of the blow's AttackInformation with no
// native call, the board gives the team values, and the hook counts the blows a rule changed. Tagged RequiresGame like the other hook tests: they
// build engine structs and characters. An Agent, a Team and a Formation cannot be built, so the team of an attack that carries no agent is
// the unknown team here, and the join of the board to the inputs is tested at its seam (InputsFor).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class DynamicHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    private static TroopRoleRuntime NewRuntime(TroopRolesConfig config, bool live = true)
    {
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.SetConditions(new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false));
        runtime.Live = live;
        return runtime;
    }

    /// <summary>"hurt" is a line troop with +50 melee might while under half his hit points; "tough" has 50 percent cut resist while under half; "still" has +50 melee might while standing still.</summary>
    private static TroopRolesConfig Config()
    {
        var config = OneTroop("hurt", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["tough"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);
        config.Troops["still"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Skirmisher);
        config.Troops["mighty"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(healthBelow: 0.5f) },
                new TraitSet { Might = new MightRow { MeleePercent = 50f } }, null),
        };
        config.FunctionConditionals[TroopRoleFunction.Shieldbearer] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(healthBelow: 0.5f) },
                new TraitSet { Resist = new ResistRow { CutPercent = 50f } }, null),
        };
        config.FunctionConditionals[TroopRoleFunction.Shock] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(still: true) },
                new TraitSet { Might = new MightRow { MeleePercent = 50f } }, null),
        };
        config.Functions[TroopRoleFunction.Bowman] = new TraitSet { Might = new MightRow { MeleePercent = 10f } };
        return config;
    }

    private static AttackInformation Attack(string attacker, string victim, float attackerHealth = 1f, float victimHealth = 1f, float attackerSpeed = 3f)
    {
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop(attacker);
        attack.VictimAgentCharacter = Troop(victim);
        attack.AttackerHitPointRate = attackerHealth;
        attack.VictimHitPointRate = victimHealth;
        attack.AttackerAgentMovementVelocity = new Vec2(0f, attackerSpeed);
        return attack;
    }

    [TestMethod]
    public void ScaleDamage_ADynamicMightRule_HoldsWhileTheAttackersHealthIsLow()
    {
        var runtime = NewRuntime(Config());
        TroopRoleHooks.Runtime = runtime;
        var collision = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);
        var hurt = Attack("hurt", "plain", attackerHealth: 0.3f);
        var healthy = Attack("hurt", "plain", attackerHealth: 0.9f);

        Assert.AreEqual(150f, TroopRoleHooks.ScaleDamage(in hurt, in collision, 100f), Delta);
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in healthy, in collision, 100f), Delta);
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().Dynamic, "only the blow the rule changed counts");
    }

    [TestMethod]
    public void ScaleDamage_ADynamicResistRule_HoldsWhileTheVictimsHealthIsLow()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config());
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var hurt = Attack("plain", "tough", victimHealth: 0.2f);
        var healthy = Attack("plain", "tough", victimHealth: 0.8f);

        Assert.AreEqual(50f, TroopRoleHooks.ScaleDamage(in hurt, in collision, 100f), Delta);
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in healthy, in collision, 100f), Delta);
    }

    [TestMethod]
    public void ScaleDamage_StillRule_ReadsTheAttackersSpeedFromTheBlow()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config());
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var standing = Attack("still", "plain", attackerSpeed: 0.1f);
        var running = Attack("still", "plain", attackerSpeed: 4f);

        Assert.AreEqual(150f, TroopRoleHooks.ScaleDamage(in standing, in collision, 100f), Delta);
        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in running, in collision, 100f), Delta);
    }

    [TestMethod]
    public void ScaleDamage_ANaNHealthRate_FailsTheRule()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config());
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var unread = Attack("hurt", "plain", attackerHealth: float.NaN);

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in unread, in collision, 100f), Delta);
    }

    [TestMethod]
    public void ScaleDamage_AMountAttacker_ReadsNoHealthOfTheRider()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config());
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var attack = Attack("hurt", "plain", attackerHealth: 0.1f);
        attack.AttackerAgentCharacter = null;
        attack.AttackerRiderAgentCharacter = Troop("hurt");
        attack.IsAttackerAgentMount = true;

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta,
            "AttackerHitPointRate is the horse's own health, not the rider's, so the rule is not asked of it");
    }

    [TestMethod]
    public void ScaleDamage_AProfileWithNoDynamicRule_IsUnchanged_AndCountsNoDynamicBlow()
    {
        var runtime = NewRuntime(Config());
        TroopRoleHooks.Runtime = runtime;
        var collision = CollisionDataFixture.With(isColliderAgent: true, collisionResult: CombatCollisionResult.StrikeAgent);
        var attack = Attack("mighty", "plain");

        Assert.AreEqual(110f, TroopRoleHooks.ScaleDamage(in attack, in collision, 100f), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Dynamic);
    }

    [TestMethod]
    public void ScaleDamage_ARuleThatFailsItsStaticKey_NeverReachesTheHook()
    {
        var config = Config();
        config.FunctionConditionals[TroopRoleFunction.Line][0].When.Light = LightCondition.Night;
        TroopRoleHooks.Runtime = NewRuntime(config);
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        var hurt = Attack("hurt", "plain", attackerHealth: 0.3f);

        Assert.AreEqual(100f, TroopRoleHooks.ScaleDamage(in hurt, in collision, 100f), Delta, "the mission is by day: the rule was dropped when the profile was built");
    }

    [TestMethod]
    public void InputsFor_JoinsTheBoardRowOfTheTeamToTheReadings()
    {
        var runtime = NewRuntime(Config());
        runtime.Board.Publish(2, 3.5f, 0.1f, 0.4f, winning: true);
        var formation = new FormationReading(true, true, 40);

        var inputs = TroopRoleHooks.InputsFor(runtime, 2, in formation, 0.2f, 0.7f);

        Assert.IsTrue(inputs.Team.Known);
        Assert.AreEqual(3.5f, inputs.Team.Ratio, Delta);
        Assert.IsTrue(inputs.Team.Winning);
        Assert.AreEqual(40, inputs.Formation.Count);
        Assert.AreEqual(0.2f, inputs.Speed, Delta);
        Assert.AreEqual(0.7f, inputs.HealthRate, Delta);
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(TeamBattleBoard.Capacity)]
    [DataRow(7)]
    public void InputsFor_ATeamTheBoardHasNotRead_IsTheUnknownTeam(int teamIndex)
    {
        var runtime = NewRuntime(Config());

        var inputs = TroopRoleHooks.InputsFor(runtime, teamIndex, default, 0f, 1f);

        Assert.IsFalse(inputs.Team.Known, "no agent, no team, an index out of range or a team not yet published all read the same: no rule holds");
    }

    [TestMethod]
    public void Nerve_CountsOnlyTheTrueAnswers()
    {
        var runtime = NewRuntime(Config());
        var holding = new TroopTraits { HoldsNerve = true };

        Assert.IsTrue(TroopRoleHooks.Nerve(runtime, holding, default));
        Assert.IsTrue(TroopRoleHooks.Nerve(runtime, holding, default));
        Assert.IsFalse(TroopRoleHooks.Nerve(runtime, TroopTraits.None, default));
        Assert.IsFalse(TroopRoleHooks.Nerve(runtime, new TroopTraits { Might = new MightTrait(1f, 1f) }, default));

        Assert.AreEqual(2, runtime.Telemetry.Snapshot().NerveHeld);
    }

    [TestMethod]
    public void Nerve_ADynamicRule_HoldsOnlyWhileOutnumbered_AndCountsThen()
    {
        var runtime = NewRuntime(Config());
        runtime.Board.Publish(1, 2.5f, 0f, 0f, winning: false);
        runtime.Board.Publish(2, 1.0f, 0f, 0f, winning: false);
        var traits = new TroopTraits { DynamicRules = new[] { new DynamicRule(new DynamicCondition(outnumberedFrom: 2f), null, null, true) } };

        Assert.IsTrue(TroopRoleHooks.Nerve(runtime, traits, TroopRoleHooks.InputsFor(runtime, 1, default, 0f, 1f)));
        Assert.IsFalse(TroopRoleHooks.Nerve(runtime, traits, TroopRoleHooks.InputsFor(runtime, 2, default, 0f, 1f)));
        Assert.IsFalse(TroopRoleHooks.Nerve(runtime, traits, TroopRoleHooks.InputsFor(runtime, -1, default, 0f, 1f)));

        Assert.AreEqual(1, runtime.Telemetry.Snapshot().NerveHeld);
    }

    [TestMethod]
    public void Nerve_AgentIsNull_AnswersFalse_WhateverTheGate()
    {
        TroopRoleHooks.Runtime = NewRuntime(Config());

        Assert.IsFalse(TroopRoleHooks.HoldsNerve(null));
    }

    [TestMethod]
    public void Nerve_RuntimeNullOrNotLive_AnswersFalse()
    {
        foreach (var runtime in new[] { null, NewRuntime(Config(), live: false) })
        {
            TroopRoleHooks.Runtime = runtime;

            Assert.IsFalse(TroopRoleHooks.HoldsNerve(null));
        }
    }
}
