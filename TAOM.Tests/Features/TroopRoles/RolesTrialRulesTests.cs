using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The roles step of the command trial (#1649): which step exists and when it is armed, the armies it fields, and the rule that turns
/// the Troop Roles counts of one battle into a pass or a fail. The ids of the armies are test data and live in the trial roster.
/// </summary>
[TestClass]
public class RolesTrialRulesTests
{
    private const string Step = "roles_battle";

    private static readonly (string Id, string Function)[] PlayerRoles =
    {
        ("gundabad_grunt", "shock"),
        ("gundabad_sword_warrior", "shock"),
        ("gundabad_veteran_berserker", "berserker"),
        ("gundabad_bolgs_ironfang", "shieldbearer"),
        ("gundabad_brute", "line"),
        ("gundabad_veteran_spear_warrior", "pike"),
        ("gundabad_archer", "bowman"),
        ("gundabad_tracker", "beast_rider"),
    };

    private static XDocument Troops(string file) => XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file));

    private static IEnumerable<XElement> TroopRows(string file) => Troops(file).Descendants("NPCCharacter");

    private static JObject Generated() =>
        (JObject)JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))["troops"]!;

    private static RolesReading Working(Action<TroopRoleSnapshot, bool[]>? change = null)
    {
        var snapshot = new TroopRoleSnapshot
        {
            Calls = 900, Seconds = 148.5, Scaled = 120, Charge = 80, Bonus = 30, Weak = 0, Might = 7, Resist = 5, WardRolls = 40, Warded = 9,
            KnockdownRolls = 25, Knockdowns = 6, Pierced = 4, RallyAllies = 12, RallySlowestMs = 1.2345, RallySlowestAt = 61.04, Dynamic = 3, KnockResisted = 12, StaggerResisted = 3, FearResisted = 8, SwayDeaths = 31, DriftVisits = 240, Shaken = 87, RageBlows = 19, AuraSources = 4, AuraMeleeBlows = 33, AuraChargeBlows = 5, SetBlows = 11, Rears = 3, ReachKnockbacks = 5, NonTipBlows = 2, RearRolls = 8, Placed = 150, Commanders = 1,
        };
        var live = new[] { true };
        change?.Invoke(snapshot, live);
        return new RolesReading(live[0], snapshot);
    }

    private static RolesFight Fight() => new(142f, false, 151, 120, 150, 98, 2);

    // ---- the rows ----

    [TestMethod]
    public void TheRolesStep_IsKnownByName_NeedsNoOtherStep_AndHasTheBudgetOfItsWatch()
    {
        var row = RolesTrialRows.Rows.Single(r => r.Name == Step);

        Assert.AreEqual(Step, row.Name);
        Assert.AreEqual(Step, RolesTrialRows.Battle);
        Assert.AreEqual(0, row.Requires.Count);
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var chosen, out var error), error);
        CollectionAssert.AreEqual(new[] { Step }, chosen.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == Step));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step), "a run with no step list does not arm it");
    }

    [TestMethod]
    public void TheRowsBudget_CoversTheLongestRunOfTheStepAndTenSecondsMore()
    {
        var longest = RolesTrialRules.BattleWaitSeconds + RolesTrialRules.StartPictureSeconds + RolesTrialRules.WatchLimitSeconds + RolesTrialRules.ReadEverySeconds;

        var budget = RolesTrialRows.Rows.Single(r => r.Name == Step).BudgetSeconds;
        Assert.IsTrue(budget >= longest + 10f, budget + " s for a run of up to " + longest + " s");
    }

    [TestMethod]
    public void ARunWithNoStepList_DoesNotArmTheRolesStep()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(null, out var steps, out var error), error);

        Assert.IsFalse(steps.Any(s => s.Name == Step));
    }

    [DataTestMethod]
    [DataRow("enter,roles_battle")]
    [DataRow(" ROLES_BATTLE , Enter ")]
    public void TheRolesStep_RunsAloneOrWithEnter(string list)
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(list, out var steps, out var error), error);

        CollectionAssert.AreEqual(new[] { "enter", Step }, steps.Select(s => s.Name).ToArray());
    }

    [DataTestMethod]
    [DataRow("enter,fly,roles_battle", "fly")]
    [DataRow("enter,roles_battle,hero_falls", "hero_falls")]
    [DataRow("refuse_in_deployment,enter,roles_battle", "refuse_in_deployment")]
    public void TheRolesStep_BesideAStepOtherThanEnter_IsRefused_NamingThatStep(string list, string other)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error));

        Assert.AreEqual(0, steps.Count);
        StringAssert.Contains(error, "a roles step runs with 'enter' only");
        StringAssert.Contains(error, "'" + other + "'");
    }

    [DataTestMethod]
    [DataRow("enter,crew_mumakil,roles_battle")]
    [DataRow("roles_battle,stamina_gate")]
    [DataRow("enter,spider_gaits,roles_battle")]
    [DataRow("warg_gaits,enter,roles_battle")]
    public void TheRolesStep_BesideAnotherFeaturesBattleStep_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out _));

        Assert.AreEqual(0, steps.Count);
    }

    [TestMethod]
    public void StepThatCannotShareARolesBattle_IsTheFirstStepThatIsNeitherEnterNorRoles()
    {
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step }));
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", Step }));
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", "fly" }), "no roles step, no rule");
        Assert.AreEqual("fly", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", "fly", Step }));
        Assert.AreEqual("stamina_gate", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step, "stamina_gate", "fly" }));
    }

    [DataTestMethod]
    [DataRow("roles_battle", true)]
    [DataRow(" Enter , ROLES_BATTLE ", true)]
    [DataRow("enter,fly", false)]
    [DataRow("roles_battles", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void NamedIn_FindsTheStepInAnyCaseWithBlanks(string? steps, bool expected)
    {
        Assert.AreEqual(expected, RolesTrialRows.NamedIn(steps), steps);
    }

    // ---- the armies ----

    [TestMethod]
    public void ARolesList_FieldsOneHundredFiftyGundabadAndOneHundredFiftyRohan_AndNoOtherArmy()
    {
        foreach (var steps in new[] { Step, "enter,roles_battle", " Roles_Battle " })
        {
            Assert.AreEqual(150, SeatTrialRoster.PlayerFor(steps).Sum(g => g.Count), steps);
            Assert.AreEqual(150, SeatTrialRoster.EnemyFor(steps).Sum(g => g.Count), steps);
            CollectionAssert.AreEqual(SeatTrialRoster.RolesPlayer.ToArray(), SeatTrialRoster.PlayerFor(steps).ToArray(), steps);
            CollectionAssert.AreEqual(SeatTrialRoster.RolesEnemy.ToArray(), SeatTrialRoster.EnemyFor(steps).ToArray(), steps);
        }
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("enter,fly")]
    [DataRow("enter,crew_mumakil")]
    [DataRow("stamina_gate")]
    [DataRow("advance_throwers")]
    public void AListWithNoRolesStep_FieldsNoRolesArmy(string? steps)
    {
        Assert.IsFalse(SeatTrialRoster.PlayerFor(steps).Any(g => SeatTrialRoster.RolesPlayer.Contains(g)), steps);
        Assert.IsFalse(SeatTrialRoster.EnemyFor(steps).Any(g => SeatTrialRoster.RolesEnemy.Contains(g)), steps);
        Assert.AreEqual(SeatTrialRoster.PlayerCulture, SeatTrialRoster.PlayerCultureFor(steps));
        Assert.AreEqual(SeatTrialRoster.EnemyCulture, SeatTrialRoster.EnemyCultureFor(steps));
    }

    [TestMethod]
    public void ThePlayersArmy_IsTheEightRolesOfTheWorksheet_WeightedToShockLineAndSpearOrPike()
    {
        var counts = SeatTrialRoster.RolesPlayer.ToDictionary(g => g.Id, g => g.Count);

        CollectionAssert.AreEquivalent(PlayerRoles.Select(r => r.Id).ToArray(), counts.Keys.ToArray(), "no troop is fielded without its role being checked");
        var weighted = PlayerRoles.Where(r => r.Function is "shock" or "line" or "spear" or "pike").Sum(r => counts[r.Id]);
        Assert.IsTrue(weighted >= 0.75 * 150, "shock, line, spear or pike are " + weighted + " of 150");
        Assert.IsTrue(counts.Values.All(c => c > 0));
    }

    [TestMethod]
    public void TheEnemyArmy_IsOneCavalryOneArcherAndOneInfantryTroop_AllThreeInUse()
    {
        Assert.AreEqual(3, SeatTrialRoster.RolesEnemy.Count);
        Assert.IsTrue(SeatTrialRoster.RolesEnemy.All(g => g.Count > 0));
    }

    [TestMethod]
    public void ARolesBattle_IsOfGundabadAgainstTheCultureOfTheRohirrim()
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

        foreach (var group in SeatTrialRoster.RolesPlayer)
        {
            Assert.IsTrue(gundabad.ContainsKey(group.Id), group.Id + " is not in troops_gundabad.xml");
            Assert.AreEqual("Culture." + SeatTrialRoster.RolesPlayerCulture, (string?)gundabad[group.Id].Attribute("culture"), group.Id);
        }

        foreach (var group in SeatTrialRoster.RolesEnemy)
        {
            Assert.IsTrue(rohan.ContainsKey(group.Id), group.Id + " is not in troops_rohan.xml");
            Assert.AreEqual("Culture." + SeatTrialRoster.RolesEnemyCulture, (string?)rohan[group.Id].Attribute("culture"), group.Id);
        }
    }

    [TestMethod]
    public void EachPlayerTroop_HasTheRoleTheBriefNamesInTheGeneratedFile()
    {
        var generated = Generated();
        Assert.IsTrue(generated.Count > 100, "the scan found the generated file (a floor, so an empty read cannot pass)");

        foreach (var (id, function) in PlayerRoles)
            Assert.AreEqual(function, (string?)generated[id]?["function"], id);
    }

    [TestMethod]
    public void TheEnemyTroops_AreARiderWithAMountAnArcherAndAFootSoldier_EachWithARole()
    {
        var rohan = TroopRows("troops_rohan.xml").ToDictionary(n => (string)n.Attribute("id")!);
        var generated = Generated();
        var groups = SeatTrialRoster.RolesEnemy.Select(g => g.Id).ToList();

        var byGroup = groups.ToDictionary(id => id, id => (string?)rohan[id].Attribute("default_group"));
        CollectionAssert.AreEquivalent(new[] { "Cavalry", "Ranged", "Infantry" }, byGroup.Values.ToArray());
        foreach (var id in groups)
        {
            Assert.IsNotNull(generated[id], id + " has no row in the generated file");
            if (byGroup[id] == "Cavalry")
            {
                Assert.IsTrue(rohan[id].Descendants("equipment").Any(e => (string?)e.Attribute("slot") == "Horse"), id + " carries a horse");
                Assert.AreEqual("shock_cavalry", (string?)generated[id]!["function"], id);
            }
            else if (byGroup[id] == "Ranged")
            {
                Assert.AreEqual("bowman", (string?)generated[id]!["function"], id);
            }
            else
            {
                Assert.AreEqual("line", (string?)generated[id]!["function"], id);
            }
        }
    }

    [TestMethod]
    public void ThePlayersGundabadRider_CarriesAMount()
    {
        var tracker = TroopRows("troops_gundabad.xml").Single(n => (string?)n.Attribute("id") == "gundabad_tracker");

        Assert.IsTrue(tracker.Descendants("equipment").Any(e => (string?)e.Attribute("slot") == "Horse"));
    }

    [TestMethod]
    public void Missing_RefusesTheStart_ForEachIdOfEitherRolesArmy_AndForEachCulture()
    {
        foreach (var group in SeatTrialRoster.RolesPlayer.Concat(SeatTrialRoster.RolesEnemy))
        {
            var missing = SeatTrialRoster.Missing(_ => true, id => id != group.Id, Step);

            CollectionAssert.Contains(missing.ToList(), "character:" + group.Id);
            Assert.AreEqual(1, missing.Count, group.Id);
        }

        CollectionAssert.AreEquivalent(new[] { "culture:gundabad" }, SeatTrialRoster.Missing(c => c != "gundabad", _ => true, Step).ToArray());
        CollectionAssert.AreEquivalent(new[] { "culture:vlandia" }, SeatTrialRoster.Missing(c => c != "vlandia", _ => true, "enter," + Step).ToArray());
    }

    [TestMethod]
    public void Missing_ForARolesBattle_AsksForNeitherTheUsualArmiesNorTheirCultures()
    {
        var cultures = new List<string>();
        var characters = new List<string>();

        SeatTrialRoster.Missing(c => { cultures.Add(c); return true; }, id => { characters.Add(id); return true; }, Step);

        CollectionAssert.AreEquivalent(new[] { "gundabad", "vlandia" }, cultures.ToArray());
        CollectionAssert.DoesNotContain(characters, "fow_mordor_orc_fighter");
        CollectionAssert.DoesNotContain(characters, "fow_gondor_militia_spearman");
        CollectionAssert.Contains(characters, SeatTrialRoster.Hero);
    }

    [TestMethod]
    public void Missing_ForAListWithNoRolesStep_DoesNotAskForTheRolesArmies()
    {
        var characters = new List<string>();

        var missing = SeatTrialRoster.Missing(_ => true, id => { characters.Add(id); return true; }, "enter,fly");

        Assert.AreEqual(0, missing.Count);
        Assert.IsFalse(characters.Any(id => SeatTrialRoster.RolesPlayer.Concat(SeatTrialRoster.RolesEnemy).Any(g => g.Id == id)));
    }

    // ---- the pass rule ----

    [TestMethod]
    public void AWorkingBattle_Passes()
    {
        var reading = Working();

        Assert.IsNull(RolesTrialRules.FirstUnmet(reading));
        Assert.IsTrue(RolesTrialRules.Passes(reading));
    }

    [TestMethod]
    public void ABattleWithNoWard_NoKnockdownAndNoRally_StillPasses_BecauseThoseAreReportedNotRequired()
    {
        var reading = Working((s, _) =>
        {
            s.WardRolls = 0;
            s.Warded = 0;
            s.KnockdownRolls = 0;
            s.Knockdowns = 0;
            s.Pierced = 0;
            s.RallyAllies = 0;
            s.Commanders = 0;
            s.Charge = 0;
            s.Bonus = 0;
            s.Weak = 0;
        });

        Assert.IsTrue(RolesTrialRules.Passes(reading));
    }

    [DataTestMethod]
    [DataRow("live")]
    [DataRow("calls")]
    [DataRow("scaled")]
    [DataRow("placed")]
    [DataRow("warded")]
    [DataRow("knockdowns")]
    [DataRow("seconds")]
    public void EachRequirement_BrokenAlone_FailsAndIsNamed(string requirement)
    {
        var reading = requirement switch
        {
            "live" => Working((_, live) => live[0] = false),
            "calls" => Working((s, _) => s.Calls = 0),
            "scaled" => Working((s, _) => s.Scaled = 0),
            "placed" => Working((s, _) => s.Placed = 0),
            "warded" => Working((s, _) => s.Warded = s.WardRolls + 1),
            "knockdowns" => Working((s, _) => s.Knockdowns = s.KnockdownRolls + 1),
            _ => Working((s, _) => s.Seconds = 0.0),
        };

        Assert.AreEqual(requirement, RolesTrialRules.FirstUnmet(reading));
        Assert.IsFalse(RolesTrialRules.Passes(reading));
    }

    [DataTestMethod]
    [DataRow(double.NaN)]
    [DataRow(-3.0)]
    [DataRow(double.PositiveInfinity)]
    public void ASecondsValueThatIsNotAPositiveNumber_Fails(double seconds)
    {
        var reading = Working((s, _) => s.Seconds = seconds);

        Assert.AreEqual("seconds", RolesTrialRules.FirstUnmet(reading));
    }

    [DataTestMethod]
    [DataRow("calls")]
    [DataRow("scaled")]
    [DataRow("placed")]
    [DataRow("warded")]
    [DataRow("knockdowns")]
    public void ANegativeCount_Fails_EvenWhereTheOtherCountIsLarger(string name)
    {
        var reading = name switch
        {
            "calls" => Working((s, _) => s.Calls = -1),
            "scaled" => Working((s, _) => s.Scaled = -1),
            "placed" => Working((s, _) => s.Placed = -1),
            "warded" => Working((s, _) => s.Warded = -1),
            _ => Working((s, _) => s.Knockdowns = -1),
        };

        Assert.AreEqual(name, RolesTrialRules.FirstUnmet(reading));
    }

    [TestMethod]
    public void WardedEqualToRolls_AndKnockdownsEqualToRolls_Pass()
    {
        var reading = Working((s, _) =>
        {
            s.Warded = s.WardRolls;
            s.Knockdowns = s.KnockdownRolls;
        });

        Assert.IsNull(RolesTrialRules.FirstUnmet(reading));
    }

    [TestMethod]
    public void WhenSeveralRequirementsFail_TheFirstInTheBriefsOrderIsNamed()
    {
        var reading = Working((s, live) =>
        {
            live[0] = false;
            s.Calls = 0;
            s.Placed = 0;
        });
        Assert.AreEqual("live", RolesTrialRules.FirstUnmet(reading));

        var noCalls = Working((s, _) =>
        {
            s.Calls = 0;
            s.Scaled = 0;
            s.Placed = 0;
            s.Warded = 99;
        });
        Assert.AreEqual("calls", RolesTrialRules.FirstUnmet(noCalls));

        var late = Working((s, _) =>
        {
            s.Placed = 0;
            s.Warded = 99;
            s.Knockdowns = 99;
        });
        Assert.AreEqual("placed", RolesTrialRules.FirstUnmet(late));
    }

    // ---- the facts ----

    [TestMethod]
    public void TheFacts_AreTheBriefsKeysInTheBriefsOrder_ThenTheFightsOwn()
    {
        var facts = RolesTrialRules.Facts(Working(), Fight());

        Assert.AreEqual(
            "live=true calls=900 scaled=120 charge=80 bonus=30 weak=0 might=7 resist=5 dynamic=3 bane=0 knock=12 stagger=3 fear=8 sway_deaths=31 drift_visits=240 shaken=87 rage_blows=19 aura_sources=4 aura_melee=33 aura_charge=5 poison_hits=0 poison_blades=0 poison_health=0.0 set_blows=11 rears=3 reach_knockbacks=5 ward_rolls=40 warded=9 kd_rolls=25 knockdowns=6 pierced=4 rally_allies=12 placed=150 commanders=1 seconds=148.5"
            + " watched=142.0 ended=budget allies_start=151 allies_left=120 enemies_start=150 enemies_left=98 pictures=2 rally_slowest_ms=1.235 rally_slowest_at=61.0",
            facts);
    }

    [TestMethod]
    public void AFailedStepsFacts_StartWithItsWhy_AndKeepEveryNumber()
    {
        var facts = RolesTrialRules.Facts(Working((s, _) => s.Scaled = 0), Fight());

        StringAssert.StartsWith(facts, "why=scaled live=true calls=900 scaled=0 ");
        StringAssert.Contains(facts, " seconds=148.5 ");
    }

    [TestMethod]
    public void APassedStepsFacts_CarryNoWhy()
    {
        Assert.IsFalse(RolesTrialRules.Facts(Working(), Fight()).Contains("why="));
    }

    [TestMethod]
    public void TheFacts_OfANotLiveBattle_SayLiveFalse()
    {
        var facts = RolesTrialRules.Facts(Working((_, live) => live[0] = false), Fight());

        StringAssert.StartsWith(facts, "why=live live=false ");
    }

    [TestMethod]
    public void ASecondsValueThatIsNotANumber_ReadsNanInTheFacts_AndNeverNaN()
    {
        var facts = RolesTrialRules.Facts(Working((s, _) => s.Seconds = double.NaN), Fight());

        StringAssert.Contains(facts, " seconds=nan ");
    }

    [TestMethod]
    public void TheFacts_UseTheInvariantCulture()
    {
        var before = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            var facts = RolesTrialRules.Facts(Working(), Fight());

            StringAssert.Contains(facts, "seconds=148.5");
            StringAssert.Contains(facts, "watched=142.0");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void TheLineAStepWrites_HoldsTheBriefsKeysInOrder_AfterTheStepAndResultWords()
    {
        var line = SeatTrialRules.Line(Step, true, RolesTrialRules.Facts(Working(), Fight()));

        StringAssert.Matches(line, new Regex(@"^\[SeatTrial\] step=roles_battle result=PASS live=(true|false) calls=\d+ scaled=\d+ charge=\d+ bonus=\d+ weak=\d+ might=\d+ resist=\d+ dynamic=\d+ bane=\d+ knock=\d+ stagger=\d+ fear=\d+ sway_deaths=\d+ drift_visits=\d+ shaken=\d+ rage_blows=\d+ aura_sources=\d+ aura_melee=\d+ aura_charge=\d+ poison_hits=\d+ poison_blades=\d+ poison_health=\d+\.\d set_blows=\d+ rears=\d+ reach_knockbacks=\d+ ward_rolls=\d+ warded=\d+ kd_rolls=\d+ knockdowns=\d+ pierced=\d+ rally_allies=\d+ placed=\d+ commanders=\d+ seconds=\S+ "));
    }

    // ---- the watch ----

    [TestMethod]
    public void Loss_IsTheShareOfTheStartingSoldiersWhoAreGone_AndNotANumberWithNoStart()
    {
        Assert.AreEqual(0.3f, RolesTrialRules.Loss(100, 70), 1e-6f);
        Assert.AreEqual(0f, RolesTrialRules.Loss(150, 150));
        Assert.AreEqual(1f, RolesTrialRules.Loss(150, 0));
        Assert.IsTrue(float.IsNaN(RolesTrialRules.Loss(0, 0)));
        Assert.IsTrue(float.IsNaN(RolesTrialRules.Loss(-5, 3)));
    }

    [TestMethod]
    public void TheWatchIsOver_AtTheLimit_OrWhenEitherSideLostSeventyPercent()
    {
        Assert.IsFalse(RolesTrialRules.WatchIsOver(10f, 0.1f, 0.2f));
        Assert.IsFalse(RolesTrialRules.WatchIsOver(RolesTrialRules.WatchLimitSeconds - 0.1f, 0.69f, 0.69f));
        Assert.IsTrue(RolesTrialRules.WatchIsOver(RolesTrialRules.WatchLimitSeconds, 0f, 0f));
        Assert.IsTrue(RolesTrialRules.WatchIsOver(10f, 0.7f, 0f));
        Assert.IsTrue(RolesTrialRules.WatchIsOver(10f, 0f, 0.7f));
        Assert.AreEqual(0.7f, RolesTrialRules.LossLimit);
    }

    [TestMethod]
    public void ATimeOrLossThatIsNotANumber_NeverStopsTheWatchEarly_ButANotANumberTimeEndsIt()
    {
        Assert.IsFalse(RolesTrialRules.WatchIsOver(10f, float.NaN, float.NaN), "a loss that cannot be measured does not end the fight");
        Assert.IsTrue(RolesTrialRules.WatchIsOver(float.NaN, 0f, 0f), "a clock that fails ends the watch rather than running for ever");
    }

    [TestMethod]
    public void TheFightPicture_IsDueWhenTheMeleeIsOn_OrAtTheLatestTime()
    {
        Assert.IsFalse(RolesTrialRules.FightPictureDue(10f, RolesTrialRules.FightPictureScaled - 1));
        Assert.IsTrue(RolesTrialRules.FightPictureDue(10f, RolesTrialRules.FightPictureScaled));
        Assert.IsTrue(RolesTrialRules.FightPictureDue(RolesTrialRules.FightPictureLatestSeconds, 0));
        Assert.IsTrue(RolesTrialRules.FightPictureDue(float.NaN, 0));
    }

    [TestMethod]
    public void ThePictures_AreNamedForTheRunnersPngStep()
    {
        Assert.AreEqual("hud_roles_start.bmp", RolesTrialRules.StartPicture);
        Assert.AreEqual("hud_roles_fight.bmp", RolesTrialRules.FightPicture);
    }
}
