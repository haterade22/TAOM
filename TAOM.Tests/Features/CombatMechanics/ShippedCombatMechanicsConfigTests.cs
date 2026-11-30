using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.CombatMechanics;

namespace TAOM.Tests.Features.CombatMechanics;

/// <summary>
/// Pins the combat-mechanics config actually shipped to players, and its agreement with the compiled
/// defaults and the MCM default.
///
/// Shield penetration is the reason this file exists. It ships OFF with empty grant lists since
/// 2026-08-17, and that state is spread across THREE surfaces which must agree: this JSON, the
/// compiled <see cref="ShieldPenetrationConfig"/> initializers (the revert-to target when the JSON
/// fails validation), and <see cref="TaomSettings.EnableShieldPenetration"/> (the MCM default).
/// Before this file, only the compiled surface was covered: restoring "Javelin" to the shipped JSON
/// would have handed every player a live class-wide shield-penetration grant with the whole suite
/// still green. The provider is fail-soft by design, so a bad shipped file reverts to defaults and
/// looks fine while ignoring what was authored.
/// </summary>
[TestClass]
public class ShippedCombatMechanicsConfigTests
{
    private static string RepoRoot => Path.GetFullPath(
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\.."));

    private static string ModuleDataPath => Path.Combine(RepoRoot, @"Main\_Module\ModuleData");

    private static string ConfigPath =>
        Path.Combine(ModuleDataPath, "combat_mechanics", "combat_mechanics_config.json");

    private IModLogger _logger = null!;
    private CombatMechanicsConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(ModuleDataPath);
        _logger = Substitute.For<IModLogger>();
        _sut = new CombatMechanicsConfigProvider(pathService, _logger);
    }

    // ---- Cavalry (#610) ------------------------------------------------------------------------

    [TestMethod]
    public void ShippedConfig_ChargeKnockdown_IsVanillaParityWithAnyAngleAutoFloor()
    {
        // Mike, 2026-09-17: every ordinary victim gets vanilla's rule (the floor never scales the
        // penetration below it) and a full-speed horse + man contact floors a man from any angle
        // (auto ratio 6 == horse 400 + rider 80 over man 80). Change these with a control battle.
        var c = _sut.GetConfig().ChargeKnockdown;

        Assert.AreEqual(6f, c.NeutralWeightRatio, 0.0001f);
        Assert.AreEqual(6f, c.AutoKnockdownWeightRatio, 0.0001f);
        Assert.AreEqual(1f, c.MinPenetrationFactor, 0.0001f);
        Assert.AreEqual(0.4f, c.HorseChargePenetration, 0.0001f);
    }

    [TestMethod]
    public void ShippedConfig_OrcShieldCrushRaces_MatchCompiledDefaultsAndIncludeTheNine()
    {
        // Mike, 2026-09-23 (#644): three of the Nine had orc shield-crush only because they were
        // tagged uruk; as race nazghul all nine get it, beside sauron. The compiled list is what a
        // missing or invalid file reverts to, so the two surfaces agree entry for entry.
        var shipped = _sut.GetConfig().CrushThrough.OrcShieldCrushRaces;

        CollectionAssert.AreEqual(new CombatMechanicsConfig().CrushThrough.OrcShieldCrushRaces, shipped);
        CollectionAssert.Contains(shipped, "nazghul");
    }

    [TestMethod]
    public void ShippedConfig_SkillWindow_IsScaledToTheTroopSkillCurve()
    {
        // #343: the troop skill curve now tops out at 260 where it reached 390, so the skill window
        // was scaled by 260/390 (dead zone 30 to 20, target delta 200 to 135; the race bonuses
        // in the next test). The compiled
        // defaults are what an invalid file reverts to, so both surfaces agree.
        var shipped = _sut.GetConfig().CrushThrough;
        var compiled = new CombatMechanicsConfig().CrushThrough;

        Assert.AreEqual(20, shipped.SkillDeadZone);
        Assert.AreEqual(135, shipped.SkillTargetDelta);
        Assert.AreEqual(compiled.SkillDeadZone, shipped.SkillDeadZone);
        Assert.AreEqual(compiled.SkillTargetDelta, shipped.SkillTargetDelta);
    }

    [TestMethod]
    public void ShippedConfig_SkillCurveExponent_KeepsTheCurveShapeOverTheScaledWindow()
    {
        // #343: the window between the dead zone and the target delta shrank from 170 skill points
        // to 115, so the exponent grows by 170/115. Halfway through the window the chance is then
        // the same share of its full value as with the old tuning (30, 200, 0.008097).
        var shipped = _sut.GetConfig().CrushThrough;
        var compiled = new CombatMechanicsConfig().CrushThrough;

        double before = ShareAtHalfWindow(200 - 30, 0.008097);
        double now = ShareAtHalfWindow(shipped.SkillTargetDelta - shipped.SkillDeadZone, shipped.SkillCurveExponent);

        Assert.AreEqual(before, now, 0.001);
        Assert.AreEqual(compiled.SkillCurveExponent, shipped.SkillCurveExponent, 0.000001f);
    }

    // CrushThroughService.EvaluateSkillCurve: (1 - e^(-(delta - deadZone) * exponent)) / (1 - e^(-window * exponent)).
    private static double ShareAtHalfWindow(double window, double exponent) =>
        (1.0 - Math.Exp(-(window / 2.0) * exponent)) / (1.0 - Math.Exp(-window * exponent));

    [TestMethod]
    public void ShippedConfig_RaceCrushBonuses_AreScaledWithTheSkillWindow()
    {
        // #343: the race bonuses are added to the weapon-skill gap, so they were scaled by 260/390
        // with the window (elf and Sauron attack 20 to 13, dwarf defence 15 to 10). The compiled
        // rows are what an invalid file reverts to, so both surfaces agree.
        var shipped = _sut.GetConfig().RaceModifiers;
        var compiled = new CombatMechanicsConfig().RaceModifiers;

        Assert.AreEqual(13f, shipped["elf"].CtbAttackBonus, 0.0001f);
        Assert.AreEqual(13f, shipped["sauron"].CtbAttackBonus, 0.0001f);
        Assert.AreEqual(10f, shipped["dwarf"].CtbDefenseBonus, 0.0001f);
        foreach (var race in new[] { "elf", "sauron", "dwarf" })
        {
            Assert.AreEqual(compiled[race].CtbAttackBonus, shipped[race].CtbAttackBonus, 0.0001f, race);
            Assert.AreEqual(compiled[race].CtbDefenseBonus, shipped[race].CtbDefenseBonus, 0.0001f, race);
        }
    }

    [TestMethod]
    public void ShippedConfig_OnlyTrollsDwarvesAndSauronResistAHorse()
    {
        // Once the weight term stops protecting the 160-weight victims, the race rows are the
        // only thing keeping a troll on its feet; uruk-hai deliberately lost theirs (parity).
        var races = _sut.GetConfig().RaceModifiers;

        Assert.AreEqual(4f, races["cave_troll"].KnockdownResistanceMultiplier, 0.0001f);
        Assert.AreEqual(4f, races["hill_troll"].KnockdownResistanceMultiplier, 0.0001f);
        Assert.AreEqual(2.5f, races["dwarf"].KnockdownResistanceMultiplier, 0.0001f);
        Assert.AreEqual(3f, races["sauron"].KnockdownResistanceMultiplier, 0.0001f);
        Assert.AreEqual(1f, races["uruk_hai"].KnockdownResistanceMultiplier, 0.0001f);
    }

    [TestMethod]
    public void ShippedConfig_BothTrollsCarry1000BaseHitPoints_AndNoOtherRaceDoes()
    {
        // The cave and the hill troll have 1000 health (the user, 2026-11-23; 200 since Mike, 2026-09-25). Custom Battle
        // reads the Monster's hit_points; the campaign starts every troop at 100, so this row is what lifts a campaign troll.
        var races = _sut.GetConfig().RaceModifiers;
        var compiled = new CombatMechanicsConfig().RaceModifiers;

        Assert.AreEqual(1000, races["cave_troll"].BaseHitPoints);
        Assert.AreEqual(1000, races["hill_troll"].BaseHitPoints);
        Assert.AreEqual(1000, compiled["cave_troll"].BaseHitPoints, "the compiled default is the revert-to target");
        Assert.AreEqual(1000, compiled["hill_troll"].BaseHitPoints);
        foreach (var pair in races)
            if (pair.Key != "cave_troll" && pair.Key != "hill_troll")
                Assert.AreEqual(0, pair.Value.BaseHitPoints, pair.Key + " gained a base hit point row");
    }

    [TestMethod]
    public void ShippedConfig_ChargeDamage_MatchesMikesKingdomTable()
    {
        var m = _sut.GetConfig().ChargeDamage.CultureMultipliers;

        foreach (var elf in new[] { "mirkwood", "lothlorien", "rivendell", "lindon" })
            Assert.AreEqual(1.6f, m[elf], 0.0001f, elf);
        Assert.AreEqual(1.5f, m["vlandia"], 0.0001f, "Rohan");
        Assert.AreEqual(1.4f, m["khuzait"], 0.0001f, "Rhun");
        Assert.AreEqual(1.3f, m["gondor"], 0.0001f);
        Assert.AreEqual(1.3f, m["arthedain"], 0.0001f, "Arthedain rides like Gondor");
        Assert.AreEqual(1.2f, m["sturgia"], 0.0001f, "Dale");
        foreach (var orc in new[] { "mordor", "isengard", "gundabad", "dolguldur", "umbar" })
            Assert.AreEqual(1.2f, m[orc], 0.0001f, orc);
        Assert.AreEqual(1f, m["erebor"], 0.0001f, "dwarves do not ride");
    }

    [TestMethod]
    public void CompiledDefaults_ChargeDamage_MatchTheShippedFile()
    {
        // The compiled table is the fallback for a missing or unreadable file, so it carries every
        // culture row the shipped file does.
        var shipped = _sut.GetConfig().ChargeDamage.CultureMultipliers;
        var compiled = new ChargeDamageConfig().CultureMultipliers;

        CollectionAssert.AreEquivalent(shipped.Keys.ToList(), compiled.Keys.ToList());
        foreach (var pair in shipped)
            Assert.AreEqual(pair.Value, compiled[pair.Key], 0.0001f, pair.Key);
    }

    [TestMethod]
    public void ShippedConfig_EveryChargeDamageKeyIsAShippedCultureId()
    {
        // xml-data.md "Config ID Cross-Reference": a dead dictionary key is silent at every layer.
        // Custom cultures come from taom_spcultures.xml; the six XSLT cultures keep vanilla ids.
        var xml = File.ReadAllText(Path.Combine(ModuleDataPath, "taom_spcultures.xml"));
        var custom = System.Text.RegularExpressions.Regex.Matches(xml, "<Culture\\s[^>]*?\\bid=\"([^\"]+)\"", System.Text.RegularExpressions.RegexOptions.Singleline);
        var known = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal)
            { "vlandia", "empire", "aserai", "khuzait", "sturgia", "battania" };
        foreach (System.Text.RegularExpressions.Match match in custom)
            known.Add(match.Groups[1].Value);

        foreach (var key in _sut.GetConfig().ChargeDamage.CultureMultipliers.Keys)
            Assert.IsTrue(known.Contains(key), $"'{key}' is not a shipped culture id (rohan is vlandia, dunland is empire).");
    }

    [TestMethod]
    public void ShippedConfig_FileExists()
        => Assert.IsTrue(File.Exists(ConfigPath), $"Shipped config missing at {ConfigPath}");

    [TestMethod]
    public void ShippedConfig_ParsesWithoutErrorOrRejection()
    {
        _sut.GetConfig();

        _logger.DidNotReceive().LogError(Arg.Any<string>());
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(m => m.Contains("not found")));
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(m => m.Contains("contained invalid values")));
    }

    [TestMethod]
    public void ShippedConfig_ShieldPenetrationDisabledWithEmptyGrantLists()
    {
        // The load-bearing one. An empty weaponClasses is what makes the mechanic inert for players
        // whose MCM profile still has the toggle saved as ON from before 2026-08-17 — MCM merges
        // over JSON per read, so the toggle itself cannot be flipped for them retroactively.
        // Re-adding "Javelin" here would restore a class-wide CanPenetrateShield +
        // MultiplePenetration grant to every agent in the game, and the 3.33x shield-damage
        // correction with it if that flag were also flipped.
        var config = _sut.GetConfig();

        Assert.IsFalse(config.ShieldPenetration.Enabled,
            "shieldPenetration.enabled must ship false — javelins pierce shields only via the " +
            "vanilla Throwing.Impale grant. See docs/features/combat-mechanics.md.");
        Assert.AreEqual(0, config.ShieldPenetration.WeaponClasses.Count,
            "shieldPenetration.weaponClasses must ship EMPTY. This is the backstop against a " +
            "persisted MCM toggle; a class entry here re-arms the mechanic for those players.");
        Assert.AreEqual(0, config.ShieldPenetration.ItemIds.Count);
        Assert.IsFalse(config.ShieldPenetration.AddMultiplePenetration);
        Assert.IsFalse(config.ShieldPenetration.RuntimeShieldDamageCorrectionEnabled,
            "The /0.3 correction was disproved against v1.4.8 (ComputeBlowDamageOnShield picks the " +
            "missile multiplier by weapon CLASS and never reads the penetration flags for Javelin).");
    }

    [TestMethod]
    public void ShippedConfig_ShieldPenetrationMatchesCompiledDefaults()
    {
        // CombatMechanicsConfig.cs states the compiled values "must match the shipped JSON" because
        // they are the revert-to target on a validation failure. Nothing enforced that before this
        // test, so the two surfaces could drift and the drift would only show as a behaviour change
        // in whichever direction a malformed edit happened to push.
        var shipped = _sut.GetConfig().ShieldPenetration;
        var compiled = new ShieldPenetrationConfig();

        Assert.AreEqual(compiled.Enabled, shipped.Enabled);
        Assert.AreEqual(compiled.WeaponClasses.Count, shipped.WeaponClasses.Count);
        Assert.AreEqual(compiled.ItemIds.Count, shipped.ItemIds.Count);
        Assert.AreEqual(compiled.AddMultiplePenetration, shipped.AddMultiplePenetration);
        Assert.AreEqual(compiled.RuntimeShieldDamageCorrectionEnabled, shipped.RuntimeShieldDamageCorrectionEnabled);
        Assert.AreEqual(compiled.RuntimeShieldDamageCorrectionDivisor, shipped.RuntimeShieldDamageCorrectionDivisor, 0.0001f);
    }

    // Hammerhand (#895). The compiled values are the revert-to target on a validation failure, and the MCM toggle is the
    // third surface of the default.
    [TestMethod]
    public void ShippedConfig_ShieldBash_IsOnWithTheDecidedNumbers()
    {
        var c = _sut.GetConfig().ShieldBash;

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(10f, c.MinChancePercent, 0.0001f);
        Assert.AreEqual(75f, c.MaxChancePercent, 0.0001f);
        Assert.AreEqual(0.5f, c.KickChanceFactor, 0.0001f);
        Assert.AreEqual(0.5f, c.PlayerVictimChanceFactor, 0.0001f);
    }

    [TestMethod]
    public void ShippedConfig_ShieldBashMatchesCompiledDefaults()
    {
        var shipped = _sut.GetConfig().ShieldBash;
        var compiled = new ShieldBashConfig();

        Assert.AreEqual(compiled.Enabled, shipped.Enabled);
        Assert.AreEqual(compiled.MinChancePercent, shipped.MinChancePercent, 0.0001f);
        Assert.AreEqual(compiled.MaxChancePercent, shipped.MaxChancePercent, 0.0001f);
        Assert.AreEqual(compiled.KickChanceFactor, shipped.KickChanceFactor, 0.0001f);
        Assert.AreEqual(compiled.PlayerVictimChanceFactor, shipped.PlayerVictimChanceFactor, 0.0001f);
    }

    [TestMethod]
    public void McmDefault_ShieldBashKnockdown_MatchesShippedConfig()
    {
        Assert.AreEqual(_sut.GetConfig().ShieldBash.Enabled, new TaomSettings().EnableShieldBashKnockdown);
    }

    [TestMethod]
    public void McmDefault_ShieldPenetrationOff_MatchesShippedConfig()
    {
        // The third surface. TaomSettings is the MCM default for a FRESH profile; existing profiles
        // keep whatever they saved. A revert of this one line is otherwise invisible to CI.
        var settings = new TaomSettings();

        Assert.IsFalse(settings.EnableShieldPenetration,
            "TaomSettings.EnableShieldPenetration must default false to match the shipped JSON.");
        Assert.AreEqual(_sut.GetConfig().ShieldPenetration.Enabled, settings.EnableShieldPenetration,
            "The MCM default and the shipped JSON 'enabled' must agree, or a fresh install and a " +
            "config-only reader disagree about whether the mechanic is on.");
    }

    // Cleaving Blows. The compiled values are the revert-to target on a validation failure, and the MCM defaults are the
    // third surface; the AI path ships off on all three.
    [TestMethod]
    public void ShippedConfig_CleavingBlows_MatchesCompiledDefaults()
    {
        var shipped = _sut.GetConfig().CleavingBlows;
        var compiled = new CleavingBlowsConfig();

        Assert.AreEqual(compiled.Enabled, shipped.Enabled);
        Assert.AreEqual(compiled.AiEnabled, shipped.AiEnabled);
        Assert.AreEqual(compiled.WeaponClassCarry.Count, shipped.WeaponClassCarry.Count);
        foreach (var pair in compiled.WeaponClassCarry)
            Assert.AreEqual(pair.Value, shipped.WeaponClassCarry[pair.Key], 0.0001f, pair.Key);
        CollectionAssert.AreEqual(compiled.AiWeaponClasses, shipped.AiWeaponClasses);
        Assert.AreEqual(compiled.KillCarryBonus, shipped.KillCarryBonus, 0.0001f);
        Assert.AreEqual(compiled.SkillCarryBonus, shipped.SkillCarryBonus, 0.0001f);
        Assert.AreEqual(compiled.MaxCarryFactor, shipped.MaxCarryFactor, 0.0001f);
        Assert.AreEqual(compiled.MinRemainingMomentum, shipped.MinRemainingMomentum, 0.0001f);
        Assert.AreEqual(compiled.MaxTargetsPerSwing, shipped.MaxTargetsPerSwing);
        Assert.AreEqual(compiled.IncludeMountedAttackers, shipped.IncludeMountedAttackers);
    }

    [TestMethod]
    public void ShippedConfig_CleavingBlows_AiShipsOff()
    {
        Assert.IsFalse(_sut.GetConfig().CleavingBlows.AiEnabled);
        Assert.IsFalse(new CleavingBlowsConfig().AiEnabled);
        Assert.IsFalse(new TaomSettings().EnableCleavingBlowsForAi);
    }

    [TestMethod]
    public void McmDefault_CleavingBlows_MatchesShippedConfig()
    {
        var shipped = _sut.GetConfig().CleavingBlows;
        var settings = new TaomSettings();

        Assert.AreEqual(shipped.Enabled, settings.EnableCleavingBlows);
        Assert.AreEqual(shipped.AiEnabled, settings.EnableCleavingBlowsForAi);
        Assert.AreEqual(shipped.MaxTargetsPerSwing, settings.CleavingBlowsMaxTargets);
    }

    // Troll Strikes (2026-11-23). The compiled values are the revert-to target on a validation failure, and the MCM default
    // is the third surface.
    [TestMethod]
    public void ShippedConfig_TrollStrikes_MatchesCompiledDefaults()
    {
        var shipped = _sut.GetConfig().TrollStrikes;
        var compiled = new TrollStrikesConfig();

        Assert.AreEqual(compiled.Enabled, shipped.Enabled);
        CollectionAssert.AreEqual(compiled.MonsterIds, shipped.MonsterIds);
        Assert.AreEqual(compiled.Unblockable, shipped.Unblockable);
        Assert.AreEqual(compiled.ShieldCrushDamageMultiplier, shipped.ShieldCrushDamageMultiplier, 0.0001f);
        Assert.AreEqual(compiled.WeaponCrushDamageMultiplier, shipped.WeaponCrushDamageMultiplier, 0.0001f);
        Assert.AreEqual(compiled.SweepEnabled, shipped.SweepEnabled);
        Assert.AreEqual(compiled.MaxTargetsPerSwing, shipped.MaxTargetsPerSwing);
        Assert.AreEqual(compiled.MomentumCarryFactor, shipped.MomentumCarryFactor, 0.0001f);
        Assert.AreEqual(compiled.KnockdownEnabled, shipped.KnockdownEnabled);
        Assert.AreEqual(compiled.KnockdownMinDamage, shipped.KnockdownMinDamage);
        Assert.AreEqual(compiled.ShieldBlockerKnockedDown, shipped.ShieldBlockerKnockedDown);
        Assert.AreEqual(compiled.DismountRiders, shipped.DismountRiders);
        CollectionAssert.AreEqual(compiled.KnockdownImmuneMonsterIds, shipped.KnockdownImmuneMonsterIds);
        Assert.AreEqual(compiled.MinDamage, shipped.MinDamage);
        Assert.AreEqual(compiled.MaxDamage, shipped.MaxDamage);
        Assert.AreEqual(compiled.ShieldBearerDamageShare, shipped.ShieldBearerDamageShare, 0.0001f);
        Assert.AreEqual(compiled.ShieldDamageShare, shipped.ShieldDamageShare, 0.0001f);
        Assert.AreEqual(compiled.BlockFollowThrough, shipped.BlockFollowThrough);
        Assert.AreEqual(compiled.ThrowAnimation, shipped.ThrowAnimation);
        Assert.IsTrue(shipped.ThrowAnimation);
        Assert.AreEqual(compiled.BlockFollowThroughDelaySeconds, shipped.BlockFollowThroughDelaySeconds, 0.0001f);
    }

    // The user's numbers after the first in-game test, 2026-11-23: 50 to 70 to anyone, the man behind a shield about half, a
    // shield gone in three to four strikes (0.3 of its hit points a strike breaks it on the fourth).
    [TestMethod]
    public void ShippedConfig_TrollStrikes_FixedDamage_ShieldBearer_ShieldShare()
    {
        var c = _sut.GetConfig().TrollStrikes;

        Assert.AreEqual(50, c.MinDamage);
        Assert.AreEqual(70, c.MaxDamage);
        Assert.AreEqual(0.5f, c.ShieldBearerDamageShare, 0.0001f, "half of the rolled hit: 25 to 35");
        Assert.AreEqual(0.3f, c.ShieldDamageShare, 0.0001f);
        Assert.IsTrue(c.BlockFollowThrough);
        Assert.IsTrue(3 * c.ShieldDamageShare < 1f && 4 * c.ShieldDamageShare >= 1f, "three strikes leave the shield, the fourth breaks it");
    }

    // The user's numbers, 2026-11-23: unblockable, five enemies a swing, a shield takes half, and only the two battle
    // trolls. A mumak, a war elephant, a spider and Sauron keep the rules they had.
    [TestMethod]
    public void ShippedConfig_TrollStrikes_AreTheTwoBattleTrolls_Unblockable_FiveTargets_ShieldTakesHalf()
    {
        var c = _sut.GetConfig().TrollStrikes;

        CollectionAssert.AreEquivalent(new[] { "cave_troll", "hill_troll" }, c.MonsterIds);
        Assert.IsTrue(c.Enabled && c.Unblockable && c.SweepEnabled && c.KnockdownEnabled);
        Assert.AreEqual(5, c.MaxTargetsPerSwing);
        Assert.AreEqual(0.5f, c.ShieldCrushDamageMultiplier, 0.0001f);
        Assert.AreEqual(1f, c.WeaponCrushDamageMultiplier, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("trollStrikes")));
    }

    [TestMethod]
    public void McmDefault_TrollStrikes_MatchesShippedConfig()
    {
        Assert.AreEqual(_sut.GetConfig().TrollStrikes.Enabled, new TaomSettings().EnableTrollStrikes);
    }

    // The user's numbers, 2026-11-23: both trolls take half of every hit. Shipped and compiled agree, and no other race is scaled.
    [TestMethod]
    public void ShippedConfig_BothTrollsTakeHalfDamage_AndNoOtherRaceIsScaled()
    {
        var races = _sut.GetConfig().RaceModifiers;
        var compiled = new CombatMechanicsConfig().RaceModifiers;

        Assert.AreEqual(0.5f, races["cave_troll"].IncomingDamageMultiplier, 0.0001f);
        Assert.AreEqual(0.5f, races["hill_troll"].IncomingDamageMultiplier, 0.0001f);
        foreach (var pair in races)
        {
            Assert.AreEqual(compiled[pair.Key].IncomingDamageMultiplier, pair.Value.IncomingDamageMultiplier, 0.0001f, pair.Key);
            if (pair.Key != "cave_troll" && pair.Key != "hill_troll")
                Assert.AreEqual(1f, pair.Value.IncomingDamageMultiplier, 0.0001f, pair.Key + " gained a damage-taken row");
        }
        _logger.DidNotReceive().LogWarning(Arg.Is<string>(s => s.Contains("incomingDamageMultiplier")));
    }
}
