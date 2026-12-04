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
// BaneDamageServiceTests', RoleEffectStoreTests' and RoleEffectHooksTests'. Each pin is the cheapest edit that would bring back the defect it names: an item read
// before the race is tested, a health written from a callback, a blow registered for a poison tick, an agent held without its identity check, a
// per-frame scan.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BanePoisonWiringTests
{
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";
    private const string BaneHookPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Bane.cs";
    private const string PoisonHookPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Poison.cs";
    private const string EffectsHookPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Effects.cs";
    private const string HitLogicPath = "Main/Features/TroopRoles/Hooks/TroopRoleHitLogic.cs";
    private const string TickerPath = "Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs";
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string RuntimePath = "Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs";
    private const string TablePath = "Main/Features/TroopRoles/Domain/BaneTable.cs";
    private const string SpiderServicePath = "Main/Features/Spider/SpiderAttackService.cs";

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
    public void NoteScoreHit_TestsTheGateAndEffectsLiveFirst_ThenDispatchesMissileChargeOrMelee()
    {
        var body = MethodBody(Source(PoisonHookPath), "public static void NoteScoreHit(");

        var live = body.IndexOf("!runtime.Live");
        var effects = body.IndexOf("!runtime.EffectsLive");
        var missile = body.IndexOf("if (collision.IsMissile)");
        var noteMissile = body.IndexOf("NoteMissileHit(runtime,");
        var melee = body.IndexOf("NoteMeleeHit(runtime,");
        Assert.IsTrue(live >= 0 && effects > live && missile > effects && noteMissile > missile && melee > noteMissile);
        Assert.IsFalse(body.Contains("NotePoison"), "poison goes through the effect store now");
        Assert.IsFalse(body.Contains("ProfileOf"), "no profile is read before the route is known");
    }

    [TestMethod]
    public void NoteBite_OnlyPostsPoisonBlade_AndSpiderAttackServiceCallsItAfterTakeDamage()
    {
        var body = MethodBody(Source(EffectsHookPath), "public static void NoteBite(");

        StringAssert.Contains(body, "ReferenceEquals(victim, attacker)");
        StringAssert.Contains(body, "victim.RiderAgent != null || victim.Character == null");
        StringAssert.Contains(body, "victim.Health >= 1f");
        StringAssert.Contains(body, "runtime.ProfileOf(attacker.Character).Traits.PoisonBlade");
        StringAssert.Contains(body, "runtime.Telemetry.CountPoison(blade: true);");
        Assert.IsFalse(Regex.IsMatch(body, @"\.Health\s*[-+]?="), "the bite hook posts, the main thread writes");
        Assert.IsFalse(Regex.IsMatch(body, @"\bnew\b"), "no allocation in NoteBite");

        var spider = Source(SpiderServicePath);
        var takeDamage = spider.IndexOf("CustomAttacksUtils.TakeDamage(targetAgent, damagerAgent, damage);");
        var before = spider.IndexOf("float healthBefore = targetAgent.Health;");
        var bite = Regex.Matches(spider, @"if \(targetAgent\.Health < healthBefore\)\s*\{?\s*TroopRoleHooks\.NoteBite\(targetAgent, damagerAgent\);");
        Assert.AreEqual(1, bite.Count, "a bite poisons only when the blow took health: TakeDamage can return without one");
        Assert.AreEqual(1, Regex.Matches(spider, @"NoteBite\(").Count);
        Assert.IsTrue(before >= 0 && takeDamage > before && bite[0].Index > takeDamage);
    }

    [TestMethod]
    public void TheTicker_RunsTheSwayBeforeTheTwoHertzGate_AndHasNoSeparatePoisonRunner()
    {
        var battle = MethodBody(Source(TickerPath), "public void Tick(Mission mission, float now)");
        var sway = battle.IndexOf("_sway.Tick(mission, now)");
        Assert.IsTrue(sway >= 0 && battle.IndexOf("now < _next") > sway);
        Assert.IsFalse(Source(TickerPath).Contains("_poison"), "poison runs inside _effects.Tick");
        StringAssert.Contains(MethodBody(Source(TickerPath), "public void TickHits(float now)"), "_effects.Tick(now);");
    }

    [TestMethod]
    public void TheRuntime_HasNoSeparatePoisonStore_AndClearsEffectsWithTheMission()
    {
        var clear = MethodBody(Source(RuntimePath), "public void Clear()");

        Assert.IsFalse(Source(RuntimePath).Contains("PoisonStore"), "poison lives in RoleEffectStore");
        StringAssert.Contains(clear, "Effects.Clear();");
    }

    [TestMethod]
    public void TheMissionLogic_GainsNoLineAndNoWord_ForTheBaneOrThePoison()
    {
        var source = Source(LogicPath);

        Assert.IsFalse(source.Contains("Poison") || source.Contains("Bane") || source.Contains("OnScoreHit"), "the logic sits at the entry point gate: a second behavior and the ticker do the work");
    }

    [TestMethod]
    public void TheSnapshot_ReadsThePoisonCountsFromTheEffectStore_BeforeTheRuntimeIsCleared()
    {
        var source = Source("Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs");

        Assert.IsFalse(source.Contains("runtime.Poison."), "old PoisonStore is gone");
        foreach (var count in new[] { "PoisonVictims", "PoisonTicks", "PoisonHealth", "MaxPoison" })
            StringAssert.Contains(source, "runtime.Effects." + count + ";");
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

        Assert.IsFalse(runtime.Effects.HasWork);
        Assert.AreSame(table, runtime.Banes);
    }
}
