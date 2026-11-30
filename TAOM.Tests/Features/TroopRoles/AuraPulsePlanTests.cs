using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// What one pulse does for one source (#1652 slice 7), apart from the engine: one nearby-ally query serves every aura of the source (the largest radius),
// and each aura then takes the allies inside its own radius by a squared distance. The strengths are grown once per pulse, not once per ally.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraPulsePlanTests
{
    private const float Delta = 0.0001f;

    private readonly AuraPulsePlan _sut = new AuraPulsePlan();

    private static AuraTrait Aura(AuraKind kind, float radius, float value = 5f, float growth = 0f, float cap = 100f, bool rally = false) =>
        new AuraTrait(kind, radius, value, growth, cap, 30f, 80f, rally);

    [TestMethod]
    public void Load_OneQueryServesSeveralAuras_AtTheLargestRadius()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 8f), Aura(AuraKind.Morale, 12f), Aura(AuraKind.StaminaRegen, 5f) }, null, aliveSeconds: 0f);

        Assert.AreEqual(3, _sut.Count);
        Assert.AreEqual(12f, _sut.QueryRadius, Delta, "one query at the widest reach");
    }

    [TestMethod]
    public void Reaches_TakesTheAlliesInsideEachAurasOwnRadius_BySquaredDistance()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 8f), Aura(AuraKind.Morale, 12f) }, null, 0f);

        var ally = 9f * 9f;
        Assert.IsFalse(_sut.Reaches(0, ally), "9 m is outside the 8 m aura");
        Assert.IsTrue(_sut.Reaches(1, ally), "and inside the 12 m one");
        Assert.IsTrue(_sut.Reaches(0, 8f * 8f), "on the edge counts");
        Assert.IsFalse(_sut.Reaches(0, 8f * 8f + 0.01f));
    }

    [TestMethod]
    public void Reaches_ADistanceThatIsNotANumber_ReachesNobody()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 8f) }, null, 0f);

        Assert.IsFalse(_sut.Reaches(0, float.NaN));
        Assert.IsFalse(_sut.Reaches(0, -1f), "a negative square is no distance");
        Assert.IsFalse(_sut.Reaches(0, float.PositiveInfinity));
    }

    [TestMethod]
    public void NeedsDistance_OnlyWhenSomeAuraReachesLessFarThanTheQuery()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 8f), Aura(AuraKind.Charge, 8f) }, null, 0f);
        Assert.IsFalse(_sut.NeedsDistance, "every ally the query returns is inside every aura: no position is read");

        _sut.Load(new[] { Aura(AuraKind.Melee, 8f), Aura(AuraKind.Charge, 10f) }, null, 0f);
        Assert.IsTrue(_sut.NeedsDistance);
    }

    [TestMethod]
    public void Load_TheStrengthsAreGrownOncePerPulse_FromTheSecondsTheSourceHasBeenOne()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 8f, value: 2f, growth: 6f, cap: 100f), Aura(AuraKind.Morale, 8f, value: 1f) }, null, aliveSeconds: 60f);

        Assert.AreEqual(8f, _sut.StrengthAt(0), Delta, "2 + 6 per minute for a minute");
        Assert.AreEqual(1f, _sut.StrengthAt(1), Delta, "no growth: the value");
    }

    [TestMethod]
    public void Load_TheHighestGrownStrength_IsKept_ForTheCheckLine_NotTheRallys()
    {
        _sut.Load(new[] { Aura(AuraKind.Morale, 8f, value: 9f, rally: true), Aura(AuraKind.Melee, 8f, value: 2f, growth: 6f) }, null, aliveSeconds: 60f);

        Assert.AreEqual(8f, _sut.MaxAuraStrength, Delta, "the rally row is the older trait and is counted by its own line");
    }

    [TestMethod]
    public void Load_TheBannersRowsFollowTheSourcesOwn()
    {
        var own = new[] { Aura(AuraKind.Melee, 8f, value: 3f) };
        var banner = new[] { Aura(AuraKind.Morale, 12f, value: 1f), Aura(AuraKind.Charge, 6f, value: 7f) };

        _sut.Load(own, banner, 0f);

        Assert.AreEqual(3, _sut.Count);
        Assert.AreEqual(AuraKind.Melee, _sut.RowAt(0).Kind);
        Assert.AreEqual(AuraKind.Morale, _sut.RowAt(1).Kind);
        Assert.AreEqual(AuraKind.Charge, _sut.RowAt(2).Kind);
        Assert.AreEqual(12f, _sut.QueryRadius, Delta, "the banner's reach counts for the query");
    }

    [TestMethod]
    public void Load_NoRowsAtAll_IsEmpty_NoQuery()
    {
        _sut.Load(new AuraTrait[0], null, 0f);

        Assert.AreEqual(0, _sut.Count);
        Assert.AreEqual(0f, _sut.QueryRadius);
    }

    [TestMethod]
    public void Load_AtMostSixteenRows_TheRestAreIgnored()
    {
        var rows = Enumerable.Range(0, 20).Select(i => Aura(AuraKind.Melee, 8f)).ToArray();

        _sut.Load(rows, null, 0f);

        Assert.AreEqual(AuraLimits.MaxRowsPerPulse, _sut.Count);
        Assert.AreEqual(16, AuraLimits.MaxRowsPerPulse);
    }

    [TestMethod]
    public void Load_AgainForTheNextSource_LeavesNothingOfTheLast()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 15f, value: 9f, growth: 20f) }, null, 600f);
        _sut.Load(new[] { Aura(AuraKind.Morale, 4f, value: 1f) }, null, 0f);

        Assert.AreEqual(1, _sut.Count);
        Assert.AreEqual(4f, _sut.QueryRadius, Delta);
        Assert.AreEqual(1f, _sut.MaxAuraStrength, Delta);
    }

    [TestMethod]
    public void Has_SaysWhichKindsTheSourceGives()
    {
        _sut.Load(new[] { Aura(AuraKind.Melee, 8f), Aura(AuraKind.StaminaRegen, 8f) }, null, 0f);

        Assert.IsTrue(_sut.Has(AuraKind.Melee));
        Assert.IsTrue(_sut.Has(AuraKind.StaminaRegen));
        Assert.IsFalse(_sut.Has(AuraKind.Charge));
        Assert.IsFalse(_sut.Has(AuraKind.Morale));
    }

    [TestMethod]
    public void RowsOf_AreExactlyTheLoadedOnes_InOrder()
    {
        var rows = new List<AuraTrait> { Aura(AuraKind.Morale, 5f), Aura(AuraKind.Melee, 6f) };

        _sut.Load(rows.ToArray(), null, 0f);

        CollectionAssert.AreEqual(rows, Enumerable.Range(0, _sut.Count).Select(_sut.RowAt).ToList());
    }

    [TestMethod]
    public void Load_SaysWhichLineEachRowBelongsTo_TheRallyLineOrTheAuraLine()
    {
        _sut.Load(new[] { Aura(AuraKind.Morale, 8f, rally: true) }, null, 0f);
        Assert.IsTrue(_sut.HasRally);
        Assert.IsFalse(_sut.HasAura);

        _sut.Load(new[] { Aura(AuraKind.Melee, 8f) }, null, 0f);
        Assert.IsFalse(_sut.HasRally);
        Assert.IsTrue(_sut.HasAura);

        _sut.Load(new[] { Aura(AuraKind.Morale, 8f, rally: true), Aura(AuraKind.Morale, 8f) }, null, 0f);
        Assert.IsTrue(_sut.HasRally && _sut.HasAura, "one pulse serves a rally row and a morale aura row, and counts for both lines");
    }

    [TestMethod]
    public void Load_MoreRowsThanAPulseCarries_KeepsTheFirstAndCountsTheRest()
    {
        var own = new AuraTrait[AuraLimits.MaxRowsPerPulse - 1];
        var banner = new AuraTrait[4];
        for (var i = 0; i < own.Length; i++)
            own[i] = new AuraTrait(AuraKind.Melee, 8f, 5f, 0f, 0f, 30f, 80f, false);
        for (var i = 0; i < banner.Length; i++)
            banner[i] = new AuraTrait(AuraKind.Charge, 8f, 5f, 0f, 0f, 30f, 80f, false);
        var plan = new AuraPulsePlan();

        plan.Load(own, banner, 0f);

        Assert.AreEqual(AuraLimits.MaxRowsPerPulse, plan.Count);
        Assert.AreEqual(3, plan.Dropped);

        plan.Load(banner, null, 0f);

        Assert.AreEqual(0, plan.Dropped, "the count is of the loaded source only");
    }
}
