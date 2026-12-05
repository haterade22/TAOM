using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// Where the role effects of #1690 meet the engine, pinned in source text because a test has no mission. The decisions are RoleEffectStoreTests',
// RoleEffectHooksTests' and RoleEffectChecksTests'. Each pin is the cheapest edit that would bring back the defect it names: a health written from the hit
// callback, a blow registered for a bleed, the effects read by one damage model and not by its twin, a tick behind the two hertz gate.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RoleEffectWiringTests
{
    private const string Hooks = "Main/Features/TroopRoles/Hooks/";
    private const string CombatModels = "Main/Features/CombatMechanics/Models/";
    private const string RoleModels = "Main/Features/TroopRoles/Models/";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    private static string Body(string source, string signature)
    {
        var start = source.IndexOf(signature);
        Assert.IsTrue(start >= 0, "found " + signature);
        var end = source.IndexOf("\n    }", start);
        Assert.IsTrue(end > start, "the end of " + signature);
        return source.Substring(start, end - start);
    }

    [TestMethod]
    public void NoteMeleeHit_OnlyPosts_AndTestsTheCheapFactsBeforeItReadsAProfile()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "private static void NoteMeleeHit(");

        var cheap = body.IndexOf("isBlocked || isSiegeEngineHit");
        var synthetic = body.IndexOf("CustomAttacksUtils.IsRegisteringSyntheticBlow");
        var profile = body.IndexOf("runtime.EffectTraitsOf(attacker, out var share)");
        var post = body.IndexOf("Post(runtime, attacker, victim, bleed,");
        StringAssert.Contains(body, "dealt == DamageTypes.Pierce");
        StringAssert.Contains(body, "var bleed = puncture ? traits.Puncture : traits.Bleed;");
        StringAssert.Contains(body, "var poison = rider == null && dealt != DamageTypes.Blunt ? traits.PoisonBlade : null;");
        StringAssert.Contains(body, "runtime.Telemetry.CountPuncture(missile: false);");
        StringAssert.Contains(body, "runtime.Telemetry.CountPoison(blade: true);");
        StringAssert.Contains(body, "share is { HasMeleeEffect: true }", "a career hit is one the share adds to");
        StringAssert.Contains(body, ": Post(runtime, attacker, rider, null, null, null, traits.Slow, victim);", "a hit on a mount leaves the slow alone");
        Assert.IsTrue(cheap >= 0 && synthetic > cheap && profile > synthetic && post > profile);
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation in a hit callback");
        foreach (var native in new[] { "IsEnemyOf", "IsFriendOf", "IsActive()", "IsHuman", "IsMount", "Position", ".Health =" })
            Assert.IsFalse(body.Contains(native), native + " is an engine call or a write: the main thread asks it at the drain");
    }

    [TestMethod]
    public void EffectsOnPlayer_TellsWhatHeTakes_AndNothingWhereTheRolesDoNotAct()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "public static int EffectsOnPlayer(");

        StringAssert.Contains(body, "runtime == null || !runtime.Live || !runtime.EffectsLive || Agent.Main is not { } player || !EffectVictims.CanAffect(player)");
        StringAssert.Contains(body, "var share = EffectVictims.WoundShareOf(player);");
        StringAssert.Contains(body, "var poisonShare = share * PoisonRules.ResistFactor(runtime.ProfileOf(player.Character).Traits.PoisonPercent);");
        StringAssert.Contains(body, "runtime.Effects.Held(player, player.Index, mount, mount?.Index ?? -1, share, poisonShare, into)");
        Assert.IsFalse(body.Contains("runtime.Poison"), "poison is read from RoleEffectStore.Held");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "asked each frame: no allocation");
    }

    [TestMethod]
    public void EffectTraitsOf_OnlyReads()
    {
        var body = Body(Source(Hooks + "TroopRoleRuntime.cs"), "internal TroopTraits EffectTraitsOf(");

        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation on the hit thread");
        Assert.IsFalse(body.Contains("Origin"), "the leader is looked up at the spawn, on the main thread, never at a hit");
        Assert.IsFalse(body.Contains("lock"), "a concurrent read, no lock");
    }

    [TestMethod]
    public void NoteMissileHit_OnlyPosts_AndMakesNoEngineCall()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "private static void NoteMissileHit(");

        var cheap = body.IndexOf("isSiegeEngineHit || CustomAttacksUtils.IsRegisteringSyntheticBlow");
        var profile = body.IndexOf("runtime.EffectTraitsOf(attacker, out var share)");
        Assert.IsTrue(cheap >= 0 && profile > cheap && body.IndexOf("Post(runtime, attacker, rider ?? victim,") > profile);
        StringAssert.Contains(body, "onShield ? EffectHitKind.MissileOnShield : EffectHitKind.Missile");
        StringAssert.Contains(body, "runtime.Telemetry.CountPuncture(missile: true);");
        StringAssert.Contains(body, "runtime.Telemetry.CountSunderBolt();");
        StringAssert.Contains(body, "var poison = rider == null && wounded ? traits.Poison : null;");
        StringAssert.Contains(body, "runtime.Telemetry.CountPoison(blade: false);");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation in a hit callback");
        foreach (var native in new[] { "IsEnemyOf", "IsFriendOf", "IsActive()", "IsHuman", "IsMount", "Position", "Morale(", "Formation", "ArrangementOrder", "IsDetachedFromFormation", "WieldsShield" })
            Assert.IsFalse(body.Contains(native), native + " is an engine call or a write: the main thread asks it at the drain");
    }

    [TestMethod]
    public void BothHitHooks_PostThroughOneLine_ThatReadsManagedFieldsAlone() =>
        StringAssert.Matches(Source(Hooks + "TroopRoleHooks.Effects.cs"), new Regex(
            @"private static bool Post\([^)]*\) =>\s+runtime\.Effects\.Post\(attacker, man, man\.Index, bleed, sunder, morale, slow, mount, mount\?\.Index \?\? -1, kind, unsteady, isPuncture, poison\);"));

    [TestMethod]
    public void UnsteadyHitHook_ReadsManagedFieldsOnly_ChecksFreeBeforeRoll_AndNeverUsesMBRandom()
    {
        var effects = Source(Hooks + "TroopRoleHooks.Effects.cs");
        var charge = Body(effects, "private static void ShakeByCharge(");
        var roll = Body(effects, "private static UnsteadyTrait? RollUnsteady(");
        foreach (var body in new[] { charge, roll })
        {
            Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation in a hit callback");
            Assert.IsFalse(body.Contains("MBRandom"), "never draw the engine's shared random generator on a hit thread");
            foreach (var native in new[] { "IsEnemyOf", "IsFriendOf", "IsActive()", "IsHuman", "IsMount", "Position", ".Health =" })
                Assert.IsFalse(body.Contains(native), native + " is an engine call or a write");
        }
        Assert.IsTrue(roll.IndexOf("CanBeUnsteadied(") >= 0 && roll.IndexOf("UnsteadyRollOf()") > roll.IndexOf("CanBeUnsteadied("),
            "lock-free free check must come before the roll");
        Assert.IsTrue(charge.IndexOf("attacker.RiderAgent") >= 0, "horse charge resolves the mount's rider");

        var runtime = Source(Hooks + "TroopRoleRuntime.cs");
        StringAssert.Contains(runtime, "lock (_unsteadyRollGate)");
        Assert.IsFalse(Regex.IsMatch(runtime, @"UnsteadyRollOf.*MBRandom"), "private locked Random, never MBRandom");
    }

    [TestMethod]
    public void TheRunner_SlowsOnlyALightMountThatHoldsItsSlot_AndAsksTheEngineForItsStats()
    {
        var runner = Source(Hooks + "RoleEffectRunner.cs");

        StringAssert.Contains(runner, "CanSlow(Agent mount) => Present(mount) && mount.Monster.Weight <= EffectLimits.SlowedMountMaxWeight;");
        StringAssert.Contains(runner, "CanRebuild(Agent mount) => Present(mount);");
        StringAssert.Contains(runner, "Present(Agent mount) => AgentSlotIdentity.IsCurrentOccupant(mount) && mount.IsActive();");
        Assert.AreEqual(1, Regex.Matches(runner, @"UpdateAgentProperties\(").Count, "the one stat update, for a mount, at most SlowStacks.RefreshesAFrame times a frame");
    }

    [TestMethod]
    public void TheStatHook_AsksTheSlowForAMountAlone_AndWritesItsSpeedAlone()
    {
        StringAssert.Matches(Source(Hooks + "TroopRoleHooks.Marksman.cs"), new Regex(@"if \(!agent\.IsHuman\)\s+\{\s+SlowMount\(agent, properties\);\s+return;\s+\}"));
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "internal static void SlowMount(");
        Assert.AreEqual(1, Regex.Matches(body, @"properties\.\w+ =").Count);
        StringAssert.Contains(body, "var lost = runtime.Effects.SlowOf(mount.Index, mount);");
        StringAssert.Matches(body, new Regex(@"if \(lost > 0f\)\s+properties\.MountSpeed = runtime\.Service\.SlowedSpeed\(properties\.MountSpeed, lost\);"), "the player's mount too");
        Assert.IsTrue(body.IndexOf("runtime.EffectsLive") >= 0 && body.IndexOf("runtime.EffectsLive") < body.IndexOf("properties.MountSpeed ="), "the flag first");
    }

    [TestMethod]
    public void TheRunner_LowersMoraleOnlyOnAManWhoStillFights_ThroughTheEnginesOwnScaleOfFear()
    {
        var runner = Source(Hooks + "RoleEffectRunner.cs");
        StringAssert.Contains(runner, "agent.IsMainAgent || ai == null || ai.IsPanicked || ai.IsRetreating ? -1f : ai.Morale", "the player has no morale to lose, also while the AI drives him");
        Assert.AreEqual(1, Regex.Matches(runner, @"ChangeMorale\(|SetMorale\(").Count, "the one morale write of the feature's effects");
        StringAssert.Contains(runner, "agent.ChangeMorale(-by);");

        var module = Source("Main/Features/TroopRoles/TroopRolesModule.cs");
        StringAssert.Contains(module, "runtime.MoraleLossOf = (victim, fear) => MoraleShock.LossOf(victim, fear, MissionGameModels.Current?.BattleMoraleModel, careers.Value, dread.Value);");
    }

    [TestMethod]
    public void TheRunner_ChecksTheShieldWall_CheapFactsFirst_AndUsesCombatMechanicsWieldsShield()
    {
        var runner = Source(Hooks + "RoleEffectRunner.cs");

        StringAssert.Contains(runner, "HasMount = man => man.MountAgent != null;");
        StringAssert.Contains(runner, "InShieldWall = man => man.Formation is { } formation && formation.ArrangementOrder.OrderEnum == ArrangementOrder.ArrangementOrderEnum.ShieldWall;");
        StringAssert.Contains(runner, "IsDetached = man => man.IsDetachedFromFormation;");
        StringAssert.Contains(runner, "WieldsShield = CombatMechanicsHooks.WieldsShield;");
        StringAssert.Contains(runner, "WallStateOf(man, shieldStoppedIt, HasMount, InShieldWall, IsDetached, WieldsShield);");
    }

    [TestMethod]
    public void TheCareerShare_ReachesTheSpawn_TheMissionEndAndTheCareerScreen()
    {
        StringAssert.Contains(Source("Main/Features/TroopRoles/TroopRolesModule.cs"), "runtime.CareerShareOf = agent => shares.Value.ShareOf(agent, runtime.Telemetry);",
            "without it nobody is led, and the check line reads like a Custom Battle's");
        var end = Source(Hooks + "TroopRoleMissionEnd.cs");
        StringAssert.Contains(end, "snapshot.CareerHeroes = runtime.LedHeroes;");
        StringAssert.Contains(end, "snapshot.CareerTroops = runtime.LedTroops;");
        var screen = Source("Main/Features/CareerSystem/UI/GauntletCareerScreen.cs");
        StringAssert.Contains(screen, "var shares = _careerShares.SharesOf(heroId);");
        StringAssert.Contains(screen, "return _roleDescriber.CareerLines(shares.Hero, shares.Troops);");
    }

    [TestMethod]
    public void TheStun_AsksTheStatModelOnlyOnAWonRoll()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "public static bool? StunKnockdown(");

        StringAssert.Contains(body, "var stunned = won && runtime.Service.StunLands(");
        Assert.IsTrue(body.IndexOf("runtime.EffectsLive") < body.IndexOf("runtime.ProfileOf("), "the flag first");
    }

    [TestMethod]
    public void TheStun_CountsItsUseBesideCountStunRoll_WithOneProfileLookup()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "public static bool? StunKnockdown(");

        Assert.AreEqual(1, Regex.Matches(body, @"ProfileOf\(").Count, "no second look at the profile on the blow thread");
        var rollCount = body.IndexOf("runtime.Telemetry.CountStunRoll(won, stunned);");
        var useAdd = body.IndexOf("runtime.Uses.Add((int)team.Side, profile.Function, EffectMark.Stun);");
        Assert.IsTrue(rollCount >= 0 && useAdd > rollCount, "stun use is counted beside CountStunRoll");
        StringAssert.Contains(body, "if (stunned && profile.HasRole && attackerAgent.Team is { } team)");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation on the blow thread");
        Assert.IsFalse(body.Contains("lock"), "no lock on the blow thread");
    }

    [TestMethod]
    public void TheRuntimeAndEffectRunner_WireAndClearRoleUses()
    {
        var runtime = Source(Hooks + "TroopRoleRuntime.cs");
        StringAssert.Contains(runtime, "public RoleUseTable Uses { get; } = new RoleUseTable();");
        StringAssert.Contains(Body(runtime, "public void GoLive()"), "Uses.Clear();");
        Assert.IsFalse(Body(runtime, "public void Clear()").Contains("Uses"), "a battle zeroes the counts when it goes live");

        var runner = Source(Hooks + "RoleEffectRunner.cs");
        StringAssert.Contains(runner, "void IRoleEffectWorld<Agent>.CountUse(Agent attacker, EffectMark mark) => _runtime.CountUse(attacker, mark);");
    }

    [DataTestMethod]
    [DataRow(CombatModels + "TaomCombatMechanicsModel.cs")]
    [DataRow(CombatModels + "TaomCustomBattleDamageModel.cs")]
    public void BothDamageModels_AskTheRolesKnockdown_BeforeTheOtherMechanics(string path)
    {
        var source = Source(path);

        var role = source.IndexOf("TroopRoleHooks.Knockdown(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow)");
        Assert.IsTrue(role >= 0 && source.IndexOf("_combat.ChargeKnockdown(attackerAgent") > role);
    }

    [TestMethod]
    public void TheRolesKnockdown_AsksTheStun_OnlyWhenTheChargeDecidedNothing() =>
        StringAssert.Matches(Source(Hooks + "TroopRoleHooks.Effects.cs"), new Regex(
            @"public static bool\? Knockdown\([^)]*\) =>\s+ChargeKnockdown\(attackerAgent, victimAgent, in collision, in blow\) \?\? StunKnockdown\("));

    [DataTestMethod]
    [DataRow(RoleModels + "TaomStrikeMagnitudeModel.cs")]
    [DataRow(RoleModels + "TaomCustomBattleStrikeMagnitudeModel.cs")]
    public void BothStrikeModels_TakeTheDentsOffTheArmour_AfterThePiercingShare(string path) =>
        StringAssert.Contains(Source(path), "TroopRoleHooks.SunderArmor(attackInformation.VictimAgent, TroopRoleHooks.PierceArmor(attackerCharacter,");

    [TestMethod]
    public void TheRunner_LowersHealthOnlyThroughTheSetter_AndGatesEveryVictim()
    {
        var source = Source(Hooks + "RoleEffectRunner.cs");

        StringAssert.Contains(source, "void IRoleEffectWorld<Agent>.SetHealth(Agent agent, float health) => agent.Health = health;");
        Assert.AreEqual(1, Regex.Matches(source, @"\.Health\s*=[^=]").Count, "the one health write of the feature");
        StringAssert.Contains(source, "bool IRoleEffectWorld<Agent>.CanAffect(Agent agent) => EffectVictims.CanAffect(agent);");
        StringAssert.Contains(source, "float IRoleEffectWorld<Agent>.WoundShareOf(Agent agent) => EffectVictims.WoundShareOf(agent);");
        StringAssert.Contains(source, "float IRoleEffectWorld<Agent>.PoisonPercentOf(Agent agent) => _runtime.ProfileOf(agent.Character).Traits.PoisonPercent;");
        StringAssert.Contains(source, "attacker.Team != null && victim.Team != null && attacker.Team.IsEnemyOf(victim.Team)");
        foreach (var banned in new[] { "RegisterBlow", "TakeDamage", "Die(", "SetAgentHealth", "Blow(" })
            Assert.IsFalse(source.Contains(banned), banned + " would make a bleed a blow, with a hit reaction and a kill credit");
    }

    [TestMethod]
    public void TheVictims_AreThisPeersPlayerAndTheMenItDrives_AndTheGamesDamageSettingsScaleTheWound()
    {
        var source = Source(Hooks + "EffectVictims.cs");

        StringAssert.Contains(source,
            "AgentSlotIdentity.IsCurrentOccupant(agent) && (agent.IsMainAgent ? agent.IsActive() : DreadAgentGate.CanAffect(agent)) && agent.CurrentMortalityState == Agent.MortalityState.Mortal && TakesDamage(agent.Mission)");
        StringAssert.Contains(source, "mission is { DisableDying: false } && mission.Mode != MissionMode.Conversation && mission.Mode != MissionMode.CutScene", "the engine takes no health for a blow there (Agent.HandleBlow)");
        StringAssert.Contains(source, "agent.Mission is { } mission ? mission.GetDamageMultiplierOfCombatDifficulty(agent) : 1f");
    }

    [TestMethod]
    public void TheWaitingHits_AreTakenOnEveryLiveFrame_WhateverTheMissionsMode()
    {
        StringAssert.Contains(Body(Source(Hooks + "TeamBattleTicker.cs"), "public void TickHits(float now)"), "_effects.Tick(now);");
        var tick = Body(Source(Hooks + "TroopRolesMissionLogic.cs"), "public override void OnMissionTick(float dt)");

        StringAssert.Matches(tick, new Regex(@"if \(_runtime\.Live\)\s+_board\.TickHits\(_lastLiveTick = Mission\.CurrentTime\);"));
        Assert.IsTrue(tick.IndexOf("MissionMode.Battle") > tick.IndexOf("_board.TickHits("),
            "a hideout assault is fought in Stealth: hits posted there and drained only in Battle would wait, and then be paid all at once");
    }

    [TestMethod]
    public void TheStun_ReadsTheRaceRow_ThatNoStatModelHolds()
    {
        StringAssert.Contains(Source("Main/Features/TroopRoles/TroopRolesModule.cs"), "runtime.RaceKnockDownFactorOf = race => races.Resolve(race).KnockdownResistanceMultiplier;");
        StringAssert.Contains(Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "public static bool? StunKnockdown("), "* runtime.RaceKnockDownFactorOf(victimAgent.Character?.Race)");
    }

    [TestMethod]
    public void TheMissionLogic_OpensTheGateThroughTheRuntime_SoTheEffectsFlagIsSetWithIt()
    {
        var source = Source(Hooks + "TroopRolesMissionLogic.cs");

        StringAssert.Contains(source, "_runtime.GoLive();");
        Assert.IsFalse(source.Contains("_runtime.Live = true"), "a gate opened without the flag would never run an effect");
    }

    [TestMethod]
    public void TheMissionEnd_ReadsEveryCountOfTheStore()
    {
        var source = Source(Hooks + "TroopRoleMissionEnd.cs");

        StringAssert.Contains(source, "snapshot.EffectsOn = runtime.EffectsLive;");
        foreach (var count in new[] { "StoodDown", "Hits", "Dropped", "PoisonVictims", "PoisonTicks", "PoisonHealth", "MaxPoison", "BleedVictims", "BleedTicks", "BleedHealth", "MaxBleed", "SunderVictims", "MaxSunder", "MoraleVictims", "MoraleTicks", "MoraleTaken", "MaxMorale", "Walled", "SlowVictims", "SlowRefreshes", "MaxSlow", "UnsteadyShaken", "UnsteadyMoraleTaken" })
            StringAssert.Contains(source, "runtime.Effects." + count + ";");
    }

    [TestMethod]
    public void EffectStarted_ForwardsOnlyForMainAgent_AndAdapterCatchesLatchesAndReports()
    {
        var runnerBody = Body(Source(Hooks + "RoleEffectRunner.cs"), "void IRoleEffectWorld<Agent>.EffectStarted(");
        StringAssert.Contains(runnerBody, "if (attacker.IsMainAgent)");
        StringAssert.Contains(runnerBody, "_runtime.EffectFeed.Started(mark);");

        var adapter = Source("Client/Features/BattleHud/EffectFeedAdapter.cs");
        StringAssert.Contains(adapter, "public void Started(EffectMark mark) => Send(mark, heartened: false);");
        var started = Body(adapter, "private void Send(");
        var latch = started.IndexOf("if (_faulted || dataSource == null)", System.StringComparison.Ordinal);
        var open = started.IndexOf("try", System.StringComparison.Ordinal);
        var option = started.IndexOf("if (!BannerlordConfig.ReportPersonalDamage)", System.StringComparison.Ordinal);
        var feed = started.IndexOf("if (feed == null)", System.StringComparison.Ordinal);
        var line = started.IndexOf("EffectFeedText.LineOf(mark)", System.StringComparison.Ordinal);
        var send = started.IndexOf("if (text != null)", System.StringComparison.Ordinal);
        var call = started.IndexOf("feed.OnPersonalMessage(text);", System.StringComparison.Ordinal);
        var caught = started.IndexOf("catch (Exception ex)", System.StringComparison.Ordinal);
        Assert.IsTrue(latch >= 0 && open > latch && option > open && feed > option && line > feed && send > line && call > send && caught > call,
            "the latch, then inside the try: the option, the feed, the words, the call: " + started);
        StringAssert.Contains(adapter, "GetMissionBehavior<MissionGauntletKillNotificationSingleplayerUIHandler>()");
        StringAssert.Contains(started.Substring(caught), "_faulted = true;");
        StringAssert.Contains(adapter, "Outcomes.Swallowed(\"BattleHud\", \"EffectFeedAdapter\", ex);");
        Assert.IsFalse(Regex.IsMatch(adapter, @"\bthrow\b"), "a throw here reaches RoleEffectRunner.Tick and stands down role effects");
        Assert.AreEqual(1, Regex.Matches(adapter, @"AccessTools\.Field\(").Count, "one reflection bind only");
    }

    [TestMethod]
    public void EffectsOn_GuardsLiveCanAffectThenHuman_WithoutAllocating()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "public static int EffectsOn(");

        StringAssert.Contains(body, "runtime == null || !runtime.Live || !runtime.EffectsLive || agent == null");
        StringAssert.Contains(body, "into == null || into.Length < HeldEffect.Kinds");
        StringAssert.Contains(body, "!EffectVictims.CanAffect(agent) || !agent.IsHuman)", "the slot check before any read of the agent; CanAffect requires IsActive");
        StringAssert.Contains(body, "runtime.Effects.Held(agent, agent.Index, mount, mount?.Index ?? -1, 1f, 1f, into)");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "asked each frame: no allocation");
    }

    [TestMethod]
    public void FearOn_ChecksHasFearBeforeCanAffectAndMoraleOf_WithoutAllocatingOrCallingMoraleLoss()
    {
        var body = Body(Source(Hooks + "TroopRoleHooks.Effects.cs"), "public static bool FearOn(");

        StringAssert.Contains(body, "runtime == null || !runtime.Live || !runtime.EffectsLive || agent == null");
        StringAssert.Contains(body, "|| !runtime.Effects.HasFear(agent, agent.Index) || !EffectVictims.CanAffect(agent) || !agent.IsHuman)",
            "refuse a man with no drain before any engine read, then one the effects cannot reach, then a beast");
        var guard = body.IndexOf("|| !runtime.Effects.HasFear(", System.StringComparison.Ordinal);
        var tryHeld = body.IndexOf("return runtime.Effects.TryHeldFear(agent, agent.Index, RoleEffectRunner.MoraleOf(agent), out mark, out secondsLeft);", System.StringComparison.Ordinal);
        Assert.IsTrue(guard >= 0 && tryHeld > guard, "MoraleOf only after the guard: " + body);
        Assert.IsFalse(body.Contains("IsActive("), "CanAffect already requires IsActive");
        Assert.IsFalse(body.Contains("IsMainAgent"), "MoraleOf returns -1 for main agent so no fear stack starts on him");
        Assert.IsFalse(body.Contains("MoraleLossOf"), "MoraleLossOf counts fear telemetry on each call");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "asked each frame: no allocation");

        var runner = Source(Hooks + "RoleEffectRunner.cs");
        StringAssert.Contains(runner, "float IRoleEffectWorld<Agent>.MoraleOf(Agent agent) => MoraleOf(agent);");
        StringAssert.Contains(runner, "internal static float MoraleOf(Agent agent)");
    }
}
