using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The role variants (#1691) of the two shipped files through the real resolver: the shieldbearer's elite and spear variants and the shock
// cavalry's heavy variant, with literals read from the data. A number that changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedRoleVariantsResolveTests
{
    private const float Delta = 0.0001f;

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    private static JObject Hand() =>
        JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles.json")));

    private static JObject Generated() =>
        (JObject)JObject.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troop_roles", "troop_roles_generated.json")))["troops"]!;

    [TestMethod]
    public void GundabadBolgsIronfang_EliteShieldbearerOfARareCulture_HasTheScaledWardRallyKnockbackAndFear()
    {
        var traits = Shipped().Resolve("gundabad_bolgs_ironfang", "gundabad", HumanRaceId).Traits;

        Assert.AreEqual(0.65f, traits.MissileWardChance, Delta, "(0.4 + 0.1) x 1.3");
        Assert.AreEqual(1.95f, traits.Rally!.MoralePerSecond, Delta);
        Assert.AreEqual(39f, traits.ShockResist!.KnockbackPercent, Delta);
        Assert.AreEqual(57.5f, traits.ShockResist.FearPercent, Delta, "25 x 1.3 from elite plus 25 unscaled from steadfast");
    }

    [TestMethod]
    public void OrthancGuard_ATierSixShieldbearer_HasTheBareWardAndNoRally()
    {
        var traits = Shipped().Resolve("orthanc_guard", "isengard", HumanRaceId).Traits;

        Assert.AreEqual(0.4f, traits.MissileWardChance, Delta);
        Assert.IsNull(traits.Rally);
    }

    [TestMethod]
    public void MordorUrukShieldbearer_ASpearShieldbearerOfAnUncommonCulture_HasTheSetSpearAndTheRiderBonus()
    {
        var traits = Shipped().Resolve("mordor_uruk_shieldbearer", "mordor", HumanRaceId).Traits;

        Assert.AreEqual(46f, traits.SetSpear!.MountedPercent, Delta, "40 x 1.15");
        Assert.AreEqual(34.5f, traits.BonusVs!.MountedPercent, Delta, "30 x 1.15");
    }

    [TestMethod]
    public void IsengardOrcReaver_ASwordShieldbearer_HasNoRiderBonus()
    {
        var traits = Shipped().Resolve("isengard_orc_reaver", "isengard", HumanRaceId).Traits;

        Assert.IsNull(traits.BonusVs);
        Assert.IsNull(traits.SetSpear);
    }

    [TestMethod]
    public void HaradSerpCavalry_AHeavyShockCavalryOfARareCulture_HasTheScaledDismountResistance()
    {
        var traits = Shipped().Resolve("harad_serp_cavalry", "aserai", HumanRaceId).Traits;

        Assert.AreEqual(39f, traits.ShockResist!.DismountPercent, Delta, "30 x 1.3");
    }

    [TestMethod]
    public void HaradSerpLancer_AUniqueHeavyShockCavalry_HasTheDismountResistanceAtTheUniqueFactor()
    {
        var traits = Shipped().Resolve("harad_serp_lancer", "aserai", HumanRaceId).Traits;

        Assert.AreEqual(52.5f, traits.ShockResist!.DismountPercent, Delta, "30 x the unique 1.75 (39 at Harad's rare 1.3 before #1716)");
    }

    [TestMethod]
    public void ArthedainLancer_AMediumShockCavalry_HasNoDismountResistance()
    {
        var traits = Shipped().Resolve("arthedain_lancer", "arthedain", HumanRaceId).Traits;

        Assert.AreEqual(0f, traits.ShockResist?.DismountPercent ?? 0f, Delta);
    }

    [TestMethod]
    public void GondorDaSwanKnight_AUniqueHeavyShockCavalry_ChargesAndResistsAtFiftyTwoPointFive()
    {
        var traits = Shipped().Resolve("gondor_da_swan_knight", "gondor", HumanRaceId).Traits;

        Assert.AreEqual(52.5f, traits.Charge!.DamagePercent, Delta, "30 x the unique 1.75 (45 at Gondor's legendary 1.5 before #1716)");
        Assert.AreEqual(52.5f, traits.ShockResist!.DismountPercent, Delta, "30 x the unique 1.75");
    }

    [TestMethod]
    public void EveryVariantNameInTheGeneratedFile_StandsOnItsFunction()
    {
        var hand = Hand();
        var functions = (JObject)hand["functions"]!;
        var shared = hand["everyFunction"]?["variants"] as JObject;
        var named = 0;
        foreach (var troop in Generated().Properties())
        {
            var names = (troop.Value["variants"] as JArray)?.Select(n => (string)n!).ToList();
            if (names == null)
                continue;
            var functionName = (string)troop.Value["function"]!;
            var table = functions[functionName]?["variants"] as JObject;
            foreach (var name in names)
            {
                named++;
                var isShared = functionName != "beast" && shared?[name] != null;
                Assert.IsTrue(table?[name] != null || isShared, troop.Name + " names variant " + name + ", which its function does not have");
            }
        }

        Assert.IsTrue(named > 50, "the scan found the variants (a floor, so an empty read cannot pass): " + named);
    }

    [TestMethod]
    public void TheSpearVariant_HasTheSpearRowsRiderBonusSetSpearAndReach()
    {
        var config = Provider().GetConfig();
        var spear = config.Functions[TroopRoleFunction.Spear];
        var variant = config.FunctionVariants[TroopRoleFunction.Shieldbearer]["spear"];

        Assert.AreEqual(spear.BonusVs!.MountedPercent, variant.BonusVs!.MountedPercent, Delta);
        Assert.AreEqual(spear.BonusVs.BeastPercent, variant.BonusVs.BeastPercent, Delta);
        Assert.AreEqual(spear.SetSpear!.MountedPercent, variant.SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(spear.SetSpear.RearChance, variant.SetSpear.RearChance, Delta);
        Assert.AreEqual(spear.Reach!.KnockbackPenetration, variant.Reach!.KnockbackPenetration, Delta);
        Assert.AreEqual(spear.Reach.NonTipPercent, variant.Reach.NonTipPercent, Delta);
    }

    [TestMethod]
    public void TheClassifierAndTheFunctionRowsNameTheSameVariants()
    {
        var hand = Hand();
        var rules = Named((JObject)hand["classifier"]!["variants"]!).SelectMany(f => Named((JObject)f.Value).Select(v => f.Name + "." + v.Name)).ToList();
        var rows = Named((JObject)hand["functions"]!).Where(f => f.Value["variants"] != null)
            .SelectMany(f => Named((JObject)f.Value["variants"]!).Select(v => f.Name + "." + v.Name)).ToList();

        Assert.IsTrue(rules.Count > 0);
        CollectionAssert.AreEquivalent(rules, rows);
        var sharedRules = Named((JObject)hand["classifier"]!["everyFunctionVariants"]!).Select(p => p.Name).ToList();
        var sharedRows = Named((JObject)hand["everyFunction"]!["variants"]!).Select(p => p.Name).ToList();
        Assert.IsTrue(sharedRules.Count > 0);
        CollectionAssert.AreEquivalent(sharedRules, sharedRows);

        static System.Collections.Generic.IEnumerable<JProperty> Named(JObject table) => table.Properties().Where(p => !p.Name.StartsWith("_"));
    }
}
