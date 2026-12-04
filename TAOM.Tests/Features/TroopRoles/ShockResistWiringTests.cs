using System.Text.RegularExpressions;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CoopInterop;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.DreadAura;
using TAOM.Features.Stamina.Hooks;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;

// Where the five resistances of #1652 slice 4 reach the engine. The models take an Agent, a Blow or a Mission, which a test cannot build, so
// each pin is the call, its argument and its place in the expression: the role term goes after the race ability's (so a role never
// raises what an ability already raised before the career counter reads it) and the career counter stays the outermost. The decision in each
// is ShockResistServiceTests'. The cheapest edit that brings back each defect keeps the text pinned here only when it moves the term.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShockResistWiringTests
{
    private const string CampaignStatModel = "Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs";
    private const string CustomBattleStatModel = "Main/Features/CultureDoctrine/Models/TaomCustomBattleAgentStatCalculateModel.cs";
    private const string CampaignDamageModel = "Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs";
    private const string CustomBattleDamageModel = "Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs";
    private const string PulseRunner = "Main/Features/DreadAura/Hooks/DreadPulseRunner.cs";
    private const string ModulePath = "Main/Features/TroopRoles/TroopRolesModule.cs";

    private static string Squashed(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    [TestMethod]
    public void CampaignStatModel_AsksTheRoleAfterTheRaceAbility_AndTheCareerCounterLast()
    {
        var source = Squashed(CampaignStatModel);

        StringAssert.Contains(source, "CareerTroopHooks.KnockDownResistance(_agentStatService, agent, TroopRoleHooks.KnockDownResistance(agent, RaceAbilityHooks.KnockDownResistance(agent, base.GetKnockDownResistance(agent, strikeType))))");
        StringAssert.Contains(source, "TroopRoleHooks.KnockBackResistance(agent, RaceAbilityHooks.KnockBackResistance(agent, base.GetKnockBackResistance(agent)))");
        StringAssert.Contains(source, "TroopRoleHooks.DismountResistance(agent, RaceAbilityHooks.DismountResistance(agent, base.GetDismountResistance(agent)))");
    }

    [TestMethod]
    public void CustomBattleStatModel_AsksTheRoleAfterTheRaceAbility()
    {
        var source = Squashed(CustomBattleStatModel);

        StringAssert.Contains(source, "TroopRoleHooks.KnockDownResistance(agent, RaceAbilityHooks.KnockDownResistance(agent, base.GetKnockDownResistance(agent, strikeType)))");
        StringAssert.Contains(source, "TroopRoleHooks.KnockBackResistance(agent, RaceAbilityHooks.KnockBackResistance(agent, base.GetKnockBackResistance(agent)))");
        StringAssert.Contains(source, "TroopRoleHooks.DismountResistance(agent, RaceAbilityHooks.DismountResistance(agent, base.GetDismountResistance(agent)))");
    }

    [TestMethod]
    public void BothDamageModels_ScaleTheStaggerThresholdAfterTheCombatMechanicsStep()
    {
        foreach (var path in new[] { CampaignDamageModel, CustomBattleDamageModel })
            StringAssert.Contains(Squashed(path),
                "TroopRoleHooks.StaggerThreshold(defenderAgent, _combat.StaggerThreshold(defenderAgent, base.CalculateStaggerThresholdDamage(defenderAgent, in blow)))", path);
    }

    [TestMethod]
    public void DreadPulse_ReachesTheFearFactorThroughCareerTroopHooks_WithNoSecondMultiply()
    {
        var source = Squashed(PulseRunner);

        StringAssert.Contains(source, "CareerTroopHooks.ScaleFearDrain(_careerStats, target, moraleModel.CalculateMoraleChangeToCharacter(target, moralePerSecond))");
        Assert.IsFalse(source.Contains("DreadFearHooks"), "DreadFearHooks is gone: ScaleFearDrain holds the one seam");
        Assert.IsFalse(source.Contains("TroopRole"), "Dread Aura names no Troop Roles type");
    }

    [TestMethod]
    public void DreadAuraSources_NameNoTroopRolesType()
    {
        foreach (var path in new[] { "Main/Features/DreadAura/Hooks/MoraleShock.cs", PulseRunner })
            Assert.IsFalse(Regex.IsMatch(RepoPaths.ReadSource(path, stripComments: true), @"TAOM\.Features\.TroopRoles|TroopRoleHooks"), path);
    }

    [TestMethod]
    public void Module_SetsTheSharedFearDelegate_ToTheRolesHook()
    {
        StringAssert.Contains(Squashed(ModulePath), "CareerTroopHooks.VictimFearFactor = TroopRoleHooks.FearFactor;");
    }

    [TestMethod]
    public void Module_InitializeStatics_SetsTheDelegate_AndItAnswersThroughTheRuntime()
    {
        var previous = TroopRoleHooks.Runtime;
        try
        {
            using var container = new Container();
            container.RegisterInstance(Substitute.For<IPathService>());
            container.RegisterInstance(Substitute.For<IRaceManager>());
            container.RegisterInstance(Substitute.For<IModLogger>());
            container.RegisterInstance(Substitute.For<IRaceCombatModifiersResolver>());
            container.RegisterInstance(Substitute.For<ICareerAgentStatService>());
            container.RegisterInstance(Substitute.For<IDreadRegistry>());
            container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
            container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
            var module = new TroopRolesModule();
            module.RegisterServices(container);

            module.InitializeStatics(container);

            Assert.IsNotNull(CareerTroopHooks.VictimFearFactor);
            Assert.AreEqual(1f, CareerTroopHooks.VictimFearFactor!(null!), "no live mission and no agent: no change");
        }
        finally
        {
            TroopRoleHooks.Runtime = previous;
            SpawnAssignmentHooks.Runtime = null;
            FormationRoutingHooks.FunctionOf = null;
            StaminaHooks.RoleMultipliers = null;
            CareerTroopHooks.VictimFearFactor = null;
            CombatMechanicsHooks.ShieldWallHoldsCharge = null;
        }
    }

    [TestMethod]
    public void TheDamageHooks_ReadTheProfileByReference_AndTouchNoAgentBeyondItsCharacter()
    {
        var source = Squashed("Main/Features/TroopRoles/Hooks/TroopRoleHooks.ShockResist.cs");

        StringAssert.Contains(source, "agent?.Character");
        Assert.IsFalse(source.Contains("GetNearby"), "no proximity query");
        Assert.IsFalse(Regex.IsMatch(source, @"foreach\s*\("), "no loop over agents");
        Assert.IsFalse(source.Contains("MBRandom"), "no random roll");
    }
}
