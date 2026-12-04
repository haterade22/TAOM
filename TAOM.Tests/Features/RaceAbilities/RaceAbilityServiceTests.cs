using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.RaceAbilities;
using TAOM.Features.RaceAbilities.Domain;

// Pure decisions shared by Hero Abilities, Hero Auras, the Long Defeat and the six model hooks:
// triggers, scan planning, effect scaling, damage, resistances and morale. Engine floats
// can be NaN, so every gate is pinned to fail closed (csharp-architecture.md "Engine-Float Decision Gates").

namespace TAOM.Tests.Features.RaceAbilities;

[TestClass]
public class RaceAbilityServiceTests
{
    private RaceAbilityService _sut = null!;
    private RaceAbilitySenses _senses = null!;

    [TestInitialize]
    public void Setup()
    {
        _sut = new RaceAbilityService();
        _senses = new RaceAbilitySenses { HealthFraction = 1f };
    }

    private static RaceAbilityTrigger T(RaceAbilityTriggerKind kind, float range = 0f,
        float fraction = 0f, int count = 0) =>
        new RaceAbilityTrigger { ParsedKind = kind, Kind = kind.ToString(), Range = range, Fraction = fraction, Count = count };

    private bool Holds(RaceAbilityTrigger trigger) =>
        _sut.FiringTrigger(new RaceAbilityProfile { AnyOf = { trigger } }, _senses).HasValue;

    private bool Fires(RaceAbilityProfile profile) => _sut.FiringTrigger(profile, _senses).HasValue;

    // --- cooldown ---

    // --- took damage, sampled once a decision ---

    [DataTestMethod]
    [DataRow(100f, 90f, true)]
    [DataRow(100f, 100f, false)]
    [DataRow(90f, 100f, false)]          // healed
    [DataRow(-1f, 50f, false)]           // the first decision has nothing to compare
    [DataRow(float.NaN, 50f, false)]
    [DataRow(100f, float.NaN, false)]
    public void TookDamage_ComparesWithThePreviousDecision(float lastHealth, float health, bool expected) =>
        Assert.AreEqual(expected, RaceAbilityService.TookDamage(lastHealth, health));

    [TestMethod]
    public void IsOffCooldown_NeverFired_IsTrue() => Assert.IsTrue(_sut.IsOffCooldown(null, 100f, 15f));

    [TestMethod]
    public void IsOffCooldown_ExactlyTheCooldownLater_IsTrue() => Assert.IsTrue(_sut.IsOffCooldown(85f, 100f, 15f));

    [TestMethod]
    public void IsOffCooldown_InsideTheCooldown_IsFalse() => Assert.IsFalse(_sut.IsOffCooldown(85.5f, 100f, 15f));

    [TestMethod]
    public void IsOffCooldown_StampInTheFuture_IsFalse() => Assert.IsFalse(_sut.IsOffCooldown(120f, 100f, 15f));

    [DataTestMethod]
    [DataRow(float.NaN, 100f)]
    [DataRow(85f, float.NaN)]
    [DataRow(float.NegativeInfinity, 100f)]
    public void IsOffCooldown_NonFiniteTime_IsFalse(float lastFired, float now) =>
        Assert.IsFalse(_sut.IsOffCooldown(lastFired, now, 15f));

    // --- requires and anyOf ---

    [TestMethod]
    public void FiringTrigger_EveryRequiresHolds_AndNoAnyOf_Fires()
    {
        _senses.Enemies.Add(new EnemySense(2f, 1f, false));
        var profile = new RaceAbilityProfile { Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 3f) } };

        Assert.IsTrue(Fires(profile));
    }

    [TestMethod]
    public void FiringTrigger_ARequiresFails_DoesNotFire()
    {
        _senses.Enemies.Add(new EnemySense(5f, 1f, false));
        var profile = new RaceAbilityProfile
        {
            Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 3f) },
            AnyOf = { T(RaceAbilityTriggerKind.Always) },
        };

        Assert.IsFalse(Fires(profile));
    }

    [TestMethod]
    public void FiringTrigger_RequiresHold_ButNoAnyOfHolds_DoesNotFire()
    {
        _senses.Enemies.Add(new EnemySense(2f, 1f, false));
        var profile = new RaceAbilityProfile
        {
            Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 3f) },
            AnyOf = { T(RaceAbilityTriggerKind.HealthBelow, fraction: 0.5f), T(RaceAbilityTriggerKind.TookDamage) },
        };

        Assert.IsFalse(Fires(profile));
    }

    [TestMethod]
    public void FiringTrigger_OneAnyOfHolds_Fires()
    {
        _senses.TookDamage = true;
        var profile = new RaceAbilityProfile
        {
            AnyOf = { T(RaceAbilityTriggerKind.HealthBelow, fraction: 0.5f), T(RaceAbilityTriggerKind.TookDamage) },
        };

        Assert.IsTrue(Fires(profile));
    }

    [TestMethod]
    public void FiringTrigger_NoTriggersAtAll_DoesNotFire() =>
        Assert.IsFalse(Fires(new RaceAbilityProfile()));

    [TestMethod]
    public void FiringTrigger_NotFiring_IsNull() =>
        Assert.IsNull(_sut.FiringTrigger(new RaceAbilityProfile { AnyOf = { T(RaceAbilityTriggerKind.TookDamage) } }, _senses));

    [TestMethod]
    public void FiringTrigger_NamesTheFirstAnyOfThatHolds()
    {
        _senses.TookDamage = true;
        _senses.HealthFraction = 0.3f;
        var profile = new RaceAbilityProfile
        {
            AnyOf = { T(RaceAbilityTriggerKind.CavalryClosing, range: 20f), T(RaceAbilityTriggerKind.HealthBelow, fraction: 0.5f), T(RaceAbilityTriggerKind.TookDamage) },
        };

        Assert.AreEqual(RaceAbilityTriggerKind.HealthBelow, _sut.FiringTrigger(profile, _senses));
    }

    [TestMethod]
    public void FiringTrigger_RequiresOnly_NamesTheFirstRequires()
    {
        _senses.Enemies.Add(new EnemySense(2f, 1f, false));
        var profile = new RaceAbilityProfile { Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 3f), T(RaceAbilityTriggerKind.Always) } };

        Assert.AreEqual(RaceAbilityTriggerKind.EnemyWithin, _sut.FiringTrigger(profile, _senses));
    }

    // --- each kind ---

    [TestMethod]
    public void Always_Holds() => Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.Always)));

    [TestMethod]
    public void EnemyWithin_AtTheRange_Holds()
    {
        _senses.Enemies.Add(new EnemySense(3f, 1f, false));
        Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.EnemyWithin, range: 3f)));
    }

    [TestMethod]
    public void EnemyWithin_NoEnemyInRange_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(3.1f, 1f, false));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.EnemyWithin, range: 3f)));
    }

    [TestMethod]
    public void EnemyWithin_NaNDistance_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(float.NaN, 1f, false));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.EnemyWithin, range: 3f)));
    }

    [TestMethod]
    public void EnemiesWithin_EnoughInRange_Holds()
    {
        _senses.Enemies.Add(new EnemySense(1f, 1f, false));
        _senses.Enemies.Add(new EnemySense(4f, 1f, false));
        _senses.Enemies.Add(new EnemySense(5f, 1f, false));
        _senses.Enemies.Add(new EnemySense(9f, 1f, false));
        Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.EnemiesWithin, range: 5f, count: 3)));
    }

    [TestMethod]
    public void EnemiesWithin_TooFewInRange_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(1f, 1f, false));
        _senses.Enemies.Add(new EnemySense(4f, 1f, false));
        _senses.Enemies.Add(new EnemySense(9f, 1f, false));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.EnemiesWithin, range: 5f, count: 3)));
    }

    [DataTestMethod]
    [DataRow(0.75f, true)]
    [DataRow(0.5f, true)]
    [DataRow(0.76f, false)]
    [DataRow(float.NaN, false)]
    public void HealthBelow_ComparesTheFraction(float health, bool expected)
    {
        _senses.HealthFraction = health;
        Assert.AreEqual(expected, Holds(T(RaceAbilityTriggerKind.HealthBelow, fraction: 0.75f)));
    }

    [DataTestMethod]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void TookDamage_ReadsTheSense(bool tookDamage, bool expected)
    {
        _senses.TookDamage = tookDamage;
        Assert.AreEqual(expected, Holds(T(RaceAbilityTriggerKind.TookDamage)));
    }

    [TestMethod]
    public void WoundedEnemyWithin_WoundedAndNear_Holds()
    {
        _senses.Enemies.Add(new EnemySense(2f, 0.4f, false));
        Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.WoundedEnemyWithin, range: 3f, fraction: 0.5f)));
    }

    [TestMethod]
    public void WoundedEnemyWithin_HealthyNearAndWoundedFar_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(2f, 0.9f, false));
        _senses.Enemies.Add(new EnemySense(6f, 0.1f, false));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.WoundedEnemyWithin, range: 3f, fraction: 0.5f)));
    }

    [TestMethod]
    public void CavalryClosing_ClosingRiderInRange_Holds()
    {
        _senses.Enemies.Add(new EnemySense(15f, 1f, true));
        Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.CavalryClosing, range: 20f)));
    }

    [TestMethod]
    public void CavalryClosing_FootmanOrDistantRider_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(5f, 1f, false));
        _senses.Enemies.Add(new EnemySense(25f, 1f, true));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.CavalryClosing, range: 20f)));
    }

    [TestMethod]
    public void RangedTargetWithin_ArcherWithATarget_Holds()
    {
        _senses.WieldsRanged = true;
        _senses.Enemies.Add(new EnemySense(25f, 1f, false));
        Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.RangedTargetWithin, range: 30f)));
    }

    [TestMethod]
    public void RangedTargetWithin_NotWieldingARangedWeapon_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(25f, 1f, false));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.RangedTargetWithin, range: 30f)));
    }

    // --- what the sensor gathers ---

    [TestMethod]
    public void PlanScan_IsTheWidestTriggerThatCanStillHold()
    {
        var profile = new RaceAbilityProfile
        {
            Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 20f) },
            AnyOf = { T(RaceAbilityTriggerKind.CavalryClosing, range: 25f), T(RaceAbilityTriggerKind.WoundedEnemyWithin, range: 35f, fraction: 0.5f) },
        };

        var plan = _sut.PlanScan(profile, _senses);

        Assert.AreEqual(35f, plan.EnemyRange, 0.0001f);
        Assert.AreEqual(25f, plan.ClosingRange, 0.0001f);
    }

    [TestMethod]
    public void PlanScan_NoSpatialTrigger_ScansNothing()
    {
        _senses.TookDamage = true;

        var plan = _sut.PlanScan(new RaceAbilityProfile { AnyOf = { T(RaceAbilityTriggerKind.TookDamage) } }, _senses);

        Assert.AreEqual(0f, plan.EnemyRange, 0.0001f);
        Assert.AreEqual(0f, plan.ClosingRange, 0.0001f);
    }

    [TestMethod]
    public void PlanScan_ARequiresHisOwnStateFails_ScansNothing()
    {
        // Rohan's riders: a footman never fires, so he never scans 30 m for it.
        var profile = new RaceAbilityProfile { Requires = { T(RaceAbilityTriggerKind.Mounted), T(RaceAbilityTriggerKind.EnemyWithin, range: 30f) } };

        Assert.AreEqual(0f, _sut.PlanScan(profile, _senses).EnemyRange, 0.0001f);
        _senses.Mounted = true;
        Assert.AreEqual(30f, _sut.PlanScan(profile, _senses).EnemyRange, 0.0001f);
    }

    [TestMethod]
    public void PlanScan_RequiredRangedTargetWithoutARangedWeapon_ScansNothing() =>
        Assert.AreEqual(0f, _sut.PlanScan(new RaceAbilityProfile { Requires = { T(RaceAbilityTriggerKind.RangedTargetWithin, range: 40f) } }, _senses).EnemyRange, 0.0001f);

    [TestMethod]
    public void PlanScan_ARangedTargetOnlyWidensTheScanForARangedWeapon()
    {
        var profile = new RaceAbilityProfile
        {
            AnyOf = { T(RaceAbilityTriggerKind.RangedTargetWithin, range: 35f), T(RaceAbilityTriggerKind.EnemyWithin, range: 4f) },
        };

        Assert.AreEqual(4f, _sut.PlanScan(profile, _senses).EnemyRange, 0.0001f);
        _senses.WieldsRanged = true;
        Assert.AreEqual(35f, _sut.PlanScan(profile, _senses).EnemyRange, 0.0001f);
    }

    [TestMethod]
    public void PlanScan_NoAnyOfCanStillHold_ScansNothing()
    {
        var profile = new RaceAbilityProfile
        {
            Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 4f) },
            AnyOf = { T(RaceAbilityTriggerKind.TookDamage), T(RaceAbilityTriggerKind.HealthBelow, fraction: 0.5f) },
        };

        Assert.AreEqual(0f, _sut.PlanScan(profile, _senses).EnemyRange, 0.0001f);
        _senses.TookDamage = true;
        Assert.AreEqual(4f, _sut.PlanScan(profile, _senses).EnemyRange, 0.0001f);
    }

    [DataTestMethod]
    [DataRow(RaceAbilityTriggerKind.EnemiesWithin)]
    [DataRow(RaceAbilityTriggerKind.NoEnemyWithin)]
    [DataRow(RaceAbilityTriggerKind.WoundedEnemyWithin)]
    public void PlanScan_EveryEnemyTriggerSetsTheReach(RaceAbilityTriggerKind kind) =>
        Assert.AreEqual(7f, _sut.PlanScan(new RaceAbilityProfile { Requires = { T(kind, range: 7f, fraction: 0.5f, count: 1) } }, _senses).EnemyRange, 0.0001f);

    // The plan may only leave out what cannot change the answer. For every shipped profile, across a grid of
    // the soldier's own states in one crowded scene, FiringTrigger on what the plan gathers (as the sensor
    // gathers it) equals FiringTrigger on everything.
    [TestMethod]
    public void PlanScan_TriggerProfiles_GatherEnoughForTheSameAnswer()
    {
        var profiles = new[]
        {
            new RaceAbilityProfile { AbilityId = "stand", Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 20f) }, AnyOf = { T(RaceAbilityTriggerKind.CavalryClosing, range: 20f), T(RaceAbilityTriggerKind.EnemiesWithin, range: 5f, count: 3), T(RaceAbilityTriggerKind.HealthBelow, fraction: 0.5f) } },
            new RaceAbilityProfile { AbilityId = "mounted", Requires = { T(RaceAbilityTriggerKind.Mounted), T(RaceAbilityTriggerKind.EnemyWithin, range: 30f) } },
            new RaceAbilityProfile { AbilityId = "ranged", Requires = { T(RaceAbilityTriggerKind.RangedTargetWithin, range: 40f) }, AnyOf = { T(RaceAbilityTriggerKind.EnemiesWithin, range: 40f, count: 3) } },
            new RaceAbilityProfile { AbilityId = "gap", Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 15f), T(RaceAbilityTriggerKind.NoEnemyWithin, range: 4f) } },
            new RaceAbilityProfile { AbilityId = "wounded", AnyOf = { T(RaceAbilityTriggerKind.WoundedEnemyWithin, range: 3f, fraction: 0.5f), T(RaceAbilityTriggerKind.TookDamage) } },
            new RaceAbilityProfile { AbilityId = "morale", Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 5f) }, AnyOf = { T(RaceAbilityTriggerKind.MoraleBelow, fraction: 0.6f), T(RaceAbilityTriggerKind.Always) } },
        };
        var enemies = new[]
        {
            new EnemySense(2f, 0.4f, false), new EnemySense(5f, 1f, false), new EnemySense(12f, 1f, true),
            new EnemySense(25f, 1f, true), new EnemySense(38f, 1f, false),
        };
        int compared = 0, fired = 0, skipped = 0;

        foreach (var profile in profiles)
        foreach (var mounted in new[] { false, true })
        foreach (var ranged in new[] { false, true })
        foreach (var health in new[] { 1f, 0.4f })
        foreach (var hurt in new[] { false, true })
        foreach (var morale in new[] { 80f, 30f })
        {
            RaceAbilitySenses Self() => new RaceAbilitySenses
            {
                HealthFraction = health, Morale = morale, TookDamage = hurt, WieldsRanged = ranged,
                Mounted = mounted,
            };
            var everything = Self();
            everything.Enemies.AddRange(enemies);

            var gathered = Self();
            var plan = _sut.PlanScan(profile, gathered);
            foreach (var enemy in enemies)
                if (enemy.Distance <= plan.EnemyRange)
                    gathered.Enemies.Add(new EnemySense(enemy.Distance, enemy.HealthFraction,
                        plan.ClosingRange > 0f && enemy.Distance <= plan.ClosingRange && enemy.CavalryClosing));

            var expected = _sut.FiringTrigger(profile, everything);
            Assert.AreEqual(expected, _sut.FiringTrigger(profile, gathered),
                $"{profile.AbilityId}: mounted={mounted} ranged={ranged} health={health} hurt={hurt} morale={morale}");
            compared++;
            if (expected.HasValue)
                fired++;
            if (gathered.Enemies.Count < enemies.Length)
                skipped++;
        }

        Assert.AreEqual(6, profiles.Length);
        Assert.IsTrue(fired > 0 && fired < compared, $"the grid must both fire and not fire ({fired} of {compared})");
        Assert.IsTrue(skipped > 0, "the plan must leave something out, or it saves nothing");
    }

    // --- scaling ---

    [TestMethod]
    public void Scale_MultipliesPercentagesAndKeepsFlagsAndFloor()
    {
        var effects = new RaceAbilityEffects
        {
            MeleeDamagePercent = 20f, BlockAbilityPercent = -60f, MoraleFloor = 30f, ShrugOffBlows = true,
        };

        var scaled = _sut.Scale(effects, 1.1f);

        Assert.AreEqual(22f, scaled.MeleeDamagePercent, 0.0001f);
        Assert.AreEqual(-66f, scaled.BlockAbilityPercent, 0.0001f);
        Assert.AreEqual(30f, scaled.MoraleFloor, 0.0001f);        // nor is a floor
        Assert.IsTrue(scaled.ShrugOffBlows);
    }

    [TestMethod]
    public void Scale_KeepsEachFieldInsideItsValidRange()
    {
        var scaled = _sut.Scale(new RaceAbilityEffects { BlockAbilityPercent = -90f, DamageReductionPercent = 80f }, 1.25f);

        Assert.AreEqual(-95f, scaled.BlockAbilityPercent, 0.0001f);
        Assert.AreEqual(90f, scaled.DamageReductionPercent, 0.0001f);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(0f)]
    [DataRow(-1f)]
    public void Scale_BadFactor_IsOne(float factor) =>
        Assert.AreEqual(20f, _sut.Scale(new RaceAbilityEffects { MeleeDamagePercent = 20f }, factor).MeleeDamagePercent, 0.0001f);

    // --- damage ---

    [TestMethod]
    public void AmplifyHit_Melee_AddsThePercentage() =>
        Assert.AreEqual(60f, _sut.AmplifyHit(50f, new RaceAbilityEffects { MeleeDamagePercent = 20f }, isMissile: false, isHorseCharge: false, isFallDamage: false), 0.0001f);

    [TestMethod]
    public void AmplifyHit_Melee_NoAbility_KeepsTheDamage() => Assert.AreEqual(50f, _sut.AmplifyHit(50f, null, isMissile: false, isHorseCharge: false, isFallDamage: false), 0.0001f);

    [TestMethod]
    public void AmplifyHit_Melee_NaNDamage_PassesItThrough() =>
        Assert.IsTrue(float.IsNaN(_sut.AmplifyHit(float.NaN, new RaceAbilityEffects { MeleeDamagePercent = 20f }, isMissile: false, isHorseCharge: false, isFallDamage: false)));

    [TestMethod]
    public void Reduce_TakesThePercentageOff() =>
        Assert.AreEqual(40f, _sut.Reduce(50f, new RaceAbilityEffects { DamageReductionPercent = 20f }, victimIsMount: false, isFallDamage: false, isMissile: false), 0.0001f);

    [TestMethod]
    public void Reduce_AMissile_AddsTheMissileReduction() =>
        Assert.AreEqual(25f, _sut.Reduce(50f, new RaceAbilityEffects { DamageReductionPercent = 20f, MissileDamageReductionPercent = 30f },
            victimIsMount: false, isFallDamage: false, isMissile: true), 0.0001f);

    [TestMethod]
    public void Reduce_AMeleeHit_IgnoresTheMissileReduction() =>
        Assert.AreEqual(50f, _sut.Reduce(50f, new RaceAbilityEffects { MissileDamageReductionPercent = 30f }, victimIsMount: false, isFallDamage: false, isMissile: false), 0.0001f);

    [TestMethod]
    public void Reduce_BothReductions_StopAt90() =>
        Assert.AreEqual(5f, _sut.Reduce(50f, new RaceAbilityEffects { DamageReductionPercent = 80f, MissileDamageReductionPercent = 30f },
            victimIsMount: false, isFallDamage: false, isMissile: true), 0.0001f);

    [TestMethod]
    public void Reduce_NoAbility_KeepsTheDamage() => Assert.AreEqual(50f, _sut.Reduce(50f, null, victimIsMount: false, isFallDamage: false, isMissile: false), 0.0001f);

    [TestMethod]
    public void Reduce_AFall_KeepsItsDamage() =>
        Assert.AreEqual(50f, _sut.Reduce(50f, new RaceAbilityEffects { DamageReductionPercent = 20f }, victimIsMount: false, isFallDamage: true, isMissile: false), 0.0001f);

    [TestMethod]
    public void Reduce_NaNDamage_PassesItThrough() =>
        Assert.IsTrue(float.IsNaN(_sut.Reduce(float.NaN, new RaceAbilityEffects { DamageReductionPercent = 20f }, victimIsMount: false, isFallDamage: false, isMissile: false)));

    // --- the percentage arithmetic every effect goes through ---

    [DataTestMethod]
    [DataRow(1f, 20f, 1.2f)]
    [DataRow(1f, -20f, 0.8f)]
    [DataRow(0.93f, 0f, 0.93f)]
    public void Times_AppliesThePercentage(float value, float percent, float expected) =>
        Assert.AreEqual(expected, RaceAbilityService.Times(value, percent), 0.0001f);

    [TestMethod]
    public void Times_NaNValue_PassesItThrough() =>
        Assert.IsTrue(float.IsNaN(RaceAbilityService.Times(float.NaN, 20f)));

    [TestMethod]
    public void Times_AnOverflow_KeepsTheValue() =>
        Assert.AreEqual(float.MaxValue, RaceAbilityService.Times(float.MaxValue, 200f));

    [TestMethod]
    public void Over_FasterAccelerationShortensTheTime() =>
        Assert.AreEqual(2f, RaceAbilityService.Over(2.5f, 25f), 0.0001f);

    [TestMethod]
    public void Over_ZeroPercent_KeepsTheValue() =>
        Assert.AreEqual(2.5f, RaceAbilityService.Over(2.5f, 0f), 0.0001f);

    [DataTestMethod]
    [DataRow(0.9f, -60f, 0.36f)]
    [DataRow(0.9f, 25f, 1f)]       // a probability stops at 1
    [DataRow(0.5f, 20f, 0.6f)]
    public void Chance_AppliesThePercentageWithinZeroToOne(float value, float percent, float expected) =>
        Assert.AreEqual(expected, RaceAbilityService.Chance(value, percent), 0.0001f);

    [TestMethod]
    public void Chance_NaNValue_PassesItThrough() =>
        Assert.IsTrue(float.IsNaN(RaceAbilityService.Chance(float.NaN, 20f)));

    // --- resistances and morale ---

    [TestMethod]
    public void ScaleResistance_AddsThePercentage() =>
        Assert.AreEqual(1.2f, _sut.ScaleResistance(0.4f, 200f), 0.0001f);

    [TestMethod]
    public void ScaleResistance_ANonHumansMaxValue_StaysFinite() =>
        Assert.AreEqual(float.MaxValue, _sut.ScaleResistance(float.MaxValue, 200f));

    [TestMethod]
    public void ScaleResistance_NaNBase_PassesItThrough() =>
        Assert.IsTrue(float.IsNaN(_sut.ScaleResistance(float.NaN, 200f)));

    [DataTestMethod]
    [DataRow(10f, 30f, 20f)]
    [DataRow(35f, 30f, 0f)]
    [DataRow(10f, 0f, 0f)]
    [DataRow(float.NaN, 30f, 0f)]
    public void MoraleTopUp_RaisesToTheFloor(float morale, float floor, float expected) =>
        Assert.AreEqual(expected, _sut.MoraleTopUp(morale, floor), 0.0001f);

    // --- triggers added with the orc family and the human cultures ---

    [DataTestMethod]
    [DataRow(55f, true)]
    [DataRow(60f, true)]
    [DataRow(61f, false)]
    [DataRow(-1f, false)]      // no morale component: never "low"
    [DataRow(float.NaN, false)]
    public void MoraleBelow_ComparesMoraleOverOneHundred(float morale, bool expected)
    {
        _senses.Morale = morale;
        Assert.AreEqual(expected, Holds(T(RaceAbilityTriggerKind.MoraleBelow, fraction: 0.6f)));
    }

    [TestMethod]
    public void NoEnemyWithin_NobodyClose_Holds()
    {
        _senses.Enemies.Add(new EnemySense(10f, 1f, false));
        Assert.IsTrue(Holds(T(RaceAbilityTriggerKind.NoEnemyWithin, range: 4f)));
    }

    [TestMethod]
    public void NoEnemyWithin_SomeoneClose_DoesNotHold()
    {
        _senses.Enemies.Add(new EnemySense(3f, 1f, false));
        Assert.IsFalse(Holds(T(RaceAbilityTriggerKind.NoEnemyWithin, range: 4f)));
    }

    [DataTestMethod]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void Mounted_ReadsTheSense(bool mounted, bool expected)
    {
        _senses.Mounted = mounted;
        Assert.AreEqual(expected, Holds(T(RaceAbilityTriggerKind.Mounted)));
    }

    [TestMethod]
    public void HuntersRush_FiresOnlyBetweenTheTwoRanges()
    {
        var profile = new RaceAbilityProfile
        {
            Requires = { T(RaceAbilityTriggerKind.EnemyWithin, range: 15f), T(RaceAbilityTriggerKind.NoEnemyWithin, range: 4f) },
        };
        _senses.Enemies.Add(new EnemySense(10f, 1f, false));
        Assert.IsTrue(Fires(profile));

        _senses.Enemies.Add(new EnemySense(2f, 1f, false));
        Assert.IsFalse(Fires(profile));
    }

    // --- rules the engine boundary asks for ---

    [DataTestMethod]
    [DataRow(-10f, 0f, 5f, 0f, false)]   // riding away
    [DataRow(10f, 0f, 2f, 0f, false)]    // towards, too slowly
    [DataRow(10f, 0f, 5f, 0f, true)]     // towards, fast
    [DataRow(10f, 0f, 0f, 9f, false)]    // across, not towards
    [DataRow(0f, 0f, 9f, 0f, false)]     // on top of him: no direction
    [DataRow(float.NaN, 0f, 9f, 0f, false)]
    public void IsClosing_NeedsSpeedTowardsTheSoldier(float offsetX, float offsetY, float vx, float vy, bool expected) =>
        Assert.AreEqual(expected, _sut.IsClosing(offsetX, offsetY, vx, vy));

    [TestMethod]
    public void Scale_MountRangedAndDismountScale()
    {
        var scaled = _sut.Scale(new RaceAbilityEffects
        {
            MountSpeedPercent = 10f, RangedDamagePercent = 20f, DismountResistancePercent = 100f,
        }, 1.2f);

        Assert.AreEqual(12f, scaled.MountSpeedPercent, 0.0001f);
        Assert.AreEqual(24f, scaled.RangedDamagePercent, 0.0001f);
        Assert.AreEqual(120f, scaled.DismountResistancePercent, 0.0001f);
    }

    [TestMethod]
    public void AmplifyHit_Missile_TakesTheRangedPercentage() =>
        Assert.AreEqual(60f, _sut.AmplifyHit(50f, new RaceAbilityEffects { RangedDamagePercent = 20f, MeleeDamagePercent = 50f },
            isMissile: true, isHorseCharge: false, isFallDamage: false), 0.0001f);

    [DataTestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void AmplifyHit_HorseChargeOrFall_KeepsItsDamage(bool charge, bool fall) =>
        Assert.AreEqual(50f, _sut.AmplifyHit(50f, new RaceAbilityEffects { MeleeDamagePercent = 20f },
            isMissile: false, isHorseCharge: charge, isFallDamage: fall), 0.0001f);

    [TestMethod]
    public void Reduce_AHitOnTheHorse_IsTheHorses() =>
        Assert.AreEqual(50f, _sut.Reduce(50f, new RaceAbilityEffects { DamageReductionPercent = 20f }, victimIsMount: true, isFallDamage: false, isMissile: false), 0.0001f);

    [TestMethod]
    public void HoldsNerve_OnlyWithAMoraleFloor()
    {
        Assert.IsTrue(_sut.HoldsNerve(new RaceAbilityEffects { MoraleFloor = 30f }));
        Assert.IsFalse(_sut.HoldsNerve(new RaceAbilityEffects()));
        Assert.IsFalse(_sut.HoldsNerve(null));
    }

    [TestMethod]
    public void Scale_CapsResistancesAndPercentages()
    {
        var scaled = _sut.Scale(new RaceAbilityEffects
        {
            KnockdownResistancePercent = 900f,
            KnockbackResistancePercent = 900f, DismountResistancePercent = 900f, MeleeDamagePercent = 290f,
        }, 1.25f);

        Assert.AreEqual(1000f, scaled.KnockdownResistancePercent, 0.0001f);
        Assert.AreEqual(1000f, scaled.KnockbackResistancePercent, 0.0001f);
        Assert.AreEqual(1000f, scaled.DismountResistancePercent, 0.0001f);
        Assert.AreEqual(300f, scaled.MeleeDamagePercent, 0.0001f);
    }
}
