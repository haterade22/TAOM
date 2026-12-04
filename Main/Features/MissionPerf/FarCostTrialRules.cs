using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using TAOM.Features.LightenTheHost;
using TAOM.Features.TroopRoles;

namespace TAOM.Features.MissionPerf;

internal enum FarCostArm
{
    A,
    S,
    L,
    H30,
    H0,
}

/// <summary>The six native graphics option indices tracked by far_cost.</summary>
internal readonly record struct FarCostOptions(
    int ShadowmapType,
    int AnimationSampling,
    int CharacterDetail,
    int ClothSimulation,
    int Ragdolls,
    int ParticleDetail)
{
    internal bool IsValid =>
        ShadowmapType >= 0 && ShadowmapType <= FarCostTrialRules.MaxShadowmapType
        && AnimationSampling >= 0 && AnimationSampling <= LightenTheHostRules.MaxLevel(HostGraphicsOption.AnimationSampling)
        && CharacterDetail >= 0 && CharacterDetail <= LightenTheHostRules.MaxLevel(HostGraphicsOption.CharacterDetail)
        && ClothSimulation >= 0 && ClothSimulation <= LightenTheHostRules.MaxLevel(HostGraphicsOption.ClothSimulation)
        && Ragdolls >= 0 && Ragdolls <= LightenTheHostRules.MaxLevel(HostGraphicsOption.Ragdolls)
        && ParticleDetail >= 0 && ParticleDetail <= LightenTheHostRules.MaxLevel(HostGraphicsOption.ParticleDetail);
}

/// <summary>Live human soldier counts in the five camera-distance bands: 0 to 15, 15 to 30, 30 to 48, 48 to 66 and over 66 m.</summary>
internal readonly record struct FarCostBands(int Band0To15, int Band15To30, int Band30To48, int Band48To66, int BandOver66)
{
    internal int Total => Band0To15 + Band15To30 + Band30To48 + Band48To66 + BandOver66;

    internal int Beyond30 => Band30To48 + Band48To66 + BandOver66;

    internal string Format() =>
        Band0To15.ToString(CultureInfo.InvariantCulture) + ","
        + Band15To30.ToString(CultureInfo.InvariantCulture) + ","
        + Band30To48.ToString(CultureInfo.InvariantCulture) + ","
        + Band48To66.ToString(CultureInfo.InvariantCulture) + ","
        + BandOver66.ToString(CultureInfo.InvariantCulture);

    internal static FarCostBands Count(IEnumerable<float> distances)
    {
        int b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0;
        foreach (var distance in distances)
        {
            switch (FarCostTrialRules.BandIndex(distance))
            {
                case 0: b0++; break;
                case 1: b1++; break;
                case 2: b2++; break;
                case 3: b3++; break;
                case 4: b4++; break;
            }
        }

        return new FarCostBands(b0, b1, b2, b3, b4);
    }
}

/// <summary>The measured facts of one 8 s window of far_cost after dropping the first 2 s.</summary>
internal readonly record struct FarCostWindowResult(
    FarCostArm Arm,
    int Number,
    int Frames,
    double FrameMeanMs,
    double FrameP95Ms,
    double MainMs,
    double RenderMs,
    double CpuMs,
    FarCostOptions Target,
    FarCostOptions ReadBack,
    int Hidden,
    FarCostBands Bands,
    bool NoChangeOnThisPc = false)
{
    internal bool OptionsMatch => ReadBack == Target;
}

/// <summary>Tracks hidden riders and their mounts by object reference: records each before its first change, drops dead or restored ones, and keeps any whose restore threw.</summary>
internal sealed class FarCostHiddenBook<T> where T : class
{
    private readonly List<T> _hidden = new();
    private readonly HashSet<T> _set = new(ReferenceComparer.Instance);

    internal int Count => _hidden.Count;

    internal void Hide(T item, Action<T> apply)
    {
        if (_set.Add(item))
            _hidden.Add(item);
        apply(item);
    }

    /// <summary>Hides each rider past <paramref name="minDistanceMetres"/> (or all when negative) together with its live mount, returning the hidden rider count.</summary>
    internal int HideWhere(
        IEnumerable<T> riders,
        float minDistanceMetres,
        Func<T, float> distanceOf,
        Func<T, T?> mountOf,
        Action<T> apply)
    {
        var hiddenRiders = 0;
        foreach (var rider in riders)
        {
            if (!FarCostTrialRules.ShouldHide(distanceOf(rider), minDistanceMetres))
                continue;
            Hide(rider, apply);
            var mount = mountOf(rider);
            if (mount != null)
                Hide(mount, apply);
            hiddenRiders++;
        }

        return hiddenRiders;
    }

    internal int RestoreAll(Func<T, bool> isLive, Action<T> restore, Action<T, Exception>? onError = null)
    {
        if (_hidden.Count == 0)
            return 0;

        var remaining = new List<T>();
        for (var i = 0; i < _hidden.Count; i++)
        {
            var item = _hidden[i];
            if (!isLive(item))
            {
                _set.Remove(item);
                continue;
            }

            try
            {
                restore(item);
                _set.Remove(item);
            }
            catch (Exception ex)
            {
                remaining.Add(item);
                onError?.Invoke(item, ex);
            }
        }

        _hidden.Clear();
        _hidden.AddRange(remaining);
        return _hidden.Count;
    }

    private sealed class ReferenceComparer : IEqualityComparer<T>
    {
        internal static readonly ReferenceComparer Instance = new();
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }
}

/// <summary>Pure 8 s window clock: drops the first 2 s, then tallies frame stopwatch durations and engine busy times.</summary>
internal sealed class FarCostWindow
{
    private readonly double _startSeconds;
    private readonly List<double> _frames = new(512);
    private bool _measuring;
    private double _prevSeconds;
    private double _frameSumMs;
    private double _mainSumMs;
    private int _mainCount;
    private double _renderSumMs;
    private int _renderCount;

    internal FarCostWindow(double startSeconds) => _startSeconds = startSeconds;

    internal bool IsMeasuring => _measuring;

    internal int Frames => _frames.Count;

    internal bool Advance(double nowSeconds, double mainBusyMs, double rendererBusyMs)
    {
        if (!FarCostTrialRules.IsFinite(nowSeconds) || !FarCostTrialRules.IsFinite(_startSeconds))
            return true;

        var elapsed = nowSeconds - _startSeconds;
        if (!_measuring)
        {
            if (elapsed >= FarCostTrialRules.WarmupSeconds)
            {
                _measuring = true;
                _prevSeconds = nowSeconds;
            }

            return elapsed >= FarCostTrialRules.WindowSeconds;
        }

        var frameMs = (nowSeconds - _prevSeconds) * 1000.0;
        _prevSeconds = nowSeconds;
        if (frameMs > 0.0 && !double.IsInfinity(frameMs))
        {
            _frames.Add(frameMs);
            _frameSumMs += frameMs;
        }

        if (mainBusyMs > 0.0 && !double.IsInfinity(mainBusyMs))
        {
            _mainSumMs += mainBusyMs;
            _mainCount++;
        }

        if (rendererBusyMs > 0.0 && !double.IsInfinity(rendererBusyMs))
        {
            _renderSumMs += rendererBusyMs;
            _renderCount++;
        }

        return elapsed >= FarCostTrialRules.WindowSeconds;
    }

    internal FarCostWindowResult Finish(
        FarCostArm arm, int number, double cpuStartSeconds, double cpuEndSeconds,
        FarCostOptions target, FarCostOptions readBack, int hidden, FarCostBands bands, bool noChangeOnThisPc = false)
    {
        var count = _frames.Count;
        var meanMs = count > 0 ? _frameSumMs / count : double.NaN;
        var p95Ms = FarCostTrialRules.Percentile95(_frames);
        var mainMs = _mainCount > 0 ? _mainSumMs / _mainCount : double.NaN;
        var renderMs = _renderCount > 0 ? _renderSumMs / _renderCount : double.NaN;
        var cpuMs = FarCostTrialRules.CpuMsPerFrame(cpuStartSeconds, cpuEndSeconds, count);
        return new FarCostWindowResult(arm, number, count, meanMs, p95Ms, mainMs, renderMs, cpuMs, target, readBack, hidden, bands, noChangeOnThisPc);
    }
}

/// <summary>Pure schedule, option targets, distance bands, statistics, line format and pass rule of far_cost.</summary>
internal static class FarCostTrialRules
{
    internal const int Rounds = 5;
    internal const double WindowSeconds = 8.0;
    internal const double WarmupSeconds = 2.0;
    internal const float PictureSettleSeconds = 1f;
    internal const float HideDistanceMetres = 30f;
    internal const float HideAllDistance = -1f;
    internal const int StaticShadowmapType = 1;
    internal const int MaxShadowmapType = 2;
    internal const int PictureArmCount = 5;
    internal const int MinFieldSoldiers = ThousandTrialRules.MinFullFieldSoldiers;
    internal const float BudgetSeconds = 420f;

    internal const string FailureWindows = "windows";
    internal const string FailureField = "field";
    internal const string FailureHidden = "hidden";
    internal const string FailureOptionsReadback = "options-readback";
    internal const string FailureNotRestored = "not-restored";
    internal const string FailurePictures = "pictures";

    internal static readonly IReadOnlyList<FarCostArm> RoundArms = new[]
    {
        FarCostArm.A, FarCostArm.S, FarCostArm.A, FarCostArm.L,
        FarCostArm.A, FarCostArm.H30, FarCostArm.A, FarCostArm.H0,
    };

    internal static readonly IReadOnlyList<FarCostArm> Schedule =
        Enumerable.Repeat(RoundArms, Rounds).SelectMany(r => r).Concat(new[] { FarCostArm.A }).ToArray();

    internal static int TotalWindows => Schedule.Count;

    internal static FarCostOptions TargetOptions(FarCostArm arm, FarCostOptions baseline) => arm switch
    {
        FarCostArm.S => baseline with { ShadowmapType = Math.Min(baseline.ShadowmapType, StaticShadowmapType) },
        FarCostArm.L => baseline with
        {
            AnimationSampling = LowerTo(baseline.AnimationSampling, DefaultLightenLevel(HostGraphicsOption.AnimationSampling)),
            CharacterDetail = LowerTo(baseline.CharacterDetail, DefaultLightenLevel(HostGraphicsOption.CharacterDetail)),
            ClothSimulation = LowerTo(baseline.ClothSimulation, DefaultLightenLevel(HostGraphicsOption.ClothSimulation)),
            Ragdolls = LowerTo(baseline.Ragdolls, DefaultLightenLevel(HostGraphicsOption.Ragdolls)),
            ParticleDetail = LowerTo(baseline.ParticleDetail, DefaultLightenLevel(HostGraphicsOption.ParticleDetail)),
        },
        _ => baseline,
    };

    internal static bool IsNoChangeOnThisPc(FarCostArm arm, FarCostOptions baseline, FarCostOptions target) =>
        (arm == FarCostArm.S || arm == FarCostArm.L) && target == baseline;

    internal static bool IsPictureWindow(int windowIndex)
    {
        if (windowIndex < 0 || windowIndex >= RoundArms.Count)
            return false;
        var arm = RoundArms[windowIndex];
        for (var i = 0; i < windowIndex; i++)
            if (RoundArms[i] == arm)
                return false;
        return true;
    }

    internal static string PictureFile(FarCostArm arm) => "hud_far_cost_" + arm + ".bmp";

    internal static bool ShouldHide(float distance, float minDistanceMetres)
    {
        if (minDistanceMetres < 0f)
            return true;
        return !float.IsNaN(distance) && !float.IsInfinity(distance) && distance > minDistanceMetres;
    }

    internal static int BandIndex(float distance)
    {
        if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0f)
            return -1;
        if (distance < 15f) return 0;
        if (distance < 30f) return 1;
        if (distance < 48f) return 2;
        if (distance < 66f) return 3;
        return 4;
    }

    internal static double Percentile95(IReadOnlyList<double> samples)
    {
        var count = samples.Count;
        if (count == 0)
            return double.NaN;
        var sorted = new double[count];
        for (var i = 0; i < count; i++)
            sorted[i] = samples[i];
        Array.Sort(sorted);
        var rank = (int)Math.Ceiling(0.95 * count);
        return sorted[Math.Max(0, Math.Min(count - 1, rank - 1))];
    }

    internal static double CpuMsPerFrame(double cpuStartSeconds, double cpuEndSeconds, int frames)
    {
        if (frames <= 0 || !IsFinite(cpuStartSeconds) || !IsFinite(cpuEndSeconds))
            return double.NaN;
        var delta = cpuEndSeconds - cpuStartSeconds;
        return delta >= 0.0 ? delta * 1000.0 / frames : double.NaN;
    }

    internal static string WindowLine(FarCostWindowResult r) =>
        "[SeatTrial] far_cost_window step=" + FarCostTrialRows.FarCost
        + " arm=" + r.Arm
        + " number=" + I(r.Number)
        + " frames=" + I(r.Frames)
        + " frame_mean_ms=" + Ms(r.FrameMeanMs)
        + " frame_p95_ms=" + Ms(r.FrameP95Ms)
        + " main_ms=" + Ms(r.MainMs)
        + " render_ms=" + Ms(r.RenderMs)
        + " cpu_ms=" + Ms(r.CpuMs)
        + " shadow_type=" + I(r.ReadBack.ShadowmapType)
        + " anim=" + I(r.ReadBack.AnimationSampling)
        + " char_detail=" + I(r.ReadBack.CharacterDetail)
        + " cloth=" + I(r.ReadBack.ClothSimulation)
        + " ragdolls=" + I(r.ReadBack.Ragdolls)
        + " particle=" + I(r.ReadBack.ParticleDetail)
        + " hidden=" + I(r.Hidden)
        + " bands=" + r.Bands.Format()
        + (r.NoChangeOnThisPc ? NoChangeNote(r.Arm, r.ReadBack) : "");

    internal static string? FirstFailure(
        IReadOnlyList<FarCostWindowResult> results,
        FarCostOptions baseline,
        FarCostOptions afterRestore,
        int hiddenAfter,
        bool picturesExist)
    {
        if (results.Count != TotalWindows || results.Any(r => r.Frames <= 0))
            return FailureWindows;
        if (results.Any(r => r.Bands.Total < MinFieldSoldiers))
            return FailureField;
        if (results.Any(r => (r.Arm == FarCostArm.H0 && r.Hidden <= 0)
            || (r.Arm == FarCostArm.H30 && r.Bands.Beyond30 > 0 && r.Hidden <= 0)))
            return FailureHidden;
        if (results.Any(r => !r.OptionsMatch))
            return FailureOptionsReadback;
        if (afterRestore != baseline || hiddenAfter != 0)
            return FailureNotRestored;
        if (!picturesExist)
            return FailurePictures;
        return null;
    }

    internal static string StepFacts(
        string? failure,
        IReadOnlyList<FarCostWindowResult> results,
        FarCostOptions baseline,
        FarCostOptions afterRestore,
        int hiddenAfter,
        int picturesWritten,
        bool picturesExist,
        int paused) =>
        (failure == null ? "" : "why=" + failure + " ")
        + "windows=" + I(results.Count) + "/" + I(TotalWindows)
        + " options_ok=" + (results.Count == TotalWindows && results.All(r => r.OptionsMatch) ? "1" : "0")
        + " restored=" + (afterRestore == baseline && hiddenAfter == 0 ? "1" : "0")
        + " pictures=" + I(picturesWritten) + "/" + I(PictureArmCount)
        + " pictures_exist=" + (picturesExist ? "1" : "0")
        + " paused=" + I(paused)
        + " hidden_left=" + I(hiddenAfter)
        + " min_field=" + I(results.Count > 0 ? results.Min(r => r.Bands.Total) : 0);

    internal static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static int DefaultLightenLevel(HostGraphicsOption option) =>
        LightenTheHostRules.TargetFromChoice(option, LightenTheHostChoices.DefaultChoice(option));

    private static int LowerTo(int present, int target) =>
        target == LightenTheHostRules.LeaveAsIs ? present : Math.Min(present, target);

    private static string NoChangeNote(FarCostArm arm, FarCostOptions options)
    {
        var details = arm switch
        {
            FarCostArm.S => "shadow_type=" + I(options.ShadowmapType),
            FarCostArm.L => "anim=" + I(options.AnimationSampling)
                + " char_detail=" + I(options.CharacterDetail)
                + " cloth=" + I(options.ClothSimulation)
                + " ragdolls=" + I(options.Ragdolls)
                + " particle=" + I(options.ParticleDetail),
            _ => "",
        };
        return details.Length > 0 ? " no change on this PC (" + details + ")" : " no change on this PC";
    }

    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Ms(double value) => IsFinite(value) ? value.ToString("F2", CultureInfo.InvariantCulture) : "nan";
}
