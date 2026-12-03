using System;
using System.Collections.Generic;
using TAOM.Features.Chariot;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The chariot gait step of the command trial: <see cref="ChariotTrialRows"/> names it and <see cref="ChariotTrialRules"/> judges it.</summary>
internal sealed partial class CommandTrialScript
{
    private static void ChariotSteps(Dictionary<string, Func<CommandTrialScript, IEnumerable<Verdict>>> into)
    {
        into[ChariotTrialRows.Gaits] = s => s.ChariotGaits();
    }

    /// <summary>What the step has seen so far. The speeds are the highest of each phase, so a team that ran and then fell still counts.</summary>
    private sealed class ChariotRun
    {
        internal int Riders;
        internal int Mounted;
        internal int MountedEnd;
        internal float Stand;
        internal float Top;
        internal float Stop;
        internal int Pictures;

        /// <summary>The identity of the latest mount a reading showed, so a mount that fell late still names its rig.</summary>
        internal ChariotMountIdentity Mount = ChariotMountIdentity.None;
        internal float PressedAt;
        internal bool KeepAgain;

        /// <summary>A keep begins at the orbit's own distance and pitch, so each keep after the first needs the close view again.</summary>
        internal bool NeedsZoom;

        /// <summary>The camera's pitch in radians and its distance in metres to the kept rider, read when the latest picture was taken; NaN when unread, and no distance when no keep holds.</summary>
        internal float ViewPitch = float.NaN;
        internal float ViewDistance = float.NaN;
    }

    private IEnumerable<Verdict> ChariotGaits()
    {
        if (!Seated)
            yield return NotSeated();

        var run = new ChariotRun();
        var startedAt = _now;
        while (true)
        {
            yield return Verdict.InMissionTick;
            var first = _host.ReadChariots();
            if (first.Alive > 0 && _host.ChooseChariotRider())
            {
                run.Riders = first.Alive;
                run.Mounted = first.Mounted;
                run.MountedEnd = first.Mounted;
                run.Mount = first.Mount;
                break;
            }

            if (_now - startedAt > ChariotTrialRules.ChariotWaitSeconds)
                yield return Verdict.Failed(ChariotTrialRules.NoChariotFacts(first.Alive, first.Mounted, first.Mount));
        }

        _host.HoldAll();
        yield return Verdict.Waiting("keep");
        _host.SetInput(NoInput);
        _host.PressKeep();
        run.PressedAt = _now;
        while (_host.Keeping == SeatKeepKind.None && _now - run.PressedAt < SeatTrialRules.ShortWaitSeconds)
            yield return Verdict.Waiting("keep-taken");
        if (_host.Keeping == SeatKeepKind.None)
            yield return Verdict.Failed("reason=not-kept said=" + _host.Said);

        var kind = _host.Keeping;
        var same = _host.KeepsChosen;
        foreach (var closing in ChariotCloseView())
            yield return closing;

        foreach (var waiting in ChariotPhase(run, "stand", ChariotTrialRules.StandSeconds, new[] { ChariotTrialRules.StandSeconds },
                     (reading, since) =>
                     {
                         if (since >= ChariotTrialRules.StandSeconds - ChariotTrialRules.StandWindowSeconds)
                             run.Stand = Math.Max(run.Stand, reading.TopSpeed);
                     }))
            yield return waiting;

        yield return Verdict.InMissionTick;
        _host.ChargeAll();
        foreach (var waiting in ChariotPhase(run, "charge", ChariotTrialRules.ChargeSeconds, ChariotTrialRules.ChargePictureSeconds,
                     (reading, _) => run.Top = Math.Max(run.Top, reading.TopSpeed)))
            yield return waiting;

        yield return Verdict.InMissionTick;
        _host.HoldAll();
        foreach (var waiting in ChariotPhase(run, "stop", ChariotTrialRules.StopSeconds, new[] { ChariotTrialRules.StopSeconds },
                     (reading, since) =>
                     {
                         if (since >= ChariotTrialRules.StopSeconds - ChariotTrialRules.StopWindowSeconds)
                             run.Stop = Math.Max(run.Stop, reading.TopSpeed);
                     }))
            yield return waiting;

        yield return Verdict.Waiting("let-go");
        if (_host.Keeping != SeatKeepKind.None)
        {
            _host.PressKeep();
            var letGoAt = _now;
            while (_host.Keeping != SeatKeepKind.None && _now - letGoAt < SeatTrialRules.ShortWaitSeconds)
                yield return Verdict.Waiting("let-go");
        }

        var letGo = _host.Keeping == SeatKeepKind.None;
        var facts = ChariotTrialRules.Facts(run.Riders, run.Mounted, run.MountedEnd, run.Stand, run.Top, run.Stop, run.Pictures, run.Mount, run.ViewPitch, run.ViewDistance)
            + " kind=" + kind + " chosen=" + Bit(same) + " letgo=" + Bit(letGo) + Standing();
        var pass = ChariotTrialRules.Passes(run.Riders, run.Mounted, run.Stand, run.Top, run.Pictures)
            && kind == SeatKeepKind.Soldier && same && letGo && Seated && !_host.Faulted;
        yield return pass ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }

    /// <summary>
    /// Gives the orbit the one input of <see cref="ChariotTrialRules.LowView"/>: the notches that set its distance to <see cref="ChariotTrialRules.CloseMetres"/> from its start
    /// distance, and a look pitch it clamps to its lowest, so the stills look level at the team from near. The orbit keeps its yaw: the view is no side view.
    /// The caller sends it only while a keep holds: with no keep the free camera takes the input, flies by its notches and clamps the pitch to look up. It waits one screen tick, which
    /// the camera frame reads the input in; whether it did is in the view facts at the last picture. No distance read steers it: the camera's distance to the rider lags the orbit's own.
    /// </summary>
    private IEnumerable<Verdict> ChariotCloseView()
    {
        _host.SetInputOnce(ChariotTrialRules.LowView);
        yield return Verdict.Waiting("close-view");
    }

    /// <summary>
    /// One phase of the watch: each mission tick reads the chariots, and each screen tick takes the pictures due. The keep goes to another rider when the
    /// kept one fell, and the close view is given again. <paramref name="read"/> gets the reading and the seconds since the phase began.
    /// The phase's first segment runs in the mission tick that its order was given in, so no picture is due in it.
    /// The clock is read after the close view, which waits a screen tick, so the pictures and the phase's end go by the time it is then.
    /// </summary>
    private IEnumerable<Verdict> ChariotPhase(ChariotRun run, string name, float seconds, IReadOnlyList<float> pictureAt, Action<ChariotReading, float> read)
    {
        var begunAt = _now;
        var taken = 0;
        while (true)
        {
            if (run.KeepAgain && _host.Keeping == SeatKeepKind.None && _now - run.PressedAt >= SeatTrialRules.ShortWaitSeconds)
            {
                _host.PressKeep();
                run.PressedAt = _now;
                run.NeedsZoom = true;
            }

            run.KeepAgain = false;
            if (run.NeedsZoom && _host.Keeping != SeatKeepKind.None)
            {
                run.NeedsZoom = false;
                foreach (var closing in ChariotCloseView())
                    yield return closing;
            }

            var since = _now - begunAt;
            if (taken < pictureAt.Count && since >= pictureAt[taken])
            {
                taken++;
                run.Pictures++;
                _host.Screenshot(SeatTrialRules.PictureName(ChariotTrialRows.Gaits, run.Pictures));
                run.ViewPitch = _host.ViewPitch();
                run.ViewDistance = _host.DistanceToKept();
            }

            if (!(since < seconds))
                yield break;

            yield return Verdict.InMissionTick;
            var reading = _host.ReadChariots();
            run.MountedEnd = reading.Mounted;
            if (reading.Mount.IsKnown)
                run.Mount = reading.Mount;
            read(reading, _now - begunAt);
            run.KeepAgain = _host.Keeping == SeatKeepKind.None && _host.ChooseChariotRider();
            yield return Verdict.Waiting(name);
        }
    }
}
