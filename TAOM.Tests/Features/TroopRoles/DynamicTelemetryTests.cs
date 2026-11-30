using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The two counters of #1652 slice 3: blows a dynamic rule changed, and the times the nerve hook answered true. Both are one
// Interlocked add (the hooks run off the main thread) and both reset with the mission.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DynamicTelemetryTests
{
    private readonly TroopRoleTelemetry _sut = new TroopRoleTelemetry();

    [TestMethod]
    public void CountBlow_ADynamicBlow_CountsOnceBesideMightOrResist()
    {
        _sut.CountBlow(DamageRules.Might | DamageRules.Dynamic, changed: true);
        _sut.CountBlow(DamageRules.Resist | DamageRules.Dynamic, changed: true);
        _sut.CountBlow(DamageRules.Might, changed: true);

        var s = _sut.Snapshot();

        Assert.AreEqual(2, s.Dynamic);
        Assert.AreEqual(2, s.Might);
        Assert.AreEqual(1, s.Resist);
        Assert.AreEqual(3, s.Scaled);
    }

    [TestMethod]
    public void CountBlow_NoDynamicFlag_CountsNoDynamic()
    {
        _sut.CountBlow(DamageRules.Charge, changed: true);

        Assert.AreEqual(0, _sut.Snapshot().Dynamic);
    }

    [TestMethod]
    public void CountNerve_CountsEachTrueAnswer()
    {
        _sut.CountNerve();
        _sut.CountNerve();

        Assert.AreEqual(2, _sut.Snapshot().NerveHeld);
    }

    [TestMethod]
    public void Reset_ClearsBothCounts()
    {
        _sut.CountBlow(DamageRules.Might | DamageRules.Dynamic, changed: true);
        _sut.CountNerve();

        _sut.Reset();

        var s = _sut.Snapshot();
        Assert.AreEqual(0, s.Dynamic);
        Assert.AreEqual(0, s.NerveHeld);
    }

    [TestMethod]
    public void CountNerve_FromManyThreads_LosesNone()
    {
        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 1000; i++)
                _sut.CountNerve();
        });

        Assert.AreEqual(8000, _sut.Snapshot().NerveHeld);
    }
}
