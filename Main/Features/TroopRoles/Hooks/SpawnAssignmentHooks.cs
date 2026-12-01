using System;
using System.Collections.Generic;
using TAOM.Features.CultureDoctrine.Domain;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// What the two spawn models (TaomBattleSpawnModel, TaomCustomBattleSpawnModel) and the Order of Battle patches ask of the
/// player's formations by role (#1649), one call per seam so each model body stays a one-line delegate (gamemodels.md rule 4).
/// <see cref="Assign"/> runs the engine's own model first, under <see cref="RoutingScope.None"/>: the engine's reinforcement
/// helper counts its troops in an array of four (<c>MissionReinforcementsHelper.cs:54,76</c>, <c>AddProspectiveTroop</c>), and a
/// doctrine's routed class 4 to 7 reaching it, through <c>Mission.GetAgentTroopClass</c> (:204, :230), throws. Then it
/// overwrites the formation index of the troops that need it (<see cref="SpawnAssignmentRules"/>). A throw in the
/// second step leaves the engine's own answer. The engine calls a model once per spawn batch
/// (<c>MissionBattleSideSpawnContext.cs:158, :316, :511</c>); this adds one pass over the batch and no allocation beyond the
/// engine's own list. The scope is per thread and put back in a finally, so the two steps share a thread.
/// </summary>
public static class SpawnAssignmentHooks
{
    internal static SpawnAssignmentRuntime? Runtime { get; set; }

    /// <summary>A model's initial or reinforcement answer: <paramref name="engineModel"/> is the engine's own method.</summary>
    public static List<(IAgentOriginBase origin, int formationIndex)> Assign(
        BattleSideEnum side,
        List<IAgentOriginBase> origins,
        Func<BattleSideEnum, List<IAgentOriginBase>, List<(IAgentOriginBase origin, int formationIndex)>> engineModel)
    {
        var runtime = Runtime;
        if (runtime == null)
            return engineModel(side, origins);
        var previous = FormationRoutingHooks.Scope;
        FormationRoutingHooks.Scope = RoutingScope.None;
        List<(IAgentOriginBase origin, int formationIndex)> answer;
        try
        {
            answer = engineModel(side, origins);
        }
        finally
        {
            FormationRoutingHooks.Scope = previous;
        }
        try
        {
            Adjust(runtime, side, answer);
        }
        catch (Exception ex)
        {
            runtime.Logger.LogError($"[TroopRoles] spawn assignment kept the engine's formations: {ex.GetType().Name}: {ex.Message}");
        }
        return answer;
    }

    /// <summary>True when the player's own team forms by role in the current mission (the Order of Battle patches ask this).</summary>
    public static bool PlayerFormationsActive()
    {
        var runtime = Runtime;
        return runtime != null && runtime.PlayerFormationsActive(Mission.Current);
    }

    /// <summary>The role function of a character, by name, for <see cref="FormationRoutingHooks.FunctionOf"/>; a hero has none.</summary>
    public static string? FunctionNameOf(BasicCharacterObject? character)
    {
        var runtime = Runtime;
        return runtime == null || character == null || character.IsHero ? null : runtime.Service.FunctionName(character.StringId);
    }

    /// <summary>Overwrites what needs it, in place, and counts the troops that took a role slot and the routes put back.</summary>
    private static void Adjust(SpawnAssignmentRuntime runtime, BattleSideEnum side, List<(IAgentOriginBase origin, int formationIndex)> answer)
    {
        var mission = Mission.Current;
        var playerTeam = mission?.PlayerTeam;
        if (mission == null || playerTeam == null)
            return;
        var gate = runtime.GateOf(mission);
        runtime.Telemetry.NoteFormationGate(gate);
        var slotsOn = gate == PlayerFormationGate.Open;
        var routing = FormationRoutingHooks.Subscribed;
        if (!slotsOn && !routing)
            return;
        var kind = SpawnAssignmentRuntime.KindOf(mission);
        var isPlayerSide = playerTeam.Side == side;
        for (var i = 0; i < answer.Count; i++)
        {
            var (origin, index) = answer[i];
            var troop = origin?.Troop;
            if (troop == null)
                continue;
            var originTeamIsPlayerTeam = isPlayerSide && ReferenceEquals(Mission.GetAgentTeam(origin, isPlayerSide: true), playerTeam);
            var isPlayerTeam = SpawnAssignmentRules.IsPlayerTeam(isPlayerSide, originTeamIsPlayerTeam);
            FormationClass? slot = null;
            if (SpawnAssignmentRules.TakesRoleSlot(slotsOn, isPlayerSide, originTeamIsPlayerTeam, troop.IsHero))
            {
                slot = runtime.Service.SlotFor(runtime.Service.FunctionOf(troop.StringId), kind, playerIsGeneral: true);
                slot = SpawnAssignmentRules.SlotFor(troop.DefaultFormationClass, slot);
            }
            var unrouted = FormationClass.NumberOfAllFormations;
            var routed = FormationClass.NumberOfAllFormations;
            if (routing && !slot.HasValue)
            {
                unrouted = ClassUnder(mission, side, troop, RoutingScope.None);
                routed = ClassUnder(mission, side, troop, isPlayerTeam ? RoutingScope.TroopIdsOnly : RoutingScope.Full);
            }
            var final = SpawnAssignmentRules.Final(index, isPlayerTeam, slot, unrouted, routed);
            if (final == index)
                continue;
            answer[i] = (origin!, final);
            if (slot.HasValue)
                runtime.Telemetry.CountPlaced(origin!, (int)slot.Value);
            else
                runtime.Telemetry.CountRoutedBack(origin!);
        }
    }

    private static FormationClass ClassUnder(Mission mission, BattleSideEnum side, BasicCharacterObject troop, RoutingScope scope)
    {
        var previous = FormationRoutingHooks.Scope;
        FormationRoutingHooks.Scope = scope;
        try
        {
            return mission.GetAgentTroopClass(side, troop);
        }
        finally
        {
            FormationRoutingHooks.Scope = previous;
        }
    }
}
