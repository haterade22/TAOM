using System.Collections.Generic;
using SandBox.GameComponents;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.Models;

/// <summary>
/// Troop Roles (#1649): the troops of the player's team form up by role, and an AI team keeps the formation its doctrine routes
/// each troop to. The campaign's spawn model (SandboxBattleSpawnModel, which SandBoxSubModule adds) with its two assignment
/// methods wrapped: the engine answers first, then <see cref="SpawnAssignmentHooks.Assign"/> overwrites the formation
/// index of the troops that need it. Registered by hand in SubModule: it derives from a SandBox type, so a feature module
/// cannot declare it. Custom Battle's twin: TaomCustomBattleSpawnModel.
/// </summary>
public class TaomBattleSpawnModel : SandboxBattleSpawnModel
{
    public override List<(IAgentOriginBase origin, int formationIndex)> GetInitialSpawnAssignments(BattleSideEnum battleSide, List<IAgentOriginBase> troopOrigins)
        => SpawnAssignmentHooks.Assign(battleSide, troopOrigins, base.GetInitialSpawnAssignments);

    public override List<(IAgentOriginBase origin, int formationIndex)> GetReinforcementAssignments(BattleSideEnum battleSide, List<IAgentOriginBase> troopOrigins)
        => SpawnAssignmentHooks.Assign(battleSide, troopOrigins, base.GetReinforcementAssignments);
}
