using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The armies of the roles_screen step (#1649): sixty Rohan riders on the player's side against forty Gundabad spearmen and thirty Gundabad archers on the AI side, with the cultures swapped for
/// this step only, so the spear behaviour of the AI formations is the one under test. The step's row, its cannot-share rules and the ids the choice rests on.
/// </summary>
[TestClass]
public class ScreenRosterTests
{
    private const string Step = "roles_screen";
    private const string RiderTroop = "rohan_eastemnet_elite_lancer";
    private const string SpearTroop = "gundabad_spear_warrior";
    private const string ArcherTroop = "gundabad_archer";

    private static Dictionary<string, XElement> Troops(string file) =>
        XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file)).Descendants("NPCCharacter")
            .ToDictionary(e => (string?)e.Attribute("id") ?? "", e => e);

    // ---- the armies ----

    [TestMethod]
    public void ThePlayersArmy_IsSixtyRohanRidersAndNothingElse()
    {
        foreach (var steps in new[] { Step, "enter,roles_screen", " Roles_Screen ", "roles_screen,enter" })
        {
            var army = SeatTrialRoster.PlayerFor(steps);

            Assert.AreSame(SeatTrialRoster.ScreenPlayer, army, steps);
            Assert.AreEqual(RiderTroop, army.Single().Id);
            Assert.AreEqual(60, army.Single().Count);
        }
    }

    [TestMethod]
    public void TheEnemy_IsFortySpearmenAndThirtyArchers()
    {
        foreach (var steps in new[] { Step, "enter,roles_screen" })
        {
            var enemy = SeatTrialRoster.EnemyFor(steps);

            Assert.AreSame(SeatTrialRoster.ScreenEnemy, enemy, steps);
            CollectionAssert.AreEqual(new[] { SpearTroop, ArcherTroop }, enemy.Select(g => g.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 40, 30 }, enemy.Select(g => g.Count).ToArray());
        }
    }

    [TestMethod]
    public void TheCultures_AreSwappedForThisStep()
    {
        Assert.AreEqual("vlandia", SeatTrialRoster.PlayerCultureFor(Step));
        Assert.AreEqual("gundabad", SeatTrialRoster.EnemyCultureFor(Step));
        Assert.AreEqual("vlandia", SeatTrialRoster.PlayerCultureFor("enter," + Step));
        Assert.AreEqual("gundabad", SeatTrialRoster.EnemyCultureFor("enter," + Step));
        Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.PlayerCultureFor(Step));
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.EnemyCultureFor(Step));
    }

    [DataTestMethod]
    [DataRow("roles_battle")]
    [DataRow("roles_outnumbered")]
    [DataRow("roles_spears")]
    [DataRow("brace_probe")]
    [DataRow("brace_probe_spear")]
    [DataRow("enter,roles_spears")]
    public void TheOtherRolesSteps_KeepTheirCultures(string steps)
    {
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor(steps));
        Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.EnemyCultureFor(steps));
    }

    [TestMethod]
    public void TheStepsOutsideTheRoles_KeepTheirCulturesAndArmies()
    {
        Assert.AreEqual(SeatTrialRoster.PlayerCulture, SeatTrialRoster.PlayerCultureFor(null));
        Assert.AreEqual(SeatTrialRoster.EnemyCulture, SeatTrialRoster.EnemyCultureFor(null));
        Assert.AreEqual(SeatTrialRoster.PlayerCulture, SeatTrialRoster.PlayerCultureFor("enter,fly"));
        Assert.AreSame(SeatTrialRoster.Player, SeatTrialRoster.PlayerFor(null));
        Assert.AreSame(SeatTrialRoster.Enemy, SeatTrialRoster.EnemyFor(null));
    }

    [TestMethod]
    public void TheOtherRolesSteps_KeepTheirArmies()
    {
        Assert.AreSame(SeatTrialRoster.RolesPlayer, SeatTrialRoster.PlayerFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.OutnumberedPlayer, SeatTrialRoster.PlayerFor("roles_outnumbered"));
        Assert.AreSame(SeatTrialRoster.SpearsPlayer, SeatTrialRoster.PlayerFor("roles_spears"));
        Assert.AreSame(SeatTrialRoster.BracePlayerSpear, SeatTrialRoster.PlayerFor("brace_probe_spear"));
        Assert.AreSame(SeatTrialRoster.RolesEnemy, SeatTrialRoster.EnemyFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.SpearsEnemy, SeatTrialRoster.EnemyFor("roles_spears"));
        Assert.AreSame(SeatTrialRoster.BraceEnemy, SeatTrialRoster.EnemyFor("brace_probe"));
    }

    [TestMethod]
    public void TheRider_IsALancerWithAChargeRow_InTheGeneratedFile()
    {
        var generated = (JObject)JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))["troops"]!;

        Assert.AreEqual("shock_cavalry", (string?)generated[RiderTroop]?["function"], RiderTroop);
    }

    // ---- the ids ----

    [TestMethod]
    public void EveryIdOfTheStep_IsInTheTroopFiles_AndMissingNamesWhatTheGameLacks()
    {
        var known = new HashSet<string>(Troops("troops_gundabad.xml").Keys.Concat(Troops("troops_rohan.xml").Keys)) { SeatTrialRoster.Hero };

        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, known.Contains, Step).Count, string.Join(", ", SeatTrialRoster.Missing(_ => true, known.Contains, Step)));
        foreach (var id in new[] { RiderTroop, SpearTroop, ArcherTroop })
            CollectionAssert.AreEqual(new[] { "character:" + id }, SeatTrialRoster.Missing(_ => true, c => c != id && known.Contains(c), Step).ToArray(), id);
        CollectionAssert.AreEqual(new[] { "culture:vlandia" }, SeatTrialRoster.Missing(c => c != "vlandia", known.Contains, Step).ToArray());
        CollectionAssert.AreEqual(new[] { "culture:gundabad" }, SeatTrialRoster.Missing(c => c != "gundabad", known.Contains, Step).ToArray());
    }

    [TestMethod]
    public void EachTroop_BelongsToTheCultureOfItsSideForThisStep()
    {
        var gundabad = Troops("troops_gundabad.xml");
        var rohan = Troops("troops_rohan.xml");

        Assert.AreEqual("Culture." + SeatTrialRoster.PlayerCultureFor(Step), (string?)rohan[RiderTroop].Attribute("culture"));
        Assert.AreEqual("Culture." + SeatTrialRoster.EnemyCultureFor(Step), (string?)gundabad[SpearTroop].Attribute("culture"));
        Assert.AreEqual("Culture." + SeatTrialRoster.EnemyCultureFor(Step), (string?)gundabad[ArcherTroop].Attribute("culture"));
    }

    // ---- the row and the cannot-share rules ----

    [TestMethod]
    public void TheRow_IsKnownByNameNotInAll_AndTheHelperReadsTheList()
    {
        Assert.AreEqual(Step, RolesTrialRows.Screen);
        Assert.IsTrue(RolesTrialRows.ScreenNamedIn(" Roles_Screen,enter"));
        Assert.IsFalse(RolesTrialRows.ScreenNamedIn("roles_spears"));
        Assert.IsFalse(RolesTrialRows.ScreenNamedIn(null));
        Assert.IsTrue(RolesTrialRows.NamedIn(Step), "the roles battle's settings follow any roles row");
        var row = RolesTrialRows.Rows.Single(r => r.Name == Step);
        Assert.AreEqual(ScreenTrialRules.BudgetSeconds, row.BudgetSeconds);
        Assert.AreEqual(0, row.Requires.Count);
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step));
        Assert.AreEqual(RolesTrialRows.Spears, RolesTrialRows.Rows[RolesTrialRows.Rows.ToList().FindIndex(r => r.Name == Step) - 1].Name, "right after the spears row");
    }

    [TestMethod]
    public void TheStep_AloneOrBesideEnter_IsAccepted()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var alone, out _));
        CollectionAssert.AreEqual(new[] { Step }, alone.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.TryChoose("roles_screen,enter", out var withEnter, out _));
        CollectionAssert.AreEqual(new[] { "enter", Step }, withEnter.Select(s => s.Name).ToArray());
    }

    [DataTestMethod]
    [DataRow("enter,fly,roles_screen")]
    [DataRow("roles_screen,hero_falls")]
    [DataRow("roles_screen,stamina_gate")]
    [DataRow("enter,crew_mumakil,roles_screen")]
    [DataRow("advance_throwers,roles_screen")]
    [DataRow("roles_screen,roles_battle")]
    [DataRow("roles_spears,roles_screen")]
    [DataRow("roles_screen,roles_spears")]
    [DataRow("roles_screen,roles_outnumbered")]
    [DataRow("brace_probe_spear,roles_screen")]
    [DataRow("enter,roles_screen,roles_spears")]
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
        Assert.AreEqual("roles_spears", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step, "roles_spears" }));
        Assert.AreEqual(Step, RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "roles_spears", Step }));
    }
}
