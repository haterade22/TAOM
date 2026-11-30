using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// Which sources pulse when (#1652 slice 7): rally sources and aura sources share ONE scheduler, so the cap of eight nearby-ally queries a frame holds for
// them together. A banner bearer is nominated by an event (a pickup, a deployment, a spawn) from any thread and admitted on the main thread; one who
// is dead, routed, no longer in his slot or no longer carrying is pruned at the next round, so the aura follows the standard from hand to hand. Soldiers
// here are plain objects with flags.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraSourceBookTests
{
    private sealed class Soldier
    {
        public bool Gone { get; set; }

        public bool Carrying { get; set; }

        public bool Wants { get; set; } = true;
    }

    private readonly AuraSourceBook<Soldier> _sut = new AuraSourceBook<Soldier>();
    private readonly List<RallyPulseScheduler<Soldier>.Due> _due = new List<RallyPulseScheduler<Soldier>.Due>();

    private static List<Soldier> Soldiers(int count) => Enumerable.Range(0, count).Select(i => new Soldier()).ToList();

    [TestMethod]
    public void Book_RallyAndAuraSourcesTogether_ShareTheEightQueriesAFrame()
    {
        var rally = Soldiers(5);
        var aura = Soldiers(7);
        foreach (var s in rally.Concat(aura))
            _sut.Add(s, 0f);

        _sut.SelectDue(5f, _due);
        Assert.AreEqual(RallyPulseScheduler<Soldier>.MaxQueriesPerFrame, _due.Count, "twelve are due, eight pulse");
        var first = _due.Select(d => d.Source).ToList();

        _sut.SelectDue(5.05f, _due);
        Assert.AreEqual(4, _due.Count, "the rest come in the next frame");
        Assert.AreEqual(12, first.Concat(_due.Select(d => d.Source)).Distinct().Count(), "nobody twice, nobody missed");
    }

    [TestMethod]
    public void Book_ASourceIsOneEntry_HoweverManyAurasItHas()
    {
        var soldier = new Soldier();

        Assert.IsTrue(_sut.Add(soldier, 0f));
        Assert.IsFalse(_sut.Add(soldier, 0.5f), "the same soldier added twice (as a rally source, then as an aura source) is one entry");

        _sut.SelectDue(5f, _due);
        Assert.AreEqual(1, _due.Count);
    }

    [TestMethod]
    public void Due_CarriesTheTimeTheSourceWasAdded_ForTheGrowth()
    {
        var soldier = new Soldier();
        _sut.Add(soldier, 12.5f);

        _sut.SelectDue(14f, _due);

        Assert.AreEqual(12.5f, _due.Single().AddedAt);
    }

    [TestMethod]
    public void Prune_ADeadOrRoutedSource_PulsesNoMore()
    {
        var alive = new Soldier();
        var dead = new Soldier();
        _sut.Add(alive, 0f);
        _sut.Add(dead, 0f);
        dead.Gone = true;

        var removed = _sut.Prune(s => s.Gone);

        Assert.AreEqual(1, removed);
        _sut.SelectDue(5f, _due);
        CollectionAssert.AreEqual(new[] { alive }, _due.Select(d => d.Source).ToArray());
    }

    [TestMethod]
    public void Prune_ADeadSource_LeavesNoBoostBeyondTheWindow_OneTickOfTheSchedulerAndTheTable()
    {
        // A source pulses at 10.0 and writes its ally's boost; he falls at 10.3; the next round (11.0) prunes him; nothing is written after that.
        var table = new AuraBoostTable<Soldier>();
        var source = new Soldier();
        var ally = new Soldier();
        _sut.Add(source, 9f);
        _sut.SelectDue(10f, _due);
        Assert.AreEqual(1, _due.Count);
        table.Write(AuraKind.Melee, 4, ally, 5f, 10f);
        source.Gone = true;

        _sut.StartsRound(10f);
        Assert.IsTrue(_sut.StartsRound(11f), "the round that follows the pulse is the one that prunes");
        _sut.Prune(s => s.Gone);
        _sut.SelectDue(11f, _due);

        Assert.AreEqual(0, _due.Count, "no pulse, so no refresh");
        Assert.AreEqual(5f, table.Read(AuraKind.Melee, 4, ally, 11.4f), "the last boost still holds for its own window");
        Assert.AreEqual(0f, table.Read(AuraKind.Melee, 4, ally, 11.5f), "and is gone 1.5 s after the last pulse: the death costs at most that");
    }

    [TestMethod]
    public void Nominate_ThenAdmit_AddsTheBearerThatTheEngineWantsAsASource()
    {
        var bearer = new Soldier { Carrying = true };

        _sut.Nominate(bearer);
        var added = _sut.Admit(10f, s => s.Wants);

        Assert.AreEqual(1, added);
        Assert.AreEqual(1, _sut.Count);
    }

    [TestMethod]
    public void Admit_ASoldierTheEngineDoesNotWant_IsNotAdded()
    {
        var other = new Soldier { Wants = false };

        _sut.Nominate(other);

        Assert.AreEqual(0, _sut.Admit(10f, s => s.Wants), "a culture with no banner aura gives a standard no effect");
        Assert.AreEqual(0, _sut.Count);
    }

    [TestMethod]
    public void Admit_TheSameBearerNominatedTwice_IsOneSource()
    {
        var bearer = new Soldier();
        _sut.Nominate(bearer);
        _sut.Nominate(bearer);

        Assert.AreEqual(1, _sut.Admit(10f, s => true), "a deployment event and a pickup event for one man");
        Assert.AreEqual(1, _sut.Count);
    }

    [TestMethod]
    public void Admit_EmptiesTheQueue_SoANominationIsHandledOnce()
    {
        _sut.Nominate(new Soldier());

        Assert.AreEqual(1, _sut.Admit(10f, s => true));
        Assert.AreEqual(0, _sut.Admit(11f, s => true));
    }

    [TestMethod]
    public void Nominate_FromManyThreads_LosesNobody()
    {
        var soldiers = Soldiers(400);

        Parallel.ForEach(soldiers, s => _sut.Nominate(s));

        Assert.AreEqual(400, _sut.Admit(10f, s => true));
        Assert.AreEqual(400, _sut.Count);
    }

    [TestMethod]
    public void HandOver_TheOldBearerFalls_TheNewOneTakesTheStandard_TheSourceMoves()
    {
        var old = new Soldier { Carrying = true };
        var next = new Soldier();
        _sut.Add(old, 0f);

        // The old bearer falls and drops the standard; at the next round he is pruned.
        old.Gone = true;
        old.Carrying = false;
        _sut.Prune(s => s.Gone);
        Assert.AreEqual(0, _sut.Count, "no source while the standard lies on the ground");

        // A man picks it up: the engine's pickup event nominates him, the main thread admits him.
        next.Carrying = true;
        _sut.Nominate(next);
        _sut.Admit(20f, s => true);

        Assert.AreEqual(1, _sut.Count);
        _sut.SelectDue(25f, _due);
        CollectionAssert.AreEqual(new[] { next }, _due.Select(d => d.Source).ToArray());
        Assert.AreEqual(20f, _due.Single().AddedAt, "his growth starts when he took the standard up, not with the man who dropped it");
    }

    [TestMethod]
    public void Dormant_ANominatedSoldierWhoDoesNotCarry_IsPrunedAtTheNextRound_AndMayBeNominatedAgain()
    {
        var soldier = new Soldier();
        _sut.Add(soldier, 0f);

        _sut.MarkDormant(soldier);
        Assert.AreEqual(1, _sut.Count, "marked, not yet removed: the prune is the round's");
        Assert.AreEqual(1, _sut.Prune(s => s.Gone));
        Assert.AreEqual(0, _sut.Count);

        soldier.Carrying = true;
        _sut.Nominate(soldier);
        Assert.AreEqual(1, _sut.Admit(30f, s => true), "later he picks a standard up and is a source again");
    }

    [TestMethod]
    public void Dormant_TheMarkIsForgottenOncePruned_ASoldierAddedAgainIsNotPrunedForIt()
    {
        var soldier = new Soldier();
        _sut.Add(soldier, 0f);
        _sut.MarkDormant(soldier);
        _sut.Prune(s => false);

        _sut.Add(soldier, 5f);

        Assert.AreEqual(0, _sut.Prune(s => false));
        Assert.AreEqual(1, _sut.Count);
    }

    [TestMethod]
    public void Round_StartsOnceASecond_ForTheCallersForgetting()
    {
        Assert.IsTrue(_sut.StartsRound(10f));
        Assert.IsFalse(_sut.StartsRound(10.5f));
        Assert.IsTrue(_sut.StartsRound(11f));
    }

    [TestMethod]
    public void Clear_EmptiesEverything_NominationsAndMarksToo()
    {
        var soldier = new Soldier();
        _sut.Add(soldier, 0f);
        _sut.MarkDormant(soldier);
        _sut.Nominate(new Soldier());
        _sut.StartsRound(5f);

        _sut.Clear();

        Assert.AreEqual(0, _sut.Count);
        Assert.AreEqual(0, _sut.Admit(10f, s => true), "a nomination of the last mission is not admitted in the next");
        Assert.IsTrue(_sut.StartsRound(5.1f), "and the round clock starts over");
    }
}
