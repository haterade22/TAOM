using System;
using System.Linq;
using System.Text.RegularExpressions;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Composition;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.WeaponChoice;
using TAOM.Features.WeaponChoice.Hooks;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.WeaponChoice;

/// <summary>
/// Source-text pins for Weapon Choice's wiring (#1666): who calls what, and in which order. Each
/// rule itself has behaviour tests in its own pure type (WeaponFavorRules, PolearmReadiness,
/// ChargeBoard, WeaponChoiceChecks).
/// </summary>
[TestClass]
public class WeaponChoiceWiringTests
{
    private static string Code(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    private static int At(string code, string needle)
    {
        var index = code.IndexOf(needle, StringComparison.Ordinal);
        Assert.IsTrue(index >= 0, "not found: " + needle);
        return index;
    }

    [DataTestMethod]
    [DataRow("Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs")]
    [DataRow("Main/Features/CultureDoctrine/Models/TaomCustomBattleAgentStatCalculateModel.cs")]
    public void BothStatModels_ApplyTheFavourAfterTheStandingWalls(string model)
    {
        // The engine keeps one stat model per game mode, so each needs the call. After StandWeaponFavor: the rule
        // reads the favour that pass wrote and never lowers it.
        var code = Code(model);
        var update = code.Substring(At(code, "public override void UpdateAgentStats("));

        Assert.IsTrue(At(update, "StandWeaponFavor.Apply(") < At(update, "WeaponChoiceHooks.ApplyStats(agent, agentDrivenProperties);"));
    }

    [TestMethod]
    public void TheCampaignModel_AppliesTheFavourOutsideTheDoctrineBlock()
    {
        // The doctrine service can be absent; the favour must not depend on it.
        var code = Code("Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs");

        StringAssert.Contains(code,
            "StandWeaponFavor.Apply(agent, agentDrivenProperties, _aggression.StandPolearmFavor); } WeaponChoiceHooks.ApplyStats(agent, agentDrivenProperties);");
    }

    [TestMethod]
    public void TheStatHook_ReadsTheRuleOnlyForADualCarrierInABattle_AndWritesOnlyThePolearmFavour()
    {
        var hook = Code("Main/Features/WeaponChoice/Hooks/WeaponChoiceHooks.cs");
        var apply = hook.Substring(At(hook, "public static void ApplyStats("));

        Assert.IsTrue(At(apply, "if (kind == BattleKind.None) return;") < At(apply, "WeaponFavorRules.PolearmFavor("));
        Assert.IsTrue(At(apply, "if (!WeaponSlots.TryReadDualCarrier(agent, out var polearmSkill, out var meleeSkill)) return;")
                      < At(apply, "WeaponFavorRules.PolearmFavor("));
        StringAssert.Contains(apply, "!agent.IsHuman || !agent.IsAIControlled || agent.HasMount) return;");
        Assert.IsFalse(hook.Contains("AiWeaponFavorMultiplierMelee"), "the melee favour stays 1");
        Assert.IsFalse(hook.Contains("AiWeaponFavorMultiplierRanged"), "the ranged favour stays 1");
    }

    [TestMethod]
    public void TheOrder_IsGivenOnlyToALiveDualCarrierWhoseFormationIsStillCharged_AfterHisStatUpdate()
    {
        var orders = Code("Main/Features/WeaponChoice/Hooks/ChargeOrders.cs");
        var drain = orders.Substring(At(orders, "public void Drain("));

        Assert.IsTrue(At(drain, "if (!IsLive(agent)) continue;") < At(drain, "agent.UpdateAgentProperties();"));
        Assert.IsTrue(At(drain, "agent.UpdateAgentProperties();") < At(drain, "TryOrder(agent)"));
        StringAssert.Contains(drain, "if (next.Value && ordersAllowed && _stillCharged(agent) && TryOrder(agent))");
        StringAssert.Contains(drain, "if (!IsLive(agent) || !_stillCharged(agent)) continue; Sampled++;");

        var tryOrder = orders.Substring(At(orders, "private bool TryOrder(Agent agent)"));
        Assert.IsTrue(At(tryOrder, "if (!WeaponFavorRules.IsDualCarrier(slot0, slot1, slot2, slot3)) return false;")
                      < At(tryOrder, "agent.TryToWieldWeaponInSlot("));
        Assert.IsTrue(At(tryOrder, "PolearmReadiness.MayOrder(") < At(tryOrder, "agent.TryToWieldWeaponInSlot("));
    }

    [TestMethod]
    public void TheStatHook_GivesNoFavourToABannerBearer()
    {
        // The order already skips him: a weapon change drops the banner. The favour must skip him too.
        var hook = Code("Main/Features/WeaponChoice/Hooks/WeaponChoiceHooks.cs");
        var apply = hook.Substring(At(hook, "public static void ApplyStats("));

        Assert.IsTrue(At(apply, "if (WeaponSlots.CarriesBanner(agent)) return;") < At(apply, "WeaponFavorRules.PolearmFavor("));
    }

    [TestMethod]
    public void TheScan_WatchesEveryFormationSlot_TheGeneralAndBodyguardToo()
    {
        var watcher = Code("Main/Features/WeaponChoice/Hooks/ChargeWatcher.cs");
        var scan = watcher.Substring(At(watcher, "public void Scan("));

        StringAssert.Contains(scan, "var formations = team.FormationsIncludingSpecialAndEmpty;");
    }

    [TestMethod]
    public void ARaise_RemembersEachSoldier_AndTellsTheBoard()
    {
        var watcher = Code("Main/Features/WeaponChoice/Hooks/ChargeWatcher.cs");

        StringAssert.Contains(watcher, "_raise = agent => { _current!.Add(agent); _orders.Enqueue(agent, order: true); };");
        StringAssert.Contains(watcher, "_remember = agent => _current!.Add(agent);");
        var raise = watcher.Substring(At(watcher, "private void Raise(Mission mission, Formation formation)"));
        Assert.IsTrue(At(raise, "_board.Set(mission, formation.Team.TeamIndex, formation.Index, charged: true);") < At(raise, "formation.ApplyActionOnEachUnit(_raise);"));
    }

    [TestMethod]
    public void AFormationStillCharged_RemembersItsPresentMembers_SoAJoinerIsRefreshedAtTheRelease()
    {
        // A soldier who spawns or moves into a charged formation gets the raised favour at his own stat update.
        var watcher = Code("Main/Features/WeaponChoice/Hooks/ChargeWatcher.cs");
        var scan = watcher.Substring(At(watcher, "public void Scan("));

        StringAssert.Contains(scan, "else if (watch.Charged) Remember(formation);");
        var remember = watcher.Substring(At(watcher, "private void Remember(Formation formation)"));
        Assert.IsTrue(At(remember, "_current = RaisedOf(formation);") < At(remember, "formation.ApplyActionOnEachUnit(_remember);"));
    }

    [TestMethod]
    public void ARelease_RefreshesTheSoldiersWhoGotTheRaise_NotOnlyThePresentMembers()
    {
        var watcher = Code("Main/Features/WeaponChoice/Hooks/ChargeWatcher.cs");
        var release = watcher.Substring(At(watcher, "private void Release(Mission mission, Formation formation)"));

        StringAssert.Contains(release, "_watches.Remove(formation); _board.Set(mission, formation.Team.TeamIndex, formation.Index, charged: false);");
        Assert.IsTrue(At(release, "_raised.TryGetValue(formation, out var raised)") < At(release, "formation.ApplyActionOnEachUnit(_remember);"));
        StringAssert.Contains(release, "_raised.Remove(formation);");
        StringAssert.Contains(release, "foreach (var agent in raised) _orders.Enqueue(agent, order: false);");
    }

    [TestMethod]
    public void ReleaseAll_ReleasesEveryWatchedFormation_ThenClearsTheBoard()
    {
        var watcher = Code("Main/Features/WeaponChoice/Hooks/ChargeWatcher.cs");
        var all = watcher.Substring(At(watcher, "public void ReleaseAll(Mission mission)"));

        Assert.IsTrue(At(all, "_charged.AddRange(_watches.Keys);") < At(all, "Release(mission, _charged[i]);"));
        Assert.IsTrue(At(all, "Release(mission, _charged[i]);") < At(all, "_board.Clear();"));
    }

    [TestMethod]
    public void AnError_EndsEveryChargeState_AndTheQueuedStatUpdatesStillRun()
    {
        var behaviour = Code("Main/Features/WeaponChoice/Hooks/WeaponChoiceMissionBehavior.cs");
        var tick = behaviour.Substring(At(behaviour, "public override void OnMissionTick(float dt)"));

        Assert.IsTrue(At(tick, "_orders.Drain(mission.CurrentTime, ordersAllowed: _watching && !_faulted);") < At(tick, "if (_faulted) return;"));
        StringAssert.Contains(behaviour, "_faulted = true; try { _watcher.ReleaseAll(Mission); }");
        StringAssert.Contains(behaviour, "if (!_armed) return;");
    }

    [TestMethod]
    public void ASecondError_StopsTheBehaviour_AndDropsEveryState()
    {
        var behaviour = Code("Main/Features/WeaponChoice/Hooks/WeaponChoiceMissionBehavior.cs");
        var fault = behaviour.Substring(At(behaviour, "private void OnFault(Exception ex)"));

        StringAssert.Contains(fault, "if (_faulted) { _stopped = true; _board.Clear(); _orders.Clear(); return; }");
    }

    [TestMethod]
    public void TheTick_ArmsTheCheckInAFieldBattle_AndRecordsWhetherTheWatchEverRan()
    {
        var behaviour = Code("Main/Features/WeaponChoice/Hooks/WeaponChoiceMissionBehavior.cs");
        var tick = behaviour.Substring(At(behaviour, "public override void OnMissionTick(float dt)"));

        Assert.IsTrue(At(tick, "_armed |= battle;") < At(tick, "_watcher.Scan(mission, step, _watching);"));
        Assert.IsTrue(At(tick, "_watching = battle && _settings.IsChargeEnabled; _chargeSeenOn |= _watching;") < At(tick, "_watcher.Scan(mission, step, _watching);"));
        var finish = behaviour.Substring(At(behaviour, "private void Finish()"));
        StringAssert.Contains(finish, "WeaponChoiceChecks.Charge(_outcomes, _key, _faulted, _chargeSeenOn,");
    }

    [TestMethod]
    public void TheBehaviour_IsTypeOther_NeverLogic()
    {
        // Logic on a class that does not derive from MissionLogic makes vanilla add a null to MissionLogics.
        var behaviour = new WeaponChoiceMissionBehavior(new WeaponChoiceSettingsProvider(), new ChargeBoard(),
            new TAOM.Tests.Features.LongDefeat.RecordingOutcomeLog(), new TAOM.Tests.Features.LoadTimeStamps.RecordingLogger());

        Assert.AreEqual(TaleWorlds.MountAndBlade.MissionBehaviorType.Other, behaviour.BehaviorType);
    }

    [TestMethod]
    public void TheOrder_WaitsForAnArmAtRest_AndAcceptsAllThreeRestCodes()
    {
        var orders = Code("Main/Features/WeaponChoice/Hooks/ChargeOrders.cs");

        StringAssert.Contains(orders, "armIdle: IsArmFree(agent.GetCurrentActionType(1))");
        StringAssert.Contains(orders,
            "=> action == Agent.ActionCodeType.Other || action == Agent.ActionCodeType.Idle || action == Agent.ActionCodeType.Guard;");
    }

    [TestMethod]
    public void TheSlotKind_ReadsAThrownWeaponBeforeALauncher_AndKeepsAWideGripNonPolearmOutOfTheSidearms()
    {
        var slots = Code("Main/Features/WeaponChoice/Hooks/WeaponSlots.cs");
        var kind = slots.Substring(At(slots, "KindOf(in MissionWeapon"));

        Assert.IsTrue(At(kind, "IsConsumable") < At(kind, "IsRangedWeapon"));
        Assert.IsTrue(At(kind, "WideGrip") < At(kind, "CarriedKind.OtherMelee"));
    }

    [TestMethod]
    public void TheModule_IsListed_AndDeclaresTheMissionBehaviour()
    {
        var module = FeatureModules.All.Single(m => m.Id == "WeaponChoice");

        Assert.AreEqual(nameof(WeaponChoiceMissionBehavior), module.MissionBehaviors.Single().BehaviorType.Name);
        Assert.AreEqual(0, module.PatchCategories.Count);
    }

    [TestMethod]
    public void TheModule_RegistersItsServices_AndHandsThemToTheStatHook()
    {
        var module = FeatureModules.All.Single(m => m.Id == "WeaponChoice");
        var before = (WeaponChoiceHooks.Settings, WeaponChoiceHooks.Board);
        try
        {
            using var container = new Container();
            module.RegisterServices(container);
            module.InitializeStatics(container);

            Assert.AreSame(container.Resolve<WeaponChoiceSettingsProvider>(), WeaponChoiceHooks.Settings);
            Assert.AreSame(container.Resolve<ChargeBoard>(), WeaponChoiceHooks.Board);
        }
        finally
        {
            (WeaponChoiceHooks.Settings, WeaponChoiceHooks.Board) = before;
        }
    }

    [TestMethod]
    public void TheMissionBehaviour_IsDroppedFromACoopSession()
        => Assert.AreEqual(CoopMissionRole.Unsafe, CoopMissionRoles.All[nameof(WeaponChoiceMissionBehavior)]);
}
