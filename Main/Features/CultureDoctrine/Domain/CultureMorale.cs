using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Validation;

namespace TAOM.Features.CultureDoctrine.Domain;

/// <summary>
/// How a culture's soldiers hold under fear. <see cref="NeverRout"/> answers
/// <c>BattleMoraleModel.CanPanicDueToMorale</c> with false, so a soldier whose morale reaches
/// zero stands and fights (<c>CommonAIComponent.OnTickParallel</c> only raises the panic flag
/// when the model allows it); the team-level retreat is a separate knob, the doctrine's
/// <c>CoordinatedRetreat</c> row, which such a culture simply does not carry.
/// <see cref="Bravery"/> is added to every soldier's initial morale
/// (<c>CommonAIComponent.InitializeMorale</c>: 35 plus a random 0 to 29, then the model, then a
/// clamp to 15..100), so a positive value delays the break and a negative one hastens it.
/// Two optional fields make both tier-aware: <see cref="NeverRoutFromTier"/> lets only the soldiers of that tier
/// or higher hold, and <see cref="BraveryByTier"/> adds to the bravery of a soldier of one tier. A row without
/// them is the row it was before. Immutable; read on the engine's worker threads.
/// </summary>
public sealed class CultureMorale
{
    public const float MinBravery = -30f;
    public const float MaxBravery = 30f;

    private static readonly IReadOnlyDictionary<int, float> NoTiers = new Dictionary<int, float>();

    /// <summary>Vanilla: everyone can rout, nobody is braver than the dice.</summary>
    public static readonly CultureMorale Vanilla = new CultureMorale(neverRout: false, bravery: 0f);

    public CultureMorale(bool neverRout, float bravery)
        : this(neverRout, bravery, neverRoutFromTier: null, braveryByTier: null)
    {
    }

    public CultureMorale(bool neverRout, float bravery, int? neverRoutFromTier, IReadOnlyDictionary<int, float>? braveryByTier)
    {
        NeverRout = neverRout;
        Bravery = FiniteFloatValidator.IsFiniteInRange(bravery, MinBravery, MaxBravery) ? bravery : 0f;
        NeverRoutFromTier = neverRoutFromTier.HasValue && IsTier(neverRoutFromTier.Value) ? neverRoutFromTier : null;
        BraveryByTier = KeepGoodTiers(braveryByTier);
    }

    public bool NeverRout { get; }
    public float Bravery { get; }

    /// <summary>A soldier of this tier or higher never routs; a lower one can. Null means no such floor.</summary>
    public int? NeverRoutFromTier { get; }

    /// <summary>Added to <see cref="Bravery"/> for a soldier of that tier. A tier with no key adds 0.</summary>
    public IReadOnlyDictionary<int, float> BraveryByTier { get; }

    /// <summary>True when a soldier of this tier can rout. <see cref="NeverRout"/> holds every tier;
    /// <see cref="NeverRoutFromTier"/> holds that tier and the ones above it.</summary>
    public bool CanPanic(int tier) =>
        !NeverRout && !(NeverRoutFromTier.HasValue && tier >= NeverRoutFromTier.Value);

    /// <summary>The culture's bravery for a soldier of this tier: bravery plus the tier's adder, kept in
    /// the -30..30 range of bravery.</summary>
    public float BraveryAt(int tier)
    {
        var total = BraveryByTier.TryGetValue(tier, out var adder) ? Bravery + adder : Bravery;
        return total < MinBravery ? MinBravery : total > MaxBravery ? MaxBravery : total;
    }

    /// <summary>The engine's base initial morale plus this soldier's bravery; the caller clamps
    /// to its own 15..100 afterwards, so no clamp here beyond finiteness.</summary>
    public float InitialMorale(int tier, float baseMorale) =>
        FiniteFloatValidator.IsFinite(baseMorale) ? baseMorale + BraveryAt(tier) : baseMorale;

    /// <summary>True for a tier the game has: 0 to <see cref="TroopTier.Max"/>.</summary>
    public static bool IsTier(int tier) => tier >= 0 && tier <= TroopTier.Max;

    /// <summary>
    /// The config provider rejects a bad row with a warning; this keeps a row built another way (a test, a later caller) from
    /// carrying a tier or a value the arithmetic cannot take.
    /// </summary>
    private static IReadOnlyDictionary<int, float> KeepGoodTiers(IReadOnlyDictionary<int, float>? rows)
    {
        if (rows == null || rows.Count == 0)
            return NoTiers;
        var kept = new Dictionary<int, float>();
        foreach (var row in rows)
            if (IsTier(row.Key) && FiniteFloatValidator.IsFiniteInRange(row.Value, MinBravery, MaxBravery))
                kept[row.Key] = row.Value;
        return kept;
    }
}
