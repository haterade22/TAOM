using System.Linq;
using System.Text.RegularExpressions;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Composition;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CoopInterop;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.DreadAura;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;

// The player's formations by role reach the engine through two spawn models and three patches on the Order of Battle screen.
// The models derive from engine types the test project cannot load (SandBox), and the patches target client-only types, so
// their text is pinned here: this call, with these inputs, in this order. The decisions are PlayerFormationServiceTests',
// SpawnAssignmentRulesTests' and RoleFormationRoutingTests'.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PlayerFormationWiringTests
{
    private const string CampaignModel = "Main/Features/TroopRoles/Models/TaomBattleSpawnModel.cs";
    private const string CustomBattleModel = "Main/Features/TroopRoles/Models/TaomCustomBattleSpawnModel.cs";
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/SpawnAssignmentHooks.cs";
    private const string RuntimePath = "Main/Features/TroopRoles/Hooks/SpawnAssignmentRuntime.cs";
    private const string DistributePatch = "Client/Features/TroopRoles/Hooks/Patch179_DistributeAllTroops.cs";
    private const string LoadPatch = "Client/Features/TroopRoles/Hooks/Patch179_LoadSavedLayout.cs";
    private const string SavePatch = "Client/Features/TroopRoles/Hooks/Patch179_SaveLayout.cs";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    [DataTestMethod]
    [DataRow(CampaignModel, "SandboxBattleSpawnModel")]
    [DataRow(CustomBattleModel, "CustomBattleSpawnModel")]
    public void SpawnModels_WrapTheEnginesTwoAssignmentMethods_AndOverrideNothingElse(string path, string engineBase)
    {
        var source = Source(path);

        StringAssert.Contains(source, ": " + engineBase);
        Assert.AreEqual(2, Regex.Matches(source, @"\boverride\b").Count, "the initial and the reinforcement assignment, nothing else");
        Assert.IsTrue(Regex.IsMatch(source, @"GetInitialSpawnAssignments\(BattleSideEnum battleSide, List<IAgentOriginBase> troopOrigins\)\s*=> SpawnAssignmentHooks\.Assign\(battleSide, troopOrigins, base\.GetInitialSpawnAssignments\);"));
        Assert.IsTrue(Regex.IsMatch(source, @"GetReinforcementAssignments\(BattleSideEnum battleSide, List<IAgentOriginBase> troopOrigins\)\s*=> SpawnAssignmentHooks\.Assign\(battleSide, troopOrigins, base\.GetReinforcementAssignments\);"));
    }

    [TestMethod]
    public void Hooks_RunTheEnginesModelNarrowedToNoRouting_PutTheScopeBack_ThenAdjust()
    {
        var source = Source(HooksPath);

        var narrow = source.IndexOf("FormationRoutingHooks.Scope = RoutingScope.None;");
        var engine = source.IndexOf("answer = engineModel(side, origins);");
        var restore = source.IndexOf("FormationRoutingHooks.Scope = previous;");
        var adjust = source.IndexOf("Adjust(runtime, side, answer);");
        Assert.IsTrue(narrow >= 0 && engine > narrow && restore > engine && adjust > restore,
            "the engine's helper must never see a routed class 4 to 7, and the scope must be back before anything else asks");
        Assert.IsTrue(Regex.IsMatch(source, @"finally\s*\{\s*FormationRoutingHooks\.Scope = previous;"), "put back in a finally");
    }

    [TestMethod]
    public void Hooks_AFailureAfterTheEnginesAnswer_KeepsTheEnginesAnswer()
    {
        var source = Source(HooksPath);

        Assert.IsTrue(Regex.IsMatch(source, @"try\s*\{\s*Adjust\(runtime, side, answer\);"), "Adjust is inside its own try");
        StringAssert.Contains(source, "catch (Exception ex)");
        StringAssert.Contains(source, "return answer;");
    }

    [TestMethod]
    public void Hooks_NameTheTeamOfEachTroop_FromTheEnginesOwnRule()
    {
        var source = Source(HooksPath);

        StringAssert.Contains(source, "Mission.GetAgentTeam(origin, isPlayerSide: true)");
        StringAssert.Contains(source, "ReferenceEquals(");
        StringAssert.Contains(source, "var isPlayerSide = playerTeam.Side == side;");
    }

    [TestMethod]
    public void Hooks_NeverGiveAHeroASlot_AndAskThePlayerTeamOnly()
    {
        var source = Source(HooksPath);

        StringAssert.Contains(source, "SpawnAssignmentRules.TakesRoleSlot(slotsOn, isPlayerSide, originTeamIsPlayerTeam, troop.IsHero)");
        StringAssert.Contains(source, "slot = SpawnAssignmentRules.SlotFor(troop.DefaultFormationClass, slot);");
        StringAssert.Contains(source, "if (routing && !slot.HasValue)");
        StringAssert.Contains(source, "routed = ClassUnder(mission, side, troop, isPlayerTeam ? RoutingScope.TroopIdsOnly : RoutingScope.Full);");
        StringAssert.Contains(source, "unrouted = ClassUnder(mission, side, troop, RoutingScope.None);");
        StringAssert.Contains(source, "SpawnAssignmentRules.Final(index, isPlayerTeam, slot, unrouted, routed)");
    }

    [TestMethod]
    public void Runtime_AsksTheMissionKindTheRankTheSwitchesAndCoop()
    {
        var source = Source(RuntimePath);

        StringAssert.Contains(source, "mission.IsSiegeBattle ? PlayerFormationMission.Siege : mission.IsFieldBattle ? PlayerFormationMission.Field : PlayerFormationMission.None");
        StringAssert.Contains(source, "Service.Gate(KindOf(mission), team != null && team.IsPlayerGeneral, CoopSessionPolicy.IsSinglePlayerAuthority(Coop, Dedicated))");
        StringAssert.Contains(source, "PlayerFormationsActive(Mission? mission) => GateOf(mission) == PlayerFormationGate.Open");
        Assert.IsFalse(source.Contains("IsCoopActive"), "the process-constant presence flag is for startup decisions only (CoopPresenceReadGateTests)");
    }

    [TestMethod]
    public void Module_RegistersTheRuntime_AndSetsTheSpawnHookAndTheRoutingFunction()
    {
        var previousRuntime = SpawnAssignmentHooks.Runtime;
        var previousTroopRuntime = TroopRoleHooks.Runtime;
        try
        {
            FormationRoutingHooks.FunctionOf = null;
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

            var runtime = container.Resolve<SpawnAssignmentRuntime>();
            Assert.AreSame(runtime, container.Resolve<SpawnAssignmentRuntime>());
            Assert.AreSame(runtime, SpawnAssignmentHooks.Runtime);
            Assert.AreSame(runtime.Service, container.Resolve<PlayerFormationService>());
            Assert.IsNotNull(FormationRoutingHooks.FunctionOf, "a doctrine asks a troop's function through this hook");
            Assert.IsNull(FormationRoutingHooks.FunctionOf!(null), "no character, no function");
        }
        finally
        {
            SpawnAssignmentHooks.Runtime = previousRuntime;
            TroopRoleHooks.Runtime = previousTroopRuntime;
            FormationRoutingHooks.FunctionOf = null;
            CombatMechanicsHooks.ShieldWallHoldsCharge = null;
        }
    }

    [TestMethod]
    public void Module_SetsTheRoutingFunction_ToTheHooksOwnReader()
    {
        var module = Source("Main/Features/TroopRoles/TroopRolesModule.cs");

        StringAssert.Contains(module, "FormationRoutingHooks.FunctionOf = SpawnAssignmentHooks.FunctionNameOf;");
        StringAssert.Contains(module, "SpawnAssignmentHooks.Runtime = resolver.Resolve<SpawnAssignmentRuntime>();");
    }

    [TestMethod]
    public void Module_DeclaresPatch179_AtGameInit()
    {
        var module = new TroopRolesModule();

        var category = module.PatchCategories.Single();
        Assert.AreEqual("Patch179_PlayerRoleFormations", category.Category);
        Assert.AreEqual(ApplyPhase.GameInit, category.Phase);
    }

    [TestMethod]
    public void FunctionNameOf_NoRuntime_IsNull_AndAHeroNeverHasOne()
    {
        var previous = SpawnAssignmentHooks.Runtime;
        try
        {
            SpawnAssignmentHooks.Runtime = null;

            Assert.IsNull(SpawnAssignmentHooks.FunctionNameOf(null));
            Assert.IsFalse(SpawnAssignmentHooks.PlayerFormationsActive(), "before the module wires it, the engine's own split");
        }
        finally
        {
            SpawnAssignmentHooks.Runtime = previous;
        }
        StringAssert.Contains(Source(HooksPath), "character == null || character.IsHero ? null : runtime.Service.FunctionName(character.StringId)");
    }

    // ---- the three Order of Battle patches ----

    [TestMethod]
    public void DistributePatch_SkipsTheEnginesDealOnlyWhileTheTeamFormsByRole()
    {
        var source = Source(DistributePatch);

        StringAssert.Contains(source, "[HarmonyPatch(typeof(OrderOfBattleVM), \"DistributeAllTroops\")]");
        StringAssert.Contains(source, "[HarmonyPatchCategory(TroopRolesModule.PatchCategory)]");
        StringAssert.Contains(source, "return !RoleScreenDecision.IsActive(__instance, SpawnAssignmentHooks.PlayerFormationsActive);");
        StringAssert.Contains(source, "[HarmonyPrefix]");
    }

    [TestMethod]
    public void LoadPatch_SkipsTheRestoreOnlyWhileTheTeamFormsByRole_AndTouchesNoField()
    {
        var source = Source(LoadPatch);

        StringAssert.Contains(source, "[HarmonyPatch(typeof(SPOrderOfBattleVM), \"LoadConfiguration\")]");
        StringAssert.Contains(source, "[HarmonyPatchCategory(TroopRolesModule.PatchCategory)]");
        StringAssert.Contains(source, "return !RoleScreenDecision.IsActive(__instance, SpawnAssignmentHooks.PlayerFormationsActive);");
        Assert.IsFalse(source.Contains("FieldRefAccess") || source.Contains("_orderOfBattleBehavior") || source.Contains("Campaign.Current"),
            "the save is skipped too, so nothing reads the behavior field in a role mission");
    }

    [TestMethod]
    public void SavePatch_SkipsTheSaveOnlyWhileTheTeamFormsByRole()
    {
        var source = Source(SavePatch);

        StringAssert.Contains(source, "[HarmonyPatch(typeof(SPOrderOfBattleVM), \"SaveConfiguration\")]");
        StringAssert.Contains(source, "[HarmonyPatchCategory(TroopRolesModule.PatchCategory)]");
        StringAssert.Contains(source, "[HarmonyPrefix]");
        StringAssert.Contains(source, "return !RoleScreenDecision.IsActive(__instance, SpawnAssignmentHooks.PlayerFormationsActive);");
    }

    [TestMethod]
    public void ThePatchCategory_HoldsExactlyTheThreeOrderOfBattlePrefixes()
    {
        var files = System.IO.Directory.GetFiles(RepoPaths.RepoPath("Client", "Features", "TroopRoles", "Hooks"), "Patch179_*.cs")
            .Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(n => n).ToArray();

        CollectionAssert.AreEqual(new[] { "Patch179_DistributeAllTroops", "Patch179_LoadSavedLayout", "Patch179_SaveLayout" }, files);
    }

    [DataTestMethod]
    [DataRow(DistributePatch)]
    [DataRow(LoadPatch)]
    [DataRow(SavePatch)]
    public void AllThreePatches_LeaveAFaultToTheDecision_WhichAnswersNotActive(string path)
    {
        var source = Source(path);

        Assert.IsFalse(Regex.IsMatch(source, @"(try|catch)"), "RoleScreenDecision catches the activity check; the prefix has nothing else that can throw");
        Assert.IsTrue(Patch179_SaveLayout.Prefix(null!), "no screen is not active, so the engine's own method runs (RoleScreenDecisionTests holds the fault path)");
    }

    [TestMethod]
    public void AllThreePatches_LiveInTheClientProject_AndNoneIsInCore()
    {
        Assert.IsTrue(System.IO.File.Exists(RepoPaths.RepoPath("Client", "Features", "TroopRoles", "Hooks", "Patch179_DistributeAllTroops.cs")));
        Assert.IsTrue(System.IO.File.Exists(RepoPaths.RepoPath("Client", "Features", "TroopRoles", "Hooks", "Patch179_LoadSavedLayout.cs")));
        Assert.IsTrue(System.IO.File.Exists(RepoPaths.RepoPath("Client", "Features", "TroopRoles", "Hooks", "Patch179_SaveLayout.cs")));
        var core = System.IO.Directory.GetFiles(RepoPaths.RepoPath("Main", "Features", "TroopRoles"), "Patch179*.cs", System.IO.SearchOption.AllDirectories);
        Assert.AreEqual(0, core.Length, "a patch that names a ViewModelCollection type goes in TAOM.Client (ADR-013)");
    }
}
