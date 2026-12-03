using System;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;
using TAOM.Adapters;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The duel step's window onto the engine (#1670): the battle the run is on, the mission's pace, its tally logic, the men of each side, the hold and the charge of both sides, and the hero moved out of the fight.
/// Every write passes <c>NoteWrite</c>; the counts leave the hero out.
/// </summary>
internal sealed partial class CommandTrialHost
{
    private DuelTallyLogic? _duelLogic;

    public DuelArmies? DuelArmies => CommandTrialRun.Duel?.Armies;

    public string DuelCulture(string troopId) => CharacterCulture.IdOf(MBObjectManager.Instance?.GetObject<BasicCharacterObject>(troopId)) ?? "none";

    public DuelPace DuelSetPace()
    {
        NoteWrite("CommandTrialHost.DuelSetPace");
        var step = CommandTrialRun.Options?.FixedStepSeconds ?? 0f;
        var draw = CommandTrialRun.Options?.Draw ?? true;
        if (step > 0f)
            FordsMissionSpeed.HoldStep(_mission, step);

        var view = _screen.SceneView;
        var switchedOff = !draw && view != null;
        if (switchedOff)
            view!.SetEnable(false);
        return new DuelPace(step, !switchedOff);
    }

    public void DuelArm(bool aOnPlayerSide)
    {
        NoteWrite("CommandTrialHost.DuelArm");
        if (_duelLogic != null)
            return;
        _duelLogic = new DuelTallyLogic(aOnPlayerSide);
        _mission.AddMissionBehavior(_duelLogic);
    }

    public DuelTallyReading ReadDuelTally() => _duelLogic?.Tally.Read() ?? default;

    public void DuelRestartTally()
    {
        NoteWrite("CommandTrialHost.DuelRestartTally");
        _duelLogic?.Tally.Reset();
    }

    public DuelSideReading ReadDuelSide(bool enemies, string troopId)
    {
        var team = _mission.PlayerTeam;
        if (team == null)
            return default;

        int men = 0, fleeing = 0, mounted = 0;
        float health = 0f, limit = 0f, x = 0f, y = 0f;
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent) || !agent.IsHuman || agent.IsMount || agent.IsMainAgent || agent.Team == null)
                continue;
            if (agent.Team.IsEnemyOf(team) != enemies || agent.Character?.StringId != troopId)
                continue;
            men++;
            if (agent.IsRunningAway)
                fleeing++;
            if (agent.HasMount)
                mounted++;
            health += agent.Health;
            limit += agent.HealthLimit;
            var at = agent.Position.AsVec2;
            x += at.x;
            y += at.y;
        }

        return men == 0 ? new DuelSideReading(0, 0, 0, 0f, 0f) : new DuelSideReading(men, fleeing, mounted, health, limit, x / men, y / men);
    }

    public void DuelHoldBoth()
    {
        NoteWrite("CommandTrialHost.DuelHoldBoth");
        OrderBoth(MovementOrder.MovementOrderStop);
    }

    public void DuelChargeBoth()
    {
        NoteWrite("CommandTrialHost.DuelChargeBoth");
        OrderBoth(MovementOrder.MovementOrderCharge);
    }

    /// <summary>Takes every formation with men, of the player's team and of each team against it, off AI control and gives it the order.</summary>
    private void OrderBoth(MovementOrder order)
    {
        var player = _mission.PlayerTeam;
        if (player == null)
            return;

        foreach (var team in _mission.Teams)
        {
            if (team != player && !team.IsEnemyOf(player))
                continue;
            foreach (var formation in team.FormationsIncludingEmpty)
            {
                if (formation.CountOfUnits <= 0)
                    continue;
                formation.SetControlledByAI(false);
                formation.SetMovementOrder(order);
            }
        }
    }

    public float DuelMoveHeroAside()
    {
        NoteWrite("CommandTrialHost.DuelMoveHeroAside");
        var hero = _mission.MainAgent;
        var team = _mission.PlayerTeam;
        if (hero == null || !IsLive(hero) || team == null)
            return float.NaN;
        if (!TryCentre(team, false, out var own) || !TryCentre(team, true, out var foe))
            return 0f;

        var from = hero.Position.AsVec2;
        foreach (var (x, y) in DuelTrialRules.AsidePoints(own.x, own.y, foe.x, foe.y))
        {
            var z = GroundHeight(x, y);
            if (!(z > -100000f && z < 100000f))
                continue;
            var at = new Vec3(x, y, z);
            if (!_mission.IsPositionInsideBoundaries(at.AsVec2) || _mission.Scene.GetNavigationMeshForPosition(in at) == UIntPtr.Zero)
                continue;
            hero.TeleportToPosition(at);
            return from.Distance(at.AsVec2);
        }

        return 0f;
    }

    /// <summary>The mean place of the live men, the hero left out, on the player's side or on the other side; false when the side has nobody.</summary>
    private bool TryCentre(Team team, bool enemies, out Vec2 centre)
    {
        centre = Vec2.Zero;
        var count = 0;
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent) || !agent.IsHuman || agent.IsMount || agent.IsMainAgent || agent.Team == null || agent.Team.IsEnemyOf(team) != enemies)
                continue;
            centre += agent.Position.AsVec2;
            count++;
        }

        if (count == 0)
            return false;
        centre = new Vec2(centre.x / count, centre.y / count);
        return true;
    }
}
