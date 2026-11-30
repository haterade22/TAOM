using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// What one pulse of one source does, apart from the engine (#1652 slice 7): the rows it gives (its own, then the banner's), their strengths grown once
/// for the whole pulse, and the one radius a single nearby-ally query is made at, which is the widest. An ally the query returns is then tested against
/// each aura's own radius by a squared distance. One plan is reused for every source of the mission: <see cref="Load"/> overwrites it, and nothing
/// here allocates after construction. Main thread only.
/// </summary>
public sealed class AuraPulsePlan
{
    private readonly AuraTrait[] _rows = new AuraTrait[AuraLimits.MaxRowsPerPulse];
    private readonly float[] _strength = new float[AuraLimits.MaxRowsPerPulse];
    private readonly float[] _radiusSquared = new float[AuraLimits.MaxRowsPerPulse];

    /// <summary>How many rows the loaded source gives, at most <see cref="AuraLimits.MaxRowsPerPulse"/>.</summary>
    public int Count { get; private set; }

    /// <summary>The one radius of the pulse's nearby-ally query: the widest of the rows, at most the engine's 15 m cap. Zero for no rows.</summary>
    public float QueryRadius { get; private set; }

    /// <summary>True when some row reaches less far than the query, so an ally's distance is worth reading; with one radius for all, the query's answer is exact.</summary>
    public bool NeedsDistance { get; private set; }

    /// <summary>True when a loaded row is the older rally trait folded in: the pulse then counts for the rally line.</summary>
    public bool HasRally { get; private set; }

    /// <summary>True when a loaded row is not the rally: the pulse then counts for the aura line.</summary>
    public bool HasAura { get; private set; }

    /// <summary>The highest strength a row of the data's (not the rally trait) reached in this pulse, for the check line.</summary>
    public float MaxAuraStrength { get; private set; }

    /// <summary>Loads a source's rows for a pulse: <paramref name="own"/> first, then <paramref name="banner"/> (null for none), the strengths grown to <paramref name="aliveSeconds"/>.</summary>
    public void Load(AuraTrait[] own, AuraTrait[]? banner, float aliveSeconds)
    {
        Count = 0;
        Dropped = 0;
        QueryRadius = 0f;
        MaxAuraStrength = 0f;
        HasRally = false;
        HasAura = false;
        Take(own, aliveSeconds);
        if (banner != null)
            Take(banner, aliveSeconds);
        NeedsDistance = false;
        for (var i = 0; i < Count; i++)
            if (_rows[i].Radius < QueryRadius)
                NeedsDistance = true;
    }

    /// <summary>The rows of the loaded source that did not fit under <see cref="AuraLimits.MaxRowsPerPulse"/> and give nothing.</summary>
    public int Dropped { get; private set; }

    public AuraTrait RowAt(int i) => _rows[i];

    public float StrengthAt(int i) => _strength[i];

    /// <summary>True when an ally at this squared distance from the source (metres squared) is inside the row's radius. A distance that is not a number reaches nobody.</summary>
    public bool Reaches(int i, float distanceSquared) => distanceSquared >= 0f && distanceSquared <= _radiusSquared[i];

    /// <summary>True when some loaded row is of this kind.</summary>
    public bool Has(AuraKind kind)
    {
        for (var i = 0; i < Count; i++)
            if (_rows[i].Kind == kind)
                return true;
        return false;
    }

    private void Take(AuraTrait[] rows, float aliveSeconds)
    {
        if (rows.Length > _rows.Length - Count)
            Dropped += rows.Length - (_rows.Length - Count);
        for (var i = 0; i < rows.Length && Count < _rows.Length; i++)
        {
            var row = rows[i];
            _rows[Count] = row;
            var strength = AuraMath.Strength(row, aliveSeconds);
            _strength[Count] = strength;
            _radiusSquared[Count] = row.Radius * row.Radius;
            if (row.Radius > QueryRadius)
                QueryRadius = row.Radius;
            if (row.IsRally)
                HasRally = true;
            else
                HasAura = true;
            if (!row.IsRally && strength > MaxAuraStrength)
                MaxAuraStrength = strength;
            Count++;
        }
    }
}
