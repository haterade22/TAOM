namespace TAOM.Adapters;

/// <summary>
/// The engine statics the native agent capacity patch reads, and the two notices it shows (ADR-007). Every
/// <c>TaleWorlds</c> type stays behind this interface, so the apply service holds none.
/// </summary>
public interface IAgentCapacityEnvironmentAdapter
{
    /// <summary><c>Module.CurrentModule.StartupInfo.StartupType == GameStartupType.Singleplayer</c>. False for multiplayer, a server, or when it is not known yet.</summary>
    bool IsSinglePlayerLaunch { get; }

    /// <summary><c>Game.Current != null || Mission.Current != null</c>.</summary>
    bool GameOrMissionExists { get; }

    bool IsManagedDebuggerAttached { get; }

    /// <summary>The private static cache behind <c>DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission</c>, by reflection; null when the field is not found.</summary>
    int? ReadManagedCapacityCache();

    /// <summary>Sets that cache to 0 so the next read asks the engine again. False when the field is not found.</summary>
    bool ClearManagedCapacityCache();

    /// <summary><c>DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission</c>: asks the engine when the cache is 0.</summary>
    int ReadManagedCapacity();

    /// <summary>The breaker notice: one button. Texts may carry <c>{=key}default</c> markup.</summary>
    void ShowInquiry(string title, string text);

    /// <summary>The poisoned-state notice: an engine message box whose only action closes the game (the box <c>GameVersionNotice</c> uses). Texts may carry <c>{=key}default</c> markup.</summary>
    void ShowExitBox(string title, string text);
}
