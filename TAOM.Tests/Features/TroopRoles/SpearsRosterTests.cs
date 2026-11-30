using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The armies of the roles_spears step (#1652 slice 10): sixty Gundabad Spearmen against sixty Rohan foot swordsmen, the step's row, its cannot-share rules and the data the choice rests on. The
/// spearman carries one battle set, a spear and nothing else (no shield, no sidearm), and his function in the generated roles file is spear.
/// </summary>
[TestClass]
public class SpearsRosterTests
{
    private const string Step = "roles_spears";
    private const string SpearTroop = "gundabad_spear_warrior";
    private const string FootTroop = "rohan_edoras_veteran_swordsman";

    private static XElement Troop(string file, string id) =>
        XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file)).Descendants("NPCCharacter").Single(e => (string?)e.Attribute("id") == id);

    // ---- the armies ----

    [TestMethod]
    public void ThePlayersArmy_IsSixtySpearmenAndNothingElse()
    {
        foreach (var steps in new[] { Step, "enter,roles_spears", " Roles_Spears ", "roles_spears,enter" })
        {
            var army = SeatTrialRoster.PlayerFor(steps);

            Assert.AreSame(SeatTrialRoster.SpearsPlayer, army, steps);
            Assert.AreEqual(SpearTroop, army.Single().Id);
            Assert.AreEqual(60, army.Single().Count);
        }
    }

    [TestMethod]
    public void TheEnemy_IsSixtyRohanFootSwordsmen_AndTheCulturesAreTheRolesBattlesOwn()
    {
        var enemy = SeatTrialRoster.EnemyFor(Step);

        Assert.AreSame(SeatTrialRoster.SpearsEnemy, enemy);
        Assert.AreEqual(FootTroop, enemy.Single().Id);
        Assert.AreEqual(60, enemy.Single().Count);
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor(Step));
        Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.EnemyCultureFor(Step));
    }

    [TestMethod]
    public void TheOtherSteps_KeepTheirArmies()
    {
        Assert.AreSame(SeatTrialRoster.RolesPlayer, SeatTrialRoster.PlayerFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.OutnumberedPlayer, SeatTrialRoster.PlayerFor("roles_outnumbered"));
        Assert.AreSame(SeatTrialRoster.BracePlayer, SeatTrialRoster.PlayerFor("brace_probe"));
        Assert.AreSame(SeatTrialRoster.BracePlayerSpear, SeatTrialRoster.PlayerFor("brace_probe_spear"));
        Assert.AreSame(SeatTrialRoster.RolesEnemy, SeatTrialRoster.EnemyFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.OutnumberedEnemy, SeatTrialRoster.EnemyFor("roles_outnumbered"));
        Assert.AreSame(SeatTrialRoster.BraceEnemy, SeatTrialRoster.EnemyFor("brace_probe_spear"));
        Assert.AreSame(SeatTrialRoster.Player, SeatTrialRoster.PlayerFor(null));
    }

    [TestMethod]
    public void EveryIdOfTheStep_IsInTheTroopFiles_AndMissingNamesWhatTheGameLacks()
    {
        var known = new HashSet<string>(XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_gundabad.xml")).Descendants("NPCCharacter")
            .Concat(XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_rohan.xml")).Descendants("NPCCharacter"))
            .Select(e => (string?)e.Attribute("id") ?? ""))
        {
            SeatTrialRoster.Hero,
        };

        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, known.Contains, Step).Count, string.Join(", ", SeatTrialRoster.Missing(_ => true, known.Contains, Step)));
        CollectionAssert.AreEqual(new[] { "character:" + SpearTroop }, SeatTrialRoster.Missing(_ => true, id => id != SpearTroop && known.Contains(id), Step).ToArray());
        CollectionAssert.AreEqual(new[] { "character:" + FootTroop }, SeatTrialRoster.Missing(_ => true, id => id != FootTroop && known.Contains(id), Step).ToArray());
    }

    // ---- the data the choice rests on ----

    [TestMethod]
    public void TheSpearman_HasOneBattleSet_WithASpearAndNoShieldAndNoSidearm()
    {
        var troop = Troop("troops_gundabad.xml", SpearTroop);

        var battleSets = troop.Descendants("EquipmentRoster").Where(r => (string?)r.Attribute("civilian") != "true").ToList();
        Assert.AreEqual(1, battleSets.Count, "one battle set");
        var slots = battleSets[0].Elements("equipment").ToDictionary(e => (string)e.Attribute("slot")!, e => (string)e.Attribute("id")!);
        Assert.AreEqual("Item.taom_ph_gundabad_spear_a02_t4", slots["Item0"]);
        foreach (var slot in new[] { "Item1", "Item2", "Item3", "Horse", "HorseHarness" })
            Assert.IsFalse(slots.ContainsKey(slot), "no " + slot + ": no shield, no sidearm, no mount");
    }

    [TestMethod]
    public void TheSpearmansFunction_InTheGeneratedRolesFile_IsSpear()
    {
        var text = System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json"));

        StringAssert.Matches(text, new Regex("\"" + SpearTroop + "\": [{]\"weight\": \"[a-z]+\", \"function\": \"spear\"[}]"));
    }

    // ---- the row and the cannot-share rules ----

    [TestMethod]
    public void TheRow_IsKnownByNameNotInAll_AndTheHelperReadsTheList()
    {
        Assert.AreEqual(Step, RolesTrialRows.Spears);
        Assert.IsTrue(RolesTrialRows.SpearsNamedIn(" Roles_Spears,enter"));
        Assert.IsFalse(RolesTrialRows.SpearsNamedIn("roles_battle"));
        Assert.IsFalse(RolesTrialRows.SpearsNamedIn(null));
        Assert.IsTrue(RolesTrialRows.NamedIn(Step), "the roles battle's cultures and settings follow any roles row");
        var row = RolesTrialRows.Rows.Single(r => r.Name == Step);
        Assert.AreEqual(SpearsTrialRules.BudgetSeconds, row.BudgetSeconds);
        Assert.AreEqual(0, row.Requires.Count);
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step));
    }

    [TestMethod]
    public void TheStep_AloneOrBesideEnter_IsAccepted()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var alone, out _));
        CollectionAssert.AreEqual(new[] { Step }, alone.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.TryChoose("roles_spears,enter", out var withEnter, out _));
        CollectionAssert.AreEqual(new[] { "enter", Step }, withEnter.Select(s => s.Name).ToArray());
    }

    [DataTestMethod]
    [DataRow("enter,fly,roles_spears")]
    [DataRow("roles_spears,hero_falls")]
    [DataRow("roles_spears,stamina_gate")]
    [DataRow("enter,crew_mumakil,roles_spears")]
    [DataRow("warg_gaits,enter,roles_spears")]
    [DataRow("enter,spider_gaits,roles_spears")]
    [DataRow("advance_throwers,roles_spears")]
    [DataRow("roles_spears,roles_battle")]
    [DataRow("roles_battle,roles_spears")]
    [DataRow("roles_spears,roles_outnumbered")]
    [DataRow("roles_outnumbered,roles_spears")]
    [DataRow("roles_spears,brace_probe")]
    [DataRow("brace_probe_spear,roles_spears")]
    [DataRow("enter,roles_spears,roles_battle")]
    public void TheStep_BesideAnyStepButEnter_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error), list);
        Assert.AreEqual(0, steps.Count);
        Assert.IsTrue(error.Length > 0);
    }

    [TestMethod]
    public void TheRule_NamesTheFirstStepThatCannotShare()
    {
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", Step }));
        Assert.AreEqual("fly", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "fly", Step }));
        Assert.AreEqual("roles_battle", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step, "roles_battle" }));
        Assert.AreEqual(Step, RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "roles_outnumbered", Step }));
    }
}
