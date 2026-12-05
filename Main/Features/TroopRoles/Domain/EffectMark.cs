namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// What a troop's hits leave (#1722), in the one order that every surface draws. On a role row a mark means "his hits leave this". The same picture means "he suffers this"
/// on the player's effect bar and on the effects row of the crosshair plate (<see cref="HeldEffectKind"/>, #1746; Suppress and Demoralize there since #1748), so the row gives the meaning.
/// </summary>
public enum EffectMark
{
    Bleed,
    Puncture,
    Poison,
    Sunder,
    Stun,
    Slow,
    Suppress,
    Demoralize,
    Knockdown,
    Unsteady,
}
