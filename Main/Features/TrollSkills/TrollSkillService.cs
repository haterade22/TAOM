using System;
using System.Collections.Generic;
using TAOM.Core.Validation;

namespace TAOM.Features.TrollSkills;

/// <summary>The four skills on the skill key; the Stomp is not one of them, it rides the kick.</summary>
public enum TrollSkillKind
{
    Roar = 0,
    SlamOverhead = 1,
    SlamLeft = 2,
    SlamRight = 3,
}

/// <summary>Why a skill cannot start now, or <see cref="Ready"/>.</summary>
public enum TrollSkillReadiness
{
    Ready,
    FeatureOff,
    NoClip,
    Busy,
    OnCooldown,
}

/// <summary>What the stomp action needs this tick.</summary>
public enum TrollStompStep
{
    /// <summary>Nothing: the clip plays on, or has not shown yet.</summary>
    Wait,

    /// <summary>The foot lands: deliver the ring, once.</summary>
    Land,

    /// <summary>Something replaced the clip before its end: start it again at the progress it had reached.</summary>
    Resume,

    /// <summary>The stomp is over.</summary>
    End,
}

/// <summary>What one skill does, read from the config once.</summary>
public sealed class TrollSkillSpec
{
    public TrollSkillKind Kind { get; set; }
    public bool Enabled { get; set; }
    public string Action { get; set; } = "";
    public float CooldownSeconds { get; set; }
    public float ImpactProgress { get; set; }
    public float ForwardOffset { get; set; }
    public float SideOffset { get; set; }
    public float Radius { get; set; }
    public int Damage { get; set; }
    public bool KnockDown { get; set; }
    public int MaxTargets { get; set; }
    public bool IsRoar => Kind == TrollSkillKind.Roar;
}

/// <summary>One troll's skill clock. Held by the mission side, changed only through <see cref="TrollSkillService"/>.</summary>
public sealed class TrollSkillState
{
    internal readonly float[] LastUsed = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
    internal float LastAny = float.NegativeInfinity;

    /// <summary>The skill whose clip is playing and has not yet landed, or null.</summary>
    public TrollSkillKind? Running { get; internal set; }
    public float StartedAt { get; internal set; }

    /// <summary>The engine has shown the skill's action on the troll at least once.</summary>
    public bool SeenAction { get; set; }

    internal bool WasKicking;
    internal bool StompDelivered;

    /// <summary>The stomp action is playing (or was just started) and has not ended.</summary>
    public bool StompPlaying { get; internal set; }

    /// <summary>The furthest progress the stomp action was seen at, where a cut stomp starts again.</summary>
    public float StompProgress { get; internal set; }

    internal float StompStartedAt;
    internal bool StompSeen;
    internal bool StompLanded;

    /// <summary>The kick that started this stomp has not been seen to end yet, so it cannot start another.</summary>
    internal bool KickHeld;

    /// <summary>When the AI last weighed a skill for this troll.</summary>
    public float LastAiDecision { get; set; } = float.NegativeInfinity;
}

/// <summary>
/// Every Troll Skills decision, floats in and no TaleWorlds types (ADR-007): who has skills, which skill a key press means,
/// the cooldowns, when a kick's stomp lands, where an area blow's ring lies, whom it strikes and what the AI picks. A NaN or
/// an infinity fails closed.
/// </summary>
public sealed class TrollSkillService
{
    public static readonly TrollSkillKind[] AllKinds =
    {
        TrollSkillKind.Roar, TrollSkillKind.SlamOverhead, TrollSkillKind.SlamLeft, TrollSkillKind.SlamRight,
    };

    /// <summary>The stomp action may show a frame late; after this long "never shown" means it never started.</summary>
    private const float StompStartGraceSeconds = 0.5f;

    /// <summary>Past this progress a clip that is no longer the troll's action has ended by itself.</summary>
    private const float StompEndProgress = 0.93f;

    /// <summary>No stomp is held longer than this, whatever the clip's length (the shipped one is 3.4 s).</summary>
    private const float StompMaxSeconds = 8f;

    private readonly ITrollSkillsSettingsProvider _settings;
    private readonly TrollSkillsConfig _config;
    private readonly HashSet<string> _monsterIds;
    private readonly HashSet<string> _immuneIds;
    private readonly TrollSkillSpec[] _specs;

    public TrollSkillService(ITrollSkillsConfigProvider configProvider, ITrollSkillsSettingsProvider settings)
    {
        _settings = settings;
        _config = configProvider.GetConfig();
        _monsterIds = new HashSet<string>(_config.MonsterIds ?? new List<string>(), StringComparer.Ordinal);
        _immuneIds = new HashSet<string>(_config.KnockdownImmuneMonsterIds ?? new List<string>(), StringComparer.Ordinal);
        _specs = new[]
        {
            FromRoar(_config.Roar ?? new TrollRoarConfig()),
            FromSlam(TrollSkillKind.SlamOverhead, _config.SlamOverhead ?? new TrollSlamConfig()),
            FromSlam(TrollSkillKind.SlamLeft, _config.SlamLeft ?? new TrollSlamConfig()),
            FromSlam(TrollSkillKind.SlamRight, _config.SlamRight ?? new TrollSlamConfig()),
        };
    }

    public TrollSkillsConfig Config => _config;

    public bool SkillsEnabled => _settings.SkillsEnabled;

    public bool StompEnabled => _settings.StompEnabled;

    public bool AiEnabled => _config.Ai.Enabled && _settings.SkillsEnabled;

    /// <summary>True for a Monster that stomps and has skills: the battle trolls, never a settlement or child Monster.</summary>
    public bool IsSkillTroll(string? monsterId) => monsterId != null && _monsterIds.Contains(monsterId);

    public bool IsKnockdownImmune(string? monsterId) => monsterId != null && _immuneIds.Contains(monsterId);

    public TrollSkillSpec Spec(TrollSkillKind kind) => _specs[(int)kind];

    /// <summary>
    /// The skill a press of the skill key means, from the player's movement input: back is the Roar, left and right are the
    /// one-fist slams, forward or nothing is the overhead slam. Back wins over a strafe.
    /// </summary>
    public TrollSkillKind KindForInput(float strafe, float forward)
    {
        if (forward < -0.5f)
            return TrollSkillKind.Roar;
        if (strafe < -0.5f)
            return TrollSkillKind.SlamLeft;
        return strafe > 0.5f ? TrollSkillKind.SlamRight : TrollSkillKind.SlamOverhead;
    }

    public float CooldownRemaining(TrollSkillState state, TrollSkillKind kind, float now)
    {
        float own = state.LastUsed[(int)kind] + Spec(kind).CooldownSeconds - now;
        float shared = state.LastAny + _config.SharedCooldownSeconds - now;
        float remaining = Math.Max(own, shared);
        return remaining > 0f ? remaining : 0f;
    }

    /// <summary>
    /// <paramref name="hasClip"/>: the troll's action set binds a clip to the skill's action. <paramref name="busy"/>: struck,
    /// falling or mid-attack. A clock that is not a finite number reads as on cooldown.
    /// </summary>
    public TrollSkillReadiness Readiness(TrollSkillState state, TrollSkillKind kind, float now, bool hasClip, bool busy)
    {
        if (!_settings.SkillsEnabled || !Spec(kind).Enabled)
            return TrollSkillReadiness.FeatureOff;
        if (!hasClip)
            return TrollSkillReadiness.NoClip;
        if (busy || state.Running.HasValue || state.StompPlaying)
            return TrollSkillReadiness.Busy;
        return FiniteFloatValidator.IsFinite(now) && CooldownRemaining(state, kind, now) <= 0f
            ? TrollSkillReadiness.Ready
            : TrollSkillReadiness.OnCooldown;
    }

    /// <summary>Stamps the cooldowns at the start: a skill cut short before its impact still spends them.</summary>
    public void NoteStarted(TrollSkillState state, TrollSkillKind kind, float now)
    {
        state.LastUsed[(int)kind] = now;
        state.LastAny = now;
        state.Running = kind;
        state.StartedAt = now;
        state.SeenAction = false;
    }

    public void NoteFinished(TrollSkillState state)
    {
        state.Running = null;
        state.SeenAction = false;
    }

    public bool HasReachedImpact(TrollSkillKind kind, float progress)
        => FiniteFloatValidator.IsFinite(progress) && progress >= Spec(kind).ImpactProgress;

    /// <summary>
    /// Tells the state what the troll's channels show, every tick: a kick that is over frees the next kick to start a stomp.
    /// </summary>
    public void NoteKick(TrollSkillState state, bool inKick, bool inKickFollowUp)
    {
        if (!inKick && !inKickFollowUp)
            state.KickHeld = false;
    }

    /// <summary>
    /// True when the engine's kick is to be replaced by the stomp action now: the kick has just started, the troll's set has
    /// the stomp clip, no stomp is playing (it cannot restart mid-clip) and this kick has not started one already (the
    /// replacement cannot loop on a kick the engine keeps showing).
    /// </summary>
    public bool ShouldReplaceKick(TrollSkillState state, bool inKick, bool hasStompClip)
        => inKick && hasStompClip && _settings.StompEnabled && !state.StompPlaying && !state.KickHeld;

    public void NoteStompStarted(TrollSkillState state, float now)
    {
        state.StompPlaying = true;
        state.StompStartedAt = now;
        state.StompSeen = false;
        state.StompLanded = false;
        state.StompProgress = 0f;
        state.KickHeld = true;
    }

    /// <summary>
    /// One tick of a playing stomp action. <paramref name="ours"/>: the troll's channel 0 shows the stomp action.
    /// <paramref name="canHold"/>: the troll is alive and not falling. The ring lands once, at the impact progress. A clip
    /// that something replaced before its end is resumed while <c>stomp.uninterruptible</c> is on; one past
    /// <see cref="StompEndProgress"/>, older than <see cref="StompMaxSeconds"/> or never shown has ended.
    /// </summary>
    public TrollStompStep StompStep(TrollSkillState state, bool ours, float progress, float now, bool canHold)
    {
        if (!state.StompPlaying)
            return TrollStompStep.End;

        bool timedOut = !FiniteFloatValidator.IsFinite(now) || now < state.StompStartedAt || now - state.StompStartedAt > StompMaxSeconds;
        if (ours && !timedOut)
        {
            state.StompSeen = true;
            if (FiniteFloatValidator.IsFinite(progress) && progress > state.StompProgress)
                state.StompProgress = progress;
            if (state.StompLanded || state.StompProgress < _config.Stomp.ImpactProgress)
                return TrollStompStep.Wait;

            state.StompLanded = true;
            return TrollStompStep.Land;
        }

        bool waitingToShow = !state.StompSeen && !timedOut && now - state.StompStartedAt <= StompStartGraceSeconds;
        if (waitingToShow)
            return TrollStompStep.Wait;

        bool cutShort = state.StompSeen && !timedOut && canHold && _config.Stomp.Uninterruptible && state.StompProgress < StompEndProgress;
        if (cutShort)
            return TrollStompStep.Resume;

        state.StompPlaying = false;
        return TrollStompStep.End;
    }

    /// <summary>
    /// Without a stomp action (a set that binds no clip to it), the stomp rides the engine's kick. True on the one tick it
    /// lands: when the kick action's progress reaches the impact, or when the engine moves the troll from the kick to its
    /// follow-up (continue or hit) first, whichever comes sooner. One stomp a kick.
    /// </summary>
    public bool StompLands(TrollSkillState state, bool inKick, bool inKickFollowUp, float kickProgress)
    {
        if (!inKick && !inKickFollowUp)
        {
            state.WasKicking = false;
            state.StompDelivered = false;
            return false;
        }

        bool reachedImpact = inKick && FiniteFloatValidator.IsFinite(kickProgress) && kickProgress >= _config.Stomp.ImpactProgress;
        bool lands = !state.StompDelivered && (reachedImpact || inKickFollowUp);
        state.WasKicking = true;
        if (!lands || !_settings.StompEnabled)
            return false;

        state.StompDelivered = true;
        return true;
    }

    /// <summary>
    /// The centre of a ring ahead of the troll and to its right (the right of a facing (fx, fy) is (fy, -fx)); false when the
    /// facing or a number is unusable.
    /// </summary>
    public bool TryRingCentre(float x, float y, float lookX, float lookY, float forward, float side, out float centreX, out float centreY)
    {
        centreX = x;
        centreY = y;
        float length = (float)Math.Sqrt(lookX * lookX + lookY * lookY);
        bool usable = FiniteFloatValidator.IsFinite(x) && FiniteFloatValidator.IsFinite(y) && FiniteFloatValidator.IsFinite(length) && length > 0.0001f
            && FiniteFloatValidator.IsFinite(forward) && FiniteFloatValidator.IsFinite(side);
        if (!usable)
            return false;

        float fx = lookX / length, fy = lookY / length;
        centreX = x + fx * forward + fy * side;
        centreY = y + fy * forward - fx * side;
        return true;
    }

    /// <summary>The indices of the victims a ring strikes: those within the radius, nearest first, at most the cap (0 means all).</summary>
    public List<int> RingVictims(IReadOnlyList<float> distances, float radius, int maxTargets)
    {
        var picked = new List<int>();
        if (!FiniteFloatValidator.IsFinite(radius) || radius <= 0f)
            return picked;

        for (int i = 0; i < distances.Count; i++)
        {
            float d = distances[i];
            if (FiniteFloatValidator.IsFinite(d) && d >= 0f && d <= radius)
                picked.Add(i);
        }

        picked.Sort((a, b) => distances[a] != distances[b] ? distances[a].CompareTo(distances[b]) : a.CompareTo(b));
        if (maxTargets > 0 && picked.Count > maxTargets)
            picked.RemoveRange(maxTargets, picked.Count - maxTargets);
        return picked;
    }

    /// <summary>The share of the roar's fear a victim takes: all of it at the troll's feet, half at the edge, none beyond.</summary>
    public float RoarFalloff(float distance)
    {
        float radius = _config.Roar.Radius;
        if (!FiniteFloatValidator.IsFinite(distance) || distance < 0f || distance > radius || radius <= 0f)
            return 0f;

        return 1f - 0.5f * (distance / radius);
    }

    /// <summary>
    /// The skill an AI troll starts now, or null. The roar comes first when a crowd is close; otherwise one of the slams whose
    /// ring holds enough enemies, drawn by <paramref name="roll"/>. <paramref name="ready"/> and <paramref name="enemiesInRing"/>
    /// are indexed by <see cref="TrollSkillKind"/>.
    /// </summary>
    public TrollSkillKind? ChooseForAi(IReadOnlyList<bool> ready, IReadOnlyList<int> enemiesInRing, int enemiesNear, float roll)
    {
        if (!AiEnabled)
            return null;
        if (ready[(int)TrollSkillKind.Roar] && enemiesNear >= _config.Ai.RoarMinEnemies)
            return TrollSkillKind.Roar;

        var slams = new List<TrollSkillKind>(3);
        foreach (var kind in AllKinds)
        {
            bool isSlam = kind != TrollSkillKind.Roar;
            if (isSlam && ready[(int)kind] && enemiesInRing[(int)kind] >= _config.Ai.SlamMinEnemies)
                slams.Add(kind);
        }

        if (slams.Count == 0)
            return null;

        float share = FiniteFloatValidator.IsFinite(roll) ? Math.Min(Math.Max(roll, 0f), 0.9999f) : 0f;
        return slams[(int)(share * slams.Count)];
    }

    /// <summary>True when the AI should weigh a skill for this troll now; stamps the decision time.</summary>
    public bool AiDecisionDue(TrollSkillState state, float now)
    {
        if (!AiEnabled || !FiniteFloatValidator.IsFinite(now) || now - state.LastAiDecision < _config.Ai.DecisionIntervalSeconds)
            return false;

        state.LastAiDecision = now;
        return true;
    }

    private static TrollSkillSpec FromRoar(TrollRoarConfig roar) => new TrollSkillSpec
    {
        Kind = TrollSkillKind.Roar,
        Enabled = roar.Enabled,
        Action = roar.Action,
        CooldownSeconds = roar.CooldownSeconds,
        ImpactProgress = roar.ImpactProgress,
        Radius = roar.Radius,
        Damage = roar.StaggerDamage,
    };

    private static TrollSkillSpec FromSlam(TrollSkillKind kind, TrollSlamConfig slam) => new TrollSkillSpec
    {
        Kind = kind,
        Enabled = slam.Enabled,
        Action = slam.Action,
        CooldownSeconds = slam.CooldownSeconds,
        ImpactProgress = slam.ImpactProgress,
        ForwardOffset = slam.ForwardOffset,
        SideOffset = slam.SideOffset,
        Radius = slam.Radius,
        Damage = slam.Damage,
        KnockDown = slam.KnockDown,
        MaxTargets = slam.MaxTargets,
    };
}
