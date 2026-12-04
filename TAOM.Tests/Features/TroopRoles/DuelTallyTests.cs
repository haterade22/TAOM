using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Core;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The duel step's own counts (#1670): blows, blocks, damage, kills and losses of each side, kept by the trial's mission logic only, so a normal game pays nothing.
/// The engine may call the hit callback off the main thread, so every add is atomic.
/// </summary>
[TestClass]
public class DuelTallyTests
{
    // ---- whose side an agent is on ----

    [DataTestMethod]
    [DataRow(true, true, false, true, "Hero")]
    [DataRow(true, false, true, true, "Hero")]
    [DataRow(false, true, false, true, "A")]
    [DataRow(false, false, true, true, "B")]
    [DataRow(false, true, false, false, "B")]
    [DataRow(false, false, true, false, "A")]
    [DataRow(false, false, false, true, "None")]
    public void PartyOf_ReadsTheHeroFirst_ThenTheTeam_AndWhichSideAStandsOn(bool isMain, bool onPlayerTeam, bool enemyOfPlayer, bool aOnPlayerSide, string expected)
    {
        Assert.AreEqual(expected, DuelTally.PartyOf(isMain, onPlayerTeam, enemyOfPlayer, aOnPlayerSide).ToString());
    }

    // ---- blows ----

    [TestMethod]
    public void NoteHit_ALandedBlow_CountsAHitAndItsDamageForTheAttacker()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.A, DuelParty.B, false, false, false, 33.3f);

        var read = tally.Read();
        Assert.AreEqual(1, read.A.Hits);
        Assert.AreEqual(33.3f, read.A.Damage, 0.01f);
        Assert.AreEqual(0, read.B.Hits);
        Assert.AreEqual(0f, read.B.Damage);
    }

    [TestMethod]
    public void NoteHit_ABlockedBlow_CountsABlockAndNoDamage()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.B, DuelParty.A, false, true, true, 20f);

        var read = tally.Read();
        Assert.AreEqual(1, read.B.Blocked);
        Assert.AreEqual(0, read.B.Hits);
        Assert.AreEqual(0, read.B.MissileHits, "a missile the shield took did not land");
        Assert.AreEqual(0f, read.B.Damage);
    }

    [TestMethod]
    public void NoteHit_AMissileThatLands_IsAHitAndAMissileHit()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.B, DuelParty.A, false, false, true, 18f);

        Assert.AreEqual(1, tally.Read().B.Hits);
        Assert.AreEqual(1, tally.Read().B.MissileHits);
    }

    [TestMethod]
    public void NoteHit_ABlowOnAMount_IsMountDamage_NotDamageToMen()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.A, DuelParty.B, true, false, false, 50f);

        var read = tally.Read();
        Assert.AreEqual(1, read.A.MountHits);
        Assert.AreEqual(50f, read.A.MountDamage, 0.01f);
        Assert.AreEqual(0, read.A.Hits);
        Assert.AreEqual(0f, read.A.Damage);
    }

    [TestMethod]
    public void NoteHit_ABlowByTheHero_IsOneHeroGave_AndABlowOnHim_OneHeroTook_AndNoSidesNumber()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.Hero, DuelParty.B, false, false, false, 10f);
        tally.NoteHit(DuelParty.A, DuelParty.Hero, false, false, false, 10f);
        tally.NoteHit(DuelParty.B, DuelParty.Hero, true, true, false, 0f);

        var read = tally.Read();
        Assert.AreEqual(1, read.HeroGave);
        Assert.AreEqual(2, read.HeroTook);
        Assert.AreEqual(0, read.A.Hits + read.B.Hits + read.A.Blocked + read.B.Blocked + read.A.MountHits + read.B.MountHits);
    }

    [TestMethod]
    public void NoteHit_ABlowOnTheOwnSide_IsFriendlyDamage()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.A, DuelParty.A, false, false, true, 15f);

        var read = tally.Read();
        Assert.AreEqual(15f, read.A.FriendlyDamage, 0.01f);
        Assert.AreEqual(0, read.A.Hits);
        Assert.AreEqual(0f, read.A.Damage);
    }

    [TestMethod]
    public void NoteHit_ABlowWithNoSide_IsNotCounted()
    {
        var tally = new DuelTally();

        tally.NoteHit(DuelParty.None, DuelParty.A, false, false, false, 15f);
        tally.NoteHit(DuelParty.A, DuelParty.None, false, false, false, 15f);

        var read = tally.Read();
        Assert.AreEqual(0, read.A.Hits + read.B.Hits + read.HeroGave + read.HeroTook);
    }

    [TestMethod]
    public void NoteHit_DamageThatIsNoNumberNegativeOrHuge_AddsNoDamage_ButStillCountsTheHit()
    {
        var tally = new DuelTally();

        foreach (var damage in new[] { float.NaN, -5f, float.PositiveInfinity, 1e9f })
            tally.NoteHit(DuelParty.A, DuelParty.B, false, false, false, damage);

        Assert.AreEqual(4, tally.Read().A.Hits);
        Assert.AreEqual(0f, tally.Read().A.Damage);
    }

    // ---- shots ----

    [TestMethod]
    public void NoteShot_CountsTheShootersSide_AndIgnoresTheHero()
    {
        var tally = new DuelTally();

        tally.NoteShot(DuelParty.B, 0f);
        tally.NoteShot(DuelParty.B, 0f);
        tally.NoteShot(DuelParty.Hero, 3f);
        tally.NoteShot(DuelParty.None, 3f);

        Assert.AreEqual(2, tally.Read().B.Shots);
        Assert.AreEqual(0, tally.Read().A.Shots);
        Assert.AreEqual(0, tally.Read().A.WalkShots + tally.Read().B.WalkShots);
    }

    [TestMethod]
    public void NoteShot_CountsAShotOnTheMove_OnlyAboveOneMetreASecond()
    {
        var tally = new DuelTally();

        tally.NoteShot(DuelParty.A, 1f);
        tally.NoteShot(DuelParty.A, 1.01f);
        tally.NoteShot(DuelParty.B, float.NaN);
        tally.NoteShot(DuelParty.B, 4f);
        tally.NoteShot(DuelParty.B, 4f);

        Assert.AreEqual((2L, 1L), (tally.Read().A.Shots, tally.Read().A.WalkShots));
        Assert.AreEqual((3L, 2L), (tally.Read().B.Shots, tally.Read().B.WalkShots));
    }

    // ---- losses ----

    [DataTestMethod]
    [DataRow(AgentState.Killed, "Killed")]
    [DataRow(AgentState.Unconscious, "Wounded")]
    [DataRow(AgentState.Routed, "Routed")]
    [DataRow(AgentState.Deleted, "None")]
    [DataRow(AgentState.Active, "None")]
    public void LossOf_MapsTheEnginesState(AgentState state, string loss)
    {
        Assert.AreEqual(loss, DuelTally.LossOf(state).ToString());
    }

    [TestMethod]
    public void NoteRemoved_AKillOrAWound_CountsTheLoss_AndCreditsTheOtherSide()
    {
        var tally = new DuelTally();

        tally.NoteRemoved(DuelParty.B, DuelParty.A, DuelLoss.Killed);
        tally.NoteRemoved(DuelParty.B, DuelParty.A, DuelLoss.Wounded);

        var read = tally.Read();
        Assert.AreEqual(1, read.B.Dead);
        Assert.AreEqual(1, read.B.Wounded);
        Assert.AreEqual(2, read.A.Kills);
        Assert.AreEqual(0, read.B.Kills);
    }

    [TestMethod]
    public void NoteRemoved_ARout_IsALoss_AndNoKill()
    {
        var tally = new DuelTally();

        tally.NoteRemoved(DuelParty.A, DuelParty.B, DuelLoss.Routed);

        Assert.AreEqual(1, tally.Read().A.Routed);
        Assert.AreEqual(0, tally.Read().B.Kills);
    }

    [TestMethod]
    public void NoteRemoved_ADeathByTheOwnSideOrNobody_CreditsNoKill()
    {
        var tally = new DuelTally();

        tally.NoteRemoved(DuelParty.A, DuelParty.A, DuelLoss.Killed);
        tally.NoteRemoved(DuelParty.A, DuelParty.None, DuelLoss.Killed);
        tally.NoteRemoved(DuelParty.A, DuelParty.Hero, DuelLoss.Killed);

        Assert.AreEqual(3, tally.Read().A.Dead);
        Assert.AreEqual(0, tally.Read().A.Kills + tally.Read().B.Kills);
    }

    [TestMethod]
    public void NoteRemoved_AKillOrAWoundByTheHero_IsAHeroKill_AndARoutIsNot()
    {
        var tally = new DuelTally();

        tally.NoteRemoved(DuelParty.B, DuelParty.Hero, DuelLoss.Killed);
        tally.NoteRemoved(DuelParty.A, DuelParty.Hero, DuelLoss.Wounded);
        tally.NoteRemoved(DuelParty.B, DuelParty.Hero, DuelLoss.Routed);

        var read = tally.Read();
        Assert.AreEqual(2, read.HeroKills);
        Assert.AreEqual(1, read.B.Dead);
        Assert.AreEqual(1, read.A.Wounded);
        Assert.AreEqual(0, read.A.Kills + read.B.Kills);
    }

    [TestMethod]
    public void Reset_SetsEveryCountBackToZero()
    {
        var tally = new DuelTally();
        tally.NoteHit(DuelParty.A, DuelParty.B, false, false, false, 10f);
        tally.NoteHit(DuelParty.Hero, DuelParty.B, false, false, false, 10f);
        tally.NoteHit(DuelParty.B, DuelParty.Hero, false, false, false, 10f);
        tally.NoteShot(DuelParty.B, 2f);
        tally.NoteRemoved(DuelParty.B, DuelParty.Hero, DuelLoss.Killed);

        tally.Reset();

        Assert.AreEqual(default(DuelTallyReading), tally.Read());
    }

    [TestMethod]
    public void NoteRemoved_TheHeroOrAStateThatIsNoLoss_CountsNothing()
    {
        var tally = new DuelTally();

        tally.NoteRemoved(DuelParty.Hero, DuelParty.B, DuelLoss.Killed);
        tally.NoteRemoved(DuelParty.A, DuelParty.B, DuelLoss.None);

        var read = tally.Read();
        Assert.AreEqual(0, read.A.Dead + read.A.Wounded + read.A.Routed + read.B.Kills);
    }

    // ---- threads ----

    [TestMethod]
    public void TheAdds_FromManyThreads_LoseNoCount()
    {
        var tally = new DuelTally();

        Parallel.For(0, 20000, i =>
        {
            tally.NoteHit(DuelParty.A, DuelParty.B, false, false, false, 1f);
            tally.NoteHit(DuelParty.B, DuelParty.A, false, true, false, 0f);
        });

        var read = tally.Read();
        Assert.AreEqual(20000, read.A.Hits);
        Assert.AreEqual(20000f, read.A.Damage, 0.01f);
        Assert.AreEqual(20000, read.B.Blocked);
    }
}
