using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Composition;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.BattleHud;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CoopInterop;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.DreadAura;
using TAOM.Features.Stamina.Hooks;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;

// Troop roles reach the engine through one mission logic its module adds and the shared models.
// Nothing fails at build time if the module loses its registration or the logic loses a call, so each is pinned.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRolesWiringTests
{
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string RallyPath = "Main/Features/TroopRoles/Hooks/AuraPulse.cs";

    [TestMethod]
    public void Module_IsListedOnce_AndAddsTheMissionLogic()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<TroopRolesModule>().Count());

        var module = new TroopRolesModule();

        Assert.AreEqual("TroopRoles", module.Id);
        CollectionAssert.AreEqual(new[] { typeof(TroopRolesMissionLogic), typeof(TroopRoleHitLogic) }, module.MissionBehaviors.Select(d => d.BehaviorType).ToArray());
    }

    [TestMethod]
    public void Module_RegistersARuntimeTheContainerCanBuild_AsOneInstance()
    {
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IRaceManager>());
        container.RegisterInstance(Substitute.For<IModLogger>());

        new TroopRolesModule().RegisterServices(container);

        var runtime = container.Resolve<TroopRoleRuntime>();
        Assert.AreSame(runtime, container.Resolve<TroopRoleRuntime>());
        Assert.AreSame(runtime.Resolver, container.Resolve<TroopRoleResolver>());
        Assert.IsInstanceOfType(container.Resolve<ITroopRolesConfigProvider>(), typeof(TroopRolesConfigProvider));
        Assert.IsInstanceOfType(runtime.EffectFeed, typeof(NullEffectFeedAdapter));
    }

    [TestMethod]
    public void Module_ClientReplacesTheNullFeed_RuntimeTakesTheClientFeed()
    {
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IRaceManager>());
        container.RegisterInstance(Substitute.For<IModLogger>());
        new TroopRolesModule().RegisterServices(container);
        var clientFeed = Substitute.For<IEffectFeedAdapter>();
        container.RegisterInstance(clientFeed, IfAlreadyRegistered.Replace);

        Assert.AreSame(clientFeed, container.Resolve<TroopRoleRuntime>().EffectFeed);
    }

    [TestMethod]
    public void Module_InitializeStatics_SetsTheHooksRuntime()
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

            Assert.AreSame(container.Resolve<TroopRoleRuntime>(), TroopRoleHooks.Runtime);
        }
        finally
        {
            TroopRoleHooks.Runtime = previous;
            SpawnAssignmentHooks.Runtime = null;
            FormationRoutingHooks.FunctionOf = null;
            CareerTroopHooks.VictimFearFactor = null;
            CombatMechanicsHooks.ShieldWallHoldsCharge = null;
        }
    }

    [TestMethod]
    public void TroopRoles_SetsStaminaHook()
    {
        var previousRuntime = TroopRoleHooks.Runtime;
        var previousHook = StaminaHooks.RoleMultipliers;
        try
        {
            StaminaHooks.RoleMultipliers = null;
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

            Assert.IsNotNull(StaminaHooks.RoleMultipliers, "Stamina asks the role through this hook");
            Assert.IsNull(StaminaHooks.RoleMultipliers!(null), "a mount has no character, and the gate is not open");
        }
        finally
        {
            TroopRoleHooks.Runtime = previousRuntime;
            StaminaHooks.RoleMultipliers = previousHook;
            SpawnAssignmentHooks.Runtime = null;
            FormationRoutingHooks.FunctionOf = null;
            CareerTroopHooks.VictimFearFactor = null;
            CombatMechanicsHooks.ShieldWallHoldsCharge = null;
        }
    }

    [TestMethod]
    public void TroopRoles_SetsStaminaHook_ToTheHooksOwnReader()
    {
        var module = RepoPaths.ReadSource("Main/Features/TroopRoles/TroopRolesModule.cs", stripComments: true);

        StringAssert.Contains(module, "StaminaHooks.RoleMultipliers = TroopRoleHooks.StaminaOf;");
    }

    // Mission.OnTick runs the behaviors from the last added to the first (Mission.cs:3750-3753), and the modules add theirs
    // in list order, so the module listed later ticks first. Stamina enrols a soldier on its first look, and the role is read
    // only once the gate is open, which Troop Roles' first tick does: Troop Roles must be listed after Stamina.
    [TestMethod]
    public void TroopRolesModule_IsListedAfterStamina_SoItsGateOpensBeforeStaminaEnrolsAnyone()
    {
        var ids = FeatureModules.All.Select(m => m.Id).ToList();

        Assert.IsTrue(ids.IndexOf("TroopRoles") > ids.IndexOf("Stamina") && ids.IndexOf("Stamina") >= 0);
    }

    // The rally aura writes the morale of allied soldiers, so the logic is no longer Local. Like the Dread Aura it owns
    // its agents by an invariant, not a live ownership check: DreadAgentGate.CanAffect needs an AI controller and a
    // CommonAIComponent, which a co-op puppet lacks (DreadAgentGate_CanAffect_RequiresAnAIController pins the gate).
    [TestMethod]
    public void CoopRole_IsAgentOwner_ByTheAiControllerInvariant()
    {
        Assert.AreEqual(CoopMissionRole.AgentOwner, CoopMissionRoles.All[nameof(TroopRolesMissionLogic)]);
        Assert.AreEqual(CoopMissionRoles.All[nameof(TAOM.Features.DreadAura.Hooks.DreadAuraMissionLogic)], CoopMissionRoles.All[nameof(TroopRolesMissionLogic)], "the same role as the closest sibling");

        var pulse = RepoPaths.ReadSource(RallyPath, stripComments: true);
        StringAssert.Contains(pulse, "DreadAgentGate.CanAffect(ally)");
    }

    [TestMethod]
    public void RallyPulse_HoldsSourcesByReference_AndPrunesBySlotIdentity()
    {
        var pulse = RepoPaths.ReadSource(RallyPath, stripComments: true);

        StringAssert.Contains(pulse, "AgentSlotIdentity.IsCurrentOccupant(agent)");
        StringAssert.Contains(pulse, "ReferenceIdentity.Instance");
        Assert.AreEqual(System.Text.RegularExpressions.Regex.Matches(pulse, @"\.Index").Count, System.Text.RegularExpressions.Regex.Matches(pulse, @"\.Index, ally,").Count,
            "an agent index is only ever the first half of a boost's key: it is written beside the agent object, which every read compares");
        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(pulse, @"Dictionary<int|ConcurrentDictionary<int"), "no index-keyed map");
    }

    [TestMethod]
    public void RallyPulse_AsksTheEnginesAllyQuery_AtTheRadiusTheServiceCaps()
    {
        var pulse = RepoPaths.ReadSource(RallyPath, stripComments: true);

        StringAssert.Contains(pulse, "_plan.QueryRadius");
        StringAssert.Contains(pulse, "mission.GetNearbyAllyAgents(origin, _plan.QueryRadius, team, _nearby)");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(pulse, @"GetNearbyAllyAgents\(").Count, "one query serves all of a source's auras");
    }

    [TestMethod]
    public void MissionLogic_RunsTheRally_OnlyWhileTheGateIsOpenAndTheBattleIsOn()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(source, "if (_runtime.Live && Mission.Mode == MissionMode.Battle)");
        StringAssert.Contains(source, "_pulse.Tick(Mission, Mission.CurrentTime);");
    }

    [TestMethod]
    public void MissionLogic_RegistersEverySoldierBuilt_AndTheGeneralItNames()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(source, "_pulse.TryRegister(agent, Mission.CurrentTime);");
        StringAssert.Contains(source, "_pulse.TryRegister(general, Mission.CurrentTime);");
    }

    [TestMethod]
    public void MissionLogic_GatesOnTheSwitchTheRowsAndTheMissionKind()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(source, "_runtime.Settings.Enabled");
        StringAssert.Contains(source, "_runtime.Resolver.HasAnyRows");
        StringAssert.Contains(source, "SignatureMissionGate.IsEligible(Mission)");
        StringAssert.Contains(source, "MissionThreadGuard.MarkMainThread();");
    }

    [TestMethod]
    public void MissionLogic_ClearsTheRuntime_OnBothTeardownPaths()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        foreach (var signature in new[] { "protected override void OnEndMission()", "public override void OnRemoveBehavior()" })
            Assert.IsTrue(
                System.Text.RegularExpressions.Regex.IsMatch(source, System.Text.RegularExpressions.Regex.Escape(signature) + @"\s*\{\s*Finish\(\);"),
                signature + " must tear down first");
        var finish = source.Substring(source.IndexOf("private void Finish()"));
        var rally = finish.IndexOf("_pulse.Clear();");
        var runtime = finish.IndexOf("_runtime.Clear();");
        Assert.IsTrue(rally >= 0 && runtime > rally, "Finish clears the rally and then the runtime");
    }

    // The engine names a side's general in GeneralsAndCaptainsAssignmentLogic.OnBattleSideSpawned (Team.GeneralAgent), after
    // the side's soldiers are built. The logic reads it in its own OnBattleSideSpawned, which Mission calls on the
    // behaviors in list order, and TAOM's behaviors come last.
    [TestMethod]
    public void MissionLogic_NamesEachSidesGeneral_WhenTheSideHasSpawned()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(source, "public override void OnBattleSideSpawned(BattleSideEnum side)");
        StringAssert.Contains(source, "Mission.GetTeamsOfSide(side)");
        StringAssert.Contains(source, "var general = team.GeneralAgent;");
        StringAssert.Contains(source, "_runtime.NameGeneral(general?.Character)");
    }

    private const string CampaignDamageModel = "Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs";
    private const string CustomBattleDamageModel = "Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs";
    private const string CampaignStrikeModel = "Main/Features/TroopRoles/Models/TaomStrikeMagnitudeModel.cs";
    private const string CustomBattleStrikeModel = "Main/Features/TroopRoles/Models/TaomCustomBattleStrikeMagnitudeModel.cs";

    // Nothing fails at build time if a damage model loses a call: the traits would silently stop reaching the engine.
    // The order matters for the damage: Troop Roles scales last, so its call is the outer one (the arithmetic is TroopRoleServiceTests).
    [DataTestMethod]
    [DataRow(CampaignDamageModel)]
    [DataRow(CustomBattleDamageModel)]
    public void DamageModels_CallEachTroopRoleHook(string path)
    {
        var source = RepoPaths.ReadSource(path, stripComments: true);

        Assert.IsTrue(
            System.Text.RegularExpressions.Regex.IsMatch(source, @"ApplyDamageAmplifications\([^)]*\)\s*=>\s*TroopRoleHooks\.ScaleDamage\(in attackInformation, in collisionData,"),
            "ScaleDamage wraps the whole amplification chain");
        StringAssert.Contains(source, "=> base.IsDamageIgnored(in attackInformation, in collisionData) || TroopRoleHooks.WardsMissile(in attackInformation, in collisionData);");
        StringAssert.Contains(source, "?? TroopRoleHooks.Knockdown(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow)");
    }

    [DataTestMethod]
    [DataRow(CampaignStrikeModel, "SandboxStrikeMagnitudeModel")]
    [DataRow(CustomBattleStrikeModel, "DefaultStrikeMagnitudeModel")]
    public void StrikeModels_PierceTheBaseArmour_AndOverrideNothingElse(string path, string engineBase)
    {
        var source = RepoPaths.ReadSource(path, stripComments: true);

        StringAssert.Contains(source, ": " + engineBase);
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(source, @"\boverride\b").Count, "one override: the armour");
        StringAssert.Contains(source, "public override float CalculateAdjustedArmorForBlow(");
        StringAssert.Contains(source, "TroopRoleHooks.PierceArmor(attackerCharacter,");
        StringAssert.Contains(source, "base.CalculateAdjustedArmorForBlow(in attackInformation, in collisionData, baseArmor, attackerCharacter,");
    }

    [TestMethod]
    public void MissionLogic_WarmsOnlyAHumanAgent()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(source, "agent.IsHuman");
        StringAssert.Contains(source, "_runtime.Warm(agent);");
    }

    [TestMethod]
    public void MissionLogic_WritesTheArmedLine_AfterTheGateIsDecided_AndBeforeTheCacheIsWarmed()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        var gate = source.IndexOf("var eligible = mcm && rows && SignatureMissionGate.IsEligible(Mission);");
        var armed = source.IndexOf("TroopRoleChecks.Armed(_outcomes, _runtime.Telemetry.BeginMission(), mcm, rows, eligible, _runtime.Resolver.RowCount, reading.Conditions);");
        var live = source.IndexOf("_runtime.GoLive();");
        Assert.IsTrue(gate >= 0 && armed > gate && live > armed, "the line is written for a closed gate too, so before the early return");
        Assert.IsTrue(armed < source.IndexOf("if (!eligible)"), "a closed mission still says why");
    }

    [TestMethod]
    public void MissionLogic_WritesTheEndLinesOnce_BeforeItClearsWhatTheyRead()
    {
        var source = RepoPaths.ReadSource(LogicPath, stripComments: true);

        var finish = source.Substring(source.IndexOf("private void Finish()"));
        var guard = finish.IndexOf("if (_finished)");
        var write = finish.IndexOf("TroopRoleMissionEnd.Write(_outcomes, _runtime, _pulse, _lastLiveTick - _liveFrom);");
        var rally = finish.IndexOf("_pulse.Clear();");
        var runtime = finish.IndexOf("_runtime.Clear();");
        Assert.IsTrue(guard >= 0 && write > guard && rally > write && runtime > rally, "once, the lines, then the clears");
        StringAssert.Contains(finish, "if (_runtime.Live)");
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(finish, @"finally\s*\{\s*_pulse\.Clear\(\);"), "the clears survive a throw in the lines");
    }

    [TestMethod]
    public void MissionEnd_ReadsEveryCountTheChecksNeed_ThenWritesWhileTheGateIsStillOpen()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs", stripComments: true);

        foreach (var read in new[] { "runtime.Telemetry.Snapshot()", "pulse.SourcesRegistered", "pulse.Pulses", "pulse.AlliesRallied", "pulse.MoraleGiven", "pulse.StoodDown", "runtime.CommanderCount()" })
            StringAssert.Contains(source, read);
        StringAssert.Contains(source, "TroopRoleChecks.AtMissionEnd(log, runtime.Telemetry.MissionKey, runtime.Live, snapshot, SlotName);");
    }

    [TestMethod]
    public void Module_HandsTheMissionLogicTheOutcomeLog_AndRegistersTheTelemetryOnce()
    {
        var module = RepoPaths.ReadSource("Main/Features/TroopRoles/TroopRolesModule.cs", stripComments: true);

        StringAssert.Contains(module, "new TroopRolesMissionLogic(r.Resolve<TroopRoleRuntime>(), r.Resolve<IOutcomeLog>())");
        StringAssert.Contains(module, "registrator.Register<TroopRoleTelemetry>(Reuse.Singleton);");
    }

    [TestMethod]
    public void SpawnHooks_CountWhatTheyPlace_AndWriteNoLinePerBatch()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/SpawnAssignmentHooks.cs", stripComments: true);

        StringAssert.Contains(source, "runtime.Telemetry.CountPlaced(origin!, (int)slot.Value);");
        StringAssert.Contains(source, "runtime.Telemetry.CountRoutedBack(origin!);");
        StringAssert.Contains(source, "runtime.Telemetry.NoteFormationGate(gate);");
        Assert.IsFalse(source.Contains("LogInfo"), "the batch line was replaced by the formations check line");
    }

    [TestMethod]
    public void RallyPulse_CountsItsSources_AndExposesTheStandDown()
    {
        var pulse = RepoPaths.ReadSource(RallyPath, stripComments: true);

        StringAssert.Contains(pulse, "_book.Add(agent, now)");
        StringAssert.Contains(pulse, "_sources++;");
        StringAssert.Contains(pulse, "public bool StoodDown => _disabled;");
    }
}
