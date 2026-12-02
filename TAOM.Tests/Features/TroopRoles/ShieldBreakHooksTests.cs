using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class ShieldBreakHooksTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

    private static TroopRoleRuntime Arm(bool live = true)
    {
        var config = OneTroop("mauler", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Troops["swordsman"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Shock] = new TraitSet { ShieldBreak = new ShieldBreakRow { DamagePercent = 40f } };
        config.Functions[TroopRoleFunction.Line] = new TraitSet { Might = new MightRow { MeleePercent = 10f } };
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    private static AttackInformation BlowFrom(string? attacker)
    {
        var attack = default(AttackInformation);
        attack.AttackerAgentCharacter = attacker == null ? null : Troop(attacker);
        attack.VictimAgentCharacter = Troop("shieldman");
        return attack;
    }

    [TestMethod]
    public void ShieldDamage_AMeleeBlowOfATroopWithAShieldBreak_IsScaled_AndCounted()
    {
        var runtime = Arm();
        var attack = BlowFrom("mauler");

        Assert.AreEqual(140f, TroopRoleHooks.ShieldDamage(in attack, 100f), Delta);
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().ShieldBreaks);
    }

    [TestMethod]
    public void ShieldDamage_ABlowOfATroopWithNoShieldBreak_IsUnchanged_AndNotCounted()
    {
        var runtime = Arm();
        var attack = BlowFrom("swordsman");

        Assert.AreEqual(100f, TroopRoleHooks.ShieldDamage(in attack, 100f), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ShieldBreaks);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-3f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void ShieldDamage_ADamageThatIsNotAPositiveFiniteNumber_IsReturnedAsItCame_AndNotCounted(float damage)
    {
        var runtime = Arm();
        var attack = BlowFrom("mauler");

        var result = TroopRoleHooks.ShieldDamage(in attack, damage);

        Assert.IsTrue(float.IsNaN(damage) ? float.IsNaN(result) : result == damage, result.ToString());
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ShieldBreaks);
    }

    [TestMethod]
    public void ShieldDamage_ARaiseThatGivesTheShieldNoWholePointMore_IsScaled_ButNotCounted()
    {
        var runtime = Arm();
        var attack = BlowFrom("mauler");

        Assert.AreEqual(0.7f, TroopRoleHooks.ShieldDamage(in attack, 0.5f), Delta);
        Assert.AreEqual(2.94f, TroopRoleHooks.ShieldDamage(in attack, 2.1f), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ShieldBreaks, "the engine takes the whole part: 0 and 0, 2 and 2");
    }

    [DataTestMethod]
    [DataRow(WeaponClass.Javelin, WeaponFlags.RangedWeapon | WeaponFlags.Consumable)]
    [DataRow(WeaponClass.Arrow, WeaponFlags.Consumable)]
    public void ShieldDamage_AMissileOfATroopWithAShieldBreak_IsUnchanged_AndNotCounted(WeaponClass weaponClass, WeaponFlags flags)
    {
        var runtime = Arm();
        var attack = BlowFrom("mauler");

        Assert.AreEqual(100f, TroopRoleHooks.ShieldDamage(in attack, new WeaponComponentData(null!, weaponClass, flags), 100f), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().ShieldBreaks);
    }

    [TestMethod]
    public void ShieldDamage_AMeleeWeaponOfATroopWithAShieldBreak_IsScaled()
    {
        Arm();
        var attack = BlowFrom("mauler");

        Assert.AreEqual(140f, TroopRoleHooks.ShieldDamage(in attack, new WeaponComponentData(null!, WeaponClass.TwoHandedAxe, WeaponFlags.MeleeWeapon), 100f), Delta);
    }

    [TestMethod]
    public void ShieldDamage_TheEnginesEntry_HandsTheRuleTheUsageOfTheBlowsWeapon()
    {
        var source = TAOM.Tests.Infrastructure.RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.ShieldBreak.cs", stripComments: true);

        StringAssert.Contains(source, "ShieldDamage(in AttackInformation attack, float damage) => ShieldDamage(in attack, attack.AttackerWeapon.CurrentUsageItem, damage);");
    }

    [TestMethod]
    public void ShieldDamage_TheChargeOfAMountWhoseRiderHasAShieldBreak_IsUnchanged()
    {
        Arm();
        var attack = default(AttackInformation);
        attack.IsAttackerAgentMount = true;
        attack.AttackerRiderAgentCharacter = Troop("mauler");
        attack.AttackerAgentCharacter = Troop("mauler");

        Assert.AreEqual(100f, TroopRoleHooks.ShieldDamage(in attack, 100f), Delta, "the trait is the man's blow, never his mount's charge");
    }

    [TestMethod]
    public void ShieldDamage_AnAttackerWithNoCharacter_IsUnchanged()
    {
        Arm();
        var attack = BlowFrom(null);

        Assert.AreEqual(100f, TroopRoleHooks.ShieldDamage(in attack, 100f), Delta);
    }

    [TestMethod]
    public void ShieldDamage_WhileTheGateIsClosedOrNoRuntimeIsSet_IsUnchanged()
    {
        Arm(live: false);
        var attack = BlowFrom("mauler");
        Assert.AreEqual(100f, TroopRoleHooks.ShieldDamage(in attack, 100f), Delta);

        TroopRoleHooks.Runtime = null;
        Assert.AreEqual(100f, TroopRoleHooks.ShieldDamage(in attack, 100f), Delta);
    }

    [DataTestMethod]
    [DataRow(WeaponClass.TwoHandedAxe, WeaponFlags.MeleeWeapon, true)]
    [DataRow(WeaponClass.OneHandedSword, WeaponFlags.MeleeWeapon, true)]
    [DataRow(WeaponClass.Javelin, WeaponFlags.RangedWeapon | WeaponFlags.Consumable, false)]
    [DataRow(WeaponClass.Arrow, WeaponFlags.Consumable, false)]
    [DataRow(WeaponClass.Bow, WeaponFlags.RangedWeapon, false)]
    public void IsMeleeUsage_IsFalseForAMissileAndALauncher(WeaponClass weaponClass, WeaponFlags flags, bool melee)
    {
        Assert.AreEqual(melee, TroopRoleHooks.IsMeleeUsage(new WeaponComponentData(null!, weaponClass, flags)));
    }

    [TestMethod]
    public void IsMeleeUsage_ABareHand_IsMelee()
    {
        Assert.IsTrue(TroopRoleHooks.IsMeleeUsage(null));
    }
}
