using System;
using System.Collections.Generic;
using System.IO;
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
/// The armies of the brace probe and its spear sibling (#1652 slice 10): forty Gundabad war-pikes, or forty Gundabad spearmen, with no shield against forty Rohirrim riders, the step's cannot-share rules and the data the choice
/// rests on. The war-pike carries one pike in its only battle set, and the Isengard pike is crafted from the Pike template, which lists the bracing weapon description.
/// </summary>
[TestClass]
public class BraceProbeRosterTests
{
    private const string Step = "brace_probe";
    private const string PikeTroop = "gundabad_guardian_of_the_tower";
    private const string RiderTroop = "rohan_eastemnet_elite_lancer";
    private const string SpearStep = "brace_probe_spear";
    private const string SpearTroop = "gundabad_spear_warrior";
    private const string SpearItem = "taom_ph_gundabad_spear_a02_t4";

    private static XElement Troop(string file, string id) =>
        XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file)).Descendants("NPCCharacter").Single(e => (string?)e.Attribute("id") == id);

    // ---- the armies ----

    [TestMethod]
    public void ThePlayersArmy_IsFortyPikesAndNothingElse()
    {
        foreach (var steps in new[] { Step, "enter,brace_probe", " Brace_Probe " })
        {
            var army = SeatTrialRoster.PlayerFor(steps);

            Assert.AreEqual(1, army.Count, steps);
            Assert.AreEqual(PikeTroop, army[0].Id);
            Assert.AreEqual(40, army[0].Count);
        }
    }

    [TestMethod]
    public void TheSpearStepsArmy_IsFortySpearmenAndNothingElse_AndThePikeStepKeepsItsOwn()
    {
        foreach (var steps in new[] { SpearStep, "enter,brace_probe_spear", " Brace_Probe_Spear " })
        {
            var army = SeatTrialRoster.PlayerFor(steps);

            Assert.AreEqual(1, army.Count, steps);
            Assert.AreEqual(SpearTroop, army[0].Id);
            Assert.AreEqual(40, army[0].Count);
        }

        Assert.AreSame(SeatTrialRoster.BracePlayer, SeatTrialRoster.PlayerFor(Step), "brace_probe is not brace_probe_spear");
        Assert.AreNotSame(SeatTrialRoster.BracePlayer, SeatTrialRoster.PlayerFor(SpearStep));
    }

    [TestMethod]
    public void TheSpearStepsEnemy_IsTheSameFortyRohanRiders_AndItsCulturesAreTheRolesBattlesOwn()
    {
        var enemy = SeatTrialRoster.EnemyFor(SpearStep);

        Assert.AreSame(SeatTrialRoster.BraceEnemy, enemy);
        Assert.AreEqual(RiderTroop, enemy.Single().Id);
        Assert.AreEqual(40, enemy.Single().Count);
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor(SpearStep));
        Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.EnemyCultureFor(SpearStep));
    }

    [TestMethod]
    public void TheEnemy_IsFortyRohanRiders()
    {
        foreach (var steps in new[] { Step, "enter,brace_probe" })
        {
            var enemy = SeatTrialRoster.EnemyFor(steps);

            Assert.AreEqual(1, enemy.Count, steps);
            Assert.AreEqual(RiderTroop, enemy[0].Id);
            Assert.AreEqual(40, enemy[0].Count);
        }
    }

    [TestMethod]
    public void TheCultures_AreTheRolesBattlesOwn()
    {
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor(Step));
        Assert.AreEqual(SeatTrialRoster.RolesEnemyCulture, SeatTrialRoster.EnemyCultureFor(Step));
    }

    [TestMethod]
    public void TheOtherSteps_KeepTheirArmies()
    {
        Assert.AreSame(SeatTrialRoster.Player, SeatTrialRoster.PlayerFor(null));
        Assert.AreSame(SeatTrialRoster.RolesPlayer, SeatTrialRoster.PlayerFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.OutnumberedPlayer, SeatTrialRoster.PlayerFor("roles_outnumbered"));
        Assert.AreSame(SeatTrialRoster.RolesEnemy, SeatTrialRoster.EnemyFor("roles_battle"));
        Assert.AreSame(SeatTrialRoster.OutnumberedEnemy, SeatTrialRoster.EnemyFor("roles_outnumbered"));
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
        CollectionAssert.AreEqual(new[] { "character:" + PikeTroop }, SeatTrialRoster.Missing(_ => true, id => id != PikeTroop && known.Contains(id), Step).ToArray());
        CollectionAssert.AreEqual(new[] { "culture:" + SeatTrialRoster.RolesPlayerCulture }, SeatTrialRoster.Missing(c => c != SeatTrialRoster.RolesPlayerCulture, known.Contains, Step).ToArray());
    }

    [TestMethod]
    public void TheRidersAreRohanCavalry_OfTheRolesBattlesEnemyList()
    {
        Assert.IsTrue(SeatTrialRoster.RolesEnemy.Any(g => g.Id == RiderTroop), "the same rider the roles battle fields");
        var rider = Troop("troops_rohan.xml", RiderTroop);
        Assert.AreEqual("Cavalry", (string?)rider.Attribute("default_group"));
    }

    [TestMethod]
    public void TheRider_IsALancerWithAChargeRow_InTheGeneratedFile()
    {
        var generated = (JObject)JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))["troops"]!;

        Assert.AreEqual("shock_cavalry", (string?)generated[RiderTroop]?["function"], RiderTroop);
    }

    // ---- the data under the choice ----

    [TestMethod]
    public void ThePikeTroop_CarriesOnePikeAndNothingElse_InEveryBattleSet_SoItHasNoShield()
    {
        var troop = Troop("troops_gundabad.xml", PikeTroop);
        var battleSets = troop.Descendants("EquipmentRoster").Where(r => !string.Equals((string?)r.Attribute("civilian"), "true", StringComparison.OrdinalIgnoreCase)).ToList();

        Assert.IsTrue(battleSets.Count >= 1, "a battle set exists");
        foreach (var set in battleSets)
        {
            var slots = set.Elements("equipment").ToDictionary(e => (string)e.Attribute("slot")!, e => (string)e.Attribute("id")!);
            Assert.IsTrue(slots.TryGetValue("Item0", out var weapon), "the first weapon slot is filled");
            StringAssert.StartsWith(weapon, "Item.isengard_pike_", "a pike is the polearm that braces");
            foreach (var slot in new[] { "Item1", "Item2", "Item3", "Horse", "HorseHarness" })
                Assert.IsFalse(slots.ContainsKey(slot), slot + " is empty, so there is no shield and no mount: " + string.Join(",", slots.Keys));
        }
    }

    [TestMethod]
    public void TheSpearTroop_CarriesOnePolearmThatIsNotAPike_AndNothingElse_InEveryBattleSet()
    {
        var troop = Troop("troops_gundabad.xml", SpearTroop);
        var battleSets = troop.Descendants("EquipmentRoster").Where(r => !string.Equals((string?)r.Attribute("civilian"), "true", StringComparison.OrdinalIgnoreCase)).ToList();

        Assert.IsTrue(battleSets.Count >= 1, "a battle set exists");
        foreach (var set in battleSets)
        {
            var slots = set.Elements("equipment").ToDictionary(e => (string)e.Attribute("slot")!, e => (string)e.Attribute("id")!);
            Assert.IsTrue(slots.TryGetValue("Item0", out var weapon), "the first weapon slot is filled");
            Assert.AreEqual("Item." + SpearItem, weapon, "a spear, the polearm the probe asks to brace");
            StringAssert.DoesNotMatch(weapon, new Regex("pike", RegexOptions.IgnoreCase), "the point is a spear that is not a pike");
            foreach (var slot in new[] { "Item1", "Item2", "Item3", "Horse", "HorseHarness" })
                Assert.IsFalse(slots.ContainsKey(slot), slot + " is empty, so there is no shield and no mount: " + string.Join(",", slots.Keys));
        }
    }

    [TestMethod]
    public void TheSpearTroop_IsOnFoot_AndOfTheGundabadCulture()
    {
        var troop = Troop("troops_gundabad.xml", SpearTroop);

        Assert.AreEqual("Infantry", (string?)troop.Attribute("default_group"));
        Assert.AreEqual("Culture.gundabad", (string?)troop.Attribute("culture"));
    }

    [TestMethod]
    public void TheSpearItem_IsCraftedFromTheTwoHandedPolearmTemplate_AndItsBladeIsListedUnderEveryUsageItNeeds()
    {
        var items = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "placeholder_weapons", "ph_items.xml"));
        var item = items.Descendants("CraftedItem").Single(e => (string?)e.Attribute("id") == SpearItem);
        Assert.AreEqual("TwoHandedPolearm", (string?)item.Attribute("crafting_template"));
        var blade = item.Descendants("Piece").Single(p => (string?)p.Attribute("Type") == "Blade").Attribute("id")!.Value;

        var text = File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "placeholder_weapons", "ph_weapon_descriptions.xslt"));
        foreach (var description in new[] { "OneHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm_Couchable", "TwoHandedPolearm_Bracing" })
        {
            var start = text.IndexOf("WeaponDescription[@id='" + description + "']/AvailablePieces", StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, description);
            var end = text.IndexOf("</xsl:template>", start, StringComparison.Ordinal);
            StringAssert.Contains(text.Substring(start, end - start), "id=\"" + blade + "\"", "the blade is listed under " + description);
        }
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheSpearItem_UsagesAreInTheTemplatesOrder_BracingFourth_AndTheHandleIsListedUnderEach()
    {
        var game = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        var root = string.IsNullOrWhiteSpace(game) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : game;
        var xslt = Path.Combine(root, "Modules", "LOTRLOME_Armory", "ModuleData", "weapon_descriptions.xslt");
        var templates = Path.Combine(root, "Modules", "Native", "ModuleData", "crafting_templates.xml");
        if (!File.Exists(xslt) || !File.Exists(templates))
            Assert.Inconclusive("LOTRLOME_Armory and Native are not installed here; the spear's usages cannot be read.");

        var template = XDocument.Load(templates).Descendants("CraftingTemplate").Single(e => (string?)e.Attribute("id") == "TwoHandedPolearm");
        var order = template.Element("WeaponDescriptions")!.Elements("WeaponDescription").Select(d => (string)d.Attribute("id")!).ToList();
        CollectionAssert.AreEqual(new[] { "OneHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm_Couchable", "TwoHandedPolearm_Bracing", "TwoHandedPolearm_Thrown" }, order, "Crafting.cs adds one usage per description, in this order");

        var text = File.ReadAllText(xslt);
        foreach (var description in order.Take(4))
        {
            var start = text.IndexOf("WeaponDescription[@id='" + description + "']/AvailablePieces", StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, description);
            var end = text.IndexOf("<xsl:template", start + 10, StringComparison.Ordinal);
            StringAssert.Contains(text.Substring(start, end - start), "id=\"wm_gundabad_spear_a02_handle\"", "the handle is listed under " + description);
        }
    }

    [TestMethod]
    public void ThePikeTroop_IsOnFoot_AndOfTheGundabadCulture()
    {
        var troop = Troop("troops_gundabad.xml", PikeTroop);

        Assert.AreEqual("Infantry", (string?)troop.Attribute("default_group"));
        Assert.AreEqual("Culture.gundabad", (string?)troop.Attribute("culture"));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void ThePike_IsCraftedFromThePikeTemplate_WhichListsBracing_AndItsPiecesAreListedUnderBracing()
    {
        var game = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        var root = string.IsNullOrWhiteSpace(game) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : game;
        var weapons = Path.Combine(root, "Modules", "LOTRLOME_Armory", "ModuleData", "LOTRLOME_items", "LOTRAOM_weapons.xml");
        var xslt = Path.Combine(root, "Modules", "LOTRLOME_Armory", "ModuleData", "weapon_descriptions.xslt");
        var templates = Path.Combine(root, "Modules", "Native", "ModuleData", "crafting_templates.xml");
        if (!File.Exists(weapons) || !File.Exists(xslt) || !File.Exists(templates))
            Assert.Inconclusive("LOTRLOME_Armory and Native are not installed here; the pike's usages cannot be read.");

        var pike = XDocument.Load(weapons).Descendants("CraftedItem").Single(e => (string?)e.Attribute("id") == "isengard_pike_b");
        Assert.AreEqual("Pike", (string?)pike.Attribute("crafting_template"));
        var pieces = pike.Descendants("Piece").Select(p => (string)p.Attribute("id")!).ToList();
        Assert.AreEqual(2, pieces.Count, "a blade and a handle: the guard and the pommel are not used");

        var template = XDocument.Load(templates).Descendants("CraftingTemplate").Single(e => (string?)e.Attribute("id") == "Pike");
        CollectionAssert.Contains(template.Descendants("WeaponDescription").Select(d => (string?)d.Attribute("id")).ToList(), "TwoHandedPolearm_Bracing");

        var text = File.ReadAllText(xslt);
        var start = text.IndexOf("WeaponDescription[@id='TwoHandedPolearm_Bracing']/AvailablePieces", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "the Armory lists pieces under the bracing description");
        var end = text.IndexOf("<xsl:template", start + 10, StringComparison.Ordinal);
        var bracing = text.Substring(start, end - start);
        foreach (var piece in pieces)
            StringAssert.Contains(bracing, "id=\"" + piece + "\"", piece + " is listed under the bracing description");
    }

    // ---- the step cannot share its battle ----

    [DataTestMethod]
    [DataRow("enter,fly,brace_probe")]
    [DataRow("brace_probe,hero_falls")]
    [DataRow("brace_probe,stamina_gate")]
    [DataRow("enter,crew_mumakil,brace_probe")]
    [DataRow("warg_gaits,enter,brace_probe")]
    [DataRow("enter,spider_gaits,brace_probe")]
    [DataRow("advance_throwers,brace_probe")]
    [DataRow("brace_probe,roles_battle")]
    [DataRow("roles_battle,brace_probe")]
    [DataRow("brace_probe,brace_probe_spear")]
    [DataRow("brace_probe_spear,brace_probe")]
    [DataRow("enter,brace_probe_spear,brace_probe")]
    [DataRow("brace_probe_spear,roles_battle")]
    [DataRow("roles_outnumbered,brace_probe_spear")]
    [DataRow("enter,fly,brace_probe_spear")]
    [DataRow("brace_probe_spear,hero_falls")]
    [DataRow("brace_probe_spear,stamina_gate")]
    [DataRow("enter,crew_mumakil,brace_probe_spear")]
    [DataRow("warg_gaits,enter,brace_probe_spear")]
    [DataRow("enter,spider_gaits,brace_probe_spear")]
    [DataRow("advance_throwers,brace_probe_spear")]
    [DataRow("brace_probe,roles_outnumbered")]
    [DataRow("enter,roles_outnumbered,brace_probe")]
    public void TheStep_BesideAnyStepButEnter_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error), list);
        Assert.AreEqual(0, steps.Count);
        Assert.IsTrue(error.Length > 0);
    }

    [TestMethod]
    public void TheStep_AloneOrBesideEnter_IsAccepted_AndNamesNothingRefused()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var alone, out _));
        CollectionAssert.AreEqual(new[] { Step }, alone.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.TryChoose("brace_probe,enter", out var withEnter, out _));
        CollectionAssert.AreEqual(new[] { "enter", Step }, withEnter.Select(s => s.Name).ToArray());
    }

    [TestMethod]
    public void TheSpearStep_AloneOrBesideEnter_IsAccepted()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(SpearStep, out var alone, out _));
        CollectionAssert.AreEqual(new[] { SpearStep }, alone.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.TryChoose("brace_probe_spear,enter", out var withEnter, out _));
        CollectionAssert.AreEqual(new[] { "enter", SpearStep }, withEnter.Select(s => s.Name).ToArray());
    }

    [TestMethod]
    public void TheRule_NamesTheFirstStepThatCannotShare_AndNullWhenTheListMayRun()
    {
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "enter", Step }));
        Assert.AreEqual("fly", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "fly", Step }));
        Assert.AreEqual("roles_battle", RolesTrialRows.StepThatCannotShareARolesBattle(new[] { Step, "roles_battle" }));
        Assert.IsNull(RolesTrialRows.StepThatCannotShareARolesBattle(new[] { "fly", "enter" }));
    }

    [TestMethod]
    public void TheRow_IsKnownByNameNotInAll_AndTheBraceHelpersReadTheList()
    {
        Assert.IsTrue(RolesTrialRows.BraceProbeNamedIn(" Brace_Probe,enter"));
        Assert.IsFalse(RolesTrialRows.BraceProbeNamedIn("roles_battle"));
        Assert.IsFalse(RolesTrialRows.BraceProbeNamedIn(null));
        Assert.IsTrue(RolesTrialRows.NamedIn(Step), "the roles battle's cultures and settings follow any roles row");
        Assert.AreEqual(10, RolesTrialRows.Rows.Count);
        Assert.AreEqual(Step, RolesTrialRows.BraceProbe);
        Assert.AreEqual(SpearStep, RolesTrialRows.BraceProbeSpear);
        Assert.AreEqual(SpearStep, RolesTrialRows.Rows.Last().Name, "the spear step is the last row, beside its sibling");
        Assert.AreEqual(RolesTrialRows.Rows.Single(r => r.Name == Step).BudgetSeconds, RolesTrialRows.Rows.Last().BudgetSeconds);
        Assert.IsTrue(RolesTrialRows.BraceProbeSpearNamedIn(" Brace_Probe_Spear,enter"));
        Assert.IsFalse(RolesTrialRows.BraceProbeSpearNamedIn(Step));
        Assert.IsFalse(RolesTrialRows.BraceProbeNamedIn(SpearStep), "each helper names its own step");
        Assert.IsTrue(RolesTrialRows.NamedIn(SpearStep));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step || s.Name == SpearStep));
        Assert.IsTrue(Regex.IsMatch(Step, "^[a-z_]+$"));
    }
}
