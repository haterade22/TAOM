using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.CustomBattles.Muster;

namespace TAOM.Features.LargeBattles.Hooks;

/// <summary>
/// Patch180, Large Battles' spawn sizing. A void prefix on the public
/// <c>DefaultBattleMissionAgentSpawnLogic.InitWithSinglePhase</c> (v1.5.7) that raises the private <c>_battleSize</c> before
/// <c>Init</c> splits the initial spawn from it. Priority.Last, so it reads the four ints after Patch102 (Siege Forces,
/// Normal) has fitted them and after Patch126 (Staged Siege, Low) has written the settings; it writes none of them and
/// only the battle size, so neither of those patches sees a change. Callers (field battle, Custom Battle, siege, sally-out)
/// all arrive here; the service acts only on a plain field battle (<c>Mission.IsFieldBattle</c>) and returns at once when the
/// setting is off, so a disabled setting reads no engine state. Harmony binds the ints and <c>spawnSettings</c> by name
/// (pinned by Patch180LargeBattlesBindingTests). The body names no engine member: the work sits in a NoInlining helper
/// inside the try, and a fault leaves vanilla's size.
/// </summary>
[HarmonyPatch(typeof(DefaultBattleMissionAgentSpawnLogic), nameof(DefaultBattleMissionAgentSpawnLogic.InitWithSinglePhase))]
[HarmonyPatchCategory(Category)]
public static class Patch180_LargeBattles
{
    internal const string Category = "Patch180_LargeBattles";

    private static LargeBattleService? _service;
    private static IModLogger? _logger;

    internal static void Initialize(LargeBattleService? service, IModLogger? logger)
    {
        _service = service;
        _logger = logger;
        ArmySpec.CapProvider = service == null ? null : MusterTroopCap;
    }

    /// <summary>The muster screen's cap (both sides); a fault keeps the screen's own 1000.</summary>
    private static int? MusterTroopCap()
    {
        try
        {
            return _service?.CustomBattleMaxTotalTroops();
        }
        catch (Exception ex)
        {
            Log($"[LargeBattles] muster troop cap not raised: {ex.Message}");
            return null;
        }
    }

    internal static int? CustomBattleMaxArmySize() => _service?.CustomBattleMaxArmySize();

    internal static void Log(string message) => _logger?.LogError(message);

    [HarmonyPriority(Priority.Last)]
    [HarmonyPrefix]
    public static void Prefix(object __instance, int defenderTotalSpawn, int attackerTotalSpawn, int defenderInitialSpawn,
        int attackerInitialSpawn, ref MissionSpawnSettings spawnSettings)
    {
        if (_service == null)
            return;

        try
        {
            Fit(_service, __instance, spawnSettings, defenderTotalSpawn, attackerTotalSpawn, defenderInitialSpawn, attackerInitialSpawn);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[LargeBattles] battle size not raised, vanilla size kept: {ex}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Fit(LargeBattleService service, object logic, object settings, int defTotal, int attTotal, int defInitial, int attInitial) =>
        service.FitBattleSize(logic, settings, defTotal, attTotal, defInitial, attInitial);
}
