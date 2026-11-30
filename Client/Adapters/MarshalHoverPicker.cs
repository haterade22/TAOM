using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TAOM.Features.FordsOfWar.Domain;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.SeatOfSeeing.Hooks;

namespace TAOM.Client.Adapters;

/// <summary>
/// The enemy company under the cursor, for the hover outline (docs/features/hover-enemy-outline.md). It picks as the Seat's right click does
/// (<c>SeatCommandAdapter.Nearest</c>): the enemy soldier whose chest is nearest the pointer within <see cref="SeatPick.ReachOfScreenHeight"/>
/// of the screen height, and not hidden behind terrain or an object. It runs only from the outline pass, four times a second at most, and
/// reads nothing while the screen shows no cursor.
/// </summary>
internal sealed class MarshalHoverPicker
{
    private readonly MissionScreen _screen;
    private readonly Mission _mission;
    private readonly List<Agent> _agents = new();
    private readonly List<FordsControlCandidate> _units = new();

    internal MarshalHoverPicker(MissionScreen screen, Mission mission)
    {
        _screen = screen;
        _mission = mission;
    }

    internal Formation? Pick()
    {
        var team = _mission.PlayerTeam;
        var camera = _screen.CombatCamera;
        if (team == null || camera == null || !_screen.MouseVisible)
            return null;

        var pixel = Input.MousePositionPixel;
        _agents.Clear();
        _units.Clear();
        foreach (var enemyTeam in _mission.Teams)
        {
            if (enemyTeam == null || !enemyTeam.IsEnemyOf(team))
                continue;
            foreach (var agent in enemyTeam.ActiveAgents)
            {
                if (!agent.IsHuman || !agent.IsActive() || agent.Formation == null || agent.Formation.CountOfUnits <= 0)
                    continue;

                float x = 0f, y = 0f, w = 0f;
                MBWindowManager.WorldToScreen(camera, agent.GetChestGlobalPosition(), ref x, ref y, ref w);
                if (!(w > 0f))
                    continue;

                _agents.Add(agent);
                _units.Add(new FordsControlCandidate(x, y, false));
            }
        }

        var winner = SeatPick.Winner(_units, pixel.x, pixel.y, Screen.RealScreenResolutionHeight);
        if (winner < 0)
            return null;

        var chest = _agents[winner].GetChestGlobalPosition();
        var origin = camera.Position;
        var distance = (chest - origin).Length;
        var blocked = _mission.Scene.RayCastForClosestEntityOrTerrain(origin, chest, out var terrainDistance, out _, out _, SeatOrderRay.RayThickness, SeatOrderRay.RayFlags);
        return SeatKeepRule.AgentCounts(blocked, terrainDistance, SeatPick.TestedDistance(distance)) ? _agents[winner].Formation : null;
    }
}
