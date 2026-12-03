using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.AgentCapacity;
using TAOM.Features.TroopRoles.Domain;

// The timed boosts of #1652 slice 7: "melee +x% until now + 1.5 s" for an ally an aura pulse touched, read back by the damage hook (melee, charge) and
// by Stamina (recovery) with a few array reads and no lookup. Keyed by the engine's agent index with the agent object beside the value, so an index the
// engine hands to the next agent never lets him inherit a boost. A plain class stands in for the agent here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraBoostTableTests
{
    private sealed class FakeAgent
    {
    }

    private AuraBoostTable<FakeAgent> _table = null!;
    private FakeAgent _a = null!;
    private FakeAgent _b = null!;

    [TestInitialize]
    public void Setup()
    {
        _table = new AuraBoostTable<FakeAgent>();
        _a = new FakeAgent();
        _b = new FakeAgent();
    }

    [TestMethod]
    public void Slots_CoverEveryAgentIndexOfEveryHostSizeLimit()
    {
        // The Host Size Limit raises the engine's agent slots (docs/features/native-agent-capacity.md), and an agent index is always below the slot count.
        for (var choice = 0; choice < 32; choice++)
        {
            var capacity = AgentCapacityChoice.CapacityFor(choice);

            Assert.IsTrue(AuraBoostTable<FakeAgent>.Slots >= capacity, "auras at " + capacity);
            Assert.IsTrue(EffectStackTable<FakeAgent>.Slots >= capacity, "role effects at " + capacity);
            Assert.IsTrue(PoisonStore<FakeAgent>.IndexSlots >= capacity, "poison at " + capacity);
        }
    }

    [TestMethod]
    public void Boost_OfTheLastAgentOfTheHighestHostSizeLimit_IsWrittenAndReadBack()
    {
        _table.Write(AuraKind.StaminaRegen, 20399, _a, 5f, now: 10f);

        Assert.AreEqual(5f, _table.Read(AuraKind.StaminaRegen, 20399, _a, 10.2f));
    }

    [TestMethod]
    public void Boost_WrittenAndReadBack()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, now: 10f);

        Assert.AreEqual(5f, _table.Read(AuraKind.Melee, 7, _a, 10.2f));
        Assert.AreEqual(0f, _table.Read(AuraKind.Charge, 7, _a, 10.2f), "another kind is its own lane");
        Assert.AreEqual(0f, _table.Read(AuraKind.StaminaRegen, 7, _a, 10.2f));
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 8, _a, 10.2f), "another index");
    }

    [TestMethod]
    public void Boost_EachKindHasItsOwnLane()
    {
        _table.Write(AuraKind.Melee, 3, _a, 5f, 10f);
        _table.Write(AuraKind.Charge, 3, _a, 40f, 10f);
        _table.Write(AuraKind.StaminaRegen, 3, _a, 25f, 10f);

        Assert.AreEqual(5f, _table.Read(AuraKind.Melee, 3, _a, 10.5f));
        Assert.AreEqual(40f, _table.Read(AuraKind.Charge, 3, _a, 10.5f));
        Assert.AreEqual(25f, _table.Read(AuraKind.StaminaRegen, 3, _a, 10.5f));
    }

    [TestMethod]
    public void Boost_Expired_ReadsZero()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, now: 10f);

        Assert.AreEqual(5f, _table.Read(AuraKind.Melee, 7, _a, 11.49f), "valid for 1.5 s");
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 11.5f), "and not a frame longer");
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 60f));
    }

    [TestMethod]
    public void Boost_AtTheInstantOfTheWrite_Holds()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, now: 10f);

        Assert.AreEqual(5f, _table.Read(AuraKind.Melee, 7, _a, 10f), "at the instant of the write it holds");
    }

    [TestMethod]
    public void Boost_ANewWrite_ExtendsTheWindow()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        _table.Write(AuraKind.Melee, 7, _a, 5f, 11f);

        Assert.AreEqual(5f, _table.Read(AuraKind.Melee, 7, _a, 12.4f));
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 12.5f));
    }

    [TestMethod]
    public void Boost_AWriteOfOneKind_DoesNotExtendAnother()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        _table.Write(AuraKind.Charge, 7, _a, 9f, 11f);

        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 11.6f), "a dead melee source's boost does not live on beside a living charge source's");
        Assert.AreEqual(9f, _table.Read(AuraKind.Charge, 7, _a, 11.6f));
    }

    [TestMethod]
    public void Boost_ReusedIndexOtherIdentity_ReadsZero()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);

        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _b, 10.5f), "the engine reuses a deleted agent's index: the next agent is not the one boosted");
        Assert.AreEqual(5f, _table.Read(AuraKind.Melee, 7, _a, 10.5f), "and the one boosted still is");
    }

    [TestMethod]
    public void Boost_AWriteForTheNewTenant_ReplacesTheOldOnes_AndTheOldReadsZero()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        _table.Write(AuraKind.Melee, 7, _b, 3f, 10.1f);

        Assert.AreEqual(3f, _table.Read(AuraKind.Melee, 7, _b, 10.5f));
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 10.5f));
    }

    [TestMethod]
    public void Boost_ANewTenantNeverInheritsTheOldOnesStrongerValue()
    {
        _table.Write(AuraKind.Melee, 7, _a, 50f, 10f);
        _table.Write(AuraKind.Melee, 7, _b, 3f, 10.1f);

        Assert.AreEqual(3f, _table.Read(AuraKind.Melee, 7, _b, 10.5f), "the stronger-wins rule is for one soldier, not for an index");
    }

    [TestMethod]
    public void Boost_StrongerWins_NotAdded()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        _table.Write(AuraKind.Melee, 7, _a, 8f, 10.2f);
        _table.Write(AuraKind.Melee, 7, _a, 3f, 10.4f);

        Assert.AreEqual(8f, _table.Read(AuraKind.Melee, 7, _a, 10.5f), "two sources reaching one ally give the stronger, not the sum");
    }

    [TestMethod]
    public void Boost_ANewRound_ReplacesTheValue_SoADeadSourcesStrongerBoostDoesNotOutliveItsWindow()
    {
        _table.Write(AuraKind.Melee, 7, _a, 8f, 10f);
        _table.BeginRound();
        _table.Write(AuraKind.Melee, 7, _a, 3f, 11f);

        Assert.AreEqual(3f, _table.Read(AuraKind.Melee, 7, _a, 11.2f), "the strong source did not pulse again, so only the weak one counts");
    }

    [TestMethod]
    public void Boost_AValueThatIsNotAboveZero_IsNotStored()
    {
        _table.Write(AuraKind.Melee, 7, _a, 0f, 10f);
        _table.Write(AuraKind.Melee, 7, _a, -4f, 10f);
        _table.Write(AuraKind.Melee, 7, _a, float.NaN, 10f);

        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 10.1f));
    }

    [TestMethod]
    public void Boost_ATimeThatIsNotANumber_NeverWritesAndNeverReads()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, float.NaN);
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 10f));

        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, float.NaN), "a clock that is no number reads as expired, never as forever");
    }

    [TestMethod]
    public void Boost_AnIndexOutsideTheTable_IsIgnored_NoThrow()
    {
        _table.Write(AuraKind.Melee, -1, _a, 5f, 10f);
        _table.Write(AuraKind.Melee, AuraBoostTable<FakeAgent>.Slots, _a, 5f, 10f);
        _table.Write(AuraKind.Melee, int.MaxValue, _a, 5f, 10f);

        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, -1, _a, 10.1f));
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, AuraBoostTable<FakeAgent>.Slots, _a, 10.1f));
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, int.MinValue, _a, 10.1f));
    }

    [TestMethod]
    public void Boost_TheLastIndexOfTheRange_Works()
    {
        var last = AuraBoostTable<FakeAgent>.Slots - 1;
        _table.Write(AuraKind.Charge, last, _a, 12f, 10f);

        Assert.AreEqual(12f, _table.Read(AuraKind.Charge, last, _a, 10.1f));
    }

    [TestMethod]
    public void Boost_ANullAgent_NeverWritesAndNeverReads()
    {
        _table.Write(AuraKind.Melee, 7, null!, 5f, 10f);
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 10.1f));

        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, null, 10.1f));
    }

    [TestMethod]
    public void Boost_Morale_IsNotAThingTheTableHolds()
    {
        _table.Write(AuraKind.Morale, 7, _a, 5f, 10f);
        _table.Arm(AuraKind.Morale);

        Assert.AreEqual(0f, _table.Read(AuraKind.Morale, 7, _a, 10.1f), "morale is written to the soldier directly");
        Assert.IsFalse(_table.IsArmed(AuraKind.Morale));
    }

    [TestMethod]
    public void Table_NoSourcesOfKind_HookSkips()
    {
        Assert.IsFalse(_table.IsArmed(AuraKind.Melee), "a fresh table: no source, so the damage hook skips it with one bool test");
        Assert.IsFalse(_table.IsArmed(AuraKind.Charge));
        Assert.IsFalse(_table.IsArmed(AuraKind.StaminaRegen));

        _table.Arm(AuraKind.Melee);

        Assert.IsTrue(_table.IsArmed(AuraKind.Melee));
        Assert.IsFalse(_table.IsArmed(AuraKind.Charge), "a melee source arms melee alone");
        Assert.IsFalse(_table.IsArmed(AuraKind.StaminaRegen));
    }

    [TestMethod]
    public void Table_AnyArmed_IsTrueOnceAnyKindIs_SoTheClockIsKeptOnlyWhenSomeoneReadsIt()
    {
        Assert.IsFalse(_table.AnyArmed);

        _table.Arm(AuraKind.StaminaRegen);

        Assert.IsTrue(_table.AnyArmed);
        _table.Clear();
        Assert.IsFalse(_table.AnyArmed);
    }

    [TestMethod]
    public void Table_AWrite_DoesNotArm_ArmingIsTheSourcesRegistration()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);

        Assert.IsFalse(_table.IsArmed(AuraKind.Melee));
    }

    [TestMethod]
    public void Table_ClearedAtEnd()
    {
        _table.Arm(AuraKind.Melee);
        _table.Arm(AuraKind.Charge);
        _table.Arm(AuraKind.StaminaRegen);
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        _table.Write(AuraKind.StaminaRegen, 9, _b, 25f, 10f);

        _table.Clear();

        Assert.AreEqual(0f, _table.Read(AuraKind.Melee, 7, _a, 10.1f), "no boost of this mission reaches the next");
        Assert.AreEqual(0f, _table.Read(AuraKind.StaminaRegen, 9, _b, 10.1f));
        Assert.IsFalse(_table.IsArmed(AuraKind.Melee));
        Assert.IsFalse(_table.IsArmed(AuraKind.Charge));
        Assert.IsFalse(_table.IsArmed(AuraKind.StaminaRegen));
    }

    [TestMethod]
    public void Table_AfterClear_TakesWritesAgain_AndNoOldAgentIsHeld()
    {
        _table.Write(AuraKind.Melee, 7, _a, 5f, 10f);
        _table.Clear();

        _table.Write(AuraKind.Melee, 7, _a, 6f, 10f);

        Assert.AreEqual(6f, _table.Read(AuraKind.Melee, 7, _a, 10.1f));
    }

    [TestMethod]
    public void Boost_AWriterThatSwapsTheOwnerWhileAReaderReads_NeverHandsTheReaderTheOtherOnesValue()
    {
        // The writer alternates two agents with values 1 and 2 on one index. A reader that holds agent a may see 1 or 0 and must never see 2.
        var stop = false;
        var wrong = 0;
        var reader = Task.Run(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                var seen = _table.Read(AuraKind.Melee, 5, _a, 10.5f);
                if (seen != 0f && seen != 1f)
                    Interlocked.Increment(ref wrong);
            }
        });
        for (var i = 0; i < 300000; i++)
        {
            _table.Write(AuraKind.Melee, 5, _a, 1f, 10f);
            _table.Write(AuraKind.Melee, 5, _b, 2f, 10f);
        }

        Volatile.Write(ref stop, true);
        reader.Wait();
        Assert.AreEqual(0, wrong);
    }
}
