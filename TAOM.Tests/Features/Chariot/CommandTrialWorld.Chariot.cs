using System;
using System.Collections.Generic;
using TAOM.Features.Chariot;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

// The chariot riders of the stand-in: six riders whose chariot mounts stand while the army is held, run after the Charge order and slow down
// after the next Stop. The hold orders, the Charge order and the keep are the spider and crew partials' (HoldAll, ChargeAll, ChooseSoldier).
internal sealed partial class CommandTrialWorld
{
    internal int ChariotRiders = 6;
    internal bool NoChariots;
    internal float ChariotsAppearAt;
    internal float ChariotStandSpeed;

    /// <summary>The speed of chariots that still walk into their ranks, for <see cref="ChariotSettlesAfter"/> seconds after the first Stop order.</summary>
    internal float ChariotSettleSpeed;
    internal float ChariotSettlesAfter;
    internal float ChariotChargeSpeed = 11f;
    internal float ChariotStopSpeed = 0.2f;

    /// <summary>Seconds after the Stop that follows the charge before the team slows down; it runs at the charge speed until then.</summary>
    internal float ChariotSlowsAfter = 1f;
    internal float? ChariotMountsDieAfterSeconds;
    internal float? KeptChariotRiderFallsAfterSeconds;
    internal bool NoOtherChariotRider;
    internal bool ChariotSpeedIsNoNumber;

    /// <summary>How many of the riders sit on a mount that is not a chariot (a swapped horse item on another skeleton).</summary>
    internal int RidersOnOtherMounts;

    /// <summary>What the host would read from the shown mount.</summary>
    internal ChariotMountIdentity ChariotIdentity = new("horse_skeleton_chariot", "chariot", "horse_skeleton_chariot", 60, 1f);

    internal int ChariotReadsOutsideTheMissionTick;
    internal int ChariotChoices;
    internal int ChariotKeepsTaken;

    /// <summary>The pitch the Seat's camera has when a keep begins (it looks down from above, so well over the orbit's floor).</summary>
    internal const float ChariotStartPitch = 0.6f;

    /// <summary>The pitch of the free camera, which the view facts read when no keep holds.</summary>
    internal const float ChariotFreePitch = 0.5f;

    /// <summary>
    /// Where the kept rider stands against the camera when a keep begins: not under the camera's look line, as the first chariot rider of the team is not.
    /// The orbit's point starts on the look line and eases toward him, so the camera's distance to him is longer than the orbit's own distance for a while.
    /// </summary>
    internal float RiderBesideTheLookLine = 6f;
    internal float RiderBeyondThePoint = -2f;

    /// <summary>The orbit of the kept rider: the Seat's own <see cref="SeatOrbit"/>, so the easing of the point and the clamps are the real ones.</summary>
    internal SeatOrbitState Orbit;

    /// <summary>The orbit's own distance and pitch, the last while a keep held.</summary>
    internal float OrbitDistance = float.NaN;
    internal float KeptPitch = ChariotStartPitch;

    /// <summary>The input does not reach the orbit: a fault of the Seat (a frame it drops) the step cannot see, so only the view facts show it.</summary>
    internal bool ViewInputIsLost;

    /// <summary>The time of each camera frame that carried a negative look pitch, and how many of them came with no keep held.</summary>
    internal readonly List<float> LowViewTimes = new();
    internal int LowViewWithNoKeep;

    /// <summary>The keeps after the first last this long, seconds from the frame they were seen; a keep the rider's fall ended is not one of them.</summary>
    internal float? LaterKeepsLastSeconds;

    /// <summary>The time the latest keep was seen, NaN before the first.</summary>
    internal float KeepSeenAt = float.NaN;

    private bool _chariotOrbitOn;
    private float _chariotFrameAt = float.NaN;

    public float ViewPitch() => _chariotOrbitOn && Keeping != SeatKeepKind.None ? Orbit.Pitch : ChariotFreePitch;

    private bool _chariotRiderFell;
    private SeatKeepKind _chariotWasKept;

    private bool ChariotMountsLive => !(ChariotMountsDieAfterSeconds.HasValue && !float.IsNaN(_crewChargedAt) && Time - _crewChargedAt >= ChariotMountsDieAfterSeconds.Value);

    private int RidersOnChariots => ChariotMountsLive ? ChariotRiders - RidersOnOtherMounts : 0;

    // The Stop orders are counted by the spider partial's HoldAll: the first holds the army, the second follows the charge.
    private float ChariotSpeed
    {
        get
        {
            if (float.IsNaN(_crewChargedAt))
                return !float.IsNaN(_spiderFirstHeldAt) && Time - _spiderFirstHeldAt < ChariotSettlesAfter ? ChariotSettleSpeed : ChariotStandSpeed;
            if (float.IsNaN(_spiderStoppedAt))
                return Time - _crewChargedAt >= 1f ? ChariotChargeSpeed : ChariotChargeSpeed / 2f;
            return Time - _spiderStoppedAt >= ChariotSlowsAfter ? ChariotStopSpeed : ChariotChargeSpeed;
        }
    }

    public ChariotReading ReadChariots()
    {
        NoteChariotRead();
        if (NoChariots || Time < ChariotsAppearAt)
            return new ChariotReading(0, 0, 0f, ChariotMountIdentity.None);

        var speed = ChariotSpeedIsNoNumber ? float.NaN : RidersOnChariots > 0 ? ChariotSpeed : 0f;
        return new ChariotReading(ChariotRiders, RidersOnChariots, speed, ChariotMountsLive ? ChariotIdentity : ChariotMountIdentity.None);
    }

    public bool ChooseChariotRider()
    {
        NoteChariotRead();
        ChariotChoices++;
        if (NoChariots || Time < ChariotsAppearAt || RidersOnChariots == 0 || (_chariotRiderFell && NoOtherChariotRider))
            return false;

        ResetTheKeepTarget();
        _chariotOrbitOn = true;
        return true;
    }

    private void NoteChariotRead()
    {
        if (!InMissionTick)
            ChariotReadsOutsideTheMissionTick++;
    }

    // Once per mission tick, with the crew frame: the keeps are counted, the camera's frame is the Seat's own orbit, and the kept rider can fall once.
    private void ChariotFrame()
    {
        var dt = float.IsNaN(_chariotFrameAt) ? 0f : Time - _chariotFrameAt;
        _chariotFrameAt = Time;
        var kept = Keeping != SeatKeepKind.None;
        if (kept && _chariotWasKept == SeatKeepKind.None)
        {
            ChariotKeepsTaken++;
            KeepSeenAt = Time;
            if (_chariotOrbitOn)
                Orbit = SeatOrbit.Begin(new SeatPose(View.X, View.Y, View.Z, 0f, ChariotStartPitch));
        }

        if (kept && ChariotKeepsTaken >= 2 && LaterKeepsLastSeconds.HasValue && Time - KeepSeenAt >= LaterKeepsLastSeconds.Value)
        {
            Keeping = SeatKeepKind.None;
            kept = false;
        }

        var look = _once ?? Input;
        if (look is { LookPitch: < 0f })
        {
            LowViewTimes.Add(Time);
            if (!kept)
                LowViewWithNoKeep++;
        }

        if (_chariotOrbitOn)
            ChariotOrbitStep(kept, look, dt);

        _chariotWasKept = Keeping;
        if (!_chariotRiderFell && KeptChariotRiderFallsAfterSeconds.HasValue && Keeping == SeatKeepKind.Soldier
            && !float.IsNaN(_crewChargedAt) && Time - _crewChargedAt >= KeptChariotRiderFallsAfterSeconds.Value)
        {
            _chariotRiderFell = true;
            _soldierDead = true;
        }
    }

    // The camera's distance to the rider is read from the orbit's pose, as the host reads it from the camera; with no keep the host reads no distance.
    private void ChariotOrbitStep(bool kept, SeatInput? look, float dt)
    {
        if (!kept)
        {
            KeptDistance = float.NaN;
            return;
        }

        var x = View.X + RiderBesideTheLookLine;
        var y = View.Y + 16f + RiderBeyondThePoint;
        var z = GroundZ + 2f;
        Orbit = SeatOrbit.Step(Orbit, ViewInputIsLost ? default : look ?? default, x, y, z, dt);
        var camera = SeatOrbit.Pose(Orbit);
        KeptDistance = (float)Math.Sqrt((camera.X - x) * (camera.X - x) + (camera.Y - y) * (camera.Y - y) + (camera.Z - z) * (camera.Z - z));
        OrbitDistance = Orbit.Distance;
        KeptPitch = Orbit.Pitch;
    }
}
