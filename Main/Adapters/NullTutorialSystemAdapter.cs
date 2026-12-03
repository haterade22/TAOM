namespace TAOM.Adapters;

/// <summary>There is no tutorial system to start (a dedicated server, or a client where TAOM.Client did not load).</summary>
public sealed class NullTutorialSystemAdapter : ITutorialSystemAdapter
{
    public bool IsAvailable => false;

    public bool EnsureStarted() => false;
}
