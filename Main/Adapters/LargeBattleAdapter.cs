using System;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Adapters;

/// <summary>
/// Wraps <see cref="DefaultBattleMissionAgentSpawnLogic"/> for Large Battles (ADR-007). The battle size is a private
/// readonly field, written through a Harmony field reference resolved on first use; a missing field throws there and the
/// caller leaves the battle vanilla.
/// </summary>
public sealed class LargeBattleAdapter : ILargeBattleAdapter
{
    internal const string BattleSizeField = "_battleSize";

    private static AccessTools.FieldRef<DefaultBattleMissionAgentSpawnLogic, int>? _battleSize;

    public int EngineSlots => DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission;

    public bool TryRead(object spawnLogic, object spawnSettings, out LargeBattleFacts facts)
    {
        facts = default;
        var mission = Mission.Current;
        if (mission == null || !mission.IsFieldBattle || spawnLogic == null || spawnLogic.GetType() != typeof(DefaultBattleMissionAgentSpawnLogic)
            || !(spawnSettings is MissionSpawnSettings settings)
            || settings.InitialTroopsSpawnMethod != MissionSpawnSettings.InitialSpawnMethod.BattleSizeAllocating)
            return false;

        var logic = (DefaultBattleMissionAgentSpawnLogic)spawnLogic;
        int defMounted = CountRiders(logic, BattleSideEnum.Defender);
        int attMounted = CountRiders(logic, BattleSideEnum.Attacker);
        facts = new LargeBattleFacts(logic.NumberOfAgents, logic.BattleSize, defMounted, attMounted,
            settings.MaximumBattleSideRatio, settings.DefenderAdvantageFactor);
        return true;
    }

    public void SetBattleSize(object spawnLogic, int battleSize)
    {
        _battleSize ??= AccessTools.FieldRefAccess<DefaultBattleMissionAgentSpawnLogic, int>(BattleSizeField);
        _battleSize((DefaultBattleMissionAgentSpawnLogic)spawnLogic) = battleSize;
    }

    /// <summary>
    /// Troops that take a horse slot. The spawn context plans with <c>HasMount()</c> and the reinforcement quota with
    /// <c>IsMounted</c>, so either one counts.
    /// </summary>
    private static int CountRiders(DefaultBattleMissionAgentSpawnLogic logic, BattleSideEnum side)
    {
        if (!logic.GetSpawnHorses(side))
            return 0;

        int riders = 0;
        foreach (var origin in logic.GetAllTroopsForSide(side))
        {
            if (origin.Troop.IsMounted || origin.Troop.HasMount())
                riders++;
        }

        return riders;
    }
}
