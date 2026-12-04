using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Autorun;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// The Board Is Set (docs/features/the-board-is-set.md): a campaign-free battle in turns on a hex board, started from the main menu. No patch, no save data and no behavior in any other
/// mission: the mission logic is added by the launcher alone. The client replaces the null game-manager factory (ADR-013).
/// </summary>
internal sealed class BoardIsSetModule : TaomFeatureModule
{
    public override string Id => "BoardIsSet";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<BoardCatalog>(Reuse.Singleton);
        registrator.Register<BoardSession>(Reuse.Singleton);
        registrator.Register<BoardRunReport>(Reuse.Singleton);
        registrator.Register<IBoardTroopAdapter, BoardTroopAdapter>(Reuse.Singleton);
        registrator.Register<BoardRosterService>(Reuse.Singleton);
        registrator.Register<IBoardMenuAdapter, BoardMenuAdapter>(Reuse.Singleton);
        registrator.Register<IBoardGameManagerFactory, NullBoardGameManagerFactory>(Reuse.Singleton);
        registrator.Register<Hooks.BoardMissionLauncher>(Reuse.Singleton);
        registrator.Register<BoardSetupPrompt>(Reuse.Singleton);
        registrator.Register<BoardAgain>(Reuse.Singleton);
        registrator.Register<BoardMenuEntry>(Reuse.Singleton);
        registrator.RegisterDelegate(_ => BoardAutorunPlan.Resolve(), Reuse.Singleton);
        registrator.Register<IBoardAutorunHost, NullBoardAutorunHost>(Reuse.Singleton);
        registrator.Register<BoardAutorunDriver>(Reuse.Singleton);
    }

    public override void OnPhase(ApplyPhase phase, IResolver resolver)
    {
        // The engine calls the first-screen hook with no try and again on every tick while it throws (#807).
        if (phase == ApplyPhase.MainMenu)
            MainMenuStep.Run("board is set menu option", () => resolver.Resolve<BoardMenuEntry>().Install(), () => resolver.Resolve<IModLogger>());
    }
}
