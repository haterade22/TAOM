using System;
using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>One weapon of a troop's battle gear, as the engine's item says it.</summary>
internal sealed record WeaponFacts(WeaponFamily Family, int WeaponClassId, DamageKind Kind);

/// <summary>What the board needs from a troop's own record. An adapter reads it from the engine once; nothing here names an engine type.</summary>
internal sealed record TroopFacts
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public string CultureId { get; init; } = "";

    public int RaceId { get; init; } = -1;

    public int Level { get; init; } = 1;

    public bool Mounted { get; init; }

    public bool HasShield { get; init; }

    /// <summary>The sum of the four armour values of the body.</summary>
    public int ArmourSum { get; init; }

    public IReadOnlyList<WeaponFacts> Weapons { get; init; } = Array.Empty<WeaponFacts>();
}
