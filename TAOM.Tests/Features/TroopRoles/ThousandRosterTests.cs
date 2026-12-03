using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Features.LargeBattles;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The armies and the rows of the two thousand-soldier steps (#1649): roles_thousand fields five hundred Gundabad troops against five hundred Rohirrim with the roles on, and
/// roles_thousand_off fields the same armies with the roles off, the control of the frame time comparison. roles_full (#1690) is the same watch over 950 against 900.
/// </summary>
[TestClass]
public class ThousandRosterTests
{
    private const string On = "roles_thousand";
    private const string Off = "roles_thousand_off";
    private const string Full = "roles_full";

    [TestMethod]
    public void BothSteps_FieldTheSameFiveHundredAgainstFiveHundred()
    {
        foreach (var steps in new[] { On, Off, "enter,roles_thousand", " Roles_Thousand_Off ,enter" })
        {
            Assert.AreSame(SeatTrialRoster.ThousandPlayer, SeatTrialRoster.PlayerFor(steps), steps);
            Assert.AreSame(SeatTrialRoster.ThousandEnemy, SeatTrialRoster.EnemyFor(steps), steps);
        }

        Assert.AreEqual(500, SeatTrialRoster.ThousandPlayer.Sum(g => g.Count));
        Assert.AreEqual(500, SeatTrialRoster.ThousandEnemy.Sum(g => g.Count));
    }

    [TestMethod]
    public void TheArmies_HoldTheTroopsOfTheRolesBattle_SoEveryRoleIsOnTheField()
    {
        CollectionAssert.AreEqual(SeatTrialRoster.RolesPlayer.Select(g => g.Id).ToArray(), SeatTrialRoster.ThousandPlayer.Select(g => g.Id).ToArray());
        CollectionAssert.AreEqual(SeatTrialRoster.RolesEnemy.Select(g => g.Id).ToArray(), SeatTrialRoster.ThousandEnemy.Select(g => g.Id).ToArray());
    }

    [TestMethod]
    public void TheCultures_AreTheRolesBattlesOwn()
    {
        foreach (var step in new[] { On, Off })
        {
            Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor(step));
            Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.EnemyCultureFor(step));
        }
    }

    [TestMethod]
    public void TheLargeBattle_FieldsItsOwnArmies_AndSharesNoBattle()
    {
        foreach (var steps in new[] { Full, "enter,roles_full", " Roles_Full " })
        {
            Assert.AreSame(SeatTrialRoster.FullPlayer, SeatTrialRoster.PlayerFor(steps), steps);
            Assert.AreSame(SeatTrialRoster.FullEnemy, SeatTrialRoster.EnemyFor(steps), steps);
        }

        Assert.AreEqual((950, 900), (SeatTrialRoster.FullPlayer.Sum(g => g.Count), SeatTrialRoster.FullEnemy.Sum(g => g.Count)));
        Assert.AreEqual((SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.RolesEnemyCulture), (SeatTrialRoster.PlayerCultureFor(Full), SeatTrialRoster.EnemyCultureFor(Full)));
        Assert.IsFalse(RolesTrialRows.ThousandNamedIn(Full));
        Assert.IsFalse(RolesTrialRows.FullNamedIn(On));
        Assert.IsFalse(RolesTrialRows.FullNamedIn(null));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Full));
        Assert.AreEqual(ThousandTrialRules.BudgetSeconds, RolesTrialRows.Rows.Single(r => r.Name == Full).BudgetSeconds);
        Assert.IsFalse(SeatTrialSteps.TryChoose("roles_full,roles_thousand", out _, out _), "each roles step runs in a battle of its own");
    }

    [TestMethod]
    public void TheLargeBattle_FillsTheDefaultSlotBudget_AndAllButTheRidersHaveARoleWithAnEffect()
    {
        var groups = SeatTrialRoster.FullPlayer.Concat(SeatTrialRoster.FullEnemy).ToList();
        var riders = groups.Where(g => Mounted(g.Id)).ToList();
        CollectionAssert.AreEqual(new[] { "rohan_eastemnet_elite_lancer" }, riders.Select(g => g.Id).ToArray());

        var slots = groups.Sum(g => g.Count) + 1 + riders.Sum(g => g.Count) + 1;
        Assert.IsTrue(slots <= LargeBattlesSettingsProvider.DefaultSlots && slots > LargeBattlesSettingsProvider.DefaultSlots - 60, "the field uses nearly the whole budget: " + slots);

        var rows = JObject.Parse(File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))
            .Descendants().OfType<JProperty>().Where(p => p.Value is JObject row && row["function"] != null).ToDictionary(p => p.Name, p => (string)p.Value["function"]!);
        var functions = (JObject)JObject.Parse(File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json")))["functions"]!;
        var effects = TroopRolesTestData.EffectRows.Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name.Substring(1)).ToList();
        foreach (var group in groups.Except(riders).Where(g => g.Id != "gundabad_bolgs_ironfang"))
            Assert.IsTrue(((JObject)functions[rows[group.Id]]!).Properties().Any(p => effects.Contains(p.Name)), group.Id + ": " + rows[group.Id]);
        Assert.AreEqual("shieldbearer", rows["gundabad_bolgs_ironfang"], "he demoralizes by his race and has the shield wall");
    }

    private static bool Mounted(string id) => XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", id.StartsWith("rohan") ? "troops_rohan.xml" : "troops_gundabad.xml"))
        .Descendants("NPCCharacter").Single(e => (string?)e.Attribute("id") == id)
        .Descendants("equipment").Any(e => (string?)e.Attribute("slot") == "Horse");

    [TestMethod]
    public void TheRiders_LeaveTheWholeFieldInsideTheDefaultSlotBudget()
    {
        var groups = SeatTrialRoster.ThousandPlayer.Concat(SeatTrialRoster.ThousandEnemy).ToList();
        var soldiers = groups.Sum(g => g.Count) + 1;
        var troopRiders = groups.Where(g => Mounted(g.Id)).Sum(g => g.Count);

        Assert.AreEqual(114, troopRiders, "the hundred Rohirrim riders and the fourteen trackers: the data read found the mounts");
        var slots = soldiers + troopRiders + 1;
        Assert.IsTrue(slots <= LargeBattlesSettingsProvider.DefaultSlots - TAOM.Features.LargeBattles.Domain.LargeBattleBudget.ReserveSlots, "a soldier takes one slot and a rider two, the hero's mount included: " + slots);
    }

    [TestMethod]
    public void EveryIdOfTheSteps_IsInTheTroopFiles()
    {
        var known = new HashSet<string>(XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_gundabad.xml")).Descendants("NPCCharacter")
            .Concat(XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_rohan.xml")).Descendants("NPCCharacter"))
            .Select(e => (string?)e.Attribute("id") ?? ""))
        {
            SeatTrialRoster.Hero,
        };

        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, known.Contains, On).Count);
        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, known.Contains, Off).Count);
        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, known.Contains, Full).Count);
    }

    [TestMethod]
    public void TheOtherSteps_KeepTheirArmies()
    {
        Assert.AreSame(SeatTrialRoster.RolesPlayer, SeatTrialRoster.PlayerFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.RolesEnemy, SeatTrialRoster.EnemyFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.SpearsPlayer, SeatTrialRoster.PlayerFor("roles_spears"));
        Assert.AreSame(SeatTrialRoster.Player, SeatTrialRoster.PlayerFor(null));
    }

    [TestMethod]
    public void TheRows_AreKnownByName_NotInAll_AndTheHelpersReadTheList()
    {
        Assert.AreEqual(On, RolesTrialRows.Thousand);
        Assert.AreEqual(Off, RolesTrialRows.ThousandOff);
        Assert.IsTrue(RolesTrialRows.ThousandNamedIn(" Roles_Thousand,enter"));
        Assert.IsTrue(RolesTrialRows.ThousandNamedIn(Off), "the control fields the same armies");
        Assert.IsFalse(RolesTrialRows.ThousandNamedIn("roles_battle"));
        Assert.IsFalse(RolesTrialRows.ThousandNamedIn(null));
        Assert.IsTrue(RolesTrialRows.ThousandOffNamedIn("enter,roles_thousand_off"));
        Assert.IsFalse(RolesTrialRows.ThousandOffNamedIn(On));
        Assert.IsFalse(RolesTrialRows.BattleNamedIn(On), "a name that starts the same is another step");
        foreach (var step in new[] { On, Off })
        {
            Assert.IsTrue(RolesTrialRows.NamedIn(step));
            var row = RolesTrialRows.Rows.Single(r => r.Name == step);
            Assert.AreEqual(ThousandTrialRules.BudgetSeconds, row.BudgetSeconds);
            Assert.AreEqual(0, row.Requires.Count);
            Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == step));
        }
    }

    [TestMethod]
    public void EachStep_AloneOrBesideEnter_IsAccepted()
    {
        foreach (var step in new[] { On, Off, Full })
        {
            Assert.IsTrue(SeatTrialSteps.TryChoose(step, out var alone, out _));
            CollectionAssert.AreEqual(new[] { step }, alone.Select(s => s.Name).ToArray());
            Assert.IsTrue(SeatTrialSteps.TryChoose(step + ",enter", out var withEnter, out _));
            CollectionAssert.AreEqual(new[] { "enter", step }, withEnter.Select(s => s.Name).ToArray());
        }
    }

    [DataTestMethod]
    [DataRow("roles_thousand,roles_thousand_off")]
    [DataRow("roles_thousand_off,roles_thousand")]
    [DataRow("roles_thousand,roles_battle")]
    [DataRow("roles_spears,roles_thousand_off")]
    [DataRow("enter,fly,roles_thousand")]
    [DataRow("enter,fly,roles_full")]
    [DataRow("roles_full,roles_slow")]
    [DataRow("roles_thousand,stamina_gate")]
    [DataRow("brace_probe,roles_thousand_off")]
    public void AStep_BesideAnyStepButEnter_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error), list);
        Assert.AreEqual(0, steps.Count);
        Assert.IsTrue(error.Length > 0);
    }
}
