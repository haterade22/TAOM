using System;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Reads the mission's static conditions off the engine, once, at the gate (#1652 slice 1): the scene's time of day and its rain,
/// snow and fog densities, the mission's scene name, siege flag and terrain. Main thread. It converts and decides nothing; every
/// decision is <see cref="MissionConditionRules"/>'. The terrain is read only when the mission has a valid one, because
/// <c>Mission.TerrainType</c> answers Water for an invalid one. A throw is logged and the mission is read as knowing nothing, so a
/// native fault costs the conditional rows of one battle and not the whole gate. Boundary code, game-tested (ADR-008).
/// </summary>
internal static class MissionConditionsReader
{
    internal static ConditionsReading Read(Mission mission, ConditionsConfig bands, IModLogger logger)
    {
        try
        {
            var scene = mission.Scene;
            var hasValidTerrain = mission.HasValidTerrainType;
            return MissionConditionRules.Read(
                scene == null ? float.NaN : scene.TimeOfDay,
                scene == null ? float.NaN : scene.GetRainDensity(),
                scene == null ? float.NaN : scene.GetSnowDensity(),
                scene == null ? float.NaN : scene.GetFog(),
                mission.SceneName,
                hasValidTerrain,
                hasValidTerrain ? mission.TerrainType : TerrainType.Water,
                mission.IsSiegeBattle,
                bands);
        }
        catch (Exception ex)
        {
            logger.LogWarning($"[TroopRoles] the mission's conditions could not be read, so no conditional row applies this mission: {ex.GetType().Name}: {ex.Message}");
            return MissionConditionRules.Unread();
        }
    }
}
