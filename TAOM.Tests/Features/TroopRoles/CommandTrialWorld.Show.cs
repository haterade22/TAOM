using System;
using System.Collections.Generic;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

// Stand-in host for the roles_show step: drives player effects, hero health drain and healing, the hero on the AI or on the player, the looks, and the distance of the man in focus.
internal sealed partial class CommandTrialWorld
{
    internal float ShowHeroHealthLimit = 120f;
    internal float ShowHeroHealthValue = 120f;
    internal float ShowHeroDamagePerSecond = 8f;
    internal float? ShowKillHeroAtChargeSeconds;
    internal float ShowFocusedDistance = 5f;
    internal Func<float, (bool Lasting, bool Drain)> ShowFocusedHoldsByTime = _ => (false, false);
    internal bool ShowThrowInLook;
    internal int ShowThrowsInEndFight;
    internal Func<float, float>? ShowFocusedDistanceByTime;
    internal string? ShowRefusal;
    internal bool ShowHeroOnAi;
    internal int ShowFightLooks;
    internal int ShowFriendLooks;
    internal int ShowResetLookTargetCalls;
    internal int ShowEnsureFormationCalls;
    internal int ShowHealCalls;
    internal int ShowReadsOutsideTheMissionTick;
    internal readonly List<string> ShowControllerLog = new();
    internal readonly List<float> ShowControllerTimes = new();
    internal readonly List<float> ShowHealValues = new();

    internal Func<float, HeldEffectKind[]> ShowEffectsByChargeSecond = since =>
    {
        if (since < 3f)
            return Array.Empty<HeldEffectKind>();
        if (since < 6f)
            return new[] { HeldEffectKind.Bleed };
        return new[] { HeldEffectKind.Bleed, HeldEffectKind.Sunder };
    };

    private float _showHealthAt;

    public int ReadPlayerEffects(HeldEffect[] into)
    {
        if (!InMissionTick)
            ShowReadsOutsideTheMissionTick++;
        var kinds = SinceCharge > 0f ? ShowEffectsByChargeSecond(SinceCharge) : Array.Empty<HeldEffectKind>();
        var count = Math.Min(kinds.Length, into.Length);
        for (var i = 0; i < count; i++)
            into[i] = new HeldEffect(kinds[i], 5f, 4f);
        return count;
    }

    public (float Health, float Limit) ShowHeroHealth()
    {
        if (!InMissionTick)
            ShowReadsOutsideTheMissionTick++;
        if (SinceCharge > 0f)
        {
            var dt = _showHealthAt > 0f ? Math.Max(0f, Time - _showHealthAt) : 0f;
            _showHealthAt = Time;
            ShowHeroHealthValue = Math.Max(1f, ShowHeroHealthValue - ShowHeroDamagePerSecond * dt);
            if (ShowKillHeroAtChargeSeconds.HasValue && SinceCharge >= ShowKillHeroAtChargeSeconds.Value)
                HeroPresent = false;
        }

        return HeroPresent ? (ShowHeroHealthValue, ShowHeroHealthLimit) : (float.NaN, float.NaN);
    }

    public void ShowHealHero(float health)
    {
        Note("show-heal");
        ShowHealCalls++;
        ShowHealValues.Add(health);
        ShowHeroHealthValue = health;
    }

    public void ShowEnsureHeroFootFormation()
    {
        Note("show-ensure-formation");
        ShowEnsureFormationCalls++;
    }

    public string? ShowBeginHeroFight()
    {
        Note("show-hero-ai");
        if (ShowRefusal != null)
            return ShowRefusal;
        ShowHeroOnAi = true;
        NoteController("AI");
        return null;
    }

    public void ShowEndHeroFight()
    {
        Note("show-hero-player");
        if (ShowThrowsInEndFight > 0)
        {
            ShowThrowsInEndFight--;
            throw new InvalidOperationException("return failed");
        }

        ShowHeroOnAi = false;
        NoteController("Player");
    }

    private void NoteController(string controller)
    {
        ShowControllerLog.Add(controller);
        ShowControllerTimes.Add(Time);
    }

    public void ShowLook(float now, float dt, bool enemiesOnly)
    {
        if (!InMissionTick)
            ShowReadsOutsideTheMissionTick++;
        if (ShowThrowInLook)
            throw new InvalidOperationException("look failed");
        if (enemiesOnly)
            ShowFightLooks++;
        else
            ShowFriendLooks++;
    }

    public void ShowResetLookTarget() => ShowResetLookTargetCalls++;

    public float ShowFocusedManDistance()
    {
        if (!InMissionTick)
            ShowReadsOutsideTheMissionTick++;
        if (ShowHeroOnAi)
            return float.NaN;
        return ShowFocusedDistanceByTime?.Invoke(Time) ?? ShowFocusedDistance;
    }

    public (bool Lasting, bool Drain) ShowFocusedManHolds()
    {
        if (!InMissionTick)
            ShowReadsOutsideTheMissionTick++;
        return ShowHeroOnAi ? (false, false) : ShowFocusedHoldsByTime(Time);
    }
}
