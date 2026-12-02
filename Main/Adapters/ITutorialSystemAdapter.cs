namespace TAOM.Adapters;

/// <summary>
/// The vanilla tutorial system that draws the interface tour's hints (#882). It lives in SandBox.GauntletUI, a
/// client-only assembly (ADR-013), so core registers NullTutorialSystemAdapter and the client composition replaces it.
/// </summary>
public interface ITutorialSystemAdapter
{
    /// <summary>False where no hint can show: a dedicated server, or a client where TAOM.Client did not load.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Starts the system for this game if nothing started it, and says whether one runs now. Only StoryMode's submodule
    /// starts it in vanilla, and TAOM does not need StoryMode. Safe to call again.
    /// </summary>
    bool EnsureStarted();
}
