using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// Which hits poison (#1652 slice 9), as a pure decision the hit hook makes after the engine's own callback has said what happened: a missile that was not
// blocked and took health from a man on foot or horseback (never from a horse), shot by a troop whose profile has the trait. Everything else leaves the
// victim as he was.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PoisonRulesTests
{
    private static readonly PoisonTrait Trait = new PoisonTrait(2f, 10f);

    private static bool Applies(PoisonTrait? trait = null, bool missile = true, bool blocked = false, float damagedHp = 12f, bool mount = false, bool siege = false) =>
        PoisonRules.Applies(trait ?? Trait, missile, blocked, damagedHp, mount, siege);

    [TestMethod]
    public void Applies_AMissileThatWasNotBlockedAndDidDamage_ToAManOnFoot_Poisons()
    {
        Assert.IsTrue(Applies());
    }

    [TestMethod]
    public void Applies_AMeleeHit_DoesNotPoison()
    {
        Assert.IsFalse(Applies(missile: false));
    }

    [TestMethod]
    public void Applies_ABlockedMissile_DoesNotPoison()
    {
        Assert.IsFalse(Applies(blocked: true));
    }

    [TestMethod]
    public void Applies_NoDamageDone_DoesNotPoison()
    {
        Assert.IsFalse(Applies(damagedHp: 0f));
        Assert.IsFalse(Applies(damagedHp: -3f));
    }

    [TestMethod]
    public void Applies_DamageThatIsNotANumber_DoesNotPoison()
    {
        Assert.IsFalse(Applies(damagedHp: float.NaN));
    }

    [TestMethod]
    public void Applies_AMountVictim_DoesNotPoison()
    {
        Assert.IsFalse(Applies(mount: true));
    }

    [TestMethod]
    public void Applies_ASiegeEngineBolt_DoesNotPoison()
    {
        Assert.IsFalse(Applies(siege: true));
    }

    [TestMethod]
    public void Applies_AnAttackerWithoutTheTrait_DoesNotPoison()
    {
        Assert.IsFalse(PoisonRules.Applies(null, true, false, 12f, false, false));
    }

    [TestMethod]
    public void Applies_ASmallHit_PoisonsAsLongAsItTookHealth()
    {
        Assert.IsTrue(Applies(damagedHp: 0.5f));
    }

    [TestMethod]
    public void Trait_KeepsWhatItWasBuiltWith()
    {
        Assert.AreEqual(2f, Trait.DamagePerSecond);
        Assert.AreEqual(10f, Trait.Seconds);
    }
}
