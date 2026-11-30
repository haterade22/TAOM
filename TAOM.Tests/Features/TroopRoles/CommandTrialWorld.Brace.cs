using System;
using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The brace probe's battle of the stand-in (#1652 slice 10): forty spearmen on foot hold a line, forty riders close on it, and the probe soldiers' counts grow once they are armed.
// One switch for each count, and one for each reason the probe cannot run.
internal sealed partial class CommandTrialWorld
{
    internal int BraceProbesAvailable = 12;
    internal bool BraceClaimRefused;
    internal bool BraceNoCanBrace;
    internal bool BraceNoToggle;
    internal bool BraceNoUsage;
    internal bool BraceNoPassive;
    internal bool BraceNoAction;
    internal bool BraceNoMountHits;
    internal bool BraceUsageDropsAtThreeSeconds;
    internal bool BraceReadThrows;

    /// <summary>What the pikemen show before the component is on them: the AI's own stance, read once at the arming moment.</summary>
    internal int BracePreUsage;
    internal int BracePrePassive;
    internal int BracePreAction;
    internal int BracePreReads;
    internal int BracePreReadsAfterArming;
    internal float? BracePreReadAt;

    /// <summary>The distance of the nearest enemy rider by real seconds since the hold order: closing at ten metres a second from a hundred and ten, and standing at eight.</summary>
    internal Func<float, float> BraceNearestBySecond = since => Math.Max(8f, 110f - 10f * since);

    internal int BraceHoldOrders;
    internal int BraceChooses;
    internal int BraceLimitAsked;
    internal int BraceArms;
    internal int BraceDisarms;
    internal int BraceReleaseRequests;
    internal int BraceClaimsHeld;
    internal int BraceReadsOutsideTheMissionTick;
    internal float? BraceHoldAt;
    internal float? BraceChosenAt;
    internal float? BraceArmedAt;
    internal float? BraceDisarmedAt;
    internal float BraceArmedAtDistance = float.NaN;
    internal readonly List<float> BraceReadTimes = new();
    internal readonly List<float> BraceNearestTimes = new();

    private int _braceProbes;

    public void BraceHoldLine()
    {
        Note("brace-hold-line");
        BraceHoldOrders++;
        BraceHoldAt ??= Time;
    }

    public int BraceChooseProbes(int limit)
    {
        NoteBraceRead();
        BraceChooses++;
        BraceLimitAsked = limit;
        BraceChosenAt ??= Time;
        _braceProbes = Math.Max(0, Math.Min(limit, BraceProbesAvailable));
        return _braceProbes;
    }

    public float BraceNearestRider()
    {
        NoteBraceRead();
        BraceNearestTimes.Add(Time);
        return BraceNearestBySecond(Time - (BraceHoldAt ?? Time));
    }

    public int BraceArm()
    {
        Note("brace-arm");
        BraceArms++;
        if (BraceClaimRefused || _braceProbes <= 0)
            return 0;

        BraceArmedAt = Time;
        BraceArmedAtDistance = BraceNearestBySecond(Time - (BraceHoldAt ?? Time));
        BraceClaimsHeld = _braceProbes;
        return _braceProbes;
    }

    public BracePre BraceReadBeforeArm()
    {
        NoteBraceRead();
        BracePreReads++;
        BracePreReadAt ??= Time;
        if (BraceArms > 0)
            BracePreReadsAfterArming++;
        return new BracePre(BracePreUsage, BracePrePassive, BracePreAction);
    }

    public BraceLook BraceRead()
    {
        NoteBraceRead();
        if (BraceReadThrows)
            throw new InvalidOperationException("the engine read failed");

        BraceReadTimes.Add(Time);
        var since = BraceArmedAt.HasValue ? Time - BraceArmedAt.Value : 0f;
        var n = _braceProbes;
        var canBrace = BraceNoCanBrace ? 0 : n;
        var toggled = BraceNoToggle || since < 0.3f ? 0 : n;
        var usage = BraceNoUsage || since < 0.8f || (BraceUsageDropsAtThreeSeconds && since >= 3f) ? 0 : n / 2;
        var passive = BraceNoPassive || since < 1.5f ? 0 : n / 4;
        var action = BraceNoAction || since < 1.5f ? 0 : n / 6;
        var mountHits = BraceNoMountHits ? 0 : (int)(since * 2f);
        var names = usage > 0 ? "polearm_bracing,polearm_block_long_shield_swing_thrust" : "polearm_block_long_shield_swing_thrust";
        return new BraceLook(new BraceCounts(n, canBrace, toggled, usage, passive, action, mountHits), action + 1, toggled > 0 ? n : 0, mountHits * 2, names);
    }

    public void BraceDisarm()
    {
        Note("brace-disarm");
        BraceDisarms++;
        BraceClaimsHeld = 0;
        BraceDisarmedAt ??= Time;
    }

    public void BraceReleaseLater()
    {
        BraceReleaseRequests++;
        BraceClaimsHeld = 0;
    }

    private void NoteBraceRead()
    {
        if (!InMissionTick)
            BraceReadsOutsideTheMissionTick++;
    }
}
