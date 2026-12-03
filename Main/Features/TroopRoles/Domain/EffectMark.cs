namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// What a troop's hits leave (#1722), in the one order that every surface draws. A mark means "his hits leave this" and never "he suffers this": what the player suffers
/// is on the effect bar alone (<see cref="HeldEffectKind"/>), so one picture has one meaning.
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
