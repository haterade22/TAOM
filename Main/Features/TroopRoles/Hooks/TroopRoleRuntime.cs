using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Collections;
using TAOM.Core.Logging;
using TAOM.Features.BattleHud;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The troop roles' mission-time state and engine boundary: the profile cache keyed by character, and the switch
/// the mission logic sets once the gate has opened. Every rule is <see cref="TroopRoleResolver"/>'s. A singleton:
/// <see cref="Clear"/> runs at every mission end. The cache is concurrent, so the models may call
/// <see cref="ProfileOf"/> from any thread. A hero is a captain until <see cref="NameGeneral"/> names him the general
/// of a side, which the mission logic does when the side has spawned. Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class TroopRoleRuntime
{
    private readonly TroopRoleCache<BasicCharacterObject> _cache;
    private readonly ConcurrentDictionary<BasicCharacterObject, bool> _generals = new ConcurrentDictionary<BasicCharacterObject, bool>(ReferenceIdentity.Instance);

    private readonly ConcurrentDictionary<Agent, (TroopTraits Sum, TroopTraits Share)> _led = new ConcurrentDictionary<Agent, (TroopTraits, TroopTraits)>(ReferenceIdentity.Instance);
    private readonly Dictionary<(TroopTraits Own, TroopTraits Share), TroopTraits> _sums = new Dictionary<(TroopTraits, TroopTraits), TroopTraits>();
    private volatile bool _anyLed;

    private readonly object _baneGate = new object();
    private readonly object _unsteadyRollGate = new object();
    private readonly Random _unsteadyRandom = new Random();
    private volatile ConditionsBox _conditions = new ConditionsBox(MissionConditions.Neutral);
    private volatile BaneTable<ItemObject>? _banes;

    /// <summary>True while a mission's gate is open. The one flag a hot path reads before the cache.</summary>
    internal volatile bool Live;

    /// <summary>
    /// True while the gate is open, the Role Effects option is on and a row of the data names an effect (#1690). The one flag every hook of the effects reads first; a stand-down clears it.
    /// </summary>
    internal volatile bool EffectsLive;

    public TroopRoleRuntime(TroopRoleResolver resolver, TroopRoleService service, TroopRoleSettingsProvider settings, IModLogger logger,
        TroopRoleTelemetry telemetry, IEffectFeedAdapter? effectFeed = null)
    {
        Resolver = resolver;
        Service = service;
        Settings = settings;
        Logger = logger;
        Telemetry = telemetry;
        EffectFeed = effectFeed ?? NullEffectFeedAdapter.Instance;
        _cache = new TroopRoleCache<BasicCharacterObject>(Resolve);
        UnsteadyRollOf = () =>
        {
            lock (_unsteadyRollGate)
                return (float)_unsteadyRandom.NextDouble();
        };
    }

    public TroopRoleResolver Resolver { get; }

    public TroopRoleService Service { get; }

    public TroopRoleSettingsProvider Settings { get; }

    public IModLogger Logger { get; }

    /// <summary>The team battle board (#1652 slice 3): written by the ticker on the main thread, read by the hooks on any thread. <see cref="Clear"/> empties it.</summary>
    public TeamBattleBoard Board { get; } = new TeamBattleBoard();

    /// <summary>
    /// The timed boosts of the melee, charge and stamina auras (#1652 slice 7): written by the aura pulse on the main thread, read by the damage hook and by
    /// Stamina on any thread, keyed by the engine's agent index beside the agent object. <see cref="Clear"/> empties it and lets every agent go.
    /// </summary>
    public AuraBoostTable<Agent> Boosts { get; } = new AuraBoostTable<Agent>();

    /// <summary>
    /// The bane rules and the cache of weapon items they were matched against (#1652 slice 8). The rules are per process: they
    /// change only with a restart. The item cache is emptied by <see cref="Clear"/>, because the engine builds new item objects for each game. Built on first use, with a warning for each rule whose race name did not resolve; <see cref="SetConditions"/> asks for it when a
    /// mission's gate opens, on the main thread, so no damage thread builds it. It holds one small array for each distinct weapon item seen that a rule matches,
    /// and one shared empty entry for each other.
    /// </summary>
    public BaneTable<ItemObject> Banes => _banes ?? BindBanes();

    /// <summary>
    /// What the hits of some roles leave on their victims (#1690, poison included): the hit callback posts into it from any thread, the effect runner moves the hits in and takes the bleeds, poisons and morale drains on
    /// the main thread, and the armour hook reads the dents on any thread. Allocated once per process; <see cref="Clear"/> empties it and lets every agent go.
    /// </summary>
    public RoleEffectStore<Agent> Effects { get; } = new RoleEffectStore<Agent>();

    /// <summary>The chariot wheel sweep registry, cooldowns and blow queue (#1719). Allocated once per process; <see cref="Clear"/> empties it and lets every agent go.</summary>
    public WheelsStore<Agent> Wheels { get; } = new WheelsStore<Agent>();

    /// <summary>The longbowmen built after the gate whose range the #1680 check line can still read (<see cref="RangeProbeRunner"/>). Main thread.</summary>
    public RangeProbeQueue<Agent> RangeProbes { get; } = new RangeProbeQueue<Agent>();

    /// <summary>Reckless beasts' kill inbox, timers and lock-free active snapshot. Allocated once per process; <see cref="Clear"/> empties it and lets every agent go.</summary>
    public RecklessStore<Agent> Reckless { get; } = new RecklessStore<Agent>();

    /// <summary>Counts of landed role effects by side, role function and effect mark for the battle board report. Allocated once per process; <see cref="GoLive"/> zeroes it, so a stun still on its way at the end of a battle cannot count in the next one.</summary>
    public RoleUseTable Uses { get; } = new RoleUseTable();

    /// <summary>The mission's check counts; the hooks add to it from any thread, and <see cref="Clear"/> resets it.</summary>
    public TroopRoleTelemetry Telemetry { get; }

    /// <summary>Writes the player's personal feed line when his hit starts an effect (ADR-013).</summary>
    public IEffectFeedAdapter EffectFeed { get; }

    /// <summary>The mission's static conditions, neutral until <see cref="SetConditions"/> and again after <see cref="Clear"/>. Any thread may read it.</summary>
    public MissionConditions Conditions => _conditions.Value;

    /// <summary>
    /// The mission's conditions, set once when its gate opens and before the cache is warmed. The cache is cleared after they are in
    /// place, so no profile built under the earlier ones outlives the change; a build in flight is not kept (<see cref="TroopRoleCache{TKey}"/>).
    /// The generals named so far stay named.
    /// </summary>
    public void SetConditions(in MissionConditions conditions)
    {
        _conditions = new ConditionsBox(conditions);
        _cache.Clear();
        _ = Banes;
    }

    private BaneTable<ItemObject> BindBanes()
    {
        lock (_baneGate)
        {
            if (_banes != null)
                return _banes;
            var book = Resolver.BaneBook;
            foreach (var problem in book.Problems)
                Logger.LogWarning("[TroopRoles] " + problem);
            var table = new BaneTable<ItemObject>(book, ReadItem);
            _banes = table;
            return table;
        }
    }

    private static BaneItemInfo ReadItem(ItemObject item) => new BaneItemInfo(item.StringId, item.Culture?.StringId);

    /// <summary>
    /// The item id a mount agent stands on (#1670 review L5-1): the Horse slot of its spawn equipment, which Mission.SpawnAgent and SpawnMonster fill with the
    /// mount's own item (Mission.cs:4319-4325, 4445-4450, v1.5.7). Null for no agent and no item. Managed reads only, so any damage thread may ask it. A test
    /// that builds no agent sets its own.
    /// </summary>
    internal Func<Agent?, string?> MountItemOf { get; set; } = mount => mount?.SpawnEquipment?[EquipmentIndex.Horse].Item?.StringId;

    /// <summary>
    /// The victim's resistance to a knockdown as the engine's own rule reads it, with the shares of his ability, his role and his leader in it (#1690), and without his race's
    /// (<see cref="RaceKnockDownFactorOf"/>). Asked on the thread of the blow, where the engine asks it too (MissionCombatMechanicsHelper.DecideWeaponKnockDown). A test sets its own.
    /// </summary>
    internal Func<Agent, StrikeType, float> KnockDownResistanceOf { get; set; } = (victim, strike) => MissionGameModels.Current.AgentStatCalculateModel.GetKnockDownResistance(victim, strike);

    /// <summary>
    /// What a race multiplies that resistance by (#1690): <c>raceModifiers.knockdownResistanceMultiplier</c> of combat_mechanics_config.json, which no stat model reads, so a TAOM
    /// knockdown rule that wants it reads it itself, as the horse charge, the shield bash and the troll strike do. One until <see cref="TroopRolesModule"/> sets it.
    /// </summary>
    internal Func<int?, float> RaceKnockDownFactorOf { get; set; } = _ => 1f;

    /// <summary>
    /// What this much fear takes from a man (#1690): by the engine's morale model, his leader's career and his race. All of it until <see cref="TroopRolesModule"/> sets it. Main thread.
    /// </summary>
    internal Func<Agent, float, float> MoraleLossOf { get; set; } = (_, fear) => fear;

    /// <summary>The roll of a stun (#1690), from 0 to 1. The engine's random source, as the sibling rolls of these hooks take it. A test sets its own.</summary>
    internal Func<float> RollOf { get; set; } = () => MBRandom.RandomFloat;

    /// <summary>
    /// What a live ability on the man and his leader's career multiply his knockdown resistance by (#1719), for a TAOM rule with a chance of its own that asks no stat model, as
    /// the shield bash reads them. Null for a man who shrugs every blow off. One until <see cref="TroopRolesModule"/> sets it. Main thread.
    /// </summary>
    internal Func<Agent, float?> PersonalKnockDownFactorOf { get; set; } = _ => 1f;

    /// <summary>The roll of an unsteady hit (#1719), from 0 to 1, from a private generator behind its own lock so a worker thread never touches MBRandom. A test sets its own.</summary>
    internal Func<float> UnsteadyRollOf { get; set; }

    /// <summary>True for a monster that troll skills never floor (#1719). False until <see cref="TroopRolesModule"/> wires <c>TrollSkillService.IsKnockdownImmune</c>.</summary>
    internal Func<string?, bool> IsKnockdownImmuneMonster { get; set; } = _ => false;

    /// <summary>True for a troll or listed monster whose block-breaking bypasses <c>holdBlock</c> (#1727). False until <see cref="TroopRolesModule"/> wires <c>ICrushThroughService.IsMonsterAttacker</c>.</summary>
    internal Func<string?, bool> IsMonsterCrushAttacker { get; set; } = _ => false;

    /// <summary>True when the mount agent stands on a war machine's item (<see cref="TroopRoleResolver.IsWarMachineMount"/>).</summary>
    internal bool IsWarMachineMount(Agent? mount) => Resolver.IsWarMachineMount(MountItemOf(mount));

    /// <summary>A hero is a captain or a commander, a soldier has his troop role. A mount has no character, so a null one gets none.</summary>
    public TroopRoleProfile ProfileOf(BasicCharacterObject? character) => _cache.Get(character);

    /// <summary>Counts one landed effect for <paramref name="attacker"/>'s battle side and role function when he has both. Main thread.</summary>
    internal void CountUse(Agent? attacker, EffectMark mark)
    {
        if (attacker?.Team is not { } team || attacker.Character is not { } character)
            return;
        var profile = ProfileOf(character);
        if (profile.HasRole)
            Uses.Add((int)team.Side, profile.Function, mark);
    }

    /// <summary>
    /// What a career adds to the hits of this agent (#1690 slice 5): the share of his leader's career, or null. The hero's own share for a hero, the troops' share for a soldier of
    /// the player's party. <see cref="TroopRolesModule"/> sets it; none until then. Asked on the main thread, at the agent's spawn.
    /// </summary>
    internal Func<Agent, TroopTraits?> CareerShareOf { get; set; } = _ => null;

    /// <summary>How many heroes and how many soldiers a career leads in this mission (#1690 slice 5); <see cref="Clear"/> resets them.</summary>
    public int LedHeroes { get; private set; }

    public int LedTroops { get; private set; }

    /// <summary>
    /// Builds the profile of a man at his spawn, and the sum of his own effects and his leader's career share when he is led (#1690 slice 5). Main thread: the table is written here and
    /// read by the hit hook (<see cref="EffectTraitsOf"/>). It does not test <see cref="EffectsLive"/>, because <c>Open()</c> warms the men on the field before <see cref="GoLive"/> sets it; the hooks test it.
    /// </summary>
    public void Warm(Agent agent)
    {
        var own = ProfileOf(agent.Character).Traits;
        if (own.Wheels != null)
            Wheels.Register(agent, own.Wheels);
        if (own.Marksman != null)
            RangeProbes.Offer(agent, agent.Character, Live, own.Marksman.RangePercent, Telemetry.WantsRangeProbe);
        if (!(CareerShareOf(agent) is { } share))
            return;
        if (!_sums.TryGetValue((own, share), out var sum))
            _sums[(own, share)] = sum = CareerEffectRules.Add(own, share);
        if (_led.TryAdd(agent, (sum, share)))
        {
            if (agent.IsHero)
                LedHeroes++;
            else
                LedTroops++;
        }
        _anyLed = true;
    }

    /// <summary>
    /// The effects of a hit by this man (#1690): the sum built at his spawn when a career leads him, with what the career gave of it, else his profile's own traits. A led man skips the profile
    /// read. Reads only, on any thread: one flag, one concurrent read by reference, no lock and no allocation.
    /// </summary>
    internal TroopTraits EffectTraitsOf(Agent attacker, out TroopTraits? share)
    {
        if (_anyLed && _led.TryGetValue(attacker, out var led))
        {
            share = led.Share;
            return led.Sum;
        }
        share = null;
        return ProfileOf(attacker.Character).Traits;
    }

    /// <summary>Opens the gate, once the conditions are set and the cache is warm. The Role Effects option is read here, once a mission. Main thread.</summary>
    public void GoLive()
    {
        Epoch++;
        Uses.Clear();
        EffectsLive = Settings.RoleEffectsEnabled && Resolver.HasAnyEffect;
        Live = true;
    }

    /// <summary>
    /// The engine has named this character the general of a side, so he is a commander from now on. Called whether or
    /// not the gate is open, because the sides can spawn before the gate is decided. A character already read as a
    /// captain is resolved again at once while the gate is open. A read on another thread that began before this call
    /// is returned to its caller but not kept (<see cref="TroopRoleCache{TKey}"/> compares an epoch the invalidate
    /// moves), so the captain profile it built never outlives the upgrade.
    /// </summary>
    public void NameGeneral(BasicCharacterObject? character)
    {
        if (character == null)
            return;
        _generals[character] = true;
        _cache.Invalidate(character);
        if (Live)
            _cache.Get(character);
    }

    /// <summary>Moves when a battle goes live and when it ends: what was read of a hero under another number is out of date. Main thread.</summary>
    public int Epoch { get; private set; }

    /// <summary>The engine has named this character the general of a side in this battle.</summary>
    public bool IsGeneral(BasicCharacterObject character) => _generals.ContainsKey(character);

    /// <summary>How many heroes the engine has named the general of a side this mission: each one resolves as a commander. A troop named general keeps his troop role and does not count.</summary>
    public int CommanderCount()
    {
        var count = 0;
        foreach (var character in _generals.Keys)
            if (character.IsHero)
                count++;
        return count;
    }

    public void Clear()
    {
        Epoch++;
        Live = false;
        EffectsLive = false;
        _conditions = new ConditionsBox(MissionConditions.Neutral);
        _generals.Clear();
        _anyLed = false;
        _led.Clear();
        _sums.Clear();
        LedHeroes = 0;
        LedTroops = 0;
        _cache.Clear();
        Board.Clear();
        Boosts.Clear();
        Effects.Clear();
        Wheels.Clear();
        RangeProbes.Clear();
        Reckless.Clear();
        _banes?.ForgetItems();
        Telemetry.Reset();
    }

    private TroopRoleProfile Resolve(BasicCharacterObject character) =>
        character.IsHero
            ? Resolver.ResolveHero(character.StringId, CharacterCulture.IdOf(character), character.Race, _generals.ContainsKey(character), Conditions)
            : Resolver.Resolve(character.StringId, CharacterCulture.IdOf(character), character.Race, Conditions);

    /// <summary>The conditions as one reference, so a reader on another thread never sees half of a write.</summary>
    private sealed class ConditionsBox
    {
        public ConditionsBox(MissionConditions value) => Value = value;

        public MissionConditions Value { get; }
    }
}
