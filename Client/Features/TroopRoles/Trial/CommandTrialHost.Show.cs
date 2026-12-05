using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Adapters;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The roles_show step's window onto the engine: player effects through the effect bar's own hook, the hero's health, the Seat's own hand-over of the hero to the AI, the turn of the engine's camera and the crosshair focus.</summary>
internal sealed partial class CommandTrialHost
{
    private readonly List<Agent> _showAgents = new();
    private readonly List<ShowCandidate> _showCandidates = new();
    private Agent? _showLookTarget;
    private float _showLookPickedAt = float.NaN;
    private ISeatHeroAdapter? _showHero;
    private readonly HeldEffect[] _showFocusedEffects = new HeldEffect[HeldEffect.Kinds];

    private ISeatHeroAdapter Hero => _showHero ??= IoC.Resolve<ISeatHeroAdapter>();

    public int ReadPlayerEffects(HeldEffect[] into) => TroopRoleHooks.EffectsOnPlayer(into);

    public (float Health, float Limit) ShowHeroHealth()
    {
        var hero = _mission.MainAgent;
        return hero != null && IsLive(hero) ? (hero.Health, hero.HealthLimit) : (float.NaN, float.NaN);
    }

    public void ShowHealHero(float health)
    {
        var hero = _mission.MainAgent;
        if (hero == null || !IsLive(hero))
            return;
        NoteWrite("CommandTrialHost.ShowHealHero");
        hero.Health = health;
    }

    public void ShowEnsureHeroFootFormation()
    {
        var hero = _mission.MainAgent;
        var team = _mission.PlayerTeam;
        if (hero == null || !IsLive(hero) || team == null || !ShowTrialRules.NeedsFootFormation((int?)hero.Formation?.FormationIndex, (int)FormationClass.NumberOfRegularFormations))
            return;

        var formations = team.FormationsIncludingEmpty.ToList();
        var lone = ShowTrialRules.LoneFormation(formations.Select(f => ((int)f.FormationIndex, f.CountOfUnits)).ToList(), (int)FormationClass.NumberOfRegularFormations);
        if (lone >= 0)
        {
            NoteWrite("CommandTrialHost.ShowEnsureHeroFootFormation");
            var alone = formations[lone];
            hero.Formation = alone;
            alone.SetControlledByAI(false);
            alone.SetMovementOrder(MovementOrder.MovementOrderCharge);
            return;
        }

        var best = ShowTrialRules.LargestFootFormation(
            formations.Select(f => ((int)f.FormationIndex, f.CountOfUnits > 0 ? f.GetCountOfUnitsBelongingToPhysicalClass(FormationClass.Infantry, false) : 0)).ToList(),
            (int)FormationClass.NumberOfRegularFormations);
        if (best < 0)
            return;
        NoteWrite("CommandTrialHost.ShowEnsureHeroFootFormation");
        hero.Formation = formations[best];
    }

    public string? ShowBeginHeroFight()
    {
        NoteWrite("CommandTrialHost.ShowBeginHeroFight");
        var refusal = Hero.BeginFighting();
        if (refusal != SeatFightRefusal.None)
            return SeatFightRule.Reason(refusal);
        SeatPresence.SetHeroFightsOn(true);
        return null;
    }

    public void ShowEndHeroFight()
    {
        NoteWrite("CommandTrialHost.ShowEndHeroFight");
        try
        {
            Hero.EndFighting();
        }
        finally
        {
            SeatPresence.SetHeroFightsOn(false);
        }
    }

    public void ShowLook(float now, float dt, bool enemiesOnly)
    {
        var hero = _mission.MainAgent;
        var team = _mission.PlayerTeam;
        var camera = _screen.CombatCamera;
        if (hero == null || !IsLive(hero) || team == null || camera == null)
            return;

        _showAgents.Clear();
        _showCandidates.Clear();
        var currentIndex = -1;
        var heroPos = hero.Position;
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent) || !agent.IsHuman || agent.IsMount || agent == hero || agent.Team == null)
                continue;
            var isEnemy = agent.Team.IsEnemyOf(team);
            if (!isEnemy && (enemiesOnly || agent.Team != team))
                continue;
            if (ReferenceEquals(agent, _showLookTarget))
                currentIndex = _showAgents.Count;
            _showAgents.Add(agent);
            _showCandidates.Add(new ShowCandidate(isEnemy, heroPos.Distance(agent.Position)));
        }

        var picked = ShowTrialRules.ChooseLookTarget(_showCandidates, currentIndex, now - _showLookPickedAt);
        if (picked < 0)
        {
            ShowResetLookTarget();
            return;
        }

        var target = _showAgents[picked];
        if (!ReferenceEquals(target, _showLookTarget))
        {
            _showLookTarget = target;
            _showLookPickedAt = now;
        }

        var from = camera.Position;
        var to = target.GetChestGlobalPosition();
        var wanted = SeatCameraMath.PoseFromLook(from.x, from.y, from.z, to.x - from.x, to.y - from.y, to.z - from.z);
        var (yaw, pitch) = ShowTrialRules.TurnToward(_screen.CameraBearing, -_screen.CameraElevation, wanted.Yaw, wanted.Pitch, dt);
        _adapter.WriteLook(yaw, pitch);
    }

    public void ShowResetLookTarget()
    {
        _showLookTarget = null;
        _showLookPickedAt = float.NaN;
    }

    public float ShowFocusedManDistance()
    {
        var hero = _mission.MainAgent;
        var focused = FocusedMan(hero);
        return focused == null ? float.NaN : hero!.Position.Distance(focused.Position);
    }

    public (bool Lasting, bool Drain) ShowFocusedManHolds()
    {
        var focused = FocusedMan(_mission.MainAgent);
        if (focused == null)
            return (false, false);
        return (TroopRoleHooks.EffectsOn(focused, _showFocusedEffects) > 0, TroopRoleHooks.FearOn(focused, out _, out _));
    }

    private Agent? FocusedMan(Agent? hero)
    {
        if (hero == null || !IsLive(hero))
            return null;
        var controller = _mission.GetMissionBehavior<MissionMainAgentController>();
        var focused = controller?.InteractionComponent?.CurrentFocusedObject as Agent;
        return focused == null || focused == hero || !IsLive(focused) || !focused.IsHuman || focused.IsMount ? null : focused;
    }
}
