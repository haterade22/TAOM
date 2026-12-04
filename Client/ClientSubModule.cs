using System;
using Bannerlord.UIExtenderEx;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Client.Features.LongDefeat;
using TAOM.Client.Features.MapWarmup;
using TAOM.Client.Features.SeatOfSeeing.Trial;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.Autorun.Scenario;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FordsOfWar.Autorun;
using TAOM.Features.FordsOfWar.Diagnostics;
using TAOM.Features.LongDefeat;
using TAOM.Features.LongDefeat.Autorun;

namespace TAOM.Client;

/// <summary>
/// The TAOM module's client-only submodule (ADR-013). Its manifest tags (DedicatedServerType none,
/// IsNoRenderModeElement false) keep a dedicated server from loading it. The engine runs this
/// constructor before any submodule's OnSubModuleLoad, so it only hands core the client registrations
/// and does nothing that needs the game. Its first OnGameStart registers TAOM's UIExtenderEx extensions,
/// all of which live in this assembly; the engine runs it after core's (TAOM is listed first), so
/// IoC.Configure has run.
/// </summary>
public sealed class ClientSubModule : MBSubModuleBase
{
    // UIExtenderEx keys its instances and its Harmony ids by this name ("bannerlord.uiextender.ex.viewmodels.TAOM"),
    // which HarmonyCensusReportBuilder and PatchShieldPolicy match, so it stays "TAOM" in the client.
    private const string UiExtenderModuleName = "TAOM";

    private UIExtender? _uiExtender;
    private FordsAutorunDriver? _autorun;
    private LongDefeatAutorunDriver? _longDefeatAutorun;
    private TAOM.Features.BoardIsSet.Autorun.BoardAutorunDriver? _boardAutorun;
    private TAOM.Features.BoardIsSet.BoardAgain? _boardAgain;
    private ScenarioAutorunDriver? _scenarioAutorun;
    private CommandTrialAutostart? _commandTrial;
    private bool _autorunResolved;
    private bool _autorunFaulted;
    private TAOM.Features.ImeGuard.ImeGuardService? _imeGuard;
    private MapWarmupService? _mapWarmup;
    private bool _mapWarmupResolved;

    public ClientSubModule()
    {
        ClientComposition.Current = new TaomClientComposition();
    }

    /// <summary>
    /// Arms the command trial here rather than on the first application tick so in-memory Host Size Limit overrides
    /// are set before <c>SubModule.OnBeforeInitialModuleScreenSetAsRoot</c> runs <c>AgentCapacityModule</c> at the
    /// first main menu (TAOM.SubModule loads first in SubModule.xml, so IoC and the logger are already live).
    /// </summary>
    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();
        MainMenuStep.Run("command trial arm", () => _commandTrial = CommandTrialAutostart.Armed(IoC.Resolve<IModLogger>()), () => IoC.Resolve<IModLogger>());
    }

    // Not OnSubModuleLoad: Register compiles every mixin target, and the .NET Framework JIT may then run
    // CampaignUIHelper's static initializer, which reads GameTexts. Every game type calls OnGameStart from inside
    // Game.Initialize, after GameTexts.Initialize (Game.cs:300-301) but before the models and default objects
    // exist. Before that, the initializer throws and .NET keeps CampaignUIHelper broken for the whole process.
    // Every prefab target is a campaign or mission movie, and no mixin target exists before a game, so nothing
    // is missed. Once only: UIExtenderEx refuses a second Register.
    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        Features.Realms.RealmsClient.OnGameStart();
        if (_uiExtender != null)
            return;

        _uiExtender = UIExtender.Create(UiExtenderModuleName);
        ClientUiExtensions.Register(_uiExtender, typeof(ClientSubModule).Assembly);
        _uiExtender.Enable();
        TAOM.Features.TroopRoles.UI.TroopTooltipRole.Register();
    }

    // Game.Destroy runs this on every submodule (MBGameManager.OnGameEnd). On shutdown Module.FinalizeModule destroys the game and only
    // then saves BannerlordConfig, so the scenario autorun puts the player's focus setting back here, before that save.
    public override void OnGameEnd(Game game)
    {
        base.OnGameEnd(game);
        Features.FirstUseHints.TutorialSystemAdapter.OnGameEnd();
        SpriteSheetPatchContext.Holds?.OnGameEnd();
        _scenarioAutorun?.GameEnded();
    }

    // Shutdown (Module.FinalizeModule is this hook's only caller): the themed encyclopedia's settlement pictures are engine
    // textures this assembly owns, so they are released here, where core's OnSubModuleUnloaded released them before ADR-013's move.
    protected override void OnSubModuleUnloaded()
    {
        base.OnSubModuleUnloaded();
        // The IME guard's window thread hook goes before the engine's last GC (Module.FinalizeModule).
        _imeGuard?.Shutdown();
        TAOM.Features.FactionUI.Campaign.EncyclopediaPictureCache.ReleaseAll();
    }

    // Module.cs 536-549 and 790-798: every return to the main menu (a game ends and the global state stack is empty) runs this on every
    // submodule, and the first boot runs it too, where MainMenuReturned finds no closed run and does nothing. Fords of War writes its
    // final verdict pass here. MainMenuStep keeps a fault from throwing into the engine's tick. IoC.Configure ran in OnSubModuleLoad.
    protected override void OnBeforeInitialModuleScreenSetAsRoot()
    {
        base.OnBeforeInitialModuleScreenSetAsRoot();
        MainMenuStep.Run("fords of war final report", () => IoC.Resolve<FordsRunReport>().MainMenuReturned(), () => IoC.Resolve<IModLogger>());
    }

    // The Fords of War autorun (docs/features/fords-of-war.md), the Long Defeat autorun, the campaign scenario autorun
    // (docs/features/scenario-autorun.md) and the Seat's field trial
    // (docs/features/seat-of-seeing.md): unarmed, which is every player session, this is one bool and a null check per driver per tick.
    // The plan is resolved on the first tick (IoC.Configure ran in OnSubModuleLoad) and the driver only when it is armed, so an unarmed
    // session builds no autorun driver (the Long Defeat catalog itself is built on the first menu draw, by LongDefeatMenuEntry). A fault is logged once.
    protected override void OnApplicationTick(float dt)
    {
        base.OnApplicationTick(dt);
        Features.Realms.RealmsClient.Tick();
        // The IME guard (#1447): Tick never throws, and a failure stops it for the session.
        try
        {
            (_imeGuard ??= IoC.Resolve<TAOM.Features.ImeGuard.ImeGuardService>()).Tick();
        }
        catch
        {
            // swallow-ok: only the resolve can throw here, and then on every frame; the engine's tick must not throw.
        }
        if (!_mapWarmupResolved)
        {
            _mapWarmupResolved = true;
            _mapWarmup = MapWarmupService.ResolveOnce(IoC.Resolve<MapWarmupService>, IoC.Resolve<IModLogger>);
        }
        _mapWarmup?.Tick();
        try
        {
            if (!_autorunResolved)
            {
                _autorunResolved = true;
                _autorun = FordsAutorunStart.Driver(IoC.Resolve<FordsAutorunPlan>(), IoC.Resolve<FordsAutorunDriver>, IoC.Resolve<IModLogger>());
                _longDefeatAutorun = LongDefeatAutorunStart.Driver(IoC.Resolve<LongDefeatAutorunPlan>(), IoC.Resolve<LongDefeatAutorunDriver>, IoC.Resolve<IModLogger>());
                _boardAutorun = TAOM.Features.BoardIsSet.Autorun.BoardAutorunStart.Driver(IoC.Resolve<TAOM.Features.BoardIsSet.Autorun.BoardAutorunPlan>(),
                    IoC.Resolve<TAOM.Features.BoardIsSet.Autorun.BoardAutorunDriver>, IoC.Resolve<IModLogger>());
                _scenarioAutorun = ScenarioAutorunStart.Driver(IoC.Resolve<ScenarioPlan>(), IoC.Resolve<ScenarioAutorunDriver>, IoC.Resolve<IModLogger>());
            }

            _autorun?.Tick(dt);
            _longDefeatAutorun?.Tick(dt);
            _boardAutorun?.Tick(dt);
            _scenarioAutorun?.Tick(dt);
            _commandTrial?.Tick(dt);
            _boardAgain ??= IoC.Resolve<TAOM.Features.BoardIsSet.BoardAgain>();
            _boardAgain.Tick(dt, () => TAOM.Client.Features.BoardIsSet.BoardGameManager.IsAtMainMenu);
        }
        catch (Exception ex)
        {
            if (_autorunFaulted)
                return;

            _autorunFaulted = true;
            try
            {
                IoC.Resolve<IModLogger>().LogError($"[Autorun] an autorun tick failed (Fords of War, Long Defeat, The Board Is Set or the campaign scenario) (further failures are not logged): {ex}");
            }
            catch
            {
                // swallow-ok: the logger itself failed; this runs in the engine's tick, which must not throw.
            }
        }
    }
}
