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
        config.Troops["longbow"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Longbowman);
        config.Functions[TroopRoleFunction.Longbowman] = new TraitSet { Marksman = new MarksmanRow { RangePercent = 8f } };
        config.Troops["sharp"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.HybridArcher);
        config.Functions[TroopRoleFunction.HybridArcher] = new TraitSet { Marksman = new MarksmanRow { ReloadPercent = 10f, AccuracyPercent = 20f, RangePercent = 10f } };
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
        Assert.AreEqual(0f, p.AiShooterErrorWoRangeUpdate);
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

    // ---- the range percent (#1680) ----

    [TestMethod]
    public void ALongbowmanWithABowInHand_HasASmallerSumForTheRange_TheSameSumForTheShot_AndNothingElseChanges()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var p = Base();

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("longbow"), p, rangedInHand: true));

        Assert.AreEqual(0.01f, p.WeaponInaccuracy, "the weapon's own spread is not touched: it is the player's too");
        Assert.AreEqual(0.018f / 1.08f, p.WeaponInaccuracy + p.AiShooterError, 1e-7f, "the sum the engine's range reads");
        Assert.AreEqual(0.008f, p.AiShooterError + p.AiShooterErrorWoRangeUpdate, 1e-7f, "the sum the engine's shot adds: an AI soldier's shot is as wide as it was");
        Assert.IsTrue(p.AiShooterErrorWoRangeUpdate > 0f, "the engine's shot adds this value only when it is above zero");
        Assert.AreEqual(1f, p.ReloadSpeed);
        Assert.AreEqual(0.05f, p.AiRangerVerticalErrorMultiplier);
        Assert.AreEqual(0.02f, p.AiRangerHorizontalErrorMultiplier);
        Assert.AreEqual(0.15f, p.WeaponMaxMovementAccuracyPenalty);
        Assert.AreEqual(0.12f, p.WeaponMaxUnsteadyAccuracyPenalty);
    }

    [TestMethod]
    public void ALongbowmanWithAMeleeWeaponInHand_KeepsEveryEngineValue_BecauseTheEngineWritesAWideGripsInaccuracyToo()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var p = Base();

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("longbow"), p, rangedInHand: false));

        AssertUnchanged(p);
    }

    [TestMethod]
    public void AValueAnotherPassLeftInTheErrorTheRangeDoesNotRead_IsKept_AndTheShareIsAddedToIt()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var p = Base();
        p.AiShooterErrorWoRangeUpdate = 0.001f;

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("longbow"), p, rangedInHand: true));

        Assert.AreEqual(0.009f, p.AiShooterError + p.AiShooterErrorWoRangeUpdate, 1e-7f);
        Assert.AreEqual(0.018f / 1.08f, p.WeaponInaccuracy + p.AiShooterError, 1e-7f);
    }

    [TestMethod]
    public void AnAccuracyPercentAndARangePercent_StackByMultiplication_OnTheSumTheRangeReads()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var p = Base();

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("sharp"), p, rangedInHand: true));

        Assert.AreEqual(0.01f * 0.8f, p.WeaponInaccuracy, 1e-7f, "the accuracy percent alone");
        Assert.AreEqual(0.018f * 0.8f / 1.1f, p.WeaponInaccuracy + p.AiShooterError, 1e-7f);
        Assert.AreEqual(0.008f * 0.8f, p.AiShooterError + p.AiShooterErrorWoRangeUpdate, 1e-7f, "the shot keeps what the accuracy percent left");
        Assert.AreEqual(0.04f, p.AiRangerVerticalErrorMultiplier, Delta, "the accuracy percent alone");
        Assert.AreEqual(0.12f, p.WeaponMaxMovementAccuracyPenalty, Delta, "the accuracy percent alone");
    }

    [TestMethod]
    public void MarksmanOf_ALongbowmanHeldOutOfTheRange_KeepsBothAiErrorsAsTheAccuracyLeftThem_AndEveryOtherValueStillScales()
    {
        TroopRoleHooks.Runtime = NewRuntime();
        var p = Base();

        Assert.IsTrue(TroopRoleHooks.MarksmanOf(Troop("sharp"), p, rangedInHand: true, shiftRange: false));

        Assert.AreEqual(0.008f * 0.8f, p.AiShooterError, 1e-7f, "the range the probe reads before is the one without the range percent");
        Assert.AreEqual(0f, p.AiShooterErrorWoRangeUpdate, "no share moved");
        Assert.AreEqual(0.01f * 0.8f, p.WeaponInaccuracy, 1e-7f, "the accuracy percent still acts");
        Assert.AreEqual(0.12f, p.WeaponMaxMovementAccuracyPenalty, Delta, "the bow is in hand: the penalties still scale");
        Assert.AreEqual(0.096f, p.WeaponMaxUnsteadyAccuracyPenalty, Delta);
        Assert.AreEqual(0.04f, p.AiRangerVerticalErrorMultiplier, Delta, "the two ranger errors still scale");
        Assert.AreEqual(0.016f, p.AiRangerHorizontalErrorMultiplier, Delta);
        Assert.AreEqual(1.1f, p.ReloadSpeed, Delta, "the reload percent still acts");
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

/// <summary>Where the stat hook is called: once in each TAOM agent stat model, after the engine's own values are final and before the hero abilities' pass and stamina's. A mount gets its slow there and nothing else.</summary>
[TestClass]
public class MarksmanWiringTests
{
    private static string Body(string source, string signature)
    {
        var start = source.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "found " + signature);
        var end = source.IndexOf("\n    }", start, System.StringComparison.Ordinal);
        Assert.IsTrue(end > start, "the end of " + signature);
        return source.Substring(start, end - start);
    }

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
    public void ThePublicHook_GivesAMountItsSlowAlone_AndReadsTheWeaponInTheMainHandTheWayTheEngineDoes()
    {
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        StringAssert.Matches(hook, new System.Text.RegularExpressions.Regex(@"if \(!agent\.IsHuman\)\s+\{\s+SlowMount\(agent, properties\);\s+return;\s+\}"), "a mount has its slow (#1690) and no marksman's values");
        StringAssert.Contains(hook, "Scale(runtime!, marksman, properties, RangedInHand(agent), shiftRange: !ReferenceEquals(agent, _rangeHoldout));");
        StringAssert.Contains(hook, "var index = agent.GetPrimaryWieldedItemIndex();");
        StringAssert.Contains(hook, "var usage = index != EquipmentIndex.None ? agent.Equipment[index].CurrentUsageItem : null;");
        StringAssert.Contains(hook, "return usage != null && usage.IsRangedWeapon;");
    }

    [TestMethod]
    public void WhenTheGateOpens_TheMissionAsksOneStatUpdateOfEachMarksmanAlreadyOnTheField_AfterTheGateIsLive()
    {
        var logic = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs", stripComments: true);
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        var live = logic.IndexOf("_runtime.GoLive();", System.StringComparison.Ordinal);
        var refresh = logic.IndexOf("TroopRoleHooks.RefreshMarksmen(Mission.AllAgents);", System.StringComparison.Ordinal);
        Assert.IsTrue(live > 0 && refresh > live, "the hook answers only while the gate is live, so the update is asked after it opens");
        StringAssert.Contains(hook, "if (runtime == null || !runtime.Live)");
        StringAssert.Contains(hook, "if (agent != null && agent.IsHuman && agent.IsActive() && runtime.ProfileOf(agent.Character).Traits.Marksman != null)");
        StringAssert.Contains(hook, "agent.UpdateAgentProperties();");
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hook,
            @"Traits\.Marksman != null\)\s+Refresh\(runtime, agent, runtime\.ProfileOf\(agent\.Character\)\.Traits\.Marksman!\.RangePercent\);"),
            "the walk hands each marksman to Refresh, which holds the stat update: without this call no soldier built before the gate gets his values");
    }

    [TestMethod]
    public void TheRangePercent_MovesItsShareBetweenTheTwoAiErrors_InsideTheRangedInHandBlock_AndNowhereElse()
    {
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hook,
            @"if \(rangedInHand\)\s*\{[^}]*var shift = MarksmanMath\.RangeShift\(p\.WeaponInaccuracy, p\.AiShooterError, marksman\.RangePercent\);\s*p\.AiShooterError -= shift;\s*p\.AiShooterErrorWoRangeUpdate \+= shift;\s*\}"),
            "the three lines sit inside the block of the ranged-in-hand test, after the accuracy percent has acted");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(hook, @"MarksmanMath\.RangeShift\(").Count);
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(hook, @"AiShooterErrorWoRangeUpdate [-+*/]?= ").Count);
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(hook, @"p\.WeaponInaccuracy = ").Count, "the accuracy percent's line only: the range percent leaves the weapon's spread");
    }

    [TestMethod]
    public void WhenTheGateOpens_TheRangeIsReadBeforeAndAfterTheStatUpdate_ForALongbowmanWithAMissileWeaponInHand()
    {
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        var probe = hook.IndexOf("var probe = percent > 0f && runtime.Telemetry.WantsRangeProbe && RangedInHand(agent);", System.StringComparison.Ordinal);
        var before = hook.IndexOf("var before = probe ? agent.GetMissileRange() : 0f;", System.StringComparison.Ordinal);
        var update = hook.IndexOf("agent.UpdateAgentProperties();", System.StringComparison.Ordinal);
        var note = hook.IndexOf("runtime.Telemetry.NoteRange(before, agent.GetMissileRange(), percent,", System.StringComparison.Ordinal);
        Assert.IsTrue(probe > 0 && before > probe && update > before && note > update, "probe " + probe + ", before " + before + ", update " + update + ", note " + note);
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hook,
            @"NoteRange\(before, agent\.GetMissileRange\(\), percent, p\.WeaponInaccuracy \+ p\.AiShooterError,\s+agent\.Equipment\[agent\.GetPrimaryWieldedItemIndex\(\)\]\.GetModifiedMissileSpeedForCurrentUsage\(\)\);"),
            "the spread sum comes before the missile speed: swapped, the check line would judge the speed floor by the wrong numbers");
        Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(hook, @"agent\.UpdateAgentProperties\(\);").Count,
            "one in Refresh, the stat update of each marksman at the gate, and one in ProbeRangeAfterGate, the held-out update of a longbowman built after it");
    }

    [TestMethod]
    public void ALongbowmanBuiltAfterTheGate_IsReadFromOneUpdateWithoutHisRangePercent_ThenFromRefresh_AndTheHoldoutEndsEvenOnAThrow()
    {
        var hook = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Marksman.cs", stripComments: true);

        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hook,
            @"var marksman = runtime\.ProfileOf\(agent\.Character\)\.Traits\.Marksman;\s*if \(!runtime\.Live \|\| marksman == null \|\| !\(marksman\.RangePercent > 0f\)\)\s*return;\s*_rangeHoldout = agent;"),
            "no probe once the gate has closed, for a troop without the trait or without a range percent, and a NaN percent fails the test");
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hook,
            @"_rangeHoldout = agent;\s*try\s*\{\s*agent\.UpdateAgentProperties\(\);\s*\}\s*finally\s*\{\s*_rangeHoldout = null;\s*\}\s*Refresh\(runtime, agent, marksman\.RangePercent\);"),
            "the held-out update first, so Refresh's 'before' is the range without the percent and its own update puts the percent back");
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hook,
            @"if \(shiftRange\)\s*\{\s*var shift = MarksmanMath\.RangeShift\("),
            "the hold-out leaves out the range share alone: the accuracy percent and the two penalties still act");
    }

    [TestMethod]
    public void TheRuntime_OffersEachSoldierBuiltWhileLive_ClearsTheQueueWithTheMission_AndEveryLiveFrameRunsTheProbe()
    {
        var runtime = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs", stripComments: true);
        var ticker = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TeamBattleTicker.cs", stripComments: true);
        var runner = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/RangeProbeRunner.cs", stripComments: true);

        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(runtime,
            @"if \(own\.Marksman != null\)\s*RangeProbes\.Offer\(agent, agent\.Character, Live, own\.Marksman\.RangePercent, Telemetry\.WantsRangeProbe\);"),
            "Warm runs for every soldier built while the gate is live, and before it opens for the men already on the field, who Refresh reads; his character is his troop");
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(runtime,
            @"public void Clear\(\)\s*\{[^}]*RangeProbes\.Clear\(\);"), "the mission's end empties the queue and lifts a stand-down");
        StringAssert.Contains(Body(ticker, "public void TickHits(float now)"), "_ranges.Tick();",
            "the queue fills at every spawn while the gate is live, in any mode, so it drains on every live frame (TickHits), never behind the Battle mode test (RoleEffectWiringTests pins TickHits outside it)");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(ticker, @"_ranges\.Tick\(\);").Count, "one drain a frame");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs", stripComments: true),
            "snapshot.RangeStoodDown = runtime.RangeProbes.StoodDown;", "a stand-down reaches the check line, which then fails");
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(runner,
            @"var queue = _runtime\.RangeProbes;\s*if \(queue\.Count == 0\)\s*return;\s*try\s*\{\s*queue\.Tick\(this\);\s*\}\s*catch \(Exception ex\)\s*\{\s*queue\.StandDown\(\);"),
            "the runner drains the queue each frame, and a throw stands the queue down, so Warm queues no one for the rest of the mission");
        StringAssert.Contains(runner, "public bool Wanted => _runtime.Telemetry.WantsRangeProbe;");
        StringAssert.Contains(runner, "public bool IsAlive(Agent agent) => AgentSlotIdentity.IsCurrentOccupant(agent) && agent.IsActive();");
        StringAssert.Contains(runner, "public bool IsReady(Agent agent) => TroopRoleHooks.RangedInHand(agent);");
        StringAssert.Contains(runner, "public void Probe(Agent agent) => TroopRoleHooks.ProbeRangeAfterGate(_runtime, agent);");
    }

    [TestMethod]
    public void TheShippedRows_GiveOnlyTheLongbowmanARangePercent_AndPinTheOtherArcherRows()
    {
        var text = System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json"));
        var json = Newtonsoft.Json.Linq.JObject.Parse(text);
        var functions = (Newtonsoft.Json.Linq.JObject)json["functions"]!;
        var archer = Newtonsoft.Json.Linq.JObject.Parse("{ \"armorPiercing\": { \"share\": 0.05 }, \"marksman\": { \"reloadPercent\": 12 }, \"suppress\": { \"step\": 1.5, \"cap\": 4.5, \"seconds\": 6 } }");

        Assert.AreEqual(8.0, (double)functions["longbowman"]!["marksman"]!["rangePercent"]!, 1e-9);
        Assert.AreEqual(4.0, (double)functions["longbowman"]!["marksman"]!["reloadPercent"]!, 1e-9);
        Assert.AreEqual(0.12, (double)functions["longbowman"]!["armorPiercing"]!["share"]!, 1e-9);
        Assert.IsTrue(Newtonsoft.Json.Linq.JToken.DeepEquals(archer, functions["bowman"]), "the bowman row: " + functions["bowman"]);
        Assert.IsTrue(Newtonsoft.Json.Linq.JToken.DeepEquals(
            Newtonsoft.Json.Linq.JObject.Parse("{ \"armorPiercing\": { \"share\": 0.03 }, \"marksman\": { \"reloadPercent\": 4 }, \"might\": { \"meleePercent\": 10 }, \"suppress\": { \"step\": 1.5, \"cap\": 4.5, \"seconds\": 6 } }"), functions["hybrid_archer"]),
            "the hybrid archer row (#1681): a weaker shot than the archer, a stronger blow: " + functions["hybrid_archer"]);
        Assert.IsTrue(Newtonsoft.Json.Linq.JToken.DeepEquals(
            Newtonsoft.Json.Linq.JObject.Parse("{ \"stamina\": { \"pool\": 1.15, \"regen\": 1.1 }, \"marksman\": { \"reloadPercent\": 10 }, \"suppress\": { \"step\": 1.5, \"cap\": 4.5, \"seconds\": 6 }, \"unsteady\": { \"chance\": 0.1, \"morale\": 5, \"fearPercent\": 25, \"meleePercent\": 10, \"seconds\": 6 } }"), functions["horse_archer"]),
            "the horse archer row: " + functions["horse_archer"]);
        var named = json.Descendants().OfType<Newtonsoft.Json.Linq.JProperty>().Where(p => p.Name == "rangePercent").Select(p => p.Path).ToArray();
        CollectionAssert.AreEqual(new[] { "functions.longbowman.marksman.rangePercent" }, named,
            "the request is for longbowmen only: no other function, no override and not the assassins' ranged row carries the member");
    }

    [TestMethod]
    public void TheShippedRows_GiveTheThreeFunctionsThatHadNothingATraitOfTheirOwn()
    {
        var text = System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json"));
        var json = Newtonsoft.Json.Linq.JObject.Parse(text);
        var functions = (Newtonsoft.Json.Linq.JObject)json["functions"]!;

        Assert.AreEqual(0.05, (double)functions["bowman"]!["armorPiercing"]!["share"]!, 1e-9);
        Assert.IsTrue((double)functions["bowman"]!["armorPiercing"]!["share"]! < (double)functions["crossbowman"]!["armorPiercing"]!["share"]!, "a bow pierces less than a crossbow");
        Assert.AreEqual(12.0, (double)functions["bowman"]!["marksman"]!["reloadPercent"]!, 1e-9);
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
