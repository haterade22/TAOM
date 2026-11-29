using TaleWorlds.MountAndBlade;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The brace probe's window onto the engine (#1652 slice 10): a held line, the probes and their counts. The soldiers and their claims are <see cref="BraceProbeSoldiers"/>', held by the mission behavior <see cref="BraceProbeLogic"/>.</summary>
internal sealed partial class CommandTrialHost
{
    private BraceProbeLogic? _braceLogic;

    public void BraceHoldLine()
    {
        NoteWrite("CommandTrialHost.BraceHoldLine");
        var team = _mission.PlayerTeam;
        if (team == null)
            return;

        foreach (var formation in team.FormationsIncludingEmpty)
        {
            if (formation.CountOfUnits <= 0)
                continue;
            formation.SetMovementOrder(MovementOrder.MovementOrderStop);
            formation.SetArrangementOrder(ArrangementOrder.ArrangementOrderLine);
            formation.SetFacingOrder(FacingOrder.FacingOrderLookAtEnemy);
        }

        if (_braceLogic == null)
        {
            _braceLogic = new BraceProbeLogic(_logger);
            _mission.AddMissionBehavior(_braceLogic);
        }
    }

    public int BraceChooseProbes(int limit) => _braceLogic?.Soldiers.Choose(_mission, _mission.PlayerTeam, limit) ?? 0;

    public float BraceNearestRider() => _braceLogic?.Soldiers.NearestRider(_mission, _mission.PlayerTeam) ?? float.NaN;

    public BracePre BraceReadBeforeArm() => _braceLogic?.Soldiers.ReadBeforeArm() ?? default;

    public int BraceArm()
    {
        NoteWrite("CommandTrialHost.BraceArm");
        return _braceLogic?.Soldiers.Arm() ?? 0;
    }

    public BraceLook BraceRead() => _braceLogic?.Soldiers.Read() ?? default;

    public void BraceDisarm()
    {
        NoteWrite("CommandTrialHost.BraceDisarm");
        _braceLogic?.Soldiers.Disarm();
    }

    public void BraceReleaseLater()
    {
        _braceLogic?.RequestRelease();
    }
}
