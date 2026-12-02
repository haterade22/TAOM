using System;
using System.Collections.Generic;

namespace TAOM.Features.SiegeGateLink.Domain;

public readonly record struct SiegeGateLinkState(
    bool HasOuterGate, bool HasInnerGate, bool OuterDestroyed, bool InnerDestroyed, bool InnerOpen,
    float InnerHitPoints = 0);

public readonly record struct GateSquadAgentState(
    bool IsActive, bool IsAttacker, bool IsAIControlled, bool IsFormationAIControlled,
    bool IsInfantry, bool IsRanged, bool IsMounted, bool IsDetached, bool IsFleeing,
    bool IsOwnedCreature, bool CanTakeOrders, float DistanceSquared);

public readonly record struct GateSquadSlot(int Index, bool IsFront, float Lateral, float Forward);

public static class SiegeGateLinkRules
{
    private const int Columns = 3;
    private const float SlotSpacing = 0.8f;
    private const float FrontStandOff = 1.1f;
    private const float StagingStandOff = 1.2f;
    private const int SmallArmyThreshold = 100;

    public static bool IsEligible(GateSquadAgentState state) =>
        IsLiveAiMeleeInfantry(state) && !state.IsDetached && !state.IsFleeing && !state.IsOwnedCreature &&
        state.DistanceSquared >= 0f && !float.IsInfinity(state.DistanceSquared);

    public static bool IsOnApproach(int faceId, int outerGateFaceId) =>
        faceId == 0 || (faceId > 0 && faceId == outerGateFaceId);

    public static bool IsLiveAiMeleeInfantry(GateSquadAgentState state) =>
        state.IsActive && state.IsAttacker && state.IsAIControlled && state.IsFormationAIControlled &&
        state.IsInfantry && !state.IsRanged && !state.IsMounted;

    public static int Cap(int liveMelee, int liveAttackers, int squadMax, double squadShare, int smallArmyMax)
    {
        if (liveMelee <= 0 || liveAttackers <= 0 || squadMax <= 0 || !(squadShare > 0 && squadShare <= 1))
            return 0;

        var maximum = liveAttackers <= SmallArmyThreshold
            ? Math.Min(squadMax, Math.Max(0, smallArmyMax))
            : squadMax;
        return (int)Math.Min(maximum, Math.Floor(liveMelee * squadShare));
    }

    public static IReadOnlyList<int> RankedCandidates(IReadOnlyList<GateSquadAgentState> agents)
    {
        var ranked = new List<int>();
        for (int index = 0; index < agents.Count; index++)
            if (IsEligible(agents[index]) && agents[index].CanTakeOrders) ranked.Add(index);

        ranked.Sort((left, right) =>
        {
            var distance = agents[left].DistanceSquared.CompareTo(agents[right].DistanceSquared);
            return distance != 0 ? distance : left.CompareTo(right);
        });
        return ranked;
    }

    public static IReadOnlyList<GateSquadSlot> Slots(int count)
    {
        if (count <= 0) return Array.Empty<GateSquadSlot>();

        var slots = new GateSquadSlot[count];
        for (int index = 0; index < count; index++)
        {
            var rank = index / Columns;
            var rankStart = rank * Columns;
            var rankCount = Math.Min(Columns, count - rankStart);
            var lateral = (index - rankStart - (rankCount - 1) / 2f) * SlotSpacing;
            var forward = rank == 0 ? FrontStandOff : StagingStandOff + (rank - 1) * SlotSpacing;
            slots[index] = new(index, rank == 0, lateral, forward);
        }
        return slots;
    }
}
