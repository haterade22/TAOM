using System;
using System.Collections.Generic;

namespace TAOM.Features.MarshalsWord.Domain;

/// <summary>What a company does on its way or on its ground: Ride to Ruin (walk to a point, fight what comes near) or Keep Watch (hold a point, fight what enters its circle).</summary>
internal enum StanceKind { None, MarchAndFight, Guard }

internal enum StanceState { Marching, Engaging, Returning, Holding, Done }

/// <summary>How far a company reaches: a foot company, a company with riders, or a ranged company (<c>IsRangedFormation</c>).</summary>
internal enum StanceClass { Foot, Riders, Ranged }

/// <summary>What the driver must order for a company this pass.</summary>
internal enum StanceAct { None, Charge, MoveTo }

/// <summary>What the pass proved, for the check line.</summary>
internal enum StanceEvent { None, Engaged, Resumed, Returned }

/// <summary>One company's stance. <c>Target</c> is an enemy key while engaging, else -1; <c>ClearSince</c> is NaN or the mission time its target went out of reach; <c>Left</c> is where it left its road.</summary>
internal readonly record struct StanceEntry(StanceKind Kind, StanceState State, float PointX, float PointY, float PointZ, int Target, double ClearSince, float LeftX, float LeftY)
{
    internal static StanceEntry Begin(StanceKind kind, float x, float y, float z = float.NaN) => new(kind, StanceState.Marching, x, y, z, -1, double.NaN, float.NaN, float.NaN);
}

/// <summary>A company's centre on the ground, whether it stands on its order point, and what it can reach with.</summary>
internal readonly record struct StanceCompanyRead(float X, float Y, bool Arrived, StanceClass Class, float MissileRange, float Z = float.NaN);

/// <summary>An enemy company with units left: <c>Key</c> is team index times 16 plus formation index.</summary>
internal readonly record struct EnemyRead(int Key, float X, float Y, float HalfDepth, int Units);

/// <summary>The order to give: charge an enemy key, or walk to a point.</summary>
internal readonly record struct StanceStep(StanceAct Act, int Target, float X, float Y, float Z = float.NaN)
{
    internal static StanceStep Nothing => new(StanceAct.None, -1, 0f, 0f, float.NaN);

    internal static StanceStep ChargeAt(int target) => new(StanceAct.Charge, target, 0f, 0f, float.NaN);

    internal static StanceStep Walk(float x, float y, float z = float.NaN) => new(StanceAct.MoveTo, -1, x, y, z);
}

internal readonly record struct StanceOutcome(StanceEntry Entry, StanceStep Step, StanceEvent Event);

/// <summary>
/// The pure transitions of the two stances (docs/features/marshal-stances.md). All distances are on the ground plane, and every float gate
/// is a positive requirement, so a value that is not a number never engages and never holds a company in a chase.
/// </summary>
internal static class MarshalStanceRules
{
    /// <summary>How far a company engages, in metres. NaN for a ranged company with no missile range.</summary>
    internal static float EngageRange(StanceCompanyRead company) => company.Class switch
    {
        StanceClass.Riders => MarshalTuning.StanceRiderRange,
        StanceClass.Ranged => Math.Min(MarshalTuning.StanceRangedShare * company.MissileRange, MarshalTuning.StanceRangedCap),
        _ => MarshalTuning.StanceFootRange,
    };

    /// <summary>The ground between a point and an enemy company's near edge, never below zero.</summary>
    internal static float Gap(float x, float y, EnemyRead enemy) => Math.Max(0f, Distance(x, y, enemy.X, enemy.Y) - enemy.HalfDepth);

    /// <summary>The nearest enemy whose gap to the point is within <paramref name="within"/>; ties go to more units, then the lower key.</summary>
    internal static bool TryNearest(IReadOnlyList<EnemyRead> enemies, float x, float y, float within, out EnemyRead found)
    {
        found = default;
        var best = float.PositiveInfinity;
        var any = false;
        foreach (var enemy in enemies)
        {
            var gap = Gap(x, y, enemy);
            if (!(gap <= within))
                continue;
            if (!any || gap < best || (gap == best && (enemy.Units > found.Units || (enemy.Units == found.Units && enemy.Key < found.Key))))
            {
                found = enemy;
                best = gap;
                any = true;
            }
        }

        return any;
    }

    /// <summary>One pass over one company. A stance of kind None or a Done one changes nothing.</summary>
    internal static StanceOutcome Transition(StanceEntry entry, StanceCompanyRead company, IReadOnlyList<EnemyRead> enemies, double now, float guardRadius)
    {
        if (entry.State == StanceState.Done)
            return new StanceOutcome(entry, StanceStep.Nothing, StanceEvent.None);
        return entry.Kind switch
        {
            StanceKind.MarchAndFight => March(entry, company, enemies, now),
            StanceKind.Guard => Guard(entry, company, enemies, guardRadius),
            _ => new StanceOutcome(entry, StanceStep.Nothing, StanceEvent.None),
        };
    }

    private static StanceOutcome March(StanceEntry entry, StanceCompanyRead company, IReadOnlyList<EnemyRead> enemies, double now)
    {
        var range = EngageRange(company);
        if (entry.State == StanceState.Marching)
        {
            if (company.Arrived)
                return new StanceOutcome(entry with { State = StanceState.Done }, StanceStep.Nothing, StanceEvent.None);
            if (!TryNearest(enemies, company.X, company.Y, range, out var near))
                return Stay(entry);
            var engaged = entry with { State = StanceState.Engaging, Target = near.Key, ClearSince = double.NaN, LeftX = company.X, LeftY = company.Y };
            return new StanceOutcome(engaged, Engage(company, near.Key), StanceEvent.Engaged);
        }

        var leash = MarshalTuning.StanceHysteresis * range;
        if (!(Distance(company.X, company.Y, entry.LeftX, entry.LeftY) <= leash))
            return Resume(entry);
        var target = Find(enemies, entry.Target);
        if (target == null)
        {
            if (!TryNearest(enemies, company.X, company.Y, range, out var next))
                return Resume(entry);
            return Retarget(entry, company, next.Key);
        }

        // The target stays while it is inside the leash, even with a nearer enemy: a new target must be inside the reach and the old one outside
        // the leash (1.5 times the reach), so two enemies near the edge cannot swap the target every pass.
        if (Gap(company.X, company.Y, target.Value) <= leash)
            return Stay(entry with { ClearSince = double.NaN });
        if (TryNearest(enemies, company.X, company.Y, range, out var other))
            return Retarget(entry, company, other.Key);
        if (double.IsNaN(entry.ClearSince))
            return Stay(entry with { ClearSince = now });
        return now - entry.ClearSince >= MarshalTuning.StanceResumeSeconds ? Resume(entry) : Stay(entry);
    }

    private static StanceOutcome Guard(StanceEntry entry, StanceCompanyRead company, IReadOnlyList<EnemyRead> enemies, float radius)
    {
        switch (entry.State)
        {
            case StanceState.Marching:
                return company.Arrived ? Stay(entry with { State = StanceState.Holding }) : Stay(entry);
            case StanceState.Holding:
                if (!TryNearest(enemies, entry.PointX, entry.PointY, radius, out var near))
                    return Stay(entry);
                return new StanceOutcome(entry with { State = StanceState.Engaging, Target = near.Key }, Engage(company, near.Key, halt: false), StanceEvent.Engaged);
            case StanceState.Returning:
                return company.Arrived ? new StanceOutcome(entry with { State = StanceState.Holding }, StanceStep.Nothing, StanceEvent.Returned) : Stay(entry);
            default:
                return Defend(entry, company, enemies, radius);
        }
    }

    private static StanceOutcome Defend(StanceEntry entry, StanceCompanyRead company, IReadOnlyList<EnemyRead> enemies, float radius)
    {
        if (!(Distance(company.X, company.Y, entry.PointX, entry.PointY) <= MarshalTuning.StanceStrayFactor * radius))
            return Return(entry);
        var target = Find(enemies, entry.Target);
        if (target == null)
        {
            if (!TryNearest(enemies, entry.PointX, entry.PointY, radius, out var next))
                return Return(entry);
            return Retarget(entry, company, next.Key);
        }

        if (Gap(entry.PointX, entry.PointY, target.Value) <= MarshalTuning.StanceHysteresis * radius)
            return Stay(entry);
        return TryNearest(enemies, entry.PointX, entry.PointY, radius, out var other) ? Retarget(entry, company, other.Key) : Return(entry);
    }

    /// <summary>Takes another enemy as the target: a charge at it, or no order for a ranged company, which shoots what is in range.</summary>
    private static StanceOutcome Retarget(StanceEntry entry, StanceCompanyRead company, int key) =>
        new(entry with { Target = key, ClearSince = double.NaN }, company.Class == StanceClass.Ranged ? StanceStep.Nothing : StanceStep.ChargeAt(key), StanceEvent.None);

    private static StanceStep Engage(StanceCompanyRead company, int key, bool halt = true) =>
        company.Class == StanceClass.Ranged ? (halt ? StanceStep.Walk(company.X, company.Y, company.Z) : StanceStep.Nothing) : StanceStep.ChargeAt(key);

    private static StanceOutcome Resume(StanceEntry entry) =>
        new(entry with { State = StanceState.Marching, Target = -1, ClearSince = double.NaN, LeftX = float.NaN, LeftY = float.NaN }, StanceStep.Walk(entry.PointX, entry.PointY, entry.PointZ), StanceEvent.Resumed);

    private static StanceOutcome Return(StanceEntry entry) =>
        new(entry with { State = StanceState.Returning, Target = -1 }, StanceStep.Walk(entry.PointX, entry.PointY, entry.PointZ), StanceEvent.None);

    private static StanceOutcome Stay(StanceEntry entry) => new(entry, StanceStep.Nothing, StanceEvent.None);

    private static EnemyRead? Find(IReadOnlyList<EnemyRead> enemies, int key)
    {
        foreach (var enemy in enemies)
            if (enemy.Key == key)
                return enemy;
        return null;
    }

    private static float Distance(float ax, float ay, float bx, float by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }
}
