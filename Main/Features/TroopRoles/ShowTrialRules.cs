using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>The ordered phases of the roles_show step.</summary>
internal enum ShowPhase
{
    Settle,
    OrdersFirst,
    FightFirst,
    Look,
    OrdersSecond,
    FightSecond,
    Done,
}

/// <summary>One living soldier near the hero during the look phase: his side and his distance from the hero in metres.</summary>
internal readonly record struct ShowCandidate(bool IsEnemy, float Distance);

/// <summary>Everything the roles_show step observed, for the verdict and the log line. The step fills it while it runs.</summary>
internal struct ShowSummary
{
    internal bool HeroAlive;
    internal int EffectsMax;
    internal int SeenKindsMask;
    internal float BarSeconds;
    internal float PlateSeconds;
    internal int PlatePictures;
    internal float TargetEffectSeconds;
    internal float TargetDrainSeconds;
    internal int Panel;
    internal bool PanelLeftOpen;
    internal int Pictures;
    internal int Healed;
    internal int AlliesLeft;
    internal int AlliesStart;
    internal int EnemiesLeft;
    internal int EnemiesStart;
}

/// <summary>
/// Pure rules of the roles_show step of the command trial: timings in mission seconds, phase transitions, picture triggers, look-target selection and hysteresis, healing thresholds, effect formatting, the pass rule, and the facts line.
/// </summary>
internal static class ShowTrialRules
{
    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    internal const float DeploySeconds = 4f;

    internal const float OrdersSeconds = 8f;

    internal const float OrdersPictureSeconds = 4f;

    internal const float FightPictureDelaySeconds = 1f;

    internal const float FightAfterPictureSeconds = 25f;

    internal const float FightMaxSeconds = 90f;

    internal const float LookSeconds = 20f;

    internal const float LookNearMetres = 9f;

    internal const float LookKeepMetres = 10f;

    internal const float LookHoldSeconds = 4f;

    internal static readonly IReadOnlyList<float> LookPictureSeconds = new[] { 5f, 11f, 17f };

    /// <summary>How long a due picture of the look waits for a man in focus: less than the last one's distance to the end of the look.</summary>
    internal const float LookPictureWaitSeconds = 2.5f;

    internal const float SecondFightSeconds = 15f;

    internal const float PlateMaxMetres = 10f;

    internal const float HealBelowShare = 0.35f;

    internal const float HealToShare = 0.80f;

    internal const int MinEffectsMax = 2;

    internal const float MinPlateSeconds = 1f;

    internal const int RequiredPanels = 2;

    internal const float MinArmyShare = 0.9f;

    internal const float TurnShare = 3f;

    internal const float TurnMaxRadians = 1.6f;

    /// <summary>The two of the order panel, the one of the fight and those of the look.</summary>
    internal static readonly int RequiredPictures = 3 + LookPictureSeconds.Count;

    /// <summary>Real seconds covering the battle wait (20 s), settle (4 s), two orders phases (16 s mission, up to 64 s real if the order panel slows to a quarter speed), longest fight (90 s), look (20 s), second fight (15 s), and margin.</summary>
    internal const float BudgetSeconds = 250f;

    internal const string FightPicture = "hud_roles_show_fight.bmp";

    internal static string OrdersPicture(int number) => "hud_roles_show_orders_" + Whole(number) + ".bmp";

    internal static string LookPicture(int number) => "hud_roles_show_look_" + Whole(number) + ".bmp";

    /// <summary>The phase for the current elapsed mission seconds: stays in <paramref name="current"/> until its border is reached, then moves to the next phase. A time that is not a number ends the phase.</summary>
    internal static ShowPhase PhaseFor(ShowPhase current, float phaseElapsed, float? fightPictureElapsed = null) => current switch
    {
        ShowPhase.Settle => !(phaseElapsed < DeploySeconds) ? ShowPhase.OrdersFirst : ShowPhase.Settle,
        ShowPhase.OrdersFirst => !(phaseElapsed < OrdersSeconds) ? ShowPhase.FightFirst : ShowPhase.OrdersFirst,
        ShowPhase.FightFirst => !(phaseElapsed < FightMaxSeconds) || (fightPictureElapsed.HasValue && !(phaseElapsed - fightPictureElapsed.Value < FightAfterPictureSeconds)) ? ShowPhase.Look : ShowPhase.FightFirst,
        ShowPhase.Look => !(phaseElapsed < LookSeconds) ? ShowPhase.OrdersSecond : ShowPhase.Look,
        ShowPhase.OrdersSecond => !(phaseElapsed < OrdersSeconds) ? ShowPhase.FightSecond : ShowPhase.OrdersSecond,
        ShowPhase.FightSecond => !(phaseElapsed < SecondFightSeconds) ? ShowPhase.Done : ShowPhase.FightSecond,
        _ => ShowPhase.Done,
    };

    internal static string PhaseName(ShowPhase phase) => phase switch
    {
        ShowPhase.Settle => "deployed",
        ShowPhase.OrdersFirst => "orders",
        ShowPhase.FightFirst => "fight",
        ShowPhase.Look => "look",
        ShowPhase.OrdersSecond => "orders",
        ShowPhase.FightSecond => "fight",
        _ => "done",
    };

    internal static bool OrdersPictureDue(float phaseElapsed, bool taken) => !taken && !(phaseElapsed < OrdersPictureSeconds);

    /// <summary>Tracks when the hero continuously began holding at least <see cref="MinEffectsMax"/> effects; resets to null if the count falls below two before the picture is taken.</summary>
    internal static float? UpdatedTwoEffectsSince(float? since, int currentEffects, float now) =>
        currentEffects >= MinEffectsMax ? (since ?? now) : (float?)null;

    internal static bool FightPictureDue(bool taken, int currentEffects, float? twoSince, float now) =>
        !taken && currentEffects >= MinEffectsMax && twoSince.HasValue && !(now - twoSince.Value < FightPictureDelaySeconds);

    /// <summary>A picture of the look is taken at its time when the plate stands, and waits for the plate at most <see cref="LookPictureWaitSeconds"/> otherwise.</summary>
    internal static bool LookPictureDue(float phaseElapsed, int takenInLook, bool plateStands) =>
        takenInLook >= 0 && takenInLook < LookPictureSeconds.Count && !(phaseElapsed < LookPictureSeconds[takenInLook] + (plateStands ? 0f : LookPictureWaitSeconds));

    /// <summary>The hero needs a formation that fights when he has none, or stands in one of the engine's special ones (the General's after the deployment).</summary>
    internal static bool NeedsFootFormation(int? formationIndex, int regularFormations) => formationIndex == null || formationIndex.Value >= regularFormations;

    /// <summary>The place in <paramref name="formations"/> of the regular formation with the most men on foot, the first of equals; -1 when none has a man on foot.</summary>
    internal static int LargestFootFormation(IReadOnlyList<(int Index, int Foot)> formations, int regularFormations)
    {
        var best = -1;
        for (var i = 0; i < formations.Count; i++)
        {
            if (formations[i].Index < regularFormations && formations[i].Foot > (best < 0 ? 0 : formations[best].Foot))
                best = i;
        }

        return best;
    }

    /// <summary>The place in <paramref name="formations"/> of the last regular formation with no man (Index, Units), where the hero charges alone so the enemy reaches him and not the front rank of a big formation; -1 when every regular one holds men. The engine puts each first-spawned man in the slot of his troop class, so any empty slot is free; the last is chosen.</summary>
    internal static int LoneFormation(IReadOnlyList<(int Index, int Units)> formations, int regularFormations)
    {
        for (var i = formations.Count - 1; i >= 0; i--)
        {
            if (formations[i].Index < regularFormations && formations[i].Units == 0)
                return i;
        }

        return -1;
    }

    /// <summary>Chooses the soldier to look at in the look phase: keeps <paramref name="currentIndex"/> for at least <see cref="LookHoldSeconds"/> while alive and within <see cref="LookKeepMetres"/>, else nearest enemy within <see cref="LookNearMetres"/>, else nearest friend within <see cref="LookNearMetres"/>, else nearest enemy, else -1.</summary>
    internal static int ChooseLookTarget(IReadOnlyList<ShowCandidate> candidates, int currentIndex, float keptSeconds)
    {
        if (currentIndex >= 0 && currentIndex < candidates.Count)
        {
            var currentDistance = candidates[currentIndex].Distance;
            if (IsReal(currentDistance) && currentDistance >= 0f && currentDistance <= LookKeepMetres && IsReal(keptSeconds) && keptSeconds >= 0f && keptSeconds < LookHoldSeconds)
                return currentIndex;
        }

        var bestNearEnemy = -1;
        var bestNearEnemyDistance = float.MaxValue;
        var bestNearFriend = -1;
        var bestNearFriendDistance = float.MaxValue;
        var bestAnyEnemy = -1;
        var bestAnyEnemyDistance = float.MaxValue;
        for (var i = 0; i < candidates.Count; i++)
        {
            var d = candidates[i].Distance;
            if (!IsReal(d) || d < 0f)
                continue;
            if (candidates[i].IsEnemy)
            {
                if (d < bestAnyEnemyDistance)
                {
                    bestAnyEnemyDistance = d;
                    bestAnyEnemy = i;
                }
                if (d <= LookNearMetres && d < bestNearEnemyDistance)
                {
                    bestNearEnemyDistance = d;
                    bestNearEnemy = i;
                }
            }
            else if (d <= LookNearMetres && d < bestNearFriendDistance)
            {
                bestNearFriendDistance = d;
                bestNearFriend = i;
            }
        }

        return bestNearEnemy >= 0 ? bestNearEnemy : bestNearFriend >= 0 ? bestNearFriend : bestAnyEnemy;
    }

    /// <summary>One step of the camera's turn toward the wanted look: it closes <see cref="TurnShare"/> of the gap in a second's worth of steps, never faster than <see cref="TurnMaxRadians"/> a second, so a film shows no jump. A value that is not a number leaves the look as it is.</summary>
    internal static (float Yaw, float Pitch) TurnToward(float yaw, float pitch, float wantedYaw, float wantedPitch, float dt)
    {
        if (!IsReal(yaw) || !IsReal(pitch) || !IsReal(wantedYaw) || !IsReal(wantedPitch) || !IsReal(dt) || dt <= 0f)
            return (yaw, pitch);
        return (yaw + TurnStep(WrapAngle(wantedYaw - yaw), dt), pitch + TurnStep(wantedPitch - pitch, dt));
    }

    private static float TurnStep(float gap, float dt)
    {
        var step = gap * Math.Min(1f, TurnShare * dt);
        var most = TurnMaxRadians * dt;
        return Math.Max(-most, Math.Min(most, step));
    }

    private static float WrapAngle(float angle) => (float)Math.IEEERemainder(angle, 2.0 * Math.PI);

    /// <summary>The seconds of this look that count as held: the state must have held at the last look too, so one lucky look after a long frame counts nothing.</summary>
    internal static float HeldSeconds(bool heldBefore, bool heldNow, float dt) => heldBefore && heldNow ? dt : 0f;

    /// <summary>True when both armies stand with at least <see cref="MinArmyShare"/> of their rosters: a saved battle size that cuts them gives other pictures.</summary>
    internal static bool ArmiesStand(int allies, int enemies) =>
        allies >= MinArmyShare * SeatTrialRoster.ShowPlayer.Sum(g => g.Count) && enemies >= MinArmyShare * SeatTrialRoster.ShowEnemy.Sum(g => g.Count);

    /// <summary>One army has no man left, so no order panel opens and nobody stands near the hero.</summary>
    internal static bool BattleOver(ShowSummary summary) => summary.AlliesLeft <= 0 || summary.EnemiesLeft <= 0;

    internal static bool ShouldHeal(float health, float limit) =>
        IsReal(health) && IsReal(limit) && limit > 0f && health < limit * HealBelowShare;

    internal static float HealedHealth(float limit) => IsReal(limit) && limit > 0f ? limit * HealToShare : 0f;

    internal static bool CountsForPlate(float focusedDistance) =>
        IsReal(focusedDistance) && focusedDistance >= 0f && focusedDistance <= PlateMaxMetres;

    internal static float DeltaSeconds(float previous, float current)
    {
        var dt = current - previous;
        return IsReal(dt) && dt > 0f ? dt : 0f;
    }

    internal static int EffectMaskOf(HeldEffect[] buffer, int count)
    {
        var mask = 0;
        var limit = Math.Min(count, buffer.Length);
        for (var i = 0; i < limit; i++)
        {
            var kind = (int)buffer[i].Kind;
            if (kind >= 0 && kind < HeldEffect.Kinds)
                mask |= 1 << kind;
        }

        return mask;
    }

    internal static int CountKinds(int mask)
    {
        var count = 0;
        for (var i = 0; i < HeldEffect.Kinds; i++)
        {
            if ((mask & (1 << i)) != 0)
                count++;
        }

        return count;
    }

    internal static string FormatKinds(int mask)
    {
        var names = new List<string>(HeldEffect.Kinds);
        for (var i = 0; i < HeldEffect.Kinds; i++)
        {
            if ((mask & (1 << i)) != 0)
                names.Add(KindName((HeldEffectKind)i));
        }

        return names.Count == 0 ? "none" : string.Join("+", names);
    }

    /// <summary>Why the step did not pass, or null. A battle that ended early is the cause of everything that is missing after it, so it stands in for the missing part; one that ended after the last picture is no failure.</summary>
    internal static string? FirstUnmet(ShowSummary summary)
    {
        if (!summary.HeroAlive)
            return "hero-dead";
        var missing = FirstMissing(summary);
        return missing != null && BattleOver(summary) ? "battle-over" : missing;
    }

    private static string? FirstMissing(ShowSummary summary)
    {
        if (summary.EffectsMax < MinEffectsMax)
            return "effects";
        if (!IsReal(summary.PlateSeconds) || summary.PlateSeconds < MinPlateSeconds)
            return "plate";
        if (summary.Panel != RequiredPanels || summary.PanelLeftOpen)
            return "panel";
        if (summary.Pictures != RequiredPictures)
            return "pictures";
        return summary.PlatePictures > 0 ? null : "plate-picture";
    }

    internal static bool Passes(ShowSummary summary) => FirstUnmet(summary) == null;

    internal static string Facts(ShowSummary summary)
    {
        var why = FirstUnmet(summary);
        return (why == null ? "" : "why=" + why + " ")
            + "effects_max=" + Whole(summary.EffectsMax)
            + " kinds=" + FormatKinds(summary.SeenKindsMask)
            + " bar_seconds=" + SeatTrialRules.Num(summary.BarSeconds)
            + " plate_seconds=" + SeatTrialRules.Num(summary.PlateSeconds)
            + " panel=" + Whole(summary.Panel)
            + " pictures=" + Whole(summary.Pictures)
            + " plate_pictures=" + Whole(summary.PlatePictures)
            + " target_effect_seconds=" + SeatTrialRules.Num(summary.TargetEffectSeconds)
            + " target_drain_seconds=" + SeatTrialRules.Num(summary.TargetDrainSeconds)
            + " healed=" + Whole(summary.Healed)
            + " allies=" + Whole(summary.AlliesLeft) + "/" + Whole(summary.AlliesStart)
            + " enemies=" + Whole(summary.EnemiesLeft) + "/" + Whole(summary.EnemiesStart);
    }

    private static string KindName(HeldEffectKind kind) => kind switch
    {
        HeldEffectKind.Bleed => "bleed",
        HeldEffectKind.Poison => "poison",
        HeldEffectKind.Sunder => "sunder",
        HeldEffectKind.Slow => "slow",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private static bool IsReal(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
