using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;
using TroopTier = TAOM.Adapters.TroopTier;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The second step of the roles trial (#1652 slice 4): 60 Gundabad troops that the shipped Last Stand entry covers against 180 Rohirrim, so the team board
/// reads the player's side as outnumbered and a dynamic rule changes blows. Which step exists and when it is armed, the armies, and the pure rule that turns
/// the counts of one battle into a pass or a fail. The ids of the armies are test data and live in the trial roster.
/// </summary>
[TestClass]
public class RolesOutnumberedRulesTests
{
    private const string Step = "roles_outnumbered";
    private const string Other = "roles_battle";

    private static XDocument Troops(string file) => XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file));

    private static IEnumerable<XElement> TroopRows(string file) => Troops(file).Descendants("NPCCharacter");

    private static JObject Generated() =>
        (JObject)JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))["troops"]!;

    private static OutnumberedReading Working(Action<TroopRoleSnapshot, float[], bool[]>? change = null)
    {
        var snapshot = new TroopRoleSnapshot
        {
            Calls = 900, Seconds = 118.4, Might = 3, Resist = 40, Dynamic = 25, BoardTicks = 236, NerveHeld = 0, Scaled = 80,
        };
        var ratio = new[] { 2.95f };
        var live = new[] { true };
        change?.Invoke(snapshot, ratio, live);
        return new OutnumberedReading(live[0], snapshot, ratio[0]);
    }

    private static RolesFight Fight() => new(94.5f, true, 61, 11, 180, 90, 1);

    // ---- the row ----

    [TestMethod]
    public void TheStep_IsKnownByName_NeedsNoOtherStep_AndHasTheBudgetOfItsWatch()
    {
        var row = RolesTrialRows.Rows.Single(r => r.Name == Step);

        Assert.AreEqual(Step, RolesTrialRows.Outnumbered);
        Assert.AreEqual(0, row.Requires.Count);
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
        CollectionAssert.AreEqual(new[] { Step }, chosen.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == Step));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step), "a run with no step list does not arm it");
    }

    [TestMethod]
    public void TheRowsBudget_CoversTheLongestRunOfTheStepAndTenSecondsMore()
    {
        var longest = OutnumberedTrialRules.BattleWaitSeconds + OutnumberedTrialRules.DeploySeconds + OutnumberedTrialRules.WatchLimitSeconds + OutnumberedTrialRules.ReadEverySeconds;

        var budget = RolesTrialRows.Rows.Single(r => r.Name == Step).BudgetSeconds;

        Assert.IsTrue(budget >= longest + 10f, budget + " s for a run of up to " + longest + " s");
    }

    [TestMethod]
    public void TheWatch_IsAboutTwoMinutes_AsTheBriefSays()
    {
        Assert.AreEqual(120f, OutnumberedTrialRules.WatchLimitSeconds);
    }

    [TestMethod]
    public void ARunWithNoStepList_DoesNotArmTheStep()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(null, out var steps, out var error), error);

        Assert.IsFalse(steps.Any(s => s.Name == Step));
    }

    [DataTestMethod]
    [DataRow("roles_outnumbered")]
    [DataRow(" ROLES_OUTNUMBERED , Enter ")]
    [DataRow("enter,roles_outnumbered")]
    public void TheStep_RunsAloneOrWithEnter(string list)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(list, out var steps, out var error), error);

        Assert.AreEqual(Step, steps.Last().Name);
        Assert.IsTrue(steps.Count <= 2);
    }

    // ---- no sharing ----

    [DataTestMethod]
    [DataRow("roles_battle,roles_outnumbered", "roles_outnumbered")]
    [DataRow("enter,roles_outnumbered,roles_battle", "roles_outnumbered")]
    public void TheTwoRolesSteps_CannotShareABattle_AndTheSecondInTheTablesOrderIsNamed(string list, string named)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error));

        Assert.AreEqual(0, steps.Count);
        StringAssert.Contains(error, "a roles step runs with 'enter' only");
        StringAssert.Contains(error, "'" + named + "'");
    }

    [DataTestMethod]
    [DataRow("enter,fly,roles_outnumbered", "fly")]
    [DataRow("roles_outnumbered,hero_falls", "hero_falls")]
    [DataRow("refuse_in_deployment,enter,roles_outnumbered", "refuse_in_deployment")]
    public void TheStep_BesideAStepOtherThanEnter_IsRefused_NamingThatStep(string list, string other)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error));

        Assert.AreEqual(0, steps.Count);
        StringAssert.Contains(error, "'" + other + "'");
    }

    [DataTestMethod]
    [DataRow("enter,crew_mumakil,roles_outnumbered")]
    [DataRow("roles_outnumbered,stamina_gate")]
    [DataRow("enter,spider_gaits,roles_outnumbered")]
    [DataRow("warg_gaits,enter,roles_outnumbered")]
    [DataRow("advance_throwers,roles_outnumbered")]
    public void TheStep_BesideAnotherFeaturesBattleStep_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out _));

        Assert.AreEqual(0, steps.Count);
    }

    [TestMethod]
    public void StepThatCannotShareARolesBattle_NamesTheOtherRolesStep_InEitherOrder()
    {
        Assert.AreEqual(Step, RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Other, Step }));
        Assert.AreEqual(Other, RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step, Other }));
        Assert.AreEqual(Step, RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", Other, Step }));
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", Step }));
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step }));
        Assert.AreEqual("fly", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", "fly", Step }));
    }

    [DataTestMethod]
    [DataRow("roles_outnumbered", true, true, false)]
    [DataRow("roles_battle", true, false, true)]
    [DataRow("enter, ROLES_OUTNUMBERED", true, true, false)]
    [DataRow("enter,fly", false, false, false)]
    [DataRow("roles_outnumbered2", false, false, false)]
    [DataRow(null, false, false, false)]
    public void NamedIn_TellsWhichRolesStepAListNames(string? steps, bool any, bool outnumbered, bool battle)
    {
        Assert.AreEqual(any, RolesTrialRows.NamedIn(steps), steps);
        Assert.AreEqual(outnumbered, RolesTrialRows.OutnumberedNamedIn(steps), steps);
        Assert.AreEqual(battle, RolesTrialRows.BattleNamedIn(steps), steps);
    }

    // ---- the armies ----

    [TestMethod]
    public void TheStep_FieldsSixtyGundabadAndOneHundredEightyRohan_AndNoOtherArmy()
    {
        foreach (var steps in new[] { Step, "enter," + Step, " Roles_Outnumbered " })
        {
            Assert.AreEqual(60, SeatTrialRoster.PlayerFor(steps).Sum(g => g.Count), steps);
            Assert.AreEqual(180, SeatTrialRoster.EnemyFor(steps).Sum(g => g.Count), steps);
            CollectionAssert.AreEqual(SeatTrialRoster.OutnumberedPlayer.ToArray(), SeatTrialRoster.PlayerFor(steps).ToArray(), steps);
            CollectionAssert.AreEqual(SeatTrialRoster.OutnumberedEnemy.ToArray(), SeatTrialRoster.EnemyFor(steps).ToArray(), steps);
        }
    }

    [TestMethod]
    public void TheEnemy_IsThreeToOne_AndTheBattleRostersAreUnchanged()
    {
        Assert.AreEqual(3.0, SeatTrialRoster.OutnumberedEnemy.Sum(g => g.Count) / (double)SeatTrialRoster.OutnumberedPlayer.Sum(g => g.Count), 1e-9);
        CollectionAssert.AreEqual(SeatTrialRoster.RolesPlayer.ToArray(), SeatTrialRoster.PlayerFor(Other).ToArray());
        CollectionAssert.AreEqual(SeatTrialRoster.RolesEnemy.ToArray(), SeatTrialRoster.EnemyFor(Other).ToArray());
        Assert.AreEqual(150, SeatTrialRoster.RolesPlayer.Sum(g => g.Count));
        Assert.AreEqual(150, SeatTrialRoster.RolesEnemy.Sum(g => g.Count));
    }

    [TestMethod]
    public void ThePlayersArmy_IsThirtyGuardsAndThirtyBerserkers()
    {
        var counts = SeatTrialRoster.OutnumberedPlayer.ToDictionary(g => g.Id, g => g.Count);

        CollectionAssert.AreEquivalent(new[] { "gundabad_bolgs_ironfang", "gundabad_veteran_berserker" }, counts.Keys.ToArray());
        Assert.AreEqual(30, counts["gundabad_bolgs_ironfang"]);
        Assert.AreEqual(30, counts["gundabad_veteran_berserker"]);
    }

    [TestMethod]
    public void TheEnemy_IsAboutOneHundredThirtySwordsmenAndFiftyBowmen_OfTheRolesBattlesOwnIds()
    {
        var counts = SeatTrialRoster.OutnumberedEnemy.ToDictionary(g => g.Id, g => g.Count);

        CollectionAssert.AreEquivalent(new[] { "rohan_edoras_veteran_swordsman", "rohan_eastfold_veteran_bowman" }, counts.Keys.ToArray());
        Assert.AreEqual(130, counts["rohan_edoras_veteran_swordsman"]);
        Assert.AreEqual(50, counts["rohan_eastfold_veteran_bowman"]);
        foreach (var id in counts.Keys)
            Assert.IsTrue(SeatTrialRoster.RolesEnemy.Any(g => g.Id == id), id + " is one of the ids the roles battle already uses");
    }

    [TestMethod]
    public void TheStep_IsOfGundabadAgainstTheCultureOfTheRohirrim()
    {
        Assert.AreEqual("gundabad", SeatTrialRoster.PlayerCultureFor(Step));
        Assert.AreEqual("vlandia", SeatTrialRoster.EnemyCultureFor("enter," + Step));
    }

    [TestMethod]
    public void EveryTroopOfBothArmies_IsAnNpcCharacterOfItsFile_OfTheCultureOfItsSide()
    {
        var gundabad = TroopRows("troops_gundabad.xml").ToDictionary(n => (string)n.Attribute("id")!);
        var rohan = TroopRows("troops_rohan.xml").ToDictionary(n => (string)n.Attribute("id")!);
        Assert.IsTrue(gundabad.Count > 10 && rohan.Count > 10, "the scan found both files (a floor, so an empty read cannot pass)");

        foreach (var group in SeatTrialRoster.OutnumberedPlayer)
        {
            Assert.IsTrue(gundabad.ContainsKey(group.Id), group.Id + " is not in troops_gundabad.xml");
            Assert.AreEqual("Culture." + SeatTrialRoster.RolesPlayerCulture, (string?)gundabad[group.Id].Attribute("culture"), group.Id);
        }

        foreach (var group in SeatTrialRoster.OutnumberedEnemy)
        {
            Assert.IsTrue(rohan.ContainsKey(group.Id), group.Id + " is not in troops_rohan.xml");
            Assert.AreEqual("Culture." + SeatTrialRoster.RolesEnemyCulture, (string?)rohan[group.Id].Attribute("culture"), group.Id);
        }
    }

    [TestMethod]
    public void EachTroop_HasTheRoleTheBriefNamesInTheGeneratedFile()
    {
        var generated = Generated();
        Assert.IsTrue(generated.Count > 100, "the scan found the generated file (a floor, so an empty read cannot pass)");

        Assert.AreEqual("shieldbearer", (string?)generated["gundabad_bolgs_ironfang"]?["function"]);
        Assert.AreEqual("berserker", (string?)generated["gundabad_veteran_berserker"]?["function"]);
        Assert.AreEqual("line", (string?)generated["rohan_edoras_veteran_swordsman"]?["function"]);
        Assert.AreEqual("bowman", (string?)generated["rohan_eastfold_veteran_bowman"]?["function"]);
    }

    [TestMethod]
    public void TheEnemyIsFootOnly_NoTroopOfItCarriesAHorse()
    {
        var rohan = TroopRows("troops_rohan.xml").ToDictionary(n => (string)n.Attribute("id")!);

        foreach (var group in SeatTrialRoster.OutnumberedEnemy)
        {
            Assert.AreNotEqual("Cavalry", (string?)rohan[group.Id].Attribute("default_group"), group.Id);
            Assert.IsFalse(rohan[group.Id].Descendants("equipment").Any(e => (string?)e.Attribute("slot") == "Horse"), group.Id + " carries a horse");
        }
    }

    [TestMethod]
    public void TheShippedLastStandEntry_CoversBothOfTheTwoFunctions_AtARatioThreeToOneReaches()
    {
        var hand = JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json")));
        var entries = (JArray)hand["cultures"]!["gundabad"]!["conditional"]!;

        var lastStand = entries.OfType<JObject>().Single(e => e["when"]?["outnumbered"] != null);

        Assert.IsTrue((double)lastStand["when"]!["outnumbered"]! <= 3.0, "a 3 to 1 field reaches it");
        CollectionAssert.IsSubsetOf(new[] { "shieldbearer", "berserker" }, lastStand["functions"]!.Select(f => (string)f!).ToArray());
        Assert.IsNotNull(lastStand["traits"]!["resist"], "an entry with a resist is what makes the dynamic count rise");
    }

    [TestMethod]
    public void BothTroopsAreAtOrAboveTheNeverRoutTier_SoARoutOrNoneInThisBattleShowsNothingAboutLastStand()
    {
        var gundabad = TroopRows("troops_gundabad.xml").ToDictionary(n => (string)n.Attribute("id")!);
        var doctrines = JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "culture_doctrine", "culture_doctrines.json")));
        var from = (int)doctrines["doctrines"]!["gundabad"]!["morale"]!["neverRoutFromTier"]!;

        foreach (var group in SeatTrialRoster.OutnumberedPlayer)
            Assert.IsTrue(TroopTier.FromLevel(int.Parse((string)gundabad[group.Id].Attribute("level")!, CultureInfo.InvariantCulture)) >= from, group.Id);
    }

    [TestMethod]
    public void Missing_RefusesTheStart_ForEachIdOfEitherArmy_AndForEachCulture()
    {
        foreach (var group in SeatTrialRoster.OutnumberedPlayer.Concat(SeatTrialRoster.OutnumberedEnemy))
        {
            var missing = SeatTrialRoster.Missing(_ => true, id => id != group.Id, Step);

            CollectionAssert.Contains(missing.ToList(), "character:" + group.Id);
            Assert.AreEqual(1, missing.Count, group.Id);
        }

        CollectionAssert.AreEquivalent(new[] { "culture:gundabad" }, SeatTrialRoster.Missing(c => c != "gundabad", _ => true, Step).ToArray());
        CollectionAssert.AreEquivalent(new[] { "culture:vlandia" }, SeatTrialRoster.Missing(c => c != "vlandia", _ => true, "enter," + Step).ToArray());
    }

    [TestMethod]
    public void Missing_AsksForNoneOfTheOtherRolesBattlesTroops()
    {
        var characters = new List<string>();

        SeatTrialRoster.Missing(_ => true, id => { characters.Add(id); return true; }, Step);

        CollectionAssert.DoesNotContain(characters, "gundabad_grunt");
        CollectionAssert.DoesNotContain(characters, "rohan_eastemnet_elite_lancer");
        CollectionAssert.Contains(characters, SeatTrialRoster.Hero);
    }

    // ---- the pass rule ----

    [TestMethod]
    public void AWorkingBattle_Passes()
    {
        var reading = Working();

        Assert.IsNull(OutnumberedTrialRules.FirstUnmet(reading));
        Assert.IsTrue(OutnumberedTrialRules.Passes(reading));
    }

    [TestMethod]
    public void ABattleWhereNobodyHeldHisNerve_StillPasses_BecauseHeldIsReportedNotRequired()
    {
        var reading = Working((s, _, _) =>
        {
            s.NerveHeld = 0;
            s.Might = 0;
            s.Resist = 0;
            s.Scaled = 0;
        });

        Assert.IsTrue(OutnumberedTrialRules.Passes(reading));
    }

    [DataTestMethod]
    [DataRow("live")]
    [DataRow("calls")]
    [DataRow("board_ticks")]
    [DataRow("player_ratio")]
    [DataRow("dynamic")]
    public void EachRequirement_BrokenAlone_FailsAndIsNamed(string requirement)
    {
        var reading = requirement switch
        {
            "live" => Working((_, _, live) => live[0] = false),
            "calls" => Working((s, _, _) => s.Calls = 0),
            "board_ticks" => Working((s, _, _) => s.BoardTicks = 0),
            "player_ratio" => Working((_, ratio, _) => ratio[0] = 1.99f),
            _ => Working((s, _, _) => s.Dynamic = 0),
        };

        Assert.AreEqual(requirement, OutnumberedTrialRules.FirstUnmet(reading));
        Assert.IsFalse(OutnumberedTrialRules.Passes(reading));
    }

    [DataTestMethod]
    [DataRow("calls")]
    [DataRow("board_ticks")]
    [DataRow("dynamic")]
    public void ANegativeCount_Fails_EvenWhereTheOthersAreLarge(string name)
    {
        var reading = name switch
        {
            "calls" => Working((s, _, _) => s.Calls = -1),
            "board_ticks" => Working((s, _, _) => s.BoardTicks = -3),
            _ => Working((s, _, _) => s.Dynamic = -1),
        };

        Assert.AreEqual(name, OutnumberedTrialRules.FirstUnmet(reading));
    }

    [TestMethod]
    public void ARatioThatIsNotANumber_Fails_AndTheRatioOfTwoPasses()
    {
        Assert.AreEqual("player_ratio", OutnumberedTrialRules.FirstUnmet(Working((_, ratio, _) => ratio[0] = float.NaN)));
        Assert.AreEqual("player_ratio", OutnumberedTrialRules.FirstUnmet(Working((_, ratio, _) => ratio[0] = float.NegativeInfinity)));
        Assert.AreEqual("player_ratio", OutnumberedTrialRules.FirstUnmet(Working((_, ratio, _) => ratio[0] = -3f)));
        Assert.IsNull(OutnumberedTrialRules.FirstUnmet(Working((_, ratio, _) => ratio[0] = 2.0f)));
        Assert.AreEqual(2f, OutnumberedTrialRules.RequiredRatio);
    }

    [TestMethod]
    public void WhenSeveralRequirementsFail_TheFirstInTheBriefsOrderIsNamed()
    {
        var allBroken = Working((s, ratio, live) =>
        {
            live[0] = false;
            s.Calls = 0;
            s.BoardTicks = 0;
            ratio[0] = 0f;
            s.Dynamic = 0;
        });
        Assert.AreEqual("live", OutnumberedTrialRules.FirstUnmet(allBroken));

        var noCalls = Working((s, ratio, _) =>
        {
            s.Calls = 0;
            s.BoardTicks = 0;
            ratio[0] = 0f;
            s.Dynamic = 0;
        });
        Assert.AreEqual("calls", OutnumberedTrialRules.FirstUnmet(noCalls));

        var noTicks = Working((s, ratio, _) =>
        {
            s.BoardTicks = 0;
            ratio[0] = 0f;
            s.Dynamic = 0;
        });
        Assert.AreEqual("board_ticks", OutnumberedTrialRules.FirstUnmet(noTicks));

        var lowRatio = Working((s, ratio, _) =>
        {
            ratio[0] = 1f;
            s.Dynamic = 0;
        });
        Assert.AreEqual("player_ratio", OutnumberedTrialRules.FirstUnmet(lowRatio));
    }

    // ---- the facts ----

    [TestMethod]
    public void TheFacts_AreTheBriefsKeysInTheBriefsOrder()
    {
        var facts = OutnumberedTrialRules.Facts(Working(), Fight());

        Assert.AreEqual(
            "live=true calls=900 dynamic=25 might=3 resist=40 player_ratio=2.95 board_ticks=236 held=0 seconds=118.4"
            + " watched=94.5 ended=loss allies_start=61 allies_left=11 enemies_start=180 enemies_left=90 pictures=1",
            facts);
    }

    [TestMethod]
    public void AFailedStepsFacts_StartWithItsWhy_AndKeepEveryNumber()
    {
        var facts = OutnumberedTrialRules.Facts(Working((_, ratio, _) => ratio[0] = 1.5f), Fight());

        StringAssert.StartsWith(facts, "why=player_ratio live=true calls=900 dynamic=25 ");
        StringAssert.Contains(facts, " player_ratio=1.50 ");
    }

    [TestMethod]
    public void APassedStepsFacts_CarryNoWhy()
    {
        Assert.IsFalse(OutnumberedTrialRules.Facts(Working(), Fight()).Contains("why="));
    }

    [TestMethod]
    public void TheFacts_OfANotLiveBattle_SayLiveFalse()
    {
        StringAssert.StartsWith(OutnumberedTrialRules.Facts(Working((_, _, live) => live[0] = false), Fight()), "why=live live=false ");
    }

    [TestMethod]
    public void ARatioOrSecondsThatIsNotANumber_ReadsNanInTheFacts_AndNeverNaN()
    {
        var facts = OutnumberedTrialRules.Facts(Working((s, ratio, _) =>
        {
            ratio[0] = float.NaN;
            s.Seconds = double.NaN;
        }), Fight());

        StringAssert.Contains(facts, " player_ratio=nan ");
        StringAssert.Contains(facts, " seconds=nan ");
    }

    [TestMethod]
    public void HeldIsReported_WhenTheBattleHeldSomeNerve()
    {
        var facts = OutnumberedTrialRules.Facts(Working((s, _, _) => s.NerveHeld = 7), Fight());

        StringAssert.Contains(facts, " held=7 ");
    }

    [TestMethod]
    public void TheFacts_UseTheInvariantCulture()
    {
        var before = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");

            var facts = OutnumberedTrialRules.Facts(Working(), Fight());

            StringAssert.Contains(facts, "player_ratio=2.95");
            StringAssert.Contains(facts, "seconds=118.4");
            StringAssert.Contains(facts, "watched=94.5");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void TheLineAStepWrites_HoldsTheBriefsKeysInOrder_AfterTheStepAndResultWords()
    {
        var line = SeatTrialRules.Line(Step, true, OutnumberedTrialRules.Facts(Working(), Fight()));

        StringAssert.Matches(line, new Regex(@"^\[SeatTrial\] step=roles_outnumbered result=PASS live=(true|false) calls=\d+ dynamic=\d+ might=\d+ resist=\d+ player_ratio=\S+ board_ticks=\d+ held=\d+ seconds=\S+ watched=\S+ ended=(loss|budget) allies_start=\d+ allies_left=\d+ enemies_start=\d+ enemies_left=\d+ pictures=\d+$"));
    }

    // ---- the watch and the picture ----

    [TestMethod]
    public void TheWatchIsOver_AtTheLimit_OrWhenTheOwnSideLostEightyPercent_OrTheEnemySeventy()
    {
        Assert.IsFalse(OutnumberedTrialRules.WatchIsOver(10f, 0.1f, 0.2f));
        Assert.IsFalse(OutnumberedTrialRules.WatchIsOver(OutnumberedTrialRules.WatchLimitSeconds - 0.1f, 0.79f, 0.69f));
        Assert.IsTrue(OutnumberedTrialRules.WatchIsOver(OutnumberedTrialRules.WatchLimitSeconds, 0f, 0f));
        Assert.IsTrue(OutnumberedTrialRules.WatchIsOver(30f, 0.8f, 0f));
        Assert.IsTrue(OutnumberedTrialRules.WatchIsOver(30f, 0f, 0.7f));
        Assert.IsFalse(OutnumberedTrialRules.WatchIsOver(30f, 0.7f, 0f), "the own side may lose 70 percent and the watch goes on");
    }

    [TestMethod]
    public void TheWatch_ALossThatIsNotANumber_NeverEndsIt_AndATimeThatIsNotANumberDoes()
    {
        Assert.IsFalse(OutnumberedTrialRules.WatchIsOver(10f, float.NaN, float.NaN));
        Assert.IsTrue(OutnumberedTrialRules.WatchIsOver(float.NaN, 0f, 0f));
    }

    [TestMethod]
    public void ThePicture_IsDueOnceTheMeleeIsOn_OrAtTheLatestTime_AndATimeThatIsNotANumberIsDue()
    {
        Assert.IsFalse(OutnumberedTrialRules.PictureDue(10f, 39));
        Assert.IsTrue(OutnumberedTrialRules.PictureDue(10f, OutnumberedTrialRules.PictureCalls));
        Assert.IsTrue(OutnumberedTrialRules.PictureDue(OutnumberedTrialRules.PictureLatestSeconds, 0));
        Assert.IsFalse(OutnumberedTrialRules.PictureDue(OutnumberedTrialRules.PictureLatestSeconds - 0.1f, -5));
        Assert.IsTrue(OutnumberedTrialRules.PictureDue(float.NaN, 0));
    }

    [TestMethod]
    public void Highest_KeepsTheLargestNumber_AndNeverTakesANotANumber()
    {
        Assert.AreEqual(3f, OutnumberedTrialRules.Highest(float.NaN, 3f));
        Assert.AreEqual(3f, OutnumberedTrialRules.Highest(3f, 2.5f));
        Assert.AreEqual(3.5f, OutnumberedTrialRules.Highest(3f, 3.5f));
        Assert.AreEqual(3f, OutnumberedTrialRules.Highest(3f, float.NaN));
        Assert.IsTrue(float.IsNaN(OutnumberedTrialRules.Highest(float.NaN, float.NaN)));
    }

    [TestMethod]
    public void ThePictureName_IsOneTheRunnerTurnsIntoAPng()
    {
        StringAssert.Matches(OutnumberedTrialRules.Picture, new Regex(@"^hud_[a-z_]+\.bmp$"));
        Assert.AreEqual("hud_roles_outnumbered.bmp", OutnumberedTrialRules.Picture);
    }

    [TestMethod]
    public void LossAndTheReadingCadence_AreTheRolesBattlesOwn()
    {
        Assert.AreEqual(0.3f, RolesTrialRules.Loss(100, 70), 1e-6f);
        Assert.AreEqual(RolesTrialRules.ReadEverySeconds, OutnumberedTrialRules.ReadEverySeconds);
    }
}
