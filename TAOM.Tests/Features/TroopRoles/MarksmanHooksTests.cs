using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The stat hook of the marksman trait (#1649): what the two agent stat models ask of the roles after the engine has written a soldier's reload speed and
// missile spread. The public hook takes an Agent, which a test cannot build; it hands the character and the driven properties to the internal one, which
// these test. They build characters and driven properties, so the class is tagged RequiresGame (tests.md "Test categories"); the wiring pins read source text.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class MarksmanHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    // What a base model leaves on an archer, each value its own, so a swapped property shows.
    private static AgentDrivenProperties Base() => new AgentDrivenProperties
    {
        ReloadSpeed = 1f,
        WeaponInaccuracy = 0.01f,
        AiShooterError = 0.008f,
        AiRangerVerticalErrorMultiplier = 0.05f,
        AiRangerHorizontalErrorMultiplier = 0.02f,
        WeaponMaxMovementAccuracyPenalty = 0.15f,
        WeaponMaxUnsteadyAccuracyPenalty = 0.12f,
    };

    private static TroopRoleRuntime NewRuntime(bool live = true)
    {
        var config = OneTroop("archer", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Bowman] = new TraitSet { Marksman = new MarksmanRow { ReloadPercent = 10f, AccuracyPercent = 20f } };
        config.Functions[TroopRoleFunction.Line] = Ward(0.1f);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        return runtime;
    }

    private static void AssertUnchanged(AgentDrivenProperties p)
    {
        Assert.AreEqual(1f, p.ReloadSpeed);
        Assert.AreEqual(0.01f, p.WeaponInaccuracy);
        Assert.AreEqual(0.008f, p.AiShooterError);
        Assert.AreEqual(0.05f, p.AiRangerVerticalErrorMultiplier);
        Assert.AreEqual(0.02f, p.AiRangerHorizontalErrorMultiplier);
        Assert.AreEqual(0.15f, p.WeaponMaxMovementAccuracyPenalty);
        Assert.AreEqual(0.12f, p.WeaponMaxUnsteadyAccuracyPenalty);
    }

    [TestMethod]
    public void AMarksmanWithABowInHand_ReloadsFaster_AndEveryErrorAndPenaltyIsSmaller_AndThePassIsCounted()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var p = Base();

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("archer"), p, rangedInHand: true));

        Assert.AreEqual(1.1f, p.ReloadSpeed, Delta);
        Assert.AreEqual(0.008f, p.WeaponInaccuracy, Delta);
        Assert.AreEqual(0.0064f, p.AiShooterError, Delta);
        Assert.AreEqual(0.04f, p.AiRangerVerticalErrorMultiplier, Delta);
        Assert.AreEqual(0.016f, p.AiRangerHorizontalErrorMultiplier, Delta);
        Assert.AreEqual(0.12f, p.WeaponMaxMovementAccuracyPenalty, Delta);
        Assert.AreEqual(0.096f, p.WeaponMaxUnsteadyAccuracyPenalty, Delta);
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().MarksmanPasses);
    }

    [TestMethod]
    public void WithAMeleeWeaponInHand_TheTwoMovementPenaltiesAreLeftAlone_BecauseTheEngineDidNotRewriteThem()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var p = Base();

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("archer"), p, rangedInHand: false));

        Assert.AreEqual(1.1f, p.ReloadSpeed, Delta);
        Assert.AreEqual(0.15f, p.WeaponMaxMovementAccuracyPenalty, "a second multiply on a value the engine left would compound");
        Assert.AreEqual(0.12f, p.WeaponMaxUnsteadyAccuracyPenalty);
    }

    [TestMethod]
    public void ATroopWithoutTheTrait_KeepsTheEnginesValues_AndNothingIsCounted()
    {
        var runtime = NewRuntime();
        TroopRoleHooks.Runtime = runtime;
        var p = Base();

        Assert.IsFalse(TroopRoleHooks.MarksmanOf(Troop("plain"), p, rangedInHand: true));
        Assert.IsFalse(TroopRoleHooks.MarksmanOf(Troop("a_stranger"), p, rangedInHand: true));
        Assert.IsFalse(TroopRoleHooks.MarksmanOf(null, p, rangedInHand: true));

        AssertUnchanged(p);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().MarksmanPasses);
    }

    [TestMethod]
    public void WithNoRuntime_OrAGateThatIsShut_TheHookChangesNothing()
    {
        foreach (var runtime in new[] { null, NewRuntime(live: false) })
        {
            TroopRoleHooks.Runtime = runtime;
            var p = Base();

            Assert.IsFalse(TroopRoleHooks.MarksmanOf(Troop("archer"), p, rangedInHand: true));

            AssertUnchanged(p);
            Assert.AreEqual(0, runtime?.Telemetry.Snapshot().MarksmanPasses ?? 0);
        }
    }
}

/// <summary>Where the stat hook is called: once in each TAOM agent stat model, after the engine's own values are final and before the race ability's pass and stamina's, for a human only.</summary>
[TestClass]
public class MarksmanWiringTests
{
    [DataTestMethod]
    [DataRow("Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs")]
    [DataRow("Main/Features/CultureDoctrine/Models/TaomCustomBattleAgentStatCalculateModel.cs")]
    public void EachStatModel_AsksTheRoleOnce_AfterTheWeaponChoice_AndBeforeTheRaceAbilityAndStamina(string path)
    {
        var code = RepoPaths.ReadSource(path, stripComments: true);

        var race = code.IndexOf("RaceAbilityHooks.ApplyStats(agent, agentDrivenProperties);", System.StringComparison.Ordinal);
        var role = code.IndexOf("TroopRoleHooks.ApplyStats(agent, agentDrivenProperties);", System.StringComparison.Ordinal);
        var stamina = code.IndexOf("StaminaHooks.ApplyStats(agent, agentDrivenProperties);", System.StringComparison.Ordinal);
        var weapon = code.IndexOf("WeaponChoiceHooks.ApplyStats(agent, agentDrivenProperties);", System.StringComparison.Ordinal);
        Assert.IsTrue(weapon > 0 && role > weapon && race > role && stamina > race, path + ": weapon " + weapon + ", role " + role + ", race " + race + ", stamina " + stamina);
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(code, @"TroopRoleHooks\.ApplyStats\(").Count);
    }

    [TestMethod]
    public void ThePublicHook_SkipsAMount_AndReadsTheWeaponInTheMainHandTheWayTheEngineDoes()
    {
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        StringAssert.Contains(hook, "if (agent == null || !agent.IsHuman)");
        StringAssert.Contains(hook, "Scale(runtime!, marksman, properties, RangedInHand(agent));");
        StringAssert.Contains(hook, "var index = agent.GetPrimaryWieldedItemIndex();");
        StringAssert.Contains(hook, "var usage = index != EquipmentIndex.None ? agent.Equipment[index].CurrentUsageItem : null;");
        StringAssert.Contains(hook, "return usage != null && usage.IsRangedWeapon;");
    }

    [TestMethod]
    public void WhenTheGateOpens_TheMissionAsksOneStatUpdateOfEachMarksmanAlreadyOnTheField_AfterTheGateIsLive()
    {
        var logic = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs", stripComments: true);
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        var live = logic.IndexOf("_runtime.Live = true;", System.StringComparison.Ordinal);
        var refresh = logic.IndexOf("TroopRoleHooks.RefreshMarksmen(Mission.AllAgents);", System.StringComparison.Ordinal);
        Assert.IsTrue(live > 0 && refresh > live, "the hook answers only while the gate is live, so the update is asked after it opens");
        StringAssert.Contains(hook, "if (runtime == null || !runtime.Live)");
        StringAssert.Contains(hook, "if (agent != null && agent.IsHuman && agent.IsActive() && runtime.ProfileOf(agent.Character).Traits.Marksman != null)");
        StringAssert.Contains(hook, "agent.UpdateAgentProperties();");
    }

    [TestMethod]
    public void TheShippedRows_GiveTheThreeFunctionsThatHadNothingATraitOfTheirOwn()
    {
        var text = System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json"));
        var json = Newtonsoft.Json.Linq.JObject.Parse(text);
        var functions = (Newtonsoft.Json.Linq.JObject)json["functions"]!;

        Assert.AreEqual(0.05, (double)functions["bowman"]!["armorPiercing"]!["share"]!, 1e-9);
        Assert.IsTrue((double)functions["bowman"]!["armorPiercing"]!["share"]! < (double)functions["crossbowman"]!["armorPiercing"]!["share"]!, "a bow pierces less than a crossbow");
        Assert.AreEqual(8.0, (double)functions["bowman"]!["marksman"]!["reloadPercent"]!, 1e-9);
        Assert.AreEqual(10.0, (double)functions["horse_archer"]!["marksman"]!["reloadPercent"]!, 1e-9);
        Assert.IsNull(functions["horse_archer"]!["marksman"]!["accuracyPercent"], "the maintainer, 2026-11-30: a horse archer reloads faster and has no accuracy bonus");
        Assert.AreEqual(1.15, (double)functions["horse_archer"]!["stamina"]!["pool"]!, 1e-9);
        Assert.AreEqual(1.1, (double)functions["horse_archer"]!["stamina"]!["regen"]!, 1e-9);
        Assert.AreEqual(30.0, (double)functions["melee_cavalry"]!["resist"]!["dismountPercent"]!, 1e-9);
        Assert.AreEqual(10.0, (double)functions["melee_cavalry"]!["might"]!["meleePercent"]!, 1e-9);
        var empty = functions.Properties().Where(p => p.Name != "support" && !((Newtonsoft.Json.Linq.JObject)p.Value).HasValues).Select(p => p.Name).ToArray();
        Assert.AreEqual(0, empty.Length, "a function with no trait: " + string.Join(", ", empty));
    }
}

/// <summary>
/// The bonus against beasts through the damage hook itself (#1649): a troll on foot, the animal a beast troop rides, an ordinary mount and a mount with no rider.
/// It builds characters and the engine's attack record, so the class is tagged RequiresGame.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BeastDamageHookTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    // A spearman with 30 against riders and mounts and 50 against beasts, a troll, a beast's rider and a plain horseman.
    private static void Arm()
    {
        var config = OneTroop("spearman", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Troops["troll"] = new TroopRoleRow(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        // A fake beast on purpose: the mechanism under test is the victim-is-beast flag, which reads the Beast function only. The shipped mumak rider is a beast rider and takes the larger of 30 and 30.
        config.Troops["mumak_rider"] = new TroopRoleRow(TroopRoleWeight.Colossal, TroopRoleFunction.Beast);
        config.Troops["horseman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.MeleeCavalry);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet { BonusVs = new BonusVsRow { MountedPercent = 30f, BeastPercent = 50f } };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = true;
        TroopRoleHooks.Runtime = runtime;
    }

    private static float Hit(BasicCharacterObject? victim, bool victimIsMount = false, BasicCharacterObject? rider = null)
    {
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = Troop("spearman");
        attack.VictimAgentCharacter = victim;
        attack.IsVictimAgentMount = victimIsMount;
        attack.VictimRiderAgentCharacter = rider;
        var collision = CollisionDataFixture.With(isColliderAgent: true);
        return TroopRoleHooks.ScaleDamage(in attack, in collision, 100f);
    }

    [TestMethod]
    public void ATrollOnFoot_TakesTheBeastPercent_AndAManWhoIsNoBeastTakesNothing()
    {
        Arm();

        Assert.AreEqual(150f, Hit(Troop("troll")), Delta);
        Assert.AreEqual(100f, Hit(Troop("horseman")), Delta, "a man on foot who is no beast");
    }

    [TestMethod]
    public void TheAnimalABeastTroopRides_IsABeastThroughItsRider_AndTakesTheLargerPercentOnce()
    {
        Arm();

        Assert.AreEqual(150f, Hit(null, victimIsMount: true, rider: Troop("mumak_rider")), Delta, "the larger of 30 and 50, never 80");
    }

    [TestMethod]
    public void AnOrdinaryMount_AndAMountWithNoRider_TakeOnlyTheMountedPercent()
    {
        Arm();

        Assert.AreEqual(130f, Hit(null, victimIsMount: true, rider: Troop("horseman")), Delta);
        Assert.AreEqual(130f, Hit(null, victimIsMount: true, rider: null), Delta);
    }
}
