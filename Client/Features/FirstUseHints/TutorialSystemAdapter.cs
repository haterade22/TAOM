using System;
using SandBox.GauntletUI.Tutorial;
using TaleWorlds.Core;
using TaleWorlds.ModuleManager;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Client.Features.FirstUseHints;

/// <summary>
/// Starts vanilla's tutorial system for the interface tour (#882). In vanilla only StoryMode's submodule starts it
/// (StoryModeGauntletUISubModule.OnGameInitializationFinished), and TAOM does not need StoryMode, so a TAOM campaign has
/// no system until this adapter makes one. It starts one only for a player who accepted the tour, and it stops only a
/// system it started: with StoryMode loaded, StoryMode starts and stops its own. The system holds listeners on the
/// current game's event manager, so a system left running would stay bound to the ended game. The system's constructor
/// adds its layer before it calls GetTypes on every active game assembly with no catch; a throw there leaves a half-built
/// system that throws on every frame. TAOM.Dependencies' CollectAssemblyTypesShim swallows most of those throws, but it
/// lets one through for an active Coop module's assembly, and it catches only ReflectionTypeLoadException. So the
/// adapter loads the same types first and does not start the system when one assembly fails.
/// </summary>
internal sealed class TutorialSystemAdapter : ITutorialSystemAdapter
{
    internal const string EngineCheck = "taom.first-use-hints.engine";

    private static bool _startedHere;

    private readonly IOutcomeLog _outcomes;

    public TutorialSystemAdapter(IOutcomeLog outcomes) => _outcomes = outcomes;

    public bool IsAvailable => true;

    public bool EnsureStarted()
    {
        if (GauntletTutorialSystem.Current != null)
        {
            _outcomes.Pass(EngineCheck, "", _startedHere ? "started_by=taom" : "started_by=other");
            return true;
        }

        if (Game.Current == null)
        {
            _outcomes.Skip(EngineCheck, "", "reason=no_game");
            return false;
        }

        if (!EveryTypeLoads())
            return false;

        GauntletTutorialSystem.OnInitialize();
        _startedHere = GauntletTutorialSystem.Current != null;
        if (_startedHere)
            _outcomes.Pass(EngineCheck, "", "started_by=taom");
        else
            _outcomes.Fail(EngineCheck, "", "reason=no_instance_after_start");
        return _startedHere;
    }

    private bool EveryTypeLoads()
    {
        foreach (var assembly in ModuleHelper.GetActiveGameAssemblies())
        {
            try
            {
                assembly.GetTypes();
            }
            catch (Exception ex)
            {
                _outcomes.Fail(EngineCheck, "", "reason=type_load assembly=" + assembly.GetName().Name + " error=" + ex.GetType().Name);
                return false;
            }
        }

        return true;
    }

    /// <summary>From ClientSubModule.OnGameEnd, while the ended game's event manager still exists.</summary>
    internal static void OnGameEnd()
    {
        if (!_startedHere)
            return;

        _startedHere = false;
        try
        {
            GauntletTutorialSystem.OnUnload();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("FirstUseHints", "tutorial-system-unload", ex);
        }
    }
}
