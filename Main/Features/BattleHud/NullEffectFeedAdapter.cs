using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud;

/// <summary>
/// The personal combat feed is client-only (ADR-013): a dedicated server, or a client where TAOM.Client did not load, writes nothing.
/// TAOM.Client replaces this registration with the adapter that writes to the kill feed.
/// </summary>
public sealed class NullEffectFeedAdapter : IEffectFeedAdapter
{
    /// <summary>Shared no-op instance for headless runs and unit tests.</summary>
    public static readonly NullEffectFeedAdapter Instance = new NullEffectFeedAdapter();

    public void Started(EffectMark mark)
    {
    }

    public void Heartened()
    {
    }
}
