using System;
using System.Runtime.CompilerServices;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Dependencies.Foundation;

namespace TAOM.Dependencies;

/// <summary>
/// Engine boundary for <see cref="SettingsFileCheck"/>: warns the player before ButterLib closes the game over a
/// settings file it cannot read.
///
/// Engine facts (installed v1.5.7): PlatformFileHelperPC.GetFileContentString catches a failed read, prints the
/// Windows message ("The cloud file provider is not running.") and returns null. ButterLib's
/// SettingsProvider.PopulateSubSystemSettings passes that null to new StringReader(...), and
/// Module.InitializeSubModuleBases logs it and throws a new, empty Exception, so the game closes. The engine constructs
/// every submodule before any OnSubModuleLoad, so this runs from the SubModule constructor, before ButterLib's read.
///
/// Not on a dedicated server. Runs once per process. Never throws: a throw here would make the engine fail
/// TAOM.Dependencies itself. Run is NoInlining and holds every engine reference, so a member missing on another
/// game version fails Run's JIT inside the caller's try. Run reads the same file with the same engine calls as
/// ButterLib's SettingsProvider. The box flags are the ones the engine passes for its own "Error while loading"
/// box (Module.LoadSubModules).
/// </summary>
internal static class SettingsFileNotice
{
    private const string Tag = "SettingsFileNotice";

    private const uint EngineErrorBoxFlags = 256u;

    private static int _done;

    /// <summary>From the SubModule constructor. Catches everything, including a failed JIT of the work method.</summary>
    internal static void ShowOnceIfUnreadable()
    {
        if (System.Threading.Interlocked.Exchange(ref _done, 1) != 0) return;
        try { Run(); }
        catch (Exception ex) { DiagLog.LogCaught(Tag, "ShowOnceIfUnreadable", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        if (GameNetwork.IsDedicatedServer) return;

        var path = new PlatformFilePath(EngineFilePaths.ConfigsPath + "/ModSettings/ButterLib", "Options.json");
        bool exists = FileHelper.FileExists(path);
        if (!SettingsFileCheck.CannotRead(exists, exists ? FileHelper.GetFileContentString(path) : null)) return;

        DiagLog.Log(Tag, $"Cannot read {path.FileFullPath}: {FileHelper.GetError()}. ButterLib will close the game.");
        TaleWorlds.Library.Debug.ShowMessageBox(SettingsFileCheck.Text, SettingsFileCheck.Caption, EngineErrorBoxFlags);
    }
}
