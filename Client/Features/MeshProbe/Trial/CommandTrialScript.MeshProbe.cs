using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.MeshProbe;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The mesh_probe step of the command trial (#1676): <see cref="MeshProbeTrialRows"/> names it and <see cref="MeshProbeTrialRules"/> judges it. It holds no engine type: the host reads and writes the engine.</summary>
internal sealed partial class CommandTrialScript
{
    private static void MeshProbeSteps(Dictionary<string, Func<CommandTrialScript, IEnumerable<Verdict>>> into)
    {
        into[MeshProbeTrialRows.Probe] = s => s.MeshProbe();
    }

    /// <summary>The lookups and the entities are engine reads and scene writes, so they run in the mission tick. The picture is taken from the screen tick, and the entities stay until the engine has saved it.</summary>
    private IEnumerable<Verdict> MeshProbe()
    {
        if (!Seated)
            yield return NotSeated();

        var names = _host.MeshProbeList;
        if (names == null)
            yield return Verdict.Failed("reason=" + (_host.MeshProbeProblem ?? MeshProbeTrialRules.NoNames));

        yield return Verdict.InMissionTick;
        var ask = _host.MeshProbeLevels;
        var present = names!.Present.Select(name => _host.MeshProbeLook(name, ask.Active)).ToList();
        var absent = names.Absent.Select(name => _host.MeshProbeLook(name, false)).ToList();
        var found = present.Where(reading => reading.Found).ToList();
        var foundNames = found.Select(reading => reading.Name).ToList();
        var layout = ask.Levels > 0 ? MeshProbeLevelRules.Layout(found, ask.Levels, _host.MeshProbeFieldOfView) : null;
        var placed = layout == null ? _host.MeshProbePlace(foundNames) : _host.MeshProbePlaceLevels(foundNames, layout);

        var placedAt = _now;
        while (_now - placedAt < MeshProbeTrialRules.StreamSeconds)
            yield return Verdict.Waiting("stream");

        string? picture = null;
        if (placed > 0 && _host.MeshProbePicture(MeshProbeTrialRules.PictureFile))
            picture = MeshProbeTrialRules.PictureFile;
        var pictureAt = _now;
        while (_now - pictureAt < MeshProbeTrialRules.SettleSeconds)
            yield return Verdict.Waiting("settle");

        yield return Verdict.InMissionTick;
        _host.MeshProbeRemove();

        var failure = MeshProbeTrialRules.FirstFailure(present, absent, placed, picture != null, ask, names.AllowDefault);
        var facts = MeshProbeTrialRules.Line(failure, present, absent, placed, picture, ask);
        yield return failure == null ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }
}
