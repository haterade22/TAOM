using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The thrown weapons in the chariot crews' fourth weapon slot (#1681): every battle roster of the nine chariot troops holds it in Item3.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedChariotThrownWeaponsTests
{
    private static XElement Troop(string file, string id) =>
        XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file)).Descendants("NPCCharacter").Single(n => (string?)n.Attribute("id") == id);

    private static string[] Item3Of(string file, string id) =>
        Troop(file, id).Descendants("EquipmentRoster").Where(r => (string?)r.Attribute("civilian") != "true")
            .Select(r => r.Elements("equipment").Where(e => (string?)e.Attribute("slot") == "Item3").Select(e => (string?)e.Attribute("id") ?? "").SingleOrDefault() ?? "").ToArray();

    [DataTestMethod]
    [DataRow("troops_erebor.xml", "ironpass_ram_chariot", "Item.southern_throwing_axe_1_t4", DisplayName = "Ironpass Ram Chariot: the thrown axe of the Erebor troops")]
    [DataRow("troops_erebor.xml", "ironpass_war_chariot", "Item.southern_throwing_axe_1_t4", DisplayName = "Ironpass War Chariot: the thrown axe")]
    [DataRow("troops_erebor.xml", "ironpass_steel_chariot", "Item.southern_throwing_axe_1_t4", DisplayName = "Ironpass Steel Chariot: the thrown axe")]
    [DataRow("troops_rhun_new.xml", "wainrider_raider_chariot", "Item.eastern_javelin_3_t4", DisplayName = "Raider-Chariot (level 26): the javelin of Rhun's level 26 foot troops")]
    [DataRow("troops_rhun_new.xml", "wainrider_war_chariot", "Item.eastern_javelin_3_t4", DisplayName = "War-Chariot (level 31): the javelin of Rhun's level 31 foot troops")]
    [DataRow("troops_rhun_new.xml", "wainrider_sun_chariot", "Item.eastern_javelin_3_t4", DisplayName = "Sun-Chariot (level 36): the javelin of Rhun's level 36 foot troops")]
    [DataRow("troops_rhun_new.xml", "wainrider_swift_chariot", "Item.eastern_throwing_spear_1_t3", DisplayName = "Swift-Chariot keeps the Jagged Throwing Spear")]
    [DataRow("troops_rhun_new.xml", "wainrider_warlord_chariot", "Item.eastern_throwing_spear_1_t3", DisplayName = "Warlord Chariot keeps the Jagged Throwing Spear")]
    [DataRow("troops_rhun_new.xml", "rhun_khamul_black_chariot", "Item.eastern_javelin_3_t4", DisplayName = "Khamul's Black Chariot: Rhun's javelin, so the charioteer's missile bonus has a weapon")]
    public void EachBattleRosterOfAChariotTroop_HoldsItsThrownWeaponInItem3(string file, string id, string expected)
    {
        var rosters = Item3Of(file, id);

        Assert.IsTrue(rosters.Length > 0, id + " has battle rosters");
        foreach (var item in rosters)
            Assert.AreEqual(expected, item, id);
    }
}
