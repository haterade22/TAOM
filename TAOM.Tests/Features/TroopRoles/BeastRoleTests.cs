using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;

// The beast function and the two weights above heavy (#1649, the maintainer, 2026-11-30): a troll is an extra heavy beast and no longer a troop with no
// role, and a troop's bonus against beasts is one more number on the bonusVs row. A rider, a mount and a beast are one bonus: the larger percent counts,
// the two are never added.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BeastRoleTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();
    private static readonly TroopRoleService Service = new TroopRoleService();

    private static TroopTraits Spear(float mounted, float beast) =>
        TroopTraitsBuilder.Build(new TraitSet { BonusVs = new BonusVsRow { MountedPercent = mounted, BeastPercent = beast } }, NoRaces);

    private static TroopBlow Blow(bool victimMounted = false, bool victimIsMount = false, bool victimIsBeast = false) =>
        new TroopBlow(0f, true, victimMounted, victimIsMount, 0, 0UL, false, victimIsBeast: victimIsBeast);

    private static float Scale(TroopTraits attacker, TroopBlow blow) => Service.ScaleDamage(attacker, TroopTraits.None, in blow, 100f);

    // ---- the names ----

    [TestMethod]
    public void TheDataNames_OfTheTwoNewWeightsAndTheNewFunction_Parse_AndReadBack()
    {
        Assert.IsTrue(TroopRoleNames.TryWeight("extra_heavy", out var extra));
        Assert.AreEqual(TroopRoleWeight.ExtraHeavy, extra);
        Assert.IsTrue(TroopRoleNames.TryWeight("colossal", out var colossal));
        Assert.AreEqual(TroopRoleWeight.Colossal, colossal);
        Assert.IsTrue(TroopRoleNames.TryFunction("beast", out var beast));
        Assert.AreEqual(TroopRoleFunction.Beast, beast);
        Assert.AreEqual("beast", TroopRoleNames.NameOf(TroopRoleFunction.Beast));
    }

    // ---- the bonus against a beast ----

    [TestMethod]
    public void ABeast_TakesTheBeastPercent_AndAManWhoIsNoBeastTakesNone()
    {
        var spear = Spear(mounted: 0f, beast: 30f);

        Assert.AreEqual(130f, Scale(spear, Blow(victimIsBeast: true)), Delta);
        Assert.AreEqual(100f, Scale(spear, Blow()), Delta);
    }

    [TestMethod]
    public void ARiderAMountAndABeast_AreOneBonus_TheLargerPercentCounts_AndTheTwoAreNeverAdded()
    {
        Assert.AreEqual(130f, Scale(Spear(30f, 30f), Blow(victimMounted: true, victimIsMount: true, victimIsBeast: true)), Delta);
        Assert.AreEqual(150f, Scale(Spear(30f, 50f), Blow(victimMounted: true, victimIsBeast: true)), Delta);
        Assert.AreEqual(140f, Scale(Spear(40f, 20f), Blow(victimMounted: true, victimIsBeast: true)), Delta);
        Assert.AreEqual(130f, Scale(Spear(30f, 30f), Blow(victimMounted: true)), Delta);
    }

    [TestMethod]
    public void TheMerge_AddsTheBeastPercentsScaled_AndTheValidatorRefusesANumberThatIsNone()
    {
        var a = new TraitSet { BonusVs = new BonusVsRow { BeastPercent = 20f } };
        var b = new TraitSet { BonusVs = new BonusVsRow { BeastPercent = 5f } };

        Assert.AreEqual(35f, TraitMerge.Combine(a, 1.5f, b, 1f).BonusVs!.BeastPercent, Delta);
        Assert.IsNull(TraitValidator.Problem(a));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { BonusVs = new BonusVsRow { BeastPercent = float.NaN } }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { BonusVs = new BonusVsRow { BeastPercent = -5f } }));
    }

    [TestMethod]
    public void ARowWithOnlyABeastPercent_BuildsATrait_AndARowOfZerosBuildsNone()
    {
        Assert.AreEqual(30f, Spear(0f, 30f).BonusVs!.BeastPercent, Delta);
        Assert.IsNull(Spear(0f, 0f).BonusVs);
    }

    // ---- where the blow learns that the victim is a beast ----

    [TestMethod]
    public void TheDamageHook_TakesTheBeastFromTheVictimsProfile_OrForAMountFromItsRiders_AndReadsTheVictimsProfileOnce()
    {
        var hooks = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs", stripComments: true);

        StringAssert.Contains(hooks, "var victimProfile = attack.IsVictimAgentMount ? TroopRoleProfile.None : runtime.ProfileOf(attack.VictimAgentCharacter);");
        StringAssert.Contains(hooks, "var beastProfile = attack.IsVictimAgentMount && collision.IsMissile ? runtime.ProfileOf(attack.VictimRiderAgentCharacter) : victimProfile;");
        var mountReturn = hooks.IndexOf("if (attack.IsVictimAgentMount && !collision.IsMissile)", System.StringComparison.Ordinal);
        var earlyReturn = hooks.IndexOf("&& mountWeak == 0f)", System.StringComparison.Ordinal);
        Assert.IsTrue(mountReturn >= 0 && earlyReturn >= 0, "both anchors are in the hook source");
        Assert.IsTrue(mountReturn > earlyReturn,
            "a melee blow at a mount reads the rider's profile only after the early return");
        StringAssert.Contains(hooks, "BlowOf(in attack, in collision, WeaponBitOf(in attack), beastProfile.Function == TroopRoleFunction.Beast);");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(hooks, @"runtime\.ProfileOf\(attack\.VictimAgentCharacter\)").Count - 1,
            "the damage path and the missile ward each read it once, and the blow reads none");
    }

    [TestMethod]
    public void EveryCharacterOfATrollRace_InAnyDataFile_IsABeast_NotOnlyTheTroopsOfTheTroopFiles()
    {
        var generated = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")));
        var root = RepoPaths.RepoPath("Main", "_Module", "ModuleData");
        var trolls = new List<string>();
        var riders = new List<string>();
        foreach (var file in System.IO.Directory.EnumerateFiles(root, "*.xml", System.IO.SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Languages/"))
                continue;
            System.Xml.Linq.XDocument doc;
            try { doc = System.Xml.Linq.XDocument.Load(file); }
            catch (System.Xml.XmlException) { continue; }
            foreach (var npc in doc.Descendants("NPCCharacter"))
            {
                var id = (string?)npc.Attribute("id");
                if (id == null)
                    continue;
                var race = (string?)npc.Attribute("race");
                if (race == "cave_troll" || race == "hill_troll")
                    trolls.Add(id);
                if (npc.Descendants("equipment").Any(e => (string?)e.Attribute("slot") == "Horse" && ((string?)e.Attribute("id") == "Item.taom_mumakil" || (string?)e.Attribute("id") == "Item.taom_war_elephant")))
                    riders.Add(id);
            }
        }

        CollectionAssert.Contains(trolls, "taom_troll_bandit_cave", "the read found the troll bandits of characters/");
        CollectionAssert.Contains(trolls, "fow_hill_troll", "the read found the trolls of fords_of_war/");
        CollectionAssert.Contains(riders, "harad_mumakil_rider");
        foreach (var id in trolls.Distinct())
            Assert.AreEqual("beast", (string?)generated["troops"]![id]?["function"], id + " has no beast role: a spearman's bonus against beasts would miss it");
        foreach (var id in riders.Distinct())
            Assert.AreEqual("beast_rider", (string?)generated["troops"]![id]?["function"], id + ": the rider of a mumak or a war elephant is a beast rider by his mount, a beast is a troll");
    }

    // ---- the shipped data ----

    [TestMethod]
    public void TheShippedData_MakesEveryTrollAnExtraHeavyBeast_AndTheSpearsBonusNamesBeastsNotRaces()
    {
        var hand = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json")));
        var generated = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")));

        foreach (var troll in new[] { "cave_troll", "hill_troll", "gundabad_mountain_troll" })
        {
            Assert.AreEqual("extra_heavy", (string?)generated["troops"]![troll]?["weight"], troll);
            Assert.AreEqual("beast", (string?)generated["troops"]![troll]?["function"], troll);
        }

        var bonus = hand["functions"]!["spear"]!["bonusVs"]!;
        Assert.AreEqual(30.0, (double)bonus["mountedPercent"]!, 1e-9);
        Assert.AreEqual(30.0, (double)bonus["beastPercent"]!, 1e-9);
        Assert.IsNull(bonus["races"], "the trolls are beasts now: a race list beside it would add a second bonus");
        foreach (var name in new[] { "extra_heavy", "colossal" })
            Assert.IsTrue(((Newtonsoft.Json.Linq.JObject)hand["weights"]![name]!).HasValues, name + " has a row with a trait");
        Assert.IsTrue(((Newtonsoft.Json.Linq.JObject)hand["functions"]!["beast"]!).HasValues, "the beast function has a trait of its own");
        foreach (var map in new[] { "field", "siege" })
            Assert.IsNull(hand["playerFormations"]![map]!["beast"], "a beast has no slot row in a " + map + " battle: the engine's own class places it");
        var raceRoles = (Newtonsoft.Json.Linq.JObject)hand["classifier"]!["raceRoles"]!;
        CollectionAssert.AreEquivalent(new[] { "cave_troll", "hill_troll" }, raceRoles.Properties().Select(p => p.Name).ToArray());
        var mountRoles = hand["classifier"]!["mountRoles"]!;
        Assert.AreEqual("colossal", (string?)mountRoles["taom_mumakil"]!["weight"]);
        Assert.AreEqual("extra_heavy", (string?)mountRoles["taom_war_elephant"]!["weight"]);
        foreach (var mount in new[] { "taom_mumakil", "taom_war_elephant" })
            Assert.AreEqual("beast_rider", (string?)mountRoles[mount]!["function"], mount);
        Assert.AreEqual("HeavyCavalry", (string?)hand["playerFormations"]!["field"]!["beast_rider"], "a beast rider takes the Heavy Cavalry card in a field battle");
        Assert.IsNull(hand["playerFormations"]!["siege"]!["beast_rider"], "a beast rider has no siege row: the engine's dismounted class places it");
    }
}

/// <summary>The encyclopedia words for the new weights, the new function and the bonus against beasts. These build TextObjects, so the class is tagged RequiresGame.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BeastRoleDescriberTests
{
    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config) =>
        new TroopRoleDescriber(TroopRolesTestData.Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TAOM.Features.TaomSettings()));

    [TestMethod]
    public void TheWords_ForTheWeightsTheFunctionAndTheBonus()
    {
        var config = TroopRolesTestData.OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet { BonusVs = new BonusVsRow { MountedPercent = 30f, BeastPercent = 30f } };
        var describer = NewDescriber(config);

        Assert.AreEqual("Extra Heavy", describer.WeightText(TroopRoleWeight.ExtraHeavy).ToString());
        Assert.AreEqual("Colossal", describer.WeightText(TroopRoleWeight.Colossal).ToString());
        Assert.AreEqual("Beast", describer.FunctionText(TroopRoleFunction.Beast).ToString());
        var lines = describer.TraitLines(new TroopRoleSubject("t", "c", TroopRolesTestData.HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();
        CollectionAssert.AreEqual(new[] { "Against riders and mounts: +30% damage", "Against beasts: +30% damage" }, lines);
    }
}
