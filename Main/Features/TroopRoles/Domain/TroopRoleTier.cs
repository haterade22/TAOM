namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// How far a culture has made a role its own (#1670): the <c>specialties</c> member of a culture row in troop_roles.json names a function or a weight
/// and its tier, and the top-level <c>specialtyTiers</c> block gives each tier its factor. The factor replaces the culture's own factor for that role.
/// Ordered low to high, so the larger value is the higher tier; a new tier is appended at the end. A hero never has one. Unique (#1716) is above Legendary: a culture may name it for a whole role, and the <c>uniqueTroops</c> block gives it to single troops.
/// </summary>
public enum TroopRoleTier
{
    None,
    Uncommon,
    Rare,
    Legendary,
    Unique,
}
