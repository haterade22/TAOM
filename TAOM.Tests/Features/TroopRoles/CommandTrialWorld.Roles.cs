using System;
using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The Troop Roles battle of the stand-in (#1649): two armies of one hundred fifty whose losses and blow counts grow from the Charge order,
// and one switch for each fact the step requires.
internal sealed partial class CommandTrialWorld
{
    internal bool RolesLive = true;
    internal bool NoBlows;
    internal bool NoScaledBlows;
    internal bool NoPlaced;
    internal bool NegativePlaced;
    internal bool WardedAboveRolls;
    internal bool KnockdownsAboveRolls;
    internal bool SecondsNotANumber;
    internal int RolesArmy = 150;

    /// <summary>The size of the enemy's army when it is not the player's (the outnumbered step fields 60 against 180); null for the same size.</summary>
    internal int? EnemyArmy;

    /// <summary>What the team board gives the player's team, by real seconds since the charge (#1652 slice 4); a ratio of three to one by default.</summary>
    internal Func<float, float> PlayerRatioBySecond = _ => 3f;

    internal long? CallsOverride;
    internal long? DynamicOverride;
    internal long? BoardTicksOverride;

    /// <summary>The spear counts of the roles_spears step; null grows them from the charge, a value is read as it stands.</summary>
    internal long? ReachThrustsOverride;

    internal long? ReachAsksOverride;
    internal long? ReachKnockbacksOverride;
    internal long NerveHeldCount;

    /// <summary>The AI counts of the roles_screen step; null grows them from the charge, a value is read as it stands.</summary>
    internal long? AiScreensOverride;

    internal long? AiBracesOverride;

    /// <summary>The enemy archers of the roles_screen step and the share of them that falls every second after the charge.</summary>
    internal int EnemyArchers = 30;

    internal float ArchersLostPerSecond = 0.004f;
    internal readonly List<string> TroopCounted = new();
    internal int RatioReadsOutsideTheMissionTick;
    internal readonly List<float> RatioReadTimes = new();

    /// <summary>The share of each army that falls every second after the Charge order; 0 is a side that never breaks.</summary>
    internal float AlliesLostPerSecond = 0.002f;

    internal float EnemiesLostPerSecond = 0.008f;
    internal float BlowsPerSecond = 12f;
    internal float ScaledBlowsPerSecond = 4f;

    internal int RolesReadsOutsideTheMissionTick;
    internal readonly List<float> RolesReadTimes = new();

    /// <summary>Real seconds the picture costs: the stand-in's own clock jumps by it when a picture is taken, as a stall of the game would.</summary>
    internal float ScreenshotCostSeconds;

    private double _realExtra;

    public double RealSeconds => Time + _realExtra;

    public RolesReading ReadRoles()
    {
        NoteRolesRead();
        RolesReadTimes.Add(Time);
        var since = SinceCharge;
        var calls = CallsOverride ?? (NoBlows ? 0L : (long)(since * BlowsPerSecond));
        var scaled = NoBlows || NoScaledBlows ? 0L : (long)(since * ScaledBlowsPerSecond);
        var wardRolls = (long)(since * 0.5f);
        var knockdownRolls = (long)(since * 0.3f);
        var snapshot = new TroopRoleSnapshot
        {
            Calls = calls,
            Seconds = SecondsNotANumber ? double.NaN : Time,
            Scaled = scaled,
            Charge = scaled / 2,
            Bonus = scaled / 4,
            Weak = 0,
            WardRolls = wardRolls,
            Warded = WardedAboveRolls ? wardRolls + 1 : wardRolls / 3,
            KnockdownRolls = knockdownRolls,
            Knockdowns = KnockdownsAboveRolls ? knockdownRolls + 1 : knockdownRolls / 3,
            Pierced = (long)(since * 0.1f),
            RallyAllies = (long)(since * 0.2f),
            RallySlowestMs = since * 0.01,
            RallySlowestAt = since * 0.5,
            Placed = NoPlaced ? 0 : NegativePlaced ? -4 : RolesArmy,
            Commanders = 1,
            Might = scaled / 3,
            Resist = scaled / 3,
            Dynamic = DynamicOverride ?? (long)(since * 1.5f),
            ReachThrusts = ReachThrustsOverride ?? (long)(since * 3f),
            ReachAsks = ReachAsksOverride ?? (long)(since * 2f),
            ReachKnockbacks = ReachKnockbacksOverride ?? (long)(since * 0.5f),
            NonTipBlows = (long)(since * 0.4f),
            SetBlows = (long)(since * 0.2f),
            Rears = (long)(since * 0.05f),
            AiScreens = AiScreensOverride ?? (long)(since * 0.3f),
            AiBraces = AiBracesOverride ?? (long)(since * 0.1f),
            BoardTicks = BoardTicksOverride ?? (long)(Time * 2f),
            NerveHeld = NerveHeldCount,
        };
        return new RolesReading(RolesLive, snapshot);
    }

    public int CountRoleSoldiers(bool enemies)
    {
        NoteRolesRead();
        var lost = Math.Min(1f, (enemies ? EnemiesLostPerSecond : AlliesLostPerSecond) * SinceCharge);
        return (int)Math.Round((enemies ? EnemyArmy ?? RolesArmy : RolesArmy) * (1f - lost));
    }

    public int CountEnemyTroop(string troopId)
    {
        NoteRolesRead();
        TroopCounted.Add(troopId);
        var lost = Math.Min(1f, ArchersLostPerSecond * SinceCharge);
        return troopId == "gundabad_archer" ? (int)Math.Round(EnemyArchers * (1f - lost)) : 0;
    }

    public float ReadPlayerRatio()
    {
        if (!InMissionTick)
            RatioReadsOutsideTheMissionTick++;
        RatioReadTimes.Add(Time);
        return PlayerRatioBySecond(SinceCharge);
    }

    private void NoteRolesRead()
    {
        if (!InMissionTick)
            RolesReadsOutsideTheMissionTick++;
    }
}
