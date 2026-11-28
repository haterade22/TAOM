using System;
using System.Diagnostics;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace TAOM.Adapters;

/// <summary>
/// Engine statics for the native agent capacity patch. It names no client-only assembly (ADR-013): only
/// <c>TaleWorlds.MountAndBlade</c>, <c>TaleWorlds.Core</c>, <c>TaleWorlds.Library</c> and <c>TaleWorlds.Localization</c>.
/// </summary>
public sealed class AgentCapacityEnvironmentAdapter : IAgentCapacityEnvironmentAdapter
{
    private const string CacheFieldName = "_maxNumberOfAgentsForMissionCache";

    /// <summary>The flags the engine passes for its own "Error while loading" box: one button, and the game closes.</summary>
    private const uint EngineErrorBoxFlags = 256u;

    public bool IsSinglePlayerLaunch =>
        TaleWorlds.MountAndBlade.Module.CurrentModule?.StartupInfo?.StartupType == GameStartupType.Singleplayer;

    public bool GameOrMissionExists => Game.Current != null || Mission.Current != null;

    public bool IsManagedDebuggerAttached => Debugger.IsAttached;

    public int? ReadManagedCapacityCache() => CacheField()?.GetValue(null) as int?;

    public bool ClearManagedCapacityCache()
    {
        var field = CacheField();
        if (field == null)
            return false;
        field.SetValue(null, 0);
        return true;
    }

    public int ReadManagedCapacity() => DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission;

    public void ShowInquiry(string title, string text) =>
        InformationManager.ShowInquiry(new InquiryData(new TextObject(title).ToString(), new TextObject(text).ToString(),
            true, false, GameTexts.FindText("str_ok").ToString(), string.Empty, null, null), pauseGameActiveState: true);

    /// <summary>
    /// The box only returns (the engine's own pattern follows it with an abort, Module.cs after "Error while loading"), so the
    /// process ends here: a poisoned engine must not run on into a Mission. <c>ExitProcess</c> by P/Invoke, because the
    /// engine's abort lives in TaleWorlds.Engine, a client assembly (ADR-013). The caller has already logged the error.
    /// </summary>
    public void ShowExitBox(string title, string text)
    {
        TaleWorlds.Library.Debug.ShowMessageBox(new TextObject(text).ToString(), new TextObject(title).ToString(), EngineErrorBoxFlags);
        ExitProcess(1);
    }

    [System.Runtime.InteropServices.DllImport("kernel32", ExactSpelling = true)]
    private static extern void ExitProcess(uint exitCode);

    private static FieldInfo? CacheField() =>
        typeof(DefaultBattleMissionAgentSpawnLogic).GetField(CacheFieldName, BindingFlags.NonPublic | BindingFlags.Static);
}
