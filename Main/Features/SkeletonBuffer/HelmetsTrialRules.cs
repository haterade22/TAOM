using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Core.Validation;
using TAOM.Features.FordsOfWar.Domain;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.SkeletonBuffer;

/// <summary>Live geometry of the deployed 3,000-dwarf field read once after deployment.</summary>
internal readonly record struct HelmetsField(
    int Allies,
    int Enemies,
    float FrontX,
    float FrontY,
    float FrontZ,
    float DirX,
    float DirY,
    float MidX,
    float MidY,
    float MidZ,
    float BackExtent,
    float HalfWidth)
{
    internal int Soldiers => Allies + Enemies;

    internal bool HasArmies =>
        Allies > 0 && Enemies > 0
        && FiniteFloatValidator.IsFinite(FrontX) && FiniteFloatValidator.IsFinite(FrontY) && FiniteFloatValidator.IsFinite(FrontZ)
        && FiniteFloatValidator.IsFinite(DirX) && FiniteFloatValidator.IsFinite(DirY)
        && FiniteFloatValidator.IsFinite(MidX) && FiniteFloatValidator.IsFinite(MidY) && FiniteFloatValidator.IsFinite(MidZ);
}

/// <summary>Horizontal camera placement and look target, resolved to a world <see cref="SeatPose"/> once ground height is read.</summary>
internal readonly record struct HelmetsCameraPlan(float X, float Y, float HeightAboveGround, float LookX, float LookY, float LookZ);

/// <summary>What the 90-second battle watch measured for one helmets step.</summary>
internal readonly record struct HelmetsWatch(
    FrameTally Frames,
    int SoldiersStart,
    int SoldiersPeak,
    float SoldiersMean,
    int AlliesLeft,
    int EnemiesLeft,
    float WatchedSeconds,
    bool EndedByWipe,
    int Pictures,
    int PauseSeconds = 0);

/// <summary>
/// Pure geometry, timing, pass rule, and fact formatting for <c>helmets_full_off</c> and <c>helmets_full</c> (#1728).
/// </summary>
internal static class HelmetsTrialRules
{
    /// <summary>Host Size Limit dropdown index 1 = 4,080 agent slots (AgentCapacityChoice.CapacityFor(1)).</summary>
    internal const int AgentCapacityIndex = 1;

    /// <summary>Large Battles slot cap for the 3,000-dwarf battle, leaving room for the hero and reserve.</summary>
    internal const int LargeBattleSlots = 3400;

    /// <summary>Minimum live soldiers on the field at deployment end; below this the battle size held soldiers back.</summary>
    internal const int MinStartSoldiers = 2900;

    /// <summary>Real seconds after deployment ends before reading the deployed formations.</summary>
    internal const float DeploySeconds = 6f;

    /// <summary>Real seconds to hold each camera placement before taking its picture.</summary>
    internal const float CameraSettleSeconds = 1.5f;

    /// <summary>Real seconds to wait after a screenshot before moving the camera or resuming FPS timing.</summary>
    internal const float PictureSettleSeconds = 1f;

    /// <summary>Real seconds the armies fight after the Charge order.</summary>
    internal const float WatchLimitSeconds = 90f;

    /// <summary>Real seconds to hold the Escape-menu-equivalent battle pause in helmets_full, past the watchdog's last 40 s step.</summary>
    internal const float PauseSeconds = 65f;

    /// <summary>Real seconds between live soldier count reads during the fight.</summary>
    internal const float ReadEverySeconds = 1f;

    /// <summary>Step timeout budget in real seconds.</summary>
    internal const float BudgetSeconds = 305f;

    /// <summary>Distance in front of the player's first row for the close-up picture.</summary>
    internal const float FrontDistanceMetres = 12f;

    /// <summary>Camera height above ground for the front close-up (head height, matching SeatCameraMath.MinHeight).</summary>
    internal const float FrontHeadHeightMetres = 1.5f;

    /// <summary>Target height above the front row's feet for the close-up look point.</summary>
    internal const float FrontLookHeightMetres = 1.4f;

    /// <summary>Camera height above ground for the whole-field overview.</summary>
    internal const float HighHeightMetres = 40f;

    internal static readonly float[] FightPictureSeconds = { 30f, 60f };
    internal static readonly string[] FightPictureTags = { "fight_1", "fight_2" };

    private const float FrontRowBandMetres = 2f;
    private const float MinPitch = -0.35f;
    private const float MaxPitch = 1.45f;

    /// <summary>Computes the front-row centre, facing vector, and field extents from live soldier positions.</summary>
    internal static HelmetsField Summarize(IReadOnlyList<Vec3f> allies, IReadOnlyList<Vec3f> enemies, int alliesTotal, int enemiesTotal)
    {
        if (allies.Count == 0 || enemies.Count == 0 || alliesTotal <= 0 || enemiesTotal <= 0)
            return new HelmetsField(alliesTotal, enemiesTotal, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN);

        var allyCentre = Mean(allies);
        var enemyCentre = Mean(enemies);
        var dx = enemyCentre.X - allyCentre.X;
        var dy = enemyCentre.Y - allyCentre.Y;
        var len = (float)Math.Sqrt(dx * dx + dy * dy);
        var dirX = len >= 1e-3f ? dx / len : 0f;
        var dirY = len >= 1e-3f ? dy / len : 1f;
        var perpX = dirY;
        var perpY = -dirX;

        var maxProj = float.NegativeInfinity;
        for (var i = 0; i < allies.Count; i++)
        {
            var p = (allies[i].X - allyCentre.X) * dirX + (allies[i].Y - allyCentre.Y) * dirY;
            if (p > maxProj)
                maxProj = p;
        }

        double frontX = 0, frontY = 0, frontZ = 0;
        var frontCount = 0;
        for (var i = 0; i < allies.Count; i++)
        {
            var p = (allies[i].X - allyCentre.X) * dirX + (allies[i].Y - allyCentre.Y) * dirY;
            if (p >= maxProj - FrontRowBandMetres)
            {
                frontX += allies[i].X;
                frontY += allies[i].Y;
                frontZ += allies[i].Z;
                frontCount++;
            }
        }

        var total = allies.Count + enemies.Count;
        double sumX = 0, sumY = 0, sumZ = 0;
        for (var i = 0; i < allies.Count; i++) { sumX += allies[i].X; sumY += allies[i].Y; sumZ += allies[i].Z; }
        for (var i = 0; i < enemies.Count; i++) { sumX += enemies[i].X; sumY += enemies[i].Y; sumZ += enemies[i].Z; }
        var midX = (float)(sumX / total);
        var midY = (float)(sumY / total);
        var midZ = (float)(sumZ / total);

        var minAlong = float.PositiveInfinity;
        var minAcross = float.PositiveInfinity;
        var maxAcross = float.NegativeInfinity;
        Extend(allies, midX, midY, dirX, dirY, perpX, perpY, ref minAlong, ref minAcross, ref maxAcross);
        Extend(enemies, midX, midY, dirX, dirY, perpX, perpY, ref minAlong, ref minAcross, ref maxAcross);

        return new HelmetsField(
            alliesTotal,
            enemiesTotal,
            (float)(frontX / frontCount),
            (float)(frontY / frontCount),
            (float)(frontZ / frontCount),
            dirX,
            dirY,
            midX,
            midY,
            midZ,
            Math.Max(0f, -minAlong),
            0.5f * (maxAcross - minAcross));
    }

    /// <summary>Camera plan ~12 m in front of the player's front row at head height, looking back at the front row.</summary>
    internal static HelmetsCameraPlan FrontPlan(HelmetsField field) => new(
        field.FrontX + FrontDistanceMetres * field.DirX,
        field.FrontY + FrontDistanceMetres * field.DirY,
        FrontHeadHeightMetres,
        field.FrontX,
        field.FrontY,
        field.FrontZ + FrontLookHeightMetres);

    /// <summary>Camera plan 40 m above ground behind the rear edge of the field, looking toward the centre of both armies.</summary>
    internal static HelmetsCameraPlan HighPlan(HelmetsField field)
    {
        var backOff = Clamp(field.BackExtent + Math.Max(30f, field.HalfWidth * 0.65f), 55f, 140f);
        return new HelmetsCameraPlan(
            field.MidX - backOff * field.DirX,
            field.MidY - backOff * field.DirY,
            HighHeightMetres,
            field.MidX,
            field.MidY,
            field.MidZ);
    }

    internal static SeatPose FrontPose(HelmetsCameraPlan plan, float groundZ, float fallbackZ) =>
        PoseFor(plan, FiniteFloatValidator.IsFinite(groundZ) ? groundZ : fallbackZ);

    internal static SeatPose HighPose(HelmetsCameraPlan plan, float groundZ, float fallbackZ) =>
        PoseFor(plan, FiniteFloatValidator.IsFinite(groundZ) ? groundZ : fallbackZ);

    /// <summary>Name of a picture taken by a helmets step, converted to PNG by run_fords_autorun.py.</summary>
    internal static string PictureFile(string stepName, string tag) => "hud_" + stepName + "_" + tag + ".bmp";

    /// <summary>Whole completed seconds of a battle pause, returning 0 for non-finite or non-positive spans.</summary>
    internal static int WholePauseSeconds(float elapsedSeconds)
    {
        if (!FiniteFloatValidator.IsFinite(elapsedSeconds) || !(elapsedSeconds > 0f))
            return 0;
        return elapsedSeconds >= int.MaxValue ? int.MaxValue : (int)elapsedSeconds;
    }

    internal static bool WatchIsOver(float watchedSeconds, int alliesLeft, int enemiesLeft) =>
        !(watchedSeconds < WatchLimitSeconds) || alliesLeft <= 0 || enemiesLeft <= 0;

    internal static string? FirstUnmet(HelmetsWatch watch)
    {
        if (watch.SoldiersStart < MinStartSoldiers)
            return "field";
        if (!(watch.Frames.Frames > 0))
            return "frames";
        return null;
    }

    internal static bool Passes(HelmetsWatch watch) => FirstUnmet(watch) == null;

    internal static string Facts(bool budgetEnabled, bool stallSamplerEnabled, HelmetsWatch watch)
    {
        var f = watch.Frames;
        var why = FirstUnmet(watch);
        return (why == null ? "" : "why=" + why + " ")
            + "helmet_fit=" + (budgetEnabled ? "on" : "off")
            + " soldiers_start=" + Whole(watch.SoldiersStart)
            + " soldiers_peak=" + Whole(watch.SoldiersPeak)
            + " soldiers_mean=" + Num(watch.SoldiersMean)
            + " allies_left=" + Whole(watch.AlliesLeft)
            + " enemies_left=" + Whole(watch.EnemiesLeft)
            + " frames=" + Whole(f.Frames)
            + " fps=" + Num(f.FramesPerSecond)
            + " frame_mean_ms=" + Num(f.MeanMs)
            + " frame_p95_ms=" + Num(f.ShareMarkMs(0.95f))
            + " frame_slowest_ms=" + Num(f.SlowestMs)
            + " watched=" + Num(watch.WatchedSeconds)
            + " ended=" + (watch.EndedByWipe ? "wipe" : "time")
            + " pictures=" + Whole(watch.Pictures)
            + " pause_seconds=" + Whole(Math.Max(0, watch.PauseSeconds))
            + " stall_sampler=" + (stallSamplerEnabled ? "on" : "off");
    }

    private static SeatPose PoseFor(HelmetsCameraPlan plan, float groundZ)
    {
        var z = groundZ + plan.HeightAboveGround;
        var lookX = plan.LookX - plan.X;
        var lookY = plan.LookY - plan.Y;
        var lookZ = plan.LookZ - z;
        var horiz = Math.Sqrt(lookX * lookX + lookY * lookY);
        var yaw = horiz < 1e-4 ? 0f : (float)Math.Atan2(-lookX, lookY);
        var pitch = Clamp((float)Math.Atan2(-lookZ, horiz), MinPitch, MaxPitch);
        return new SeatPose(plan.X, plan.Y, z, yaw, pitch);
    }

    private static Vec3f Mean(IReadOnlyList<Vec3f> points)
    {
        double x = 0, y = 0, z = 0;
        for (var i = 0; i < points.Count; i++)
        {
            x += points[i].X;
            y += points[i].Y;
            z += points[i].Z;
        }

        return new Vec3f((float)(x / points.Count), (float)(y / points.Count), (float)(z / points.Count));
    }

    private static void Extend(IReadOnlyList<Vec3f> points, float midX, float midY, float dirX, float dirY, float perpX, float perpY,
        ref float minAlong, ref float minAcross, ref float maxAcross)
    {
        for (var i = 0; i < points.Count; i++)
        {
            var rx = points[i].X - midX;
            var ry = points[i].Y - midY;
            var along = rx * dirX + ry * dirY;
            var across = rx * perpX + ry * perpY;
            if (along < minAlong) minAlong = along;
            if (across < minAcross) minAcross = across;
            if (across > maxAcross) maxAcross = across;
        }
    }

    private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;

    private static string Num(float value) => SeatTrialRules.Num(value);

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
