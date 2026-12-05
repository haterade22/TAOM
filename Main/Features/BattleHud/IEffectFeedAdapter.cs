using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud;

/// <summary>
/// Writes a line to the player's personal combat feed when his hit starts a lasting role effect (ADR-013, #1746).
/// Core registers <see cref="NullEffectFeedAdapter"/> and TAOM.Client replaces it with the client feed adapter.
/// </summary>
public interface IEffectFeedAdapter
{
    /// <summary>Reports that the player's hit started <paramref name="mark"/> on an enemy. Main thread.</summary>
    void Started(EffectMark mark);

    /// <summary>Reports that a leader on the player's side heartened at least one soldier (#1760). Main thread.</summary>
    void Heartened();
}
