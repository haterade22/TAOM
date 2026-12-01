using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The rally aura's arithmetic (#1649): what one pulse gives one ally. The service sees numbers only; finding the allies,
// the clock and the engine calls are AuraPulse's, which is boundary code (game-tested). The code under test names no
// culture, troop or race.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleRallyTests
{
    private const float Delta = 0.0001f;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static RallyAuraTrait Rally(float radius = 8f, float perSecond = 2f, float ceiling = 80f) =>
        new RallyAuraTrait(radius, perSecond, ceiling);

    private float Gain(RallyAuraTrait rally, float morale, float elapsed, bool isSource = false, bool alreadyRallied = false) =>
        _sut.RallyGain(rally, isSource, alreadyRallied, morale, elapsed);

    [TestMethod]
    public void Rally_RateTimesElapsed_StopsAtCeiling()
    {
        Assert.AreEqual(2f, Gain(Rally(perSecond: 2f), morale: 50f, elapsed: 1f), Delta, "the rate for one second");
        Assert.AreEqual(1f, Gain(Rally(perSecond: 2f), morale: 50f, elapsed: 0.5f), Delta, "the rate for half a second");
        Assert.AreEqual(0.5f, Gain(Rally(perSecond: 2f, ceiling: 80f), morale: 79.5f, elapsed: 1f), Delta, "stops at the ceiling");
        Assert.AreEqual(80f, 79f + Gain(Rally(perSecond: 5f, ceiling: 80f), morale: 79f, elapsed: 1f), Delta, "never above it");
    }

    [TestMethod]
    public void Rally_AboveCeiling_NoChange()
    {
        Assert.AreEqual(0f, Gain(Rally(ceiling: 80f), morale: 80f, elapsed: 1f), "at the ceiling");
        Assert.AreEqual(0f, Gain(Rally(ceiling: 80f), morale: 95f, elapsed: 1f), "above it");
    }

    [TestMethod]
    public void Rally_NaNMorale_NoChange()
    {
        Assert.AreEqual(0f, Gain(Rally(), morale: float.NaN, elapsed: 1f));
    }

    [TestMethod]
    public void Rally_NoMoraleComponent_NoChange()
    {
        // The engine answers -1 for an agent with no morale component; that is no morale, not a drained one.
        Assert.AreEqual(0f, Gain(Rally(), morale: -1f, elapsed: 1f));
    }

    [TestMethod]
    public void Rally_ANumberThatIsNotOne_NoChange()
    {
        Assert.AreEqual(0f, Gain(Rally(perSecond: float.NaN), morale: 50f, elapsed: 1f), "rate");
        Assert.AreEqual(0f, Gain(Rally(ceiling: float.NaN), morale: 50f, elapsed: 1f), "ceiling");
        Assert.AreEqual(0f, Gain(Rally(), morale: 50f, elapsed: float.NaN), "elapsed");
        Assert.AreEqual(0f, Gain(Rally(perSecond: 0f), morale: 50f, elapsed: 1f), "no rate");
        Assert.AreEqual(0f, Gain(Rally(), morale: 50f, elapsed: 0f), "no time");
        Assert.AreEqual(0f, Gain(Rally(), morale: 50f, elapsed: -1f), "time that ran backwards");
    }

    [TestMethod]
    public void Rally_SkipsSourceItself()
    {
        Assert.AreEqual(0f, Gain(Rally(), morale: 10f, elapsed: 1f, isSource: true));
        Assert.AreEqual(2f, Gain(Rally(), morale: 10f, elapsed: 1f, isSource: false), Delta, "the same morale, an ally, is rallied");
    }

    [TestMethod]
    public void Rally_AlreadyRalliedThisRound_NoChange()
    {
        Assert.AreEqual(0f, Gain(Rally(), morale: 10f, elapsed: 1f, alreadyRallied: true));
    }

    [TestMethod]
    public void RallyRadius_IsCappedAtTheEnginesNearbyAgentReach()
    {
        Assert.AreEqual(8f, _sut.RallyRadius(Rally(radius: 8f)), Delta);
        Assert.AreEqual(15f, _sut.RallyRadius(Rally(radius: 15f)), Delta);
        Assert.AreEqual(15f, _sut.RallyRadius(Rally(radius: 40f)), Delta, "past 15 m the engine's query walks every agent");
        Assert.AreEqual(15f, TroopRoleService.MaxRallyRadius, Delta);
    }

    [TestMethod]
    public void RallyRadius_NotANumberOrNotPositive_IsZero()
    {
        Assert.AreEqual(0f, _sut.RallyRadius(Rally(radius: float.NaN)));
        Assert.AreEqual(0f, _sut.RallyRadius(Rally(radius: 0f)));
        Assert.AreEqual(0f, _sut.RallyRadius(Rally(radius: -3f)));
    }
}
