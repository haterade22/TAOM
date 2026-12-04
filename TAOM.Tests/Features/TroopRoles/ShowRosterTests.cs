using System;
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
/// The armies, hero, cultures and row of the roles_show step: Gondor with a Fountain Guard hero against Gundabad, with a Gondor spear or pike troop of level 21 or more.
/// </summary>
[TestClass]
public class ShowRosterTests
{
    private const string Step = "roles_show";

    private static Dictionary<string, XElement> Troops(string file) =>
        XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file)).Descendants("NPCCharacter")
            .ToDictionary(e => (string?)e.Attribute("id") ?? "", e => e);

    private static JObject Generated() =>
        (JObject)JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))["troops"]!;

    // ---- hero, armies and cultures ----

    [TestMethod]
    public void HeroFor_AnswersFountainGuardForShow_AndStandardHeroForEveryOtherList()
    {
        Assert.AreEqual("gondor_mt_fountain_guard", SeatTrialRoster.ShowHero);
        foreach (var steps in new[] { Step, " Roles_Show " })
            Assert.AreEqual(SeatTrialRoster.ShowHero, SeatTrialRoster.HeroFor(steps), steps);

        foreach (var steps in new string?[] { null, "", "enter,fly", "roles_battle", "roles_screen", "warg_full", "brace_probe" })
            Assert.AreEqual(SeatTrialRoster.Hero, SeatTrialRoster.HeroFor(steps), steps ?? "null");
    }

    [TestMethod]
    public void TheShowArmies_AndCultures_MatchTheContract()
    {
        foreach (var steps in new[] { Step, " Roles_Show " })
        {
            Assert.AreSame(SeatTrialRoster.ShowPlayer, SeatTrialRoster.PlayerFor(steps), steps);
            Assert.AreSame(SeatTrialRoster.ShowEnemy, SeatTrialRoster.EnemyFor(steps), steps);
            Assert.AreEqual("gondor", SeatTrialRoster.PlayerCultureFor(steps), steps);
            Assert.AreEqual("gundabad", SeatTrialRoster.EnemyCultureFor(steps), steps);
        }

        var player = SeatTrialRoster.ShowPlayer.ToDictionary(g => g.Id, g => g.Count);
        Assert.AreEqual(6, player.Count);
        Assert.AreEqual(40, player["gondor_mt_captain"]);
        Assert.AreEqual(40, player["gondor_da_swan_guard"]);
        Assert.AreEqual(40, player["gondor_ithilien_ranger"]);
        Assert.AreEqual(30, player["gondor_mt_sharpshooter"]);
        Assert.AreEqual(30, player["gondor_da_swan_knight"]);
        Assert.AreEqual(220, SeatTrialRoster.ShowPlayer.Sum(g => g.Count));

        CollectionAssert.AreEqual(
            new[]
            {
                ("gundabad_veteran_berserker", 50),
                ("gundabad_sword_warrior", 70),
                ("gundabad_veteran_spear_warrior", 50),
                ("gundabad_archer", 50),
                ("gundabad_bolgs_ironfang", 30),
                ("gundabad_tracker", 20),
            },
            SeatTrialRoster.ShowEnemy.Select(g => (g.Id, g.Count)).ToArray());
        Assert.AreEqual(270, SeatTrialRoster.ShowEnemy.Sum(g => g.Count));
    }

    [TestMethod]
    public void TheExtraGondorTroop_IsASpearOrPikeOfLevelTwentyOneOrMore()
    {
        var named = new HashSet<string>
        {
            "gondor_mt_captain",
            "gondor_da_swan_guard",
            "gondor_ithilien_ranger",
            "gondor_mt_sharpshooter",
            "gondor_da_swan_knight",
        };
        var extra = SeatTrialRoster.ShowPlayer.Single(g => !named.Contains(g.Id));
        Assert.AreEqual(40, extra.Count);

        var gondor = Troops("troops_gondor.xml");
        Assert.IsTrue(gondor.ContainsKey(extra.Id), extra.Id + " must be in troops_gondor.xml");
        var level = int.Parse((string)gondor[extra.Id].Attribute("level")!);
        Assert.IsTrue(level >= 21, extra.Id + " level is " + level);

        var fn = (string?)Generated()[extra.Id]?["function"];
        Assert.IsTrue(fn == "spear" || fn == "pike", extra.Id + " function is " + fn);
    }

    [TestMethod]
    public void NoManOfTheArmies_IsOfTheHerosOwnTroop()
    {
        Assert.IsFalse(SeatTrialRoster.ShowPlayer.Concat(SeatTrialRoster.ShowEnemy).Any(g => g.Id == SeatTrialRoster.ShowHero), "the engine keeps one man alone in each formation for the player's own troop");
    }

    [TestMethod]
    public void TheShowHero_IsAFootSoldierWithAShield_AndEveryTroopMatchesItsSidesCulture()
    {
        var gondor = Troops("troops_gondor.xml");
        var gundabad = Troops("troops_gundabad.xml");

        var hero = gondor[SeatTrialRoster.ShowHero];
        Assert.AreEqual("Infantry", (string?)hero.Attribute("default_group"));
        Assert.IsFalse(hero.Descendants("equipment").Any(e => (string?)e.Attribute("slot") == "Horse"));
        Assert.IsTrue(hero.Descendants("equipment").Any(e => ((string?)e.Attribute("id") ?? "").Contains("shield")));

        foreach (var group in SeatTrialRoster.ShowPlayer)
        {
            Assert.IsTrue(gondor.ContainsKey(group.Id), group.Id);
            Assert.AreEqual("Culture.gondor", (string?)gondor[group.Id].Attribute("culture"), group.Id);
        }

        foreach (var group in SeatTrialRoster.ShowEnemy)
        {
            Assert.IsTrue(gundabad.ContainsKey(group.Id), group.Id);
            Assert.AreEqual("Culture.gundabad", (string?)gundabad[group.Id].Attribute("culture"), group.Id);
        }
    }

    [TestMethod]
    public void Missing_ChecksHeroForInsteadOfStandardHero_AndEveryShowIdOnce()
    {
        var asked = new List<string>();
        var known = new HashSet<string>(Troops("troops_gondor.xml").Keys.Concat(Troops("troops_gundabad.xml").Keys));

        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, id => { asked.Add(id); return known.Contains(id); }, Step).Count);
        CollectionAssert.Contains(asked, SeatTrialRoster.ShowHero);
        CollectionAssert.DoesNotContain(asked, SeatTrialRoster.Hero, "roles_show does not require lord_1_9");
        Assert.AreEqual(asked.Count, asked.Distinct().Count(), "every character id checked once");

        CollectionAssert.AreEqual(new[] { "culture:gondor" }, SeatTrialRoster.Missing(c => c != "gondor", known.Contains, Step).ToArray());
        CollectionAssert.AreEqual(new[] { "culture:gundabad" }, SeatTrialRoster.Missing(c => c != "gundabad", known.Contains, Step).ToArray());
        CollectionAssert.AreEqual(new[] { "character:" + SeatTrialRoster.ShowHero },
            SeatTrialRoster.Missing(_ => true, id => id != SeatTrialRoster.ShowHero && known.Contains(id), Step).ToArray());
    }

    [TestMethod]
    public void TheOtherSteps_KeepTheirArmiesAndCultures()
    {
        Assert.AreSame(SeatTrialRoster.RolesPlayer, SeatTrialRoster.PlayerFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.WargFullPlayer, SeatTrialRoster.PlayerFor("warg_full"));
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor("roles_battle"));
        Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.EnemyCultureFor("roles_battle"));
        Assert.AreEqual(SeatTrialRoster.PlayerCulture, SeatTrialRoster.PlayerCultureFor(null));
        Assert.AreEqual(SeatTrialRoster.EnemyCulture, SeatTrialRoster.EnemyCultureFor(null));
    }

    // ---- the row and cannot-share rules ----

    [TestMethod]
    public void TheRow_IsKnownByNameNotInAll_WithItsBudget()
    {
        Assert.AreEqual(Step, RolesTrialRows.Show);
        Assert.IsTrue(RolesTrialRows.ShowNamedIn(" Roles_Show "));
        Assert.IsFalse(RolesTrialRows.ShowNamedIn("roles_battle"));
        Assert.IsFalse(RolesTrialRows.ShowNamedIn(null));
        Assert.IsTrue(RolesTrialRows.NamedIn(Step));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step));

        var row = RolesTrialRows.Rows.Single(r => r.Name == Step);
        Assert.AreEqual(ShowTrialRules.BudgetSeconds, row.BudgetSeconds);
        Assert.AreEqual(0, row.Requires.Count);
        var index = RolesTrialRows.Rows.ToList().FindIndex(r => r.Name == Step);
        Assert.AreEqual(RolesTrialRows.WargFull, RolesTrialRows.Rows[index - 1].Name);
        Assert.AreEqual(RolesTrialRows.BraceProbe, RolesTrialRows.Rows[index + 1].Name);
    }

    [TestMethod]
    public void TheStep_IsAcceptedAlone()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var alone, out _));
        CollectionAssert.AreEqual(new[] { Step }, alone.Select(s => s.Name).ToArray());
    }

    [DataTestMethod]
    [DataRow("enter,roles_show")]
    [DataRow("enter,fly,roles_show")]
    [DataRow("roles_show,hero_falls")]
    [DataRow("roles_show,stamina_gate")]
    [DataRow("enter,crew_mumakil,roles_show")]
    [DataRow("roles_show,roles_battle")]
    [DataRow("warg_full,roles_show")]
    [DataRow("roles_show,brace_probe")]
    public void TheStep_BesideAnyOtherStep_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error), list);
        Assert.AreEqual(0, steps.Count);
        Assert.IsTrue(error.Length > 0);
    }
}
