using System.Collections.Generic;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.DreadAura;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.Stamina.Hooks;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TrollSkills.Hooks;

/// <summary>
/// The engine side of Troll Skills for one mission: it keeps the trolls on the field, watches their kicks for the stomp, starts a
/// skill's action for the player's key or the AI, and at the clip's impact progress delivers the ring or the roar. Every rule
/// (cooldowns, which skill, where the ring lies, whom it strikes) is <see cref="TrollSkillService"/>'s. Each held agent
/// handle is checked with <see cref="AgentSlotIdentity.IsCurrentOccupant"/> before it touches native state (#592), and in
/// co-op only the troll's owner runs it. Main thread only.
/// </summary>
internal sealed class TrollSkillRunner
{
    /// <summary>The action may show a frame late; after this long "not ours" means it never started.</summary>
    private const float StartGraceSeconds = 0.5f;

    /// <summary>The Brute Force smash's start flags: above the AI's own attack, kick and parry, below a hit reaction and death.</summary>
    private const AnimFlags StartFlags = AnimFlags.amf_priority_reload | AnimFlags.anf_enforce_all | AnimFlags.anf_lock_movement;

    /// <summary>The stomp action's place in the action and clip arrays, after the four skills.</summary>
    private static readonly int StompIndex = TrollSkillService.AllKinds.Length;

    private sealed class Troll
    {
        public Agent Agent = null!;
        public readonly TrollSkillState State = new TrollSkillState();

        /// <summary>
        /// Which skills, and at <see cref="StompIndex"/> the stomp action, the troll's action set binds a clip to; read on its
        /// first tick, never while the agent is being built.
        /// </summary>
        public bool[]? HasClip;

        /// <summary>How often the playing stomp was started again after something replaced it.</summary>
        public int StompResumes;
    }

    private readonly TrollSkillService _service;
    private readonly IAbilityInputAdapter _input;
    private readonly ICareerAgentStatService _careerStats;
    private readonly IDreadRegistry _dreadRegistry;
    private readonly IModLogger _logger;
    private readonly List<Troll> _trolls = new List<Troll>();
    private readonly Dictionary<string, bool[]> _clipsBySet = new Dictionary<string, bool[]>();
    private readonly bool[] _ready = new bool[TrollSkillService.AllKinds.Length];
    private readonly int[] _inRing = new int[TrollSkillService.AllKinds.Length];
    private ActionIndexCache[]? _actions;
    private Agent? _engineKickBlowBy;

    public TrollSkillRunner(TrollSkillService service, IAbilityInputAdapter input, ICareerAgentStatService careerStats, IDreadRegistry dreadRegistry, IModLogger logger)
    {
        _service = service;
        _input = input;
        _careerStats = careerStats;
        _dreadRegistry = dreadRegistry;
        _logger = logger;
    }

    public int Count => _trolls.Count;

    /// <summary>
    /// Called from the engine's melee callback for a kick or bash that landed: only the attacker is kept, and the next tick
    /// says so when he is a troll whose kick was replaced by the stomp (the engine's own kick collision still ran).
    /// </summary>
    public void NoteAlternativeAttackBy(Agent? attacker) => _engineKickBlowBy = attacker;

    /// <summary>Takes a built agent onto the roster when its Monster has skills. Idempotent.</summary>
    public void Note(Agent? agent)
    {
        if (agent == null || !_service.IsSkillTroll(agent.Monster?.StringId))
            return;
        foreach (var known in _trolls)
        {
            if (ReferenceEquals(known.Agent, agent))
                return;
        }

        _trolls.Add(new Troll { Agent = agent });
    }

    public void Clear()
    {
        _trolls.Clear();
        _clipsBySet.Clear();
    }

    public void Tick(Mission mission, float now)
    {
        for (int i = _trolls.Count - 1; i >= 0; i--)
        {
            var troll = _trolls[i];
            Agent agent = troll.Agent;
            bool gone = !AgentSlotIdentity.IsCurrentOccupant(agent) || (agent.State != AgentState.Active && agent.State != AgentState.None);
            if (gone)
            {
                _trolls.RemoveAt(i);
                continue;
            }

            if (!agent.IsActive() || !CoopMissionOwnership.IsOwnedHere(agent))
                continue;

            troll.HasClip ??= ClipsOf(agent);
            WatchKick(mission, troll, now);
            if (troll.State.Running.HasValue)
                FollowRunningSkill(mission, troll, now);
            else if (agent.IsAIControlled && _service.AiDecisionDue(troll.State, now))
                DecideForAi(mission, troll, now);
        }

        PollPlayerKey(mission, now);
        ReportEngineKickBlow();
    }

    /// <summary>
    /// The engine starts its own kick (the kick key, the AI's kick). With a stomp clip in the troll's set the kick is replaced
    /// by the stomp action the tick it shows, and the ring lands at the stomp's own impact; without one the stomp rides the
    /// engine's kick as before.
    /// </summary>
    private void WatchKick(Mission mission, Troll troll, float now)
    {
        Agent agent = troll.Agent;
        var lower = agent.GetCurrentActionType(0);
        var upper = agent.GetCurrentActionType(1);
        bool inKick = lower == Agent.ActionCodeType.Kick || upper == Agent.ActionCodeType.Kick;
        bool inFollowUp = !inKick && (IsKickFollowUp(lower) || IsKickFollowUp(upper));
        _service.NoteKick(troll.State, inKick, inFollowUp);
        if (troll.State.StompPlaying)
        {
            FollowStomp(mission, troll, now, lower);
            return;
        }

        if (_service.ShouldReplaceKick(troll.State, inKick, troll.HasClip![StompIndex]) && StartStomp(troll, now))
            return;

        float progress = inKick ? agent.GetCurrentActionProgress(lower == Agent.ActionCodeType.Kick ? 0 : 1) : 0f;
        if (_service.StompLands(troll.State, inKick, inFollowUp, progress))
            DeliverStompRing(mission, agent, inKick ? $"kick progress {progress:0.00}" : "kick follow-up");
    }

    private bool StartStomp(Troll troll, float now)
    {
        Agent agent = troll.Agent;
        if (!agent.SetActionChannel(0, Actions()[StompIndex], ignorePriority: true, additionalFlags: StartFlags))
            return false;

        ClearOwnInputOnUpperChannel(agent);
        troll.StompResumes = 0;
        _service.NoteStompStarted(troll.State, now);
        _logger.LogInfo($"[TrollSkills] {agent.Name}'s kick becomes the stomp ({(agent.IsAIControlled ? "AI" : "player")}).");
        return true;
    }

    /// <summary>
    /// One tick of a playing stomp: the ring at the impact, and the hold. While the clip plays, an attack, a block, a kick or a
    /// weapon switch the troll starts on the upper channel is cleared, and whatever replaced the clip on channel 0 (the same
    /// inputs, a skill, the Brute Force smash, a hit reaction) is replaced by the stomp again at the progress it had reached.
    /// Death and a fall end it.
    /// </summary>
    private void FollowStomp(Mission mission, Troll troll, float now, Agent.ActionCodeType lower)
    {
        Agent agent = troll.Agent;
        bool ours = agent.GetCurrentAction(0) == Actions()[StompIndex];
        float progress = ours ? agent.GetCurrentActionProgress(0) : -1f;
        bool canHold = agent.Health > 0f && lower != Agent.ActionCodeType.Fall;
        switch (_service.StompStep(troll.State, ours, progress, now, canHold))
        {
            case TrollStompStep.Land:
                DeliverStompRing(mission, agent, $"stomp action, progress {progress:0.00}");
                break;
            case TrollStompStep.Resume:
                troll.StompResumes++;
                agent.SetActionChannel(0, Actions()[StompIndex], ignorePriority: true, additionalFlags: StartFlags, startProgress: troll.State.StompProgress);
                break;
            case TrollStompStep.End:
                _logger.LogInfo($"[TrollSkills] {agent.Name}'s stomp ended at progress {troll.State.StompProgress:0.00}" +
                    $"{(troll.StompResumes > 0 ? $", started again {troll.StompResumes} time(s) after something cut in" : "")}.");
                return;
        }

        if (_service.Config.Stomp.Uninterruptible)
            ClearOwnInputOnUpperChannel(agent);
    }

    private void DeliverStompRing(Mission mission, Agent agent, string moment)
    {
        var stomp = _service.Config.Stomp;
        Vec3 position = agent.Position;
        Vec3 look = agent.LookDirection;
        if (!_service.TryRingCentre(position.x, position.y, look.x, look.y, stomp.ForwardOffset, 0f, out float cx, out float cy))
            return;

        var result = TrollAreaBlow.Deliver(mission, agent, _service, new Vec2(cx, cy), stomp.Radius, stomp.Damage, stomp.KnockDown, stomp.MaxTargets);
        _logger.LogInfo($"[TrollSkills] Stomp by {agent.Name} ({moment}): {result.Hit} of {result.InRange} in the ring struck, {result.KnockedDown} floored.");
    }

    /// <summary>Ends an attack, block, kick, bash or weapon switch the troll has on the upper channel; an idle or guard action stays.</summary>
    private static void ClearOwnInputOnUpperChannel(Agent agent)
    {
        var upper = agent.GetCurrentActionType(1);
        bool ownInput = (upper >= Agent.ActionCodeType.DefendFist && upper <= Agent.ActionCodeType.BlockedMelee)
            || upper == Agent.ActionCodeType.Kick || IsKickFollowUp(upper) || upper == Agent.ActionCodeType.WeaponBash
            || upper == Agent.ActionCodeType.EquipUnequip || upper == Agent.ActionCodeType.SwitchAlternative;
        if (ownInput)
            agent.SetActionChannel(1, ActionIndexCache.act_none, ignorePriority: true);
    }

    private void ReportEngineKickBlow()
    {
        Agent? kicker = _engineKickBlowBy;
        _engineKickBlowBy = null;
        if (kicker == null)
            return;

        foreach (var troll in _trolls)
        {
            if (ReferenceEquals(troll.Agent, kicker) && troll.State.StompPlaying)
                _logger.LogWarning($"[TrollSkills] The engine's own kick blow by {kicker.Name} still landed although the kick was replaced by the stomp.");
        }
    }

    private static bool IsKickFollowUp(Agent.ActionCodeType type)
        => type == Agent.ActionCodeType.KickContinue || type == Agent.ActionCodeType.KickHit;

    private void FollowRunningSkill(Mission mission, Troll troll, float now)
    {
        Agent agent = troll.Agent;
        var kind = troll.State.Running!.Value;
        bool ours = agent.GetCurrentAction(0) == Actions()[(int)kind];
        if (ours)
            troll.State.SeenAction = true;

        if (!ours && (troll.State.SeenAction || now - troll.State.StartedAt > StartGraceSeconds))
        {
            _logger.LogInfo($"[TrollSkills] {agent.Name}'s {kind} was cut short before its impact " +
                $"({(troll.State.SeenAction ? "action replaced" : "action never showed")}).");
            _service.NoteFinished(troll.State);
            return;
        }

        float progress = ours ? agent.GetCurrentActionProgress(0) : -1f;
        if (!ours || !_service.HasReachedImpact(kind, progress))
            return;

        _service.NoteFinished(troll.State);
        if (kind == TrollSkillKind.Roar)
            DeliverRoar(mission, agent, progress);
        else
            DeliverSlam(mission, agent, kind, progress);
    }

    private void DeliverSlam(Mission mission, Agent agent, TrollSkillKind kind, float progress)
    {
        var spec = _service.Spec(kind);
        Vec3 position = agent.Position;
        Vec3 look = agent.LookDirection;
        if (!_service.TryRingCentre(position.x, position.y, look.x, look.y, spec.ForwardOffset, spec.SideOffset, out float cx, out float cy))
            return;

        var result = TrollAreaBlow.Deliver(mission, agent, _service, new Vec2(cx, cy), spec.Radius, spec.Damage, spec.KnockDown, spec.MaxTargets);
        _logger.LogInfo($"[TrollSkills] {kind} by {agent.Name} at progress {progress:0.00}: {result.Hit} of {result.InRange} in the ring struck, {result.KnockedDown} floored.");
    }

    /// <summary>Fear first, then the stagger blow: the Dread rules read a live soldier, and the blow may kill him.</summary>
    private void DeliverRoar(Mission mission, Agent agent, float progress)
    {
        var roar = _service.Config.Roar;
        if (agent.Team == null)
            return;

        var victims = TrollAreaBlow.Gather(mission, agent, agent.Position.AsVec2, roar.Radius, _service.Config.VerticalReachMeters * 2f, out var distances);
        var moraleModel = MissionGameModels.Current?.BattleMoraleModel;
        int feared = 0, staggered = 0;
        float moraleTaken = 0f;
        for (int i = 0; i < victims.Count; i++)
        {
            Agent victim = victims[i];
            float taken = MoraleShock.Apply(victim, roar.FearMorale, _service.RoarFalloff(distances[i]), moraleModel, _careerStats, _dreadRegistry);
            if (taken > 0f)
            {
                feared++;
                moraleTaken += taken;
            }

            bool staggers = roar.StaggerDamage > 0 && distances[i] <= roar.StaggerRadius && !_service.IsKnockdownImmune(victim.Monster?.StringId);
            if (!staggers)
                continue;

            Vec3 away = victim.Position - agent.Position;
            away.z = 0f;
            CustomAttacksUtils.TakeDirectedDamage(victim, agent, roar.StaggerDamage, away, knockDown: false,
                extraFlags: BlowFlags.KnockBack, damageType: DamageTypes.Blunt);
            staggered++;
        }

        _logger.LogInfo($"[TrollSkills] Roar by {agent.Name} at progress {progress:0.00}: {victims.Count} enemies in {roar.Radius:0.#} m, " +
            $"{feared} lost morale ({moraleTaken:0.#} in all), {staggered} staggered.");
    }

    private void DecideForAi(Mission mission, Troll troll, float now)
    {
        Agent agent = troll.Agent;
        if (agent.HasMount || agent.IsMainAgent || StaminaHooks.RefusesSpecialAttack(agent))
            return;

        bool busy = IsBusy(agent);
        bool any = false;
        foreach (var kind in TrollSkillService.AllKinds)
        {
            _ready[(int)kind] = _service.Readiness(troll.State, kind, now, troll.HasClip![(int)kind], busy) == TrollSkillReadiness.Ready;
            _inRing[(int)kind] = 0;
            any |= _ready[(int)kind];
        }

        if (!any)
            return;

        Vec3 position = agent.Position;
        Vec3 look = agent.LookDirection;
        float reach = _service.Config.VerticalReachMeters;
        int near = _ready[(int)TrollSkillKind.Roar]
            ? TrollAreaBlow.Gather(mission, agent, position.AsVec2, _service.Config.Ai.RoarTriggerRadius, reach, out _).Count
            : 0;
        foreach (var kind in TrollSkillService.AllKinds)
        {
            var spec = _service.Spec(kind);
            if (spec.IsRoar || !_ready[(int)kind])
                continue;
            if (_service.TryRingCentre(position.x, position.y, look.x, look.y, spec.ForwardOffset, spec.SideOffset, out float cx, out float cy))
                _inRing[(int)kind] = TrollAreaBlow.Gather(mission, agent, new Vec2(cx, cy), spec.Radius, reach, out _).Count;
        }

        var choice = _service.ChooseForAi(_ready, _inRing, near, MBRandom.RandomFloat);
        if (choice.HasValue)
            TryStart(mission, troll, choice.Value, now, announce: false);
    }

    private void PollPlayerKey(Mission mission, float now)
    {
        Agent? main = mission.MainAgent;
        if (main == null || !main.IsPlayerControlled || !_service.SkillsEnabled || !_input.IsActivationKeyPressed())
            return;

        foreach (var troll in _trolls)
        {
            if (!ReferenceEquals(troll.Agent, main))
                continue;

            Vec2 input = main.MovementInputVector;
            TryStart(mission, troll, _service.KindForInput(input.x, input.y), now, announce: true);
            return;
        }
    }

    private void TryStart(Mission mission, Troll troll, TrollSkillKind kind, float now, bool announce)
    {
        Agent agent = troll.Agent;
        var readiness = _service.Readiness(troll.State, kind, now, troll.HasClip != null && troll.HasClip[(int)kind], IsBusy(agent));
        if (readiness == TrollSkillReadiness.Ready
            && agent.SetActionChannel(0, Actions()[(int)kind], ignorePriority: true, additionalFlags: StartFlags))
        {
            _service.NoteStarted(troll.State, kind, now);
            agent.MakeVoice(SkinVoiceManager.VoiceType.Yell, SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
            _logger.LogInfo($"[TrollSkills] {agent.Name} starts {kind} ({(announce ? "player" : "AI")}).");
            return;
        }

        if (announce)
            TrollSkillMessages.Refused(kind, readiness, _service.CooldownRemaining(troll.State, kind, now));
    }

    private bool IsBusy(Agent agent)
    {
        var lower = agent.GetCurrentActionType(0);
        if (agent.HasMount || agent.IsInBeingStruckAction || lower == Agent.ActionCodeType.Fall
            || lower == Agent.ActionCodeType.Kick || IsKickFollowUp(lower))
            return true;

        var current = agent.GetCurrentAction(0);
        foreach (var action in Actions())
        {
            if (action != ActionIndexCache.act_none && current == action)
                return true;
        }

        return false;
    }

    /// <summary>Resolved on first use: resolving an action name is a native call, so never from a constructor a test runs.</summary>
    private ActionIndexCache[] Actions()
    {
        if (_actions != null)
            return _actions;

        _actions = new ActionIndexCache[TrollSkillService.AllKinds.Length + 1];
        foreach (var kind in TrollSkillService.AllKinds)
        {
            string name = _service.Spec(kind).Action;
            _actions[(int)kind] = ActionIndexCache.Create(name);
            if (_actions[(int)kind] == ActionIndexCache.act_none)
                _logger.LogWarning($"[TrollSkills] {name} resolved to act_none: it is not declared in LOTRLOME_Armory's action_types.xml, so no troll has the {kind} skill.");
        }

        string stomp = _service.Config.Stomp.Action;
        _actions[StompIndex] = ActionIndexCache.Create(stomp);
        if (_actions[StompIndex] == ActionIndexCache.act_none)
            _logger.LogWarning($"[TrollSkills] {stomp} resolved to act_none: it is not declared in LOTRLOME_Armory's action_types.xml, so the stomp rides the engine's kick.");

        return _actions;
    }

    /// <summary>Which skills this troll's action set binds a clip to; one check and one log line per action set.</summary>
    private bool[] ClipsOf(Agent agent)
    {
        MBActionSet set = agent.ActionSet;
        string setName = set.IsValid ? set.GetName() : "";
        if (_clipsBySet.TryGetValue(setName, out var known))
            return known;

        var clips = new bool[TrollSkillService.AllKinds.Length + 1];
        var actions = Actions();
        clips[StompIndex] = set.IsValid && actions[StompIndex] != ActionIndexCache.act_none && MBActionSet.CheckActionAnimationClipExists(set, actions[StompIndex]);
        var missing = new List<string>();
        foreach (var kind in TrollSkillService.AllKinds)
        {
            var action = actions[(int)kind];
            clips[(int)kind] = set.IsValid && action != ActionIndexCache.act_none && MBActionSet.CheckActionAnimationClipExists(set, action);
            if (!clips[(int)kind])
                missing.Add(_service.Spec(kind).Action);
        }

        _clipsBySet[setName] = clips;
        _logger.LogInfo(missing.Count == 0
            ? $"[TrollSkills] Action set '{setName}' ({agent.Monster?.StringId}) binds all four skill actions."
            : $"[TrollSkills] Action set '{setName}' ({agent.Monster?.StringId}) binds no clip to: {string.Join(", ", missing)}. Those skills are off for its trolls.");
        _logger.LogInfo(clips[StompIndex]
            ? $"[TrollSkills] Action set '{setName}': a kick becomes {_service.Config.Stomp.Action}."
            : $"[TrollSkills] Action set '{setName}' binds no clip to {_service.Config.Stomp.Action}: the stomp rides the engine's kick.");
        return clips;
    }
}
