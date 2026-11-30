using System.Collections.Generic;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Models;

/// <summary>
/// Custom Battle's twin of TaomBattleSpawnModel (#1649). Custom Battle installs CustomBattleSpawnModel, and the campaign
/// model derives from SandBox's, which a Custom Battle run does not use, so this extends the Custom Battle base. The same two
/// methods, wrapped the same way.
/// </summary>
public class TaomCustomBattleSpawnModel : CustomBattleSpawnModel
{
    public override List<(IAgentOriginBase origin, int formationIndex)> GetInitialSpawnAssignments(BattleSideEnum battleSide, List<IAgentOriginBase> troopOrigins)
        => SpawnAssignmentHooks.Assign(battleSide, troopOrigins, base.GetInitialSpawnAssignments);

    public override List<(IAgentOriginBase origin, int formationIndex)> GetReinforcementAssignments(BattleSideEnum battleSide, List<IAgentOriginBase> troopOrigins)
        => SpawnAssignmentHooks.Assign(battleSide, troopOrigins, base.GetReinforcementAssignments);
}
