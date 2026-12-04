using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The stacks of the role effects (#1690): one value for each victim, raised by a hit's step up to the hit's own cap, and forgotten a few seconds after the last
// hit. The main thread writes and the damage thread reads without a lock, keyed by the engine's agent index beside the agent object.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class EffectStackTableTests
{
    private const float Delta = 0.0001f;

    private sealed class FakeAgent
    {
    }

    private EffectStackTable<FakeAgent> _table = null!;

    [TestInitialize]
    public void Setup() => _table = new EffectStackTable<FakeAgent>();

    private float Until(int index)
    {
        _table.Peek(index, out _, out var until);
        return until;
    }

    [TestMethod]
    public void Add_TheFirstHit_GivesOneStep()
    {
        var a = new FakeAgent();

        Assert.AreEqual(EffectStackAddResult.Started, _table.Add(5, a, step: 5f, cap: 25f, seconds: 8f, now: 10f), "a new stack");

        Assert.AreEqual(5f, _table.Read(5, a, 10f), Delta);
        Assert.AreEqual(18f, Until(5), Delta);
    }

    [TestMethod]
    public void Add_EachHit_AddsAStep_UpToTheCap()
    {
        var a = new FakeAgent();
        for (var i = 0; i < 4; i++)
            _table.Add(5, a, 5f, 18f, 8f, 10f);

        Assert.AreEqual(18f, _table.Read(5, a, 10f), Delta, "5, 10, 15, then the cap and not 20");
        Assert.AreEqual(EffectStackAddResult.Renewed, _table.Add(5, a, 5f, 18f, 8f, 10f), "a hit on a running stack renews it");
    }

    [TestMethod]
    public void Add_AWeakerSource_NeitherLowersAStrongerStack_NorKeepsItAlive()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 20f, 25f, 8f, 10f);

        Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, a, 1f, 5f, 8f, 17f));

        Assert.AreEqual(20f, _table.Read(5, a, 17f), Delta, "his cap is 5, so he adds nothing and takes nothing");
        Assert.AreEqual(18f, Until(5), Delta, "a weak poke does not refresh what a strong man left");
        Assert.AreEqual(EffectStackAddResult.Started, _table.Add(5, a, 1f, 5f, 8f, 18f), "when it has run out, his own stack starts");
        Assert.AreEqual(1f, _table.Read(5, a, 18f), Delta);
    }

    [TestMethod]
    public void Add_ASourceNearlyAsStrong_KeepsTheStackAlive_AndNeitherRaisesNorLowersIt()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 6f, 6f, 6f, 10f);

        Assert.AreEqual(EffectStackAddResult.Renewed, _table.Add(5, a, 1.5f, 4.5f, 6f, 14f), "a plain archer beside the archers of a career");

        Assert.AreEqual(6f, _table.Read(5, a, 14f), Delta);
        Assert.AreEqual(20f, Until(5), Delta, "his cap is three quarters of the value held");
        Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, a, 1.5f, 4.4f, 6f, 15f));
        Assert.AreEqual(20f, Until(5), Delta, "and under it he changes nothing");
    }

    [TestMethod]
    public void Add_ASourceWhoseCapIsTheValueHeld_RefreshesTheTime()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 25f, 25f, 8f, 10f);

        _table.Add(5, a, 5f, 25f, 8f, 14f);

        Assert.AreEqual(25f, _table.Read(5, a, 14f), Delta);
        Assert.AreEqual(22f, Until(5), Delta);
    }

    [TestMethod]
    public void Add_AStepAboveItsOwnCap_GivesTheCap()
    {
        var a = new FakeAgent();

        _table.Add(5, a, 9f, 4f, 8f, 10f);

        Assert.AreEqual(4f, _table.Read(5, a, 10f), Delta);
    }

    [TestMethod]
    public void Add_AHit_RefreshesTheTime_AndNeverShortensIt()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 5f, 25f, 8f, 10f);

        _table.Add(5, a, 5f, 25f, 2f, 12f);
        Assert.AreEqual(18f, Until(5), Delta, "a short hit does not cut the longer time");

        _table.Add(5, a, 5f, 25f, 8f, 14f);
        Assert.AreEqual(22f, Until(5), Delta);
    }

    [TestMethod]
    public void Read_AfterTheTimeRanOut_IsZero_AndTheNextHitStartsAgainFromOneStep()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 5f, 25f, 8f, 10f);
        _table.Add(5, a, 5f, 25f, 8f, 10f);

        Assert.AreEqual(0f, _table.Read(5, a, 18f), "the last moment is out");
        Assert.AreEqual(EffectStackAddResult.Started, _table.Add(5, a, 5f, 25f, 8f, 30f), "a new stack");
        Assert.AreEqual(5f, _table.Read(5, a, 30f), Delta);
    }

    [TestMethod]
    public void Read_AnIndexTheEngineHandedOn_NeverInheritsTheStack()
    {
        var old = new FakeAgent();
        var tenant = new FakeAgent();
        _table.Add(5, old, 20f, 25f, 8f, 10f);

        Assert.AreEqual(0f, _table.Read(5, tenant, 10f));

        Assert.AreEqual(EffectStackAddResult.Started, _table.Add(5, tenant, 5f, 25f, 8f, 10f), "his own stack, from one step");
        Assert.AreEqual(5f, _table.Read(5, tenant, 10f), Delta);
        Assert.AreEqual(0f, _table.Read(5, old, 10f));
    }

    [TestMethod]
    public void Read_AnIndexOrAnAgentTheTableCannotHold_IsZero()
    {
        var a = new FakeAgent();

        Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(-1, a, 5f, 25f, 8f, 10f));
        Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(EffectStackTable<FakeAgent>.Slots, a, 5f, 25f, 8f, 10f));
        Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, null!, 5f, 25f, 8f, 10f));
        Assert.AreEqual(0f, _table.Read(-1, a, 10f));
        Assert.AreEqual(0f, _table.Read(EffectStackTable<FakeAgent>.Slots, a, 10f));
        Assert.AreEqual(0f, _table.Read(5, null, 10f));
        Assert.AreEqual(0f, _table.Read(5, a, float.NaN));
    }

    [TestMethod]
    public void Add_AValueThatIsNotAPositiveNumber_ChangesNothing()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 5f, 25f, 8f, 10f);

        foreach (var bad in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        {
            Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, a, bad, 25f, 8f, 10f), "step " + bad);
            Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, a, 5f, bad, 8f, 10f), "cap " + bad);
            Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, a, 5f, 25f, bad, 10f), "seconds " + bad);
        }
        Assert.AreEqual(EffectStackAddResult.Refused, _table.Add(5, a, 5f, 25f, 8f, float.NaN), "no time");

        Assert.AreEqual(5f, _table.Read(5, a, 10f), Delta);
        Assert.AreEqual(18f, Until(5), Delta);
    }

    [TestMethod]
    public void Clear_ForgetsEveryStack()
    {
        var a = new FakeAgent();
        _table.Add(5, a, 5f, 25f, 8f, 10f);

        _table.Clear();

        Assert.AreEqual(0f, _table.Read(5, a, 10f));
        Assert.AreEqual(0f, Until(5));
    }

    [TestMethod]
    public void Read_WhileAnotherThreadWritesTwoTenants_NeverGivesOneTheOthersValue()
    {
        var weak = new FakeAgent();
        var strong = new FakeAgent();
        var wrong = 0;
        var stop = false;
        var reader = Task.Run(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                var value = _table.Read(5, weak, 10f);
                if (value != 0f && value != 1f)
                    Interlocked.Increment(ref wrong);
            }
        });

        for (var i = 0; i < 200_000; i++)
        {
            _table.Add(5, weak, 1f, 1f, 8f, 10f);
            _table.Add(5, strong, 25f, 25f, 8f, 10f);
        }
        Volatile.Write(ref stop, true);
        reader.Wait();

        Assert.AreEqual(0, wrong);
    }
}
