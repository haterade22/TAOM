using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The engine side of the auras of #1652 slice 7. The pulse, the bearer watch and the damage hook take an Agent, a Mission or an AttackInformation
// that holds one, which a test cannot build, so what they read, in what order and behind which gate is pinned in source text. The decisions are
// AuraPulsePlanTests', AuraSourceBookTests', AuraBoostTableTests', AuraDamageServiceTests' and the Stamina tests'. Each pin is the cheapest edit that would
// bring back the defect it names: a second query per aura, a boost keyed by an index alone, a table read with no gate, a source that holds a standard it
// dropped, a write that skips the morale gate.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraWiringTests
{
    private const string PulsePath = "Main/Features/TroopRoles/Hooks/AuraPulse.cs";
    private const string WatchPath = "Main/Features/TroopRoles/Hooks/BannerBearerWatch.cs";
    private const string HooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";
    private const string AuraHooksPath = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Aura.cs";
    private const string RuntimePath = "Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs";
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string MissionEndPath = "Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs";
    private const string ModulePath = "Main/Features/TroopRoles/TroopRolesModule.cs";
    private const string TickerPath = "Main/Features/Stamina/Hooks/StaminaTicker.cs";
    private const string SwayRunnerPath = "Main/Features/TroopRoles/Hooks/SwayRunner.cs";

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

    // ---- the pulse ----

    [TestMethod]
    public void ThePulse_MakesOneNearbyQueryForEverySource_AtThePlansWidestRadius_AndGivesAllyKindsToTheAlliesItReturns()
    {
        var source = Source(PulsePath);

        Assert.AreEqual(1, Regex.Matches(source, @"GetNearbyAllyAgents\(").Count);
        StringAssert.Contains(source, "_plan.Load(");
        StringAssert.Contains(source, "_plan.QueryRadius");
        StringAssert.Contains(source, "_plan.Reaches(");
    }

    [TestMethod]
    public void ThePulse_SkipsTheSourceByReference_TheQueryReturnsItsOwnCentre()
    {
        var source = Source(PulsePath);

        StringAssert.Contains(source, "ReferenceEquals(ally, source)");
    }

    [TestMethod]
    public void ThePulse_OnlyAnAiHumanWithMoraleIsGivenMorale_AndNobodyWhoRoutes()
    {
        var source = Source(PulsePath);
        var morale = MethodBody(source, "private void Rally(");

        StringAssert.Contains(morale, "DreadAgentGate.CanAffect(ally)");
        StringAssert.Contains(morale, "IsPanicked");
        StringAssert.Contains(morale, "_rallied.Contains(ally)");
        StringAssert.Contains(morale, "ally.ChangeMorale(gain);");
    }

    [TestMethod]
    public void ThePulse_BoostsAreWrittenBesideTheAgentObject_ForAHumanWhoIsNotAMount_NeverForTheSource()
    {
        var source = Source(PulsePath);
        var boost = MethodBody(source, "private void Boost(");

        StringAssert.Contains(boost, "_runtime.Boosts.Write(row.Kind, ally.Index, ally, strength, now)");
        StringAssert.Contains(boost, "IsHuman");
        StringAssert.Contains(boost, "IsMount");
        StringAssert.Contains(boost, "IsActive()");
    }

    [TestMethod]
    public void ThePulse_BeginsTheTablesRoundWhereItForgetsWhomItRallied_AndPrunesAtTheSameTime()
    {
        var source = Source(PulsePath);
        var round = source.IndexOf("StartsRound(now)");

        Assert.IsTrue(round >= 0);
        var after = source.Substring(round, 400);
        StringAssert.Contains(after, "_rallied.Clear();");
        StringAssert.Contains(after, "_runtime.Boosts.BeginRound();");
        StringAssert.Contains(after, "_book.Prune(_isGone)");
    }

    [TestMethod]
    public void ThePulse_PrunesBySlotIdentity_AndHoldsNoIndexKeyedMap()
    {
        var source = Source(PulsePath);

        StringAssert.Contains(source, "AgentSlotIdentity.IsCurrentOccupant(agent)");
        Assert.IsFalse(Regex.IsMatch(source, @"Dictionary<int|ConcurrentDictionary<int|Dictionary<Agent|Dictionary<long"), "an agent is a key by reference or not at all");
    }

    [TestMethod]
    public void ThePulse_ASourceWhoHasPanickedIsGone_HisAuraStopsAtOnce()
    {
        var source = Source(PulsePath);
        var gone = MethodBody(source, "private static bool IsGone(");

        StringAssert.Contains(gone, "!agent.IsActive()");
        StringAssert.Contains(gone, "IsPanicked");
        StringAssert.Contains(gone, "AgentSlotIdentity.IsCurrentOccupant(agent)");
    }

    [TestMethod]
    public void ThePulse_WritesTheBoardsClockEveryFrameItHasSources_SoTheBoostsExpireByTheMissionsTime()
    {
        var source = Source(PulsePath);
        var tick = MethodBody(source, "public void Tick(Mission mission, float now)");

        StringAssert.Contains(tick, "_runtime.Board.SetNow(now);");
    }

    [TestMethod]
    public void ThePulse_KeepsTheClockWhileAnyKindIsArmed_EvenWithNoSourceLeft_SoALastBoostExpires()
    {
        var source = Source(PulsePath);
        var tick = MethodBody(source, "public void Tick(Mission mission, float now)");

        Assert.IsTrue(tick.IndexOf("_runtime.Boosts.AnyArmed") >= 0 && tick.IndexOf("_runtime.Boosts.AnyArmed") < tick.IndexOf("_book.Count > 0"),
            "the last source's boosts are read against a clock that goes on after he is gone");
        Assert.IsTrue(tick.IndexOf("_runtime.Board.SetNow(now);") > tick.IndexOf("_runtime.Boosts.AnyArmed"));
    }

    [TestMethod]
    public void ThePulse_StandingDownEmptiesTheBoostTable_ForTheClockStopsWithIt()
    {
        var source = Source(PulsePath);
        var down = MethodBody(source, "private void StandDown(Exception ex)");

        StringAssert.Contains(down, "_runtime.Boosts.Clear();");
    }

    [TestMethod]
    public void ThePulse_TheGrowthClockStartsWhenTheBattleDoes_NotInDeployment()
    {
        var source = Source(PulsePath);

        StringAssert.Contains(source, "_battleStart");
        StringAssert.Contains(source, "Math.Max(due.AddedAt, _battleStart)");
    }

    [TestMethod]
    public void ThePulse_AStandardIsReadFromTheAgent_AndTheCulturesBannerRowsAreUsedOnlyWhileHeCarriesIt()
    {
        var source = Source(PulsePath);

        StringAssert.Contains(source, "agent.Banner != null");
        StringAssert.Contains(source, "profile.BannerAuras");
        StringAssert.Contains(source, "_book.MarkDormant(source)");
    }

    [TestMethod]
    public void ThePulse_ArmsTheTableForEveryKindASourceGives_AtRegistration_NotAtTheFirstWrite()
    {
        var source = Source(PulsePath);

        StringAssert.Contains(source, "_runtime.Boosts.Arm(");
    }

    [TestMethod]
    public void ThePulse_StandsDownAfterAThrow_WithOneLogLine_AndTheRallyLineFailsOnIt()
    {
        var source = Source(PulsePath);

        StringAssert.Contains(source, "catch (Exception ex)");
        StringAssert.Contains(source, "StandDown(ex)");
        StringAssert.Contains(source, "LogError(");
        StringAssert.Contains(source, "public bool StoodDown => _disabled;");
    }

    [TestMethod]
    public void ThePulse_TimesOnlyTheFramesOnWhichASourcePulsed()
    {
        var source = Source(PulsePath);
        var pulse = MethodBody(source, "private void Pulse(");

        Assert.IsTrue(pulse.IndexOf("_due.Count == 0") >= 0 && pulse.IndexOf("_due.Count == 0") < pulse.IndexOf("Stopwatch.GetTimestamp()"), "a frame with nothing due costs no timestamp");
    }

    // ---- the bearer watch ----

    [TestMethod]
    public void TheWatch_ListensToTheEnginesThreeBannerEvents_AndOnlyNominates()
    {
        var source = Source(WatchPath);

        StringAssert.Contains(source, "OnBannerBearerAgentUpdated += ");
        StringAssert.Contains(source, "OnItemPickUp += ");
        StringAssert.Contains(source, "BannerBearerLogic.IsBannerItem(");
        Assert.IsFalse(Regex.IsMatch(source, @"\.ChangeMorale\(|Boosts\.Write\(|_scheduler|\.Add\("), "an event may come from any thread: the handler writes nothing but the nomination");
    }

    [TestMethod]
    public void TheWatch_LetsGoOfBothEventsWhenTheMissionEnds()
    {
        var source = Source(WatchPath);

        StringAssert.Contains(source, "OnBannerBearerAgentUpdated -= ");
        StringAssert.Contains(source, "OnItemPickUp -= ");
    }

    [TestMethod]
    public void TheWatch_OnlyAFormationsNewBearerIsNominated_NotTheOneWhoLostTheStandard()
    {
        var source = Source(WatchPath);

        Assert.IsTrue(Regex.IsMatch(source, @"if\s*\(\s*willBecomeBannerBearer\b"), "a bearer taken off at deployment is pruned, not nominated");
    }

    [TestMethod]
    public void ThePulse_NominatesASoldierWhoIsBuiltCarryingAStandard_AReinforcementBearer()
    {
        var source = Source(PulsePath);
        var register = MethodBody(source, "public void TryRegister(");

        StringAssert.Contains(register, "agent.Banner != null");
    }

    // ---- the damage hook ----

    [TestMethod]
    public void TheDamageHook_ReadsTheTableOnlyAfterTheArmedFlag_AndNeverBeforeTheBlowIsKnownToBeOne()
    {
        var hooks = Source(HooksPath);
        var aura = Source(AuraHooksPath);
        var body = MethodBody(hooks, "public static float ScaleDamage(");
        var read = MethodBody(aura, "private static void AuraBoostsOf(");

        Assert.IsTrue(body.IndexOf("Declined(") < body.IndexOf("AuraBoostsOf("), "a blocked blow, a fall and a horse charge are declined before the table is asked");
        Assert.IsTrue(body.IndexOf("AuraBoostsOf(") < body.IndexOf("HasAttackerTraits"), "the boost can turn on a blow no trait covers, so it is read before the early return");
        Assert.IsTrue(read.IndexOf("IsArmed(AuraKind.Melee)") >= 0 && read.IndexOf("IsArmed(AuraKind.Melee)") < read.IndexOf(".Read("), "one bool test before a table read");
        Assert.IsTrue(read.IndexOf("IsArmed(AuraKind.Charge)") >= 0 && read.IndexOf("IsArmed(AuraKind.Charge)") < read.LastIndexOf(".Read("));
    }

    [TestMethod]
    public void TheDamageHook_TheBoostIsTheRidersWhenAMountStrikes_AndComesFromTheAgentObjectNotJustItsIndex()
    {
        var read = MethodBody(Source(AuraHooksPath), "private static void AuraBoostsOf(");

        StringAssert.Contains(read, "attack.IsAttackerAgentMount ? attack.AttackerAgent?.RiderAgent : attack.AttackerAgent");
        StringAssert.Contains(read, ".Read(AuraKind.Melee, soldier.Index, soldier, now)");
        StringAssert.Contains(read, ".Read(AuraKind.Charge, soldier.Index, soldier, now)");
        StringAssert.Contains(read, "runtime.Board.Now");
    }

    [TestMethod]
    public void TheDamageHook_NamesNoDictionaryAndAllocatesNothing()
    {
        var aura = Source(AuraHooksPath);

        Assert.IsFalse(Regex.IsMatch(aura, @"Dictionary<|new List<|new \w+\[|\.ToArray\(|Linq"), "the hook path is array reads");
    }

    [TestMethod]
    public void TheDamageHook_HandsTheBoostsToTheService_WhichDecidesWhatTheyDo()
    {
        var body = MethodBody(Source(HooksPath), "public static float ScaleDamage(");

        StringAssert.Contains(body, "auraMelee, auraCharge");
        Assert.IsFalse(body.Contains("Boosts."), "the hook only reads through AuraBoostsOf");
    }

    // ---- stamina ----

    [TestMethod]
    public void TheStaminaHook_ReadsTheTableOnlyAfterTheArmedFlag_AndCountsTheAnswersThatChangedARate()
    {
        var aura = Source(AuraHooksPath);
        var body = MethodBody(aura, "public static float RegenBoostOf(");

        Assert.IsTrue(body.IndexOf("IsArmed(AuraKind.StaminaRegen)") >= 0 && body.IndexOf("IsArmed(AuraKind.StaminaRegen)") < body.IndexOf(".Read("));
        StringAssert.Contains(body, "runtime.Live");
        StringAssert.Contains(body, ".Read(AuraKind.StaminaRegen, agent.Index, agent, runtime.Board.Now)");
        StringAssert.Contains(body, "CountStaminaBoost()");
    }

    [TestMethod]
    public void TheModule_SetsTheStaminaHook_SoStaminaNamesNoTroopRolesType()
    {
        StringAssert.Contains(Source(ModulePath), "StaminaHooks.RegenBoost = TroopRoleHooks.RegenBoostOf;");
    }

    [TestMethod]
    public void TheStaminaTicker_AsksTheHookOnlyOfASoldierWhoIsNotRunning()
    {
        var ticker = Source(TickerPath);

        StringAssert.Contains(ticker, "var boost = running ? 1f : StaminaHooks.RegenBoostOf(agent);");
        StringAssert.Contains(ticker, "StaminaService.IsBlocking(cell.Type1), held, boost)");
    }

    // ---- the mission ----

    [TestMethod]
    public void TheRuntime_ClearsTheBoostTableWhenAMissionEnds_SoNoAgentIsHeldAndNoBoostLeaks()
    {
        var runtime = Source(RuntimePath);
        var clear = MethodBody(runtime, "public void Clear()");

        StringAssert.Contains(runtime, "public AuraBoostTable<Agent> Boosts { get; } = new AuraBoostTable<Agent>();");
        StringAssert.Contains(clear, "Boosts.Clear();");
    }

    [TestMethod]
    public void TheMissionLogic_HandsThePulseTheMissionAtTheGate_SoItCanListenForTheBannerEvents()
    {
        var logic = Source(LogicPath);

        StringAssert.Contains(logic, "private readonly AuraPulse _pulse;");
        StringAssert.Contains(logic, "_pulse = new AuraPulse(runtime);");
        StringAssert.Contains(logic, "_pulse.GateOpened(Mission, _liveFrom);");
        Assert.IsFalse(logic.Contains("RallyPulse"), "one pulse, named for what it is");
    }

    [TestMethod]
    public void TheMissionEnd_ReadsTheAuraNumbersFromThePulse()
    {
        var end = Source(MissionEndPath);

        foreach (var read in new[] { "pulse.AuraSources", "pulse.AuraBearers", "pulse.AuraPulses", "pulse.AuraMorale", "pulse.AuraMaxStrength" })
            StringAssert.Contains(end, read);
    }

    [TestMethod]
    public void TheDriftRunner_AndThePulseBothWriteTheBoardsClock_FromTheSameFrame()
    {
        StringAssert.Contains(Source(SwayRunnerPath), "_runtime.Board.SetNow(now);");
        StringAssert.Contains(Source(PulsePath), "_runtime.Board.SetNow(now);");
    }

    [TestMethod]
    public void Tick_GivesTheSourcesNewPhasesOnce_AtTheBattlesFirstTick()
    {
        var body = MethodBody(Source(PulsePath), "public void Tick(");

        var first = body.IndexOf("if (float.IsNaN(_battleStart))");
        var restart = body.IndexOf("_book.Restart(now);");
        var admit = body.IndexOf("_book.Admit(");
        Assert.IsTrue(first >= 0 && restart > first && admit > restart, "the sources added during deployment are all overdue at the first tick: re-phase them before any is selected");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(body, @"_book\.Restart\(").Count);
    }
}
