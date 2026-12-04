using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>
/// What each kind of ground does for a squad: a rule for its arm and its role, and on top of it one point where the role data gives its kingdom that ground as a home. The numbers are measured
/// (docs/reviews/the-board-is-set-terrain-debate-2026-12-03.md): a home that also walks faster buys strikes and tilts the kingdoms, and fewer special hexes decide nothing.
/// </summary>
internal static class GroundBook
{
    private const int Cover = 6;
    private const int Hold = 5;
    private const int Ride = 5;
    private const int Mire = 5;
    private const int ClearShot = 4;
    private const int HomePoint = 1;

    /// <summary>One row for each <see cref="HexKind"/>, in its order. <paramref name="traitsOn"/> gives the troop's traits in a battle on that ground.</summary>
    public static IReadOnlyList<GroundEffect> Rows(PieceStats stats, Func<GroundCondition, TroopTraits> traitsOn)
    {
        var plain = traitsOn(GroundCondition.None);
        GroundEffect AtHome(GroundEffect row, params GroundCondition[] names) => Home(row, plain, names.Select(traitsOn).ToList());
        return new[]
        {
            GroundEffect.None,
            AtHome(Wood(stats), GroundCondition.Forest),
            AtHome(Stony(stats), GroundCondition.Mountain, GroundCondition.Snow),
            AtHome(Grass(stats), GroundCondition.Plain, GroundCondition.Steppe),
            AtHome(Marsh(stats), GroundCondition.Swamp),
            AtHome(Barren(stats), GroundCondition.Desert),
            GroundEffect.None,
        };
    }

    private static readonly PieceStats Foot = new() { RoleId = "foot" };

    private static readonly (GroundGroup Group, PieceStats Stats)[] Groups =
    {
        (GroundGroup.Foot, Foot),
        (GroundGroup.BattleLine, Foot with { Call = RoleCall.Watch }),
        (GroundGroup.Shooters, Foot with { Missile = new PieceWeapon(WeaponFamily.Bow, new DamageRoll(1, 6, 0), 5, DamageKind.Pierce) }),
        (GroundGroup.Chargers, Foot with { ChargePercent = 20 }),
        (GroundGroup.Skirmishers, Foot with { SlipsAway = true }),
        (GroundGroup.Riders, Foot with { Mounted = true, ChargePercent = 20 }),
        (GroundGroup.Beasts, Foot with { Beast = true }),
    };

    private static readonly GroundGroup[] FootGroups = { GroundGroup.Foot, GroundGroup.BattleLine, GroundGroup.Shooters, GroundGroup.Chargers, GroundGroup.Skirmishers };

    /// <summary>What a kind of ground does, group by group, for the popup over a hex. Field and rocks have no rows: their words say all.</summary>
    public static IReadOnlyList<GroundNote> Guide(HexKind kind) => kind switch
    {
        HexKind.Wood => Guide(Wood),
        HexKind.Stony => Guide(Stony),
        HexKind.Grass => Guide(Grass),
        HexKind.Marsh => Guide(Marsh),
        HexKind.Barren => Guide(Barren),
        _ => Array.Empty<GroundNote>(),
    };

    /// <summary>
    /// The rows of one rule: <see cref="GroundGroup.All"/> when every group fares alike; else a row for each group that fares otherwise than plain foot, and the row of plain foot with every group
    /// alike to it, first as <see cref="GroundGroup.Foot"/> when it holds all foot and nothing else, last as <see cref="GroundGroup.Others"/> otherwise. No row says "no effect" for plain foot.
    /// </summary>
    internal static IReadOnlyList<GroundNote> Guide(Func<PieceStats, GroundEffect> rule)
    {
        var plain = rule(Foot);
        var alike = Groups.Where(g => rule(g.Stats) == plain).Select(g => g.Group).ToList();
        if (alike.Count == Groups.Length)
            return plain == GroundEffect.None ? Array.Empty<GroundNote>() : new[] { new GroundNote(new[] { GroundGroup.All }, plain) };

        var notes = Groups.Where(g => !alike.Contains(g.Group)).GroupBy(g => rule(g.Stats)).Select(o => new GroundNote(o.Select(g => g.Group).ToArray(), o.Key)).ToList();
        if (plain == GroundEffect.None)
            return notes;
        if (alike.SequenceEqual(FootGroups))
            notes.Insert(0, new GroundNote(new[] { GroundGroup.Foot }, plain));
        else
            notes.Add(new GroundNote(new[] { GroundGroup.Others }, plain));
        return notes;
    }

    private static GroundEffect Wood(PieceStats stats) => new() { Steps = stats.Mounted ? 3 : 2, MissileDefence = stats.Mounted || stats.Beast ? 0 : Cover, StopsCharge = true };

    private static GroundEffect Stony(PieceStats stats) => new() { Steps = 2, MeleeDefence = stats.Call == RoleCall.Watch ? Hold : 0, StopsCharge = true };

    private static GroundEffect Grass(PieceStats stats) => new() { MeleeAttack = stats.Mounted || stats.ChargePercent > 0 ? Ride : 0 };

    private static GroundEffect Marsh(PieceStats stats) => stats.SlipsAway ? GroundEffect.None : new GroundEffect { Steps = stats.Mounted ? 3 : 2, MeleeDefence = -Mire, StopsCharge = true };

    private static GroundEffect Barren(PieceStats stats) => new() { MissileAttack = stats.Missile != null ? ClearShot : 0, MissileDefence = -ClearShot };

    private static GroundEffect Home(GroundEffect row, TroopTraits plain, IReadOnlyList<TroopTraits> here)
    {
        int Point(Func<TroopTraits, float?> read) => here.Any(t => (read(t) ?? 0f) - (read(plain) ?? 0f) > 0f) ? HomePoint : 0;
        var melee = Point(t => t.Might?.MeleePercent);
        var missile = Point(t => t.Might?.MissilePercent);
        var resist = Math.Max(Point(t => t.Resist?.CutPercent), Math.Max(Point(t => t.Resist?.PiercePercent), Point(t => t.Resist?.BluntPercent)));
        var ward = Math.Max(resist, Point(t => t.Resist?.MissilePercent));
        if (melee + missile + ward == 0)
            return row;

        return row with
        {
            Home = true,
            StopsCharge = false,
            MeleeAttack = row.MeleeAttack + melee,
            MissileAttack = row.MissileAttack + missile,
            MeleeDefence = Math.Max(0, row.MeleeDefence) + resist,
            MissileDefence = Math.Max(0, row.MissileDefence) + ward,
        };
    }
}
