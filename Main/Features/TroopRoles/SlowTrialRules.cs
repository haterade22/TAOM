using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TAOM.Features.TroopRoles;

/// <summary>One group of riders in one charge phase: how many were alive and mounted at its end, how many mounts lost the speed written to them, the mean ceiling in metres a second and against the free group's, the forward speed at the
/// charge order and in the last second, the metres moved and the nearest enemy.</summary>
internal sealed record SlowRow(string Phase, int Group, int Alive, int Lost, double Ceiling, double CeilingRatio, double SpeedStart, double SpeedMean, double SpeedTop, double Moved2, double Moved4, double Moved8, double EnemyMin);

/// <summary>What the host reads of one group at one mission tick: the live mounted riders, the mean ceiling of their mounts (<c>GetMaximumForwardUnlimitedSpeed</c>; the engine copies it to the rider, so one value says both), the mean and top forward speed of the mounts,
/// the mean metres moved since the mark, the nearest enemy, and how many of the mounts no longer hold the MountSpeed they had at the enrolment or got from the write.</summary>
internal readonly record struct SlowReading(int Alive, double Ceiling, double Speed, double Top, double Moved, double EnemyMin, int Lost);

/// <summary>What the braking part saw: whether the group galloped clearly over the ceiling it was about to get, whether it kept its riders and its slow in every reading, the nearest enemy, and the milliseconds to the new ceiling (none when it did not come there).</summary>
internal readonly record struct SlowBraking(bool Fast, bool Kept, double EnemyMin, int? Ms);

/// <summary>
/// The arithmetic of the roles_slow probe (#1690, docs/reference/unattended-game-runs.md): sixty mounted riders in four groups of fifteen, whose mounts get a MountSpeed slow of 0, 20, 30 and 50 percent, charge twice (the engine's formation speed limiter on, then off),
/// and the free group is slowed while it gallops. The step measures; it passes when the measurement is complete and valid, never because the slow works. The numbers decide that.
/// </summary>
internal static class SlowTrialRules
{
    internal const string LimiterOff = "limiter_off";
    internal const string LimiterOn = "limiter_on";

    internal const int GroupSize = 15;

    internal static readonly IReadOnlyList<int> Percents = new[] { 0, 20, 30, 50 };

    /// <summary>The percent the free group gets while it gallops, for the braking time.</summary>
    internal const int BrakePercent = 50;

    internal const float HoldSeconds = 4f;

    /// <summary>The hold between the charges: a horse at 14 m/s brakes at 3.5 m/s2, so it stands after 4 s, and the order takes up to half a second to reach its rider.</summary>
    internal const float StopSeconds = 6f;

    /// <summary>The wait after the writes, before the ceilings are read at a stand: the engine computes a mount's ceiling at its next movement step.</summary>
    internal const float RestSeconds = 0.5f;

    /// <summary>A free horse gains speed as 5 times the root of the seconds (v1.5.7), so it needs 8 s for a ceiling of 14 m/s. In 6 s a slow of 20 percent would look like no slow.</summary>
    internal const float ChargeSeconds = 8f;
    internal const float BrakeLimitSeconds = 4f;

    /// <summary>The metres moved are read at each of these seconds of a charge; the speed is read over the last second.</summary>
    internal static readonly IReadOnlyList<float> Marks = new[] { 2f, 4f, 8f };

    internal const float LastSecondSeconds = 1f;

    /// <summary>A group counts in a phase with at least this many riders alive and mounted at its end.</summary>
    internal const int MinRiders = 10;

    /// <summary>A phase counts only when the nearest enemy stayed farther than this many metres.</summary>
    internal const float MinEnemyMetres = 40f;

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;
    internal const float DeploySeconds = SpearsTrialRules.DeploySeconds;

    /// <summary>Real seconds: the wait for the battle, the settling, the longest watch, and a margin for the verdict, in the way the other roles rows give theirs.</summary>
    internal const float BudgetSeconds = 150f;

    private const int PhasesTimesGroups = 8;

    /// <summary>Fewer riders than this leave a group under <see cref="MinRiders"/>, so the step ends at once instead of measuring nothing.</summary>
    internal static int RidersNeeded => Percents.Count * MinRiders;

    /// <summary>The riders are dealt out in turn, so each rank of the line holds men of every group and a group's place is not mixed with its slow.</summary>
    internal static int GroupOf(int order) => order % Percents.Count;

    internal static int PercentOf(int group) => Percents[Math.Max(0, Math.Min(group, Percents.Count - 1))];

    /// <summary>The factor the mount's MountSpeed is multiplied by.</summary>
    internal static float Factor(int percent) => 1f - percent / 100f;

    internal static double Ratio(double ceiling, double free) => double.IsNaN(ceiling) || double.IsNaN(free) || free <= 0d ? double.NaN : ceiling / free;

    internal static double Mean(IReadOnlyCollection<double> values) => values.Count == 0 ? double.NaN : values.Sum() / values.Count;

    internal static double Top(IReadOnlyCollection<double> values) => values.Count == 0 ? double.NaN : values.Max();

    /// <summary>The nearest-rank 95th percentile: the value at rank ceil(0.95 n) of the sorted list.</summary>
    internal static double Percentile95(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0)
            return double.NaN;
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[(int)Math.Ceiling(0.95d * sorted.Count) - 1];
    }

    internal static bool MarkDue(float sinceCharge, int mark) => sinceCharge >= Marks[mark];

    internal static bool InLastSecond(float sinceCharge) => sinceCharge >= ChargeSeconds - LastSecondSeconds;

    /// <summary>How far over its ceiling a speed still counts as at it: the ceiling moves with the slope under the horse and the means carry float residue.</summary>
    internal const double CeilingMargin = 1.05d;

    internal static double BrakeTarget(double ceilingBefore, int percent) => ceilingBefore * Factor(percent);

    /// <summary>True when the group gallops clearly over the ceiling it is about to get. A group that is already there has no braking time to take.</summary>
    internal static bool BrakeFast(double speedBefore, double target) => speedBefore > target * CeilingMargin;

    /// <summary>
    /// True when the write has reached the ceiling (it lost at least half of what the percent takes) and the speed is at that live ceiling. The live one is read, not the ceiling before the write times the factor, because the engine
    /// recomputes it with the slope under the horse. A speed or a ceiling that is no number never is.
    /// </summary>
    internal static bool BrakeReached(double ceilingBefore, SlowReading now, int percent) =>
        now.Ceiling <= ceilingBefore * (1d + Factor(percent)) / 2d && now.Speed <= now.Ceiling * CeilingMargin;

    internal static bool BrakeKept(SlowReading now) => now.Alive >= MinRiders && now.Lost == 0;

    internal static int BrakeMs(float wroteAt, float now) => (int)Math.Round((now - wroteAt) * 1000f);

    /// <summary>Complete and valid: enough riders, no lost slow, the enemy far, and a positive number for what the row is there to say. A comparison with a value that is no number is false.</summary>
    internal static bool RowValid(SlowRow row) =>
        row.Alive >= MinRiders && row.Lost == 0 && EnemyFar(row.EnemyMin) && row.CeilingRatio > 0d && row.SpeedMean > 0d && row.Moved8 > 0d;

    /// <summary>A distance that is no number, or the infinity of a reading with no enemy or no rider, proves nothing.</summary>
    private static bool EnemyFar(double metres) => metres > MinEnemyMetres && !double.IsInfinity(metres);

    /// <summary>The failure of a write that reached no mount: every ratio after it would read 1 and look like a slow without an effect.</summary>
    internal static string NotWritten(int group) => "reason=not-written group=" + Whole(group);

    /// <summary>The first thing that makes the measurement incomplete or invalid, or null. It says nothing about the speeds.</summary>
    internal static string? FirstProblem(IReadOnlyList<SlowRow> rows, int refreshCount, SlowBraking brake)
    {
        if (rows.Count != PhasesTimesGroups)
            return "rows_missing rows=" + rows.Count.ToString(CultureInfo.InvariantCulture);
        var bad = rows.FirstOrDefault(row => !RowValid(row));
        if (bad != null)
            return (bad.Lost > 0 ? "slow_lost" : "row_invalid") + " phase=" + bad.Phase + " group=" + bad.Group.ToString(CultureInfo.InvariantCulture);
        if (!EnemyFar(brake.EnemyMin))
            return "brake_enemy_near";
        if (!brake.Fast)
            return "brake_not_fast";
        if (!brake.Kept)
            return "brake_group_lost";
        return refreshCount <= 0 ? "no_refresh" : null;
    }

    internal static bool Passes(IReadOnlyList<SlowRow> rows, int refreshCount, SlowBraking brake) => FirstProblem(rows, refreshCount, brake) == null;

    internal static string RowLine(SlowRow row) =>
        "[SeatTrial] slow_row phase=" + row.Phase + " group=" + Whole(row.Group) + " percent=" + Whole(PercentOf(row.Group)) + " alive=" + Whole(row.Alive) + " lost=" + Whole(row.Lost)
        + " ceiling=" + Fixed(row.Ceiling, "F2") + " ceiling_ratio=" + Fixed(row.CeilingRatio, "F3") + " speed_start=" + Fixed(row.SpeedStart, "F2")
        + " speed_mean=" + Fixed(row.SpeedMean, "F2") + " speed_top=" + Fixed(row.SpeedTop, "F2")
        + " moved_2s=" + Fixed(row.Moved2, "F1") + " moved_4s=" + Fixed(row.Moved4, "F1") + " moved_8s=" + Fixed(row.Moved8, "F1") + " enemy_min=" + Fixed(row.EnemyMin, "F1");

    internal static string WriteLine(int group, int percent, int written) =>
        "[SeatTrial] slow_write group=" + Whole(group) + " percent=" + Whole(percent) + " written=" + Whole(written);

    /// <summary>The ceiling of a group that stands, against the free group's: at a stand the slope has no part in it, so this is the proof that the write arrived.</summary>
    internal static string RestLine(int group, double ceiling, double freeCeiling) =>
        "[SeatTrial] slow_rest group=" + Whole(group) + " percent=" + Whole(PercentOf(group)) + " ceiling=" + Fixed(ceiling, "F2") + " ceiling_ratio=" + Fixed(Ratio(ceiling, freeCeiling), "F3");

    /// <summary>The last reading's ceiling and speed say what <c>brake_ms=none</c> means: a ceiling near the old one is a write that did not arrive, a speed near the old one over a lower ceiling is a horse that did not brake.</summary>
    internal static string BrakeLine(int percent, double speedBefore, double target, SlowReading last, int? brakeMs) =>
        "[SeatTrial] slow_brake percent=" + Whole(percent) + " speed_before=" + Fixed(speedBefore, "F2") + " target=" + Fixed(target, "F2") + " ceiling=" + Fixed(last.Ceiling, "F2") + " speed=" + Fixed(last.Speed, "F2")
        + " alive=" + Whole(last.Alive) + " lost=" + Whole(last.Lost) + " brake_ms=" + Milliseconds(brakeMs);

    internal static string RefreshLine(IReadOnlyCollection<double> micros) =>
        "[SeatTrial] slow_refresh count=" + Whole(micros.Count) + " mean_us=" + Fixed(Mean(micros), "F1") + " p95_us=" + Fixed(Percentile95(micros), "F1");

    /// <summary>The facts of the step line: <c>why=</c> first when the measurement is not valid, then the counts, the nearest enemy over every phase, the braking time and the refresh.</summary>
    internal static string Facts(IReadOnlyList<SlowRow> rows, int refreshCount, double refreshP95, SlowBraking brake)
    {
        var problem = FirstProblem(rows, refreshCount, brake);
        var enemy = rows.Count == 0 ? double.NaN : Math.Min(rows.Min(row => row.EnemyMin), brake.EnemyMin);
        return (problem == null ? "" : "why=" + problem + " ")
            + "rows=" + Whole(rows.Count) + " valid=" + Whole(rows.Count(RowValid)) + " enemy_min=" + Fixed(enemy, "F1")
            + " brake_ms=" + Milliseconds(brake.Ms) + " refresh_count=" + Whole(refreshCount) + " refresh_p95_us=" + Fixed(refreshP95, "F1");
    }

    private static string Milliseconds(int? value) => value.HasValue ? Whole(value.Value) : "none";

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Fixed(double value, string format) =>
        double.IsNaN(value) || double.IsInfinity(value) ? "nan" : value.ToString(format, CultureInfo.InvariantCulture);
}

/// <summary>What one group's readings of one charge add up to: the latest count alive, the most mounts that had lost their slow, the speed of the first reading, the nearest enemy over the whole charge, the metres at each mark and the means of the last second.</summary>
internal sealed class SlowWatch
{
    private readonly List<double> _ceilings = new();
    private readonly List<double> _speeds = new();
    private readonly List<double> _tops = new();
    private readonly double[] _moved = { double.NaN, double.NaN, double.NaN };
    private int _alive;
    private int _lost;
    private double? _start;
    private double _enemy = double.PositiveInfinity;

    internal double Ceiling => SlowTrialRules.Mean(_ceilings);

    /// <summary>Adds the group's reading taken <paramref name="sinceCharge"/> seconds after the charge order. A distance that is no number stays no number, and so fails the row.</summary>
    internal void Add(SlowReading reading, float sinceCharge)
    {
        _alive = reading.Alive;
        _lost = Math.Max(_lost, reading.Lost);
        _start ??= reading.Speed;
        _enemy = Math.Min(_enemy, reading.EnemyMin);
        for (var mark = 0; mark < _moved.Length; mark++)
        {
            if (double.IsNaN(_moved[mark]) && SlowTrialRules.MarkDue(sinceCharge, mark))
                _moved[mark] = reading.Moved;
        }

        if (!SlowTrialRules.InLastSecond(sinceCharge) || reading.Alive == 0)
            return;
        _ceilings.Add(reading.Ceiling);
        _speeds.Add(reading.Speed);
        _tops.Add(reading.Top);
    }

    internal SlowRow Row(string phase, int group, double freeCeiling) =>
        new(phase, group, _alive, _lost, Ceiling, SlowTrialRules.Ratio(Ceiling, freeCeiling), _start ?? double.NaN, SlowTrialRules.Mean(_speeds), SlowTrialRules.Top(_tops), _moved[0], _moved[1], _moved[2], _enemy);
}
