using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The bane weapons and the poisoned missiles of #1652 slices 8 and 9 where they meet the engine. The hit callback, the attack information and the item are
// types a test cannot build, so what the hooks read, in what order and with which gate is pinned in source text; the decisions are BaneTableTests',
// BaneDamageServiceTests', PoisonStoreTests' and PoisonRulesTests'. Each pin is the cheapest edit that would bring back the defect it names: an item read
// before the race is tested, a health written from a callback, a blow registered for a poison tick, an agent held without its identity check, a
// per-frame scan.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BanePoisonWiringTests
{
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";
    private const string BaneHookPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Bane.cs";
    private const string PoisonHookPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Poison.cs";
    private const string HitLogicPath = "Main/Features/TroopRoles/Hooks/TroopRoleHitLogic.cs";
    private const string RunnerPath = "Main/Features/TroopRoles/Hooks/PoisonRunner.cs";
    private const string TickerPath = "Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs";
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string RuntimePath = "Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs";
    private const string StorePath = "Main/Features/TroopRoles/Domain/PoisonStore.cs";
    private const string TablePath = "Main/Features/TroopRoles/Domain/BaneTable.cs";

    private static string Source(string path) => RepoPaths.ReadSource(path, stripComments: true);

    private static string MethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature);
        Assert.IsTrue(start >= 0, "found " + signature);
        var arrow = source.IndexOf("=>", start);
        var brace = source.IndexOf("{", start);
        var expressionBodied = arrow >= 0 && (brace < 0 || arrow < brace);
        var end = expressionBodied ? source.IndexOf(";", arrow) : source.IndexOf("\n    }", start);
        Assert.IsTrue(end > start, "the end of " + signature);
        return source.Substring(start, end - start);
    }

    // ---- the bane in the damage hook ----

    [TestMethod]
    public void BaneOf_TestsTheBoolTheMountTheRaceMaskAndOnlyThenReadsTheItem_InThatOrder()
    {
        var body = MethodBody(Source(BaneHookPath), "private static float BaneOf(");

        var any = body.IndexOf("banes.Any");
        var mount = body.IndexOf("attack.IsVictimAgentMount");
        var character = body.IndexOf("attack.VictimAgentCharacter");
        var mask = body.IndexOf("banes.MayApply(race)");
        var item = body.IndexOf("attack.AttackerWeapon.Item");
        Assert.IsTrue(any >= 0 && mount > any && character > mount && mask > character && item > mask, "bool, mount, victim, race mask, then the item");
        Assert.AreEqual(1, Regex.Matches(body, @"\.Item\b").Count, "the item is read once, and nowhere before the mask");
        StringAssert.Contains(body, "banes.PercentFor(attack.AttackerWeapon.Item, race,");
    }

    [TestMethod]
    public void BaneOf_AllocatesNothingAndNamesNoString()
    {
        var body = MethodBody(Source(BaneHookPath), "private static float BaneOf(");

        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation on a damage thread");
        Assert.IsFalse(body.Contains("\""), "no string literal: the cache is keyed by the item object");
        Assert.IsFalse(body.Contains("StringId"), "no id is read here but the attacker's culture id, through the adapter");
        StringAssert.Contains(body, "CharacterCulture.IdOf(attack.AttackerAgentCharacter));", "a rule can name its wielders; a hero's culture is his own");
        Assert.IsFalse(body.Contains("Log") || body.Contains("IoC") || body.Contains("Interlocked"), "no logging, no container, no counter in the lookup");
    }

    [TestMethod]
    public void TheCache_IsKeyedByTheItemObject_NeverByItsId()
    {
        var source = Source(TablePath);

        StringAssert.Contains(source, "new ConcurrentDictionary<TItem, BaneEntry>(ReferenceIdentity.Instance)");
        Assert.IsFalse(Regex.IsMatch(source, @"Dictionary<string,\s*BaneEntry>"), "a dictionary of strings is a per-hit string hash");
    }

    [TestMethod]
    public void ScaleDamage_ReadsTheBaneBeforeItsEarlyExit_AndHandsItToBothServicePaths()
    {
        var source = Source(HooksPath);
        var start = source.IndexOf("public static float ScaleDamage(");
        var body = source.Substring(start, source.IndexOf("public static bool? ChargeKnockdown(", start) - start);

        var read = body.IndexOf("var bane = BaneOf(runtime, in attack);");
        var exit = body.IndexOf("&& bane == 0f && mountWeak == 0f)");
        Assert.IsTrue(read >= 0 && exit > read, "a bane alone must keep the blow in the arithmetic");
        Assert.AreEqual(2, Regex.Matches(body, @"auraCharge, bane, mountWeak\)").Count, "the dynamic and the plain overload both get it");
    }

    [TestMethod]
    public void TheBane_AppliesToNoMount_AtTheHookAndAtTheService()
    {
        StringAssert.Contains(Source(BaneHookPath), "attack.IsVictimAgentMount");
        StringAssert.Contains(Source("Main/Features/TroopRoles/TroopRoleService.cs"), "!blow.VictimIsMount && IsBoost(banePercent)");
    }

    [TestMethod]
    public void TheRuntime_BindsTheBaneTableOnTheMainThreadAtTheGate_AndForgetsItsItemsWithAMission()
    {
        var source = Source(RuntimePath);
        var set = MethodBody(source, "public void SetConditions(");
        var clear = MethodBody(source, "public void Clear()");

        StringAssert.Contains(set, "_ = Banes;");
        StringAssert.Contains(clear, "_banes?.ForgetItems();", "the engine builds new item objects for each game: an old entry only keeps its item alive");
        Assert.IsFalse(clear.Contains("_banes = "), "the book of resolved rules stays for the process");
        StringAssert.Contains(source, "public BaneTable<ItemObject> Banes => _banes ?? BindBanes();");
    }

    // ---- the poison hit callback ----

    [TestMethod]
    public void TheHitLogic_IsAMissionLogic_ThatOnlyHandsTheHitToTheHook()
    {
        var source = Source(HitLogicPath);

        StringAssert.Contains(source, "public sealed class TroopRoleHitLogic : MissionLogic");
        StringAssert.Contains(source, "TroopRoleHooks.NoteScoreHit(affectedAgent, affectorAgent, isBlocked, isSiegeEngineHit, in collisionData, damagedHp, blow.DamageType)");
        Assert.IsFalse(Regex.IsMatch(source, @"\b(if|foreach|for|while|lock)\b"), "no decision and no state in the callback");
        StringAssert.Contains(source, "public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow,");
    }

    [TestMethod]
    public void NotePoison_OnlyPostsAHit_ItNeverWritesAHealthOrARegisteredBlow()
    {
        var body = MethodBody(Source(PoisonHookPath), "private static void NotePoison(");

        StringAssert.Contains(body, "runtime.Poison.Post(victim, victim.Index, poison.DamagePerSecond, poison.Seconds);");
        Assert.IsFalse(Regex.IsMatch(body, @"\.Health\s*[-+]?="), "the callback runs on a thread native chooses: it posts, the main thread writes");
        Assert.IsFalse(body.Contains("RegisterBlow") || body.Contains("TakeDamage") || body.Contains("Die("), "poison is no blow");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation in a hit callback");
    }

    [TestMethod]
    public void NoteScoreHit_TestsTheGateFirst_ThenHandsAMissileToThePoison_AndEachHitToTheEffectsOnlyWhileTheyAreOn()
    {
        var body = MethodBody(Source(PoisonHookPath), "public static void NoteScoreHit(");

        var live = body.IndexOf("!runtime.Live");
        var missile = body.IndexOf("if (collision.IsMissile)");
        var poison = body.IndexOf("NotePoison(runtime,");
        var effects = body.IndexOf("else if (runtime.EffectsLive)");
        var melee = body.IndexOf("NoteMeleeHit(runtime,");
        Assert.IsTrue(live >= 0 && missile > live && poison > missile && effects > poison && melee > effects);
        StringAssert.Matches(body.Substring(poison, effects - poison), new Regex(@"if \(runtime\.EffectsLive\)\s+NoteMissileHit\(runtime,"));
        Assert.IsFalse(body.Contains("ProfileOf"), "no profile is read before the route is known");
    }

    [TestMethod]
    public void NotePoison_ReadsTheProfile_ThenTheRules_ThenTheEngine()
    {
        var body = MethodBody(Source(PoisonHookPath), "private static void NotePoison(");

        var profile = body.IndexOf("runtime.ProfileOf(attacker.Character)");
        var rules = body.IndexOf("PoisonRules.Applies(poison, true, isBlocked || collision.AttackBlockedWithShield, damagedHp, victim.IsMount, isSiegeEngineHit)");
        var enemy = body.IndexOf("attacker.IsEnemyOf(victim)");
        Assert.IsTrue(profile >= 0 && rules > profile && enemy > rules, "profile, rules, then the engine reads");
        StringAssert.Contains(body, "if (poison == null || !PoisonRules.Applies(", "the rules' arguments ask the engine whether the victim is a mount: not for an archer with no poison");
        StringAssert.Contains(body, "victim.IsHuman");
        StringAssert.Contains(body, "victim.Health >= 1f");
        StringAssert.Contains(body, "CustomAttacksUtils.IsRegisteringSyntheticBlow");
    }

    // ---- the poison tick ----

    [TestMethod]
    public void ThePoisonRunner_LowersHealthOnlyThroughTheSetter_NoBlowNoKillNoNativeWrite()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "void IPoisonWorld<Agent>.SetHealth(Agent agent, float health) => agent.Health = health;");
        Assert.AreEqual(1, Regex.Matches(source, @"\.Health\s*=[^=]").Count, "the one health write of the feature");
        foreach (var banned in new[] { "RegisterBlow", "TakeDamage", "Die(", "SetAgentHealth", "Blow(" })
            Assert.IsFalse(source.Contains(banned), banned + " would make the poison a blow, with a hit reaction and a kill credit");
    }

    [TestMethod]
    public void ThePoisonRunner_GatesEveryVictimByHisSlotAndByWhoOwnsHim()
    {
        var source = Source(RunnerPath);

        StringAssert.Contains(source, "bool IPoisonWorld<Agent>.IsLive(Agent agent) => EffectVictims.CanAffect(agent);");
        StringAssert.Contains(source, "float IPoisonWorld<Agent>.WoundShareOf(Agent agent) => EffectVictims.WoundShareOf(agent);");
    }

    [TestMethod]
    public void ThePoisonRunner_DoesNothingButTwoReadsWhileNothingIsPoisoned_AndTicksOnceASecond()
    {
        var body = MethodBody(Source(RunnerPath), "public void Tick(float now)");

        var work = body.IndexOf("!store.HasWork");
        var drain = body.IndexOf("store.Drain(now)");
        var due = body.IndexOf("now < _next");
        var tick = body.IndexOf("store.Tick(now, this)");
        Assert.IsTrue(work >= 0 && drain > work && due > drain && tick > due, "the idle test, the inbox every frame, the clock, then the health");
        StringAssert.Contains(Source(RunnerPath), "public const float IntervalSeconds = 1f;");
        StringAssert.Contains(body, "catch (Exception ex)");
    }

    [TestMethod]
    public void TheTicker_RunsTheSwayBeforeTheTwoHertzGate_AndThePoisonInTheTickThatRunsInEveryMode()
    {
        var battle = MethodBody(Source(TickerPath), "public void Tick(Mission mission, float now)");
        var sway = battle.IndexOf("_sway.Tick(mission, now)");
        Assert.IsTrue(sway >= 0 && battle.IndexOf("now < _next") > sway);
        Assert.IsFalse(battle.Contains("_poison"), "one tick a frame");

        StringAssert.Contains(MethodBody(Source(TickerPath), "public void TickHits(float now)"), "_poison.Tick(now);");
    }

    [TestMethod]
    public void TheRuntime_ClearsThePoisonWithTheMission_SoNoAgentOutlivesIt()
    {
        var clear = MethodBody(Source(RuntimePath), "public void Clear()");

        StringAssert.Contains(clear, "Poison.Clear();");
        StringAssert.Contains(Source(RuntimePath), "public PoisonStore<Agent> Poison { get; } = new PoisonStore<Agent>();");
    }

    [TestMethod]
    public void ThePoisonStore_HoldsItsStateInArraysAllocatedOnce_AndEveryEngineCallIsTheWorlds()
    {
        var source = Source(StorePath);

        StringAssert.Contains(source, "private readonly Entry[] _entries = new Entry[Capacity];");
        StringAssert.Contains(source, "private readonly int[] _slotOf = new int[IndexSlots];");
        var tick = MethodBody(source, "public void Tick(float now, IPoisonWorld<TAgent> world)");
        Assert.IsFalse(Regex.IsMatch(tick, @"\bnew\b"), "a tick allocates nothing");
        Assert.IsFalse(source.Contains("using TaleWorlds"), "the store names no engine type");
    }

    [TestMethod]
    public void TheMissionLogic_GainsNoLineAndNoWord_ForTheBaneOrThePoison()
    {
        var source = Source(LogicPath);

        Assert.IsFalse(source.Contains("Poison") || source.Contains("Bane") || source.Contains("OnScoreHit"), "the logic sits at the entry point gate: a second behavior and the ticker do the work");
    }

    [TestMethod]
    public void TheSnapshot_ReadsThePoisonCountsFromTheStore_BeforeTheRuntimeIsCleared()
    {
        var source = Source("Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs");

        foreach (var count in new[] { "Hits", "Victims", "Ticks", "HealthRemoved", "Dropped" })
            StringAssert.Contains(source, "runtime.Poison." + count);
    }

    // ---- the bane book through the resolver and the runtime ----

    private static BaneRuleRow Rule(params (string Race, float Percent)[] races)
    {
        var row = new BaneRuleRow { Items = new List<string> { "sting" }, Races = new Dictionary<string, float>() };
        foreach (var (race, percent) in races)
            row.Races[race] = percent;
        return row;
    }

    [TestMethod]
    public void Resolver_BaneBook_ResolvesRaceNamesThroughTheRaceLookup_OnceAndCountsTheSkippedRules()
    {
        var config = new TroopRolesConfig();
        config.Banes.Add(Rule(("orc", 30f)));
        config.Banes.Add(Rule(("gnome", 30f)));
        var resolver = Resolver(config, ("orc", 3));

        var book = resolver.BaneBook;

        Assert.IsTrue(book.Any);
        Assert.AreEqual(1UL << 3, book.RaceMask);
        Assert.AreEqual(1, book.SkippedRules);
        Assert.AreEqual(1, config.SkippedRows, "a rule that cannot resolve counts as a skipped row");
        Assert.AreSame(book, resolver.BaneBook, "built once");
        Assert.AreEqual(1, config.SkippedRows, "and counted once");
    }

    [TestMethod]
    public void Runtime_Banes_LogsOneWarningForEachRuleItCouldNotResolve_AndNoRulesIsAnEmptyTable()
    {
        var config = new TroopRolesConfig();
        config.Banes.Add(Rule(("gnome", 30f)));
        var logger = Substitute.For<IModLogger>();
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), logger, new TroopRoleTelemetry());

        Assert.IsFalse(runtime.Banes.Any);
        Assert.AreSame(runtime.Banes, runtime.Banes);
        logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("gnome")));
    }

    [TestMethod]
    public void Runtime_SetConditions_BindsTheTableOnTheCallersThread_AndTheWarningIsWrittenOnce()
    {
        var config = new TroopRolesConfig();
        config.Banes.Add(Rule(("gnome", 30f)));
        var logger = Substitute.For<IModLogger>();
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), logger, new TroopRoleTelemetry());

        runtime.SetConditions(MissionConditions.Neutral);
        _ = runtime.Banes;

        logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("gnome")));
    }

    [TestMethod]
    public void Runtime_Clear_KeepsTheBaneTable_ItIsPerProcess()
    {
        var config = new TroopRolesConfig();
        config.Banes.Add(Rule(("orc", 30f)));
        var runtime = new TroopRoleRuntime(Resolver(config, ("orc", 3)), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        var table = runtime.Banes;

        runtime.Clear();

        Assert.IsFalse(runtime.Poison.HasWork);
        Assert.AreSame(table, runtime.Banes);
    }
}
