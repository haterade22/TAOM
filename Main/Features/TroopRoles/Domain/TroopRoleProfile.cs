namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One troop's role and traits. A troop with no row at all gets <see cref="None"/>, one shared object, so a hot path
/// can compare by reference. A troop of a race with a row and no role has traits and HasRole false; a troop of a culture with a sway row or a
/// banner aura and nothing else has neither and carries only those.
/// </summary>
public sealed class TroopRoleProfile
{
    /// <summary>Declared before <see cref="None"/>: static fields start in text order, and None's constructor reads this.</summary>
    private static readonly AuraTrait[] NoAuras = new AuraTrait[0];

    public static readonly TroopRoleProfile None = new TroopRoleProfile(false, TroopRoleWeight.Medium, TroopRoleFunction.Line, TroopTraits.None);

    public TroopRoleProfile(bool hasRole, TroopRoleWeight weight, TroopRoleFunction function, TroopTraits traits, SwayTrait? sway = null,
        AuraTrait[]? bannerAuras = null, TroopRoleTier functionTier = TroopRoleTier.None, TroopRoleTier weightTier = TroopRoleTier.None, bool isAssassin = false, TroopRoleTier assassinTier = TroopRoleTier.None)
    {
        HasRole = hasRole;
        Weight = weight;
        Function = function;
        Traits = traits;
        Sway = sway;
        BannerAuras = bannerAuras ?? NoAuras;
        FunctionTier = functionTier;
        WeightTier = weightTier;
        IsAssassin = isAssassin;
        AssassinTier = assassinTier;
    }

    /// <summary>True when the troop carries the assassin mark (#1670 slice 2): his id is on the data's list, and the assassins row is in <see cref="Traits"/>. Never a hero.</summary>
    public bool IsAssassin { get; }

    /// <summary>The tier whose factor scales the mark of a marked troop (#1716): his culture's tier for the mark, or Unique for a troop of the <c>uniqueTroops</c> block. None for an unmarked troop and for a mark with no tier.</summary>
    public TroopRoleTier AssassinTier { get; }

    /// <summary>The tier the troop's culture gives its function (#1670), or Unique for a troop of the <c>uniqueTroops</c> block (#1716); None for a troop with no role, a hero, and a function the culture does not name.</summary>
    public TroopRoleTier FunctionTier { get; }

    /// <summary>The tier the troop's culture gives its weight (#1670); None as for <see cref="FunctionTier"/>.</summary>
    public TroopRoleTier WeightTier { get; }

    public bool HasRole { get; }

    public TroopRoleWeight Weight { get; }

    public TroopRoleFunction Function { get; }

    public TroopTraits Traits { get; }

    /// <summary>
    /// The morale sway of the troop's culture (#1652 slices 5 and 6), null for a culture with no sway row, which is nearly every troop: a hook
    /// pays one reference test. A troop of a culture that has a row gets a profile even when it has no role, so the hooks read the one cache.
    /// </summary>
    public SwayTrait? Sway { get; }

    /// <summary>
    /// The aura the troop's culture gives the soldier who carries its banner (#1652 slice 7); empty for nearly every troop. It is the culture's, so every troop
    /// of the culture has it, and it acts only while he carries a banner: this profile alone makes nobody a source.
    /// </summary>
    public AuraTrait[] BannerAuras { get; }
}
