using System;
using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The duel of the stand-in (#1670): one troop on each side whose men fall, and run, at a rate of their own from the Charge order, a hero that is moved aside once,
// and the duel's own counts, which grow from the charge. The player's side stands 100 m from the enemy's; the enemy's formations are under AI from the battle's start
// until the hold or the charge, and in that time they walk toward the player's side. Each knob breaks one fact.
internal sealed partial class CommandTrialWorld
{
    internal DuelArmies? DuelArmiesValue = new("troop_a", 30, "troop_b", 30, true);

    /// <summary>The share of each duel side that falls, and that starts to run, every second after the Charge order; 0 is a side that never falls.</summary>
    internal float DuelALostPerSecond = 0.01f;

    internal float DuelBLostPerSecond = 0.04f;
    internal float DuelBFleeingPerSecond;
    internal float HeroAsideMeters = 80f;

    /// <summary>Metres a second the enemy side's centre moves toward the player's while its formations are under AI before the charge.</summary>
    internal float DuelEnemyWalkPerSecond = 2f;

    /// <summary>What the arm file asked for: the fixed step in seconds, or 0, and whether the scene is drawn.</summary>
    internal DuelPace DuelPaceValue = new(0f, true);

    /// <summary>Mission seconds that pass for each real second once the pace is set; a fixed step runs the mission faster than the clock on the wall.</summary>
    internal float DuelMissionRate = 1f;

    /// <summary>True makes the mission clock read NaN from the first Charge order on, as a clock the engine cannot give would.</summary>
    internal bool DuelClockLostAtTheCharge;

    internal int DuelPaceSets;
    internal int DuelArms;
    internal int DuelCharges;
    internal int DuelHolds;
    internal int DuelRestarts;
    internal float? DuelHeldAt;
    internal readonly List<float> DuelHoldTimes = new();
    internal float DuelChargedAt => _duelChargedAt;
    internal int HeroAsideMoves;
    internal int DuelReadsOutsideTheMissionTick;
    internal readonly List<float> DuelReadTimes = new();
    internal readonly List<string> DuelOrder = new();

    private float _duelChargedAt = float.NaN;

    private float SinceDuelCharge => float.IsNaN(_duelChargedAt) ? 0f : DuelClock - _duelChargedAt;

    public DuelArmies? DuelArmies => DuelArmiesValue;

    public string DuelCulture(string troopId) => troopId + "_culture";

    public DuelPace DuelSetPace()
    {
        Note("duel-set-pace");
        DuelOrder.Add("pace");
        DuelPaceSets++;
        _duelPacedAt = Time;
        return DuelPaceValue;
    }

    /// <summary>The mission clock: the wall clock until the pace is set, and <see cref="DuelMissionRate"/> times it after.</summary>
    private float DuelClock => float.IsNaN(_duelPacedAt) ? Time : _duelPacedAt + (Time - _duelPacedAt) * DuelMissionRate;

    private float _duelPacedAt = float.NaN;
    private bool _duelClockLost;

    /// <summary>What the host's MissionTime reads: the mission clock, or NaN once <see cref="DuelClockLostAtTheCharge"/> has taken effect.</summary>
    private float DuelMissionTime => _duelClockLost ? float.NaN : DuelClock;

    public void DuelArm(bool aOnPlayerSide)
    {
        Note("duel-arm");
        DuelOrder.Add("arm");
        DuelArms++;
    }

    public void DuelHoldBoth()
    {
        Note("duel-hold-both");
        DuelOrder.Add("hold");
        DuelHolds++;
        DuelHoldTimes.Add(DuelClock);
        DuelHeldAt ??= DuelClock;
    }

    public void DuelRestartTally()
    {
        Note("duel-restart-tally");
        DuelOrder.Add("restart");
        DuelRestarts++;
    }

    public void DuelChargeBoth()
    {
        Note("duel-charge-both");
        DuelOrder.Add("charge");
        DuelCharges++;
        if (float.IsNaN(_duelChargedAt))
            _duelChargedAt = DuelClock;
        if (float.IsNaN(_crewChargedAt))
            _crewChargedAt = Time;
        _duelClockLost |= DuelClockLostAtTheCharge;
    }

    public float DuelMoveHeroAside()
    {
        Note("duel-hero-aside");
        DuelOrder.Add("aside");
        HeroAsideMoves++;
        return HeroAsideMeters;
    }

    public DuelSideReading ReadDuelSide(bool enemies, string troopId)
    {
        if (!InMissionTick)
            DuelReadsOutsideTheMissionTick++;
        DuelReadTimes.Add(DuelClock);
        var duel = DuelArmiesValue;
        if (duel == null)
            return default;
        var group = enemies ? duel.EnemyGroup : duel.PlayerGroup;
        if (group.Id != troopId)
            return default;
        var isA = enemies != duel.AOnPlayerSide;
        var lost = Math.Min(1f, (isA ? DuelALostPerSecond : DuelBLostPerSecond) * SinceDuelCharge);
        var men = (int)Math.Round(group.Count * (1f - lost));
        var fleeing = isA ? 0 : Math.Min(men, (int)Math.Round(group.Count * DuelBFleeingPerSecond * SinceDuelCharge));
        var y = enemies ? 150f - DuelEnemyWalkPerSecond * EnemyUnderAiSeconds() : 50f;
        return new DuelSideReading(men, fleeing, 0, men * 90f, men * 100f, 100f, y);
    }

    /// <summary>Seconds from the battle's start to the hold, or to the charge, or to now, whichever is first.</summary>
    private float EnemyUnderAiSeconds()
    {
        if (!DeploymentFinishedAt.HasValue)
            return 0f;
        var end = Math.Min(DuelHeldAt ?? DuelClock, float.IsNaN(_duelChargedAt) ? DuelClock : _duelChargedAt);
        return Math.Max(0f, end - DeploymentFinishedAt.Value);
    }

    public DuelTallyReading ReadDuelTally()
    {
        var tally = new DuelTally();
        var blows = (int)(SinceDuelCharge * 2f);
        for (var i = 0; i < blows; i++)
        {
            tally.NoteHit(DuelParty.A, DuelParty.B, false, false, false, 20f);
            tally.NoteHit(DuelParty.B, DuelParty.A, false, i % 2 == 0, false, 15f);
        }

        return tally.Read();
    }
}
