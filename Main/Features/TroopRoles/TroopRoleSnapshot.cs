using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// One mission's check numbers, read at its end (<see cref="TroopRoleChecks.AtMissionEnd"/>) and, in the command trial, every second. The telemetry fills the counts
/// the hooks made; the mission logic fills what only it knows: the seconds the gate was open, the rally aura's totals and the
/// generals named.
/// </summary>
public sealed class TroopRoleSnapshot
{
    public long Calls { get; set; }

    public double Seconds { get; set; }

    public long Scaled { get; set; }

    public long Charge { get; set; }

    public long Bonus { get; set; }

    public long Weak { get; set; }

    /// <summary>Blows whose damage the attacker's might changed.</summary>
    public long Might { get; set; }

    /// <summary>Blows whose damage the victim's resist changed.</summary>
    public long Resist { get; set; }

    /// <summary>Blows whose might or resist factor a dynamic rule changed (#1652 slice 3).</summary>
    public long Dynamic { get; set; }

    /// <summary>Blows whose damage a bane weapon raised against the victim's race (#1652 slice 8).</summary>
    public long Bane { get; set; }

    /// <summary>Horse charges whose damage a war machine's ram raised (#1670 slice 3). Never counted under <see cref="Charge"/>.</summary>
    public long Ram { get; set; }

    /// <summary>Missiles at a mount whose damage the weakness of its rider's animals raised (#1670 slice 3).</summary>
    public long MountWeak { get; set; }

    /// <summary>The asks the nerve hook answered true: drops of a troop's morale to the floor that were held. It counts asks, so one troop can count several times.</summary>
    public long NerveHeld { get; set; }

    /// <summary>Times a troop's resistance changed the value a knockdown, knock-back or dismount decision reads (#1652 slice 4).</summary>
    public long KnockResisted { get; set; }

    /// <summary>Times a troop's stagger resistance changed the threshold a blow was judged against.</summary>
    public long StaggerResisted { get; set; }

    /// <summary>Fear drains that a fear resistance scaled: dread pulses, abilities, suppress, demoralize and unsteady.</summary>
    public long FearResisted { get; set; }

    /// <summary>True when some culture in the data has a sway row (#1652 slices 5 and 6): the sway line skips with "no-sway" otherwise.</summary>
    public bool SwayConfigured { get; set; }

    /// <summary>Per-death calls a sway row changed the loss or the gain of.</summary>
    public long SwayDeaths { get; set; }

    /// <summary>Per-death calls whose morale loss a killer's terror raised (#1720).</summary>
    public long TerrorDeaths { get; set; }

    /// <summary>Enemy human kills scored by fearless beasts with reckless.</summary>
    public long RecklessKills { get; set; }

    /// <summary>Morale given to reckless beasts on kills.</summary>
    public double RecklessMorale { get; set; }

    /// <summary>Reckless start rolls drawn.</summary>
    public long RecklessRolls { get; set; }

    /// <summary>Reckless rages started.</summary>
    public long RecklessStarted { get; set; }

    /// <summary>Kills while reckless that added duration before reaching maxSeconds.</summary>
    public long RecklessExtended { get; set; }

    /// <summary>Reckless rages ended by time, death, or loss of control.</summary>
    public long RecklessEnded { get; set; }

    /// <summary>Reckless starts that kept the group flag during a wall battle.</summary>
    public long RecklessKeptOrders { get; set; }

    /// <summary>Melee body strikes whose damage reckless raised.</summary>
    public long RecklessBlows { get; set; }

    /// <summary>Melee damage-model calls of a raging beast with no collision with an agent: crush-through calls after which no blow follows (#1719).</summary>
    public long RageUnlanded { get; set; }

    /// <summary>The same calls that a shield stopped.</summary>
    public long RageBlocked { get; set; }

    /// <summary>The same calls of any other kind.</summary>
    public long RageOther { get; set; }

    /// <summary>The reckless runner threw and stopped for the mission.</summary>
    public bool RecklessStoodDown { get; set; }

    /// <summary>Soldiers whose morale the drift changed.</summary>
    public long DriftVisits { get; set; }

    /// <summary>The signed sum of the changes the drift made, in morale points.</summary>
    public double DriftSum { get; set; }

    /// <summary>Chieftain passes: teams whose general fell and whose cultures name a leader loss.</summary>
    public long LeaderPasses { get; set; }

    /// <summary>Soldiers who lost morale in a chieftain pass.</summary>
    public long Shaken { get; set; }

    /// <summary>Blows a rage changed the damage of.</summary>
    public long RageBlows { get; set; }

    /// <summary>The slowest frame of sway work (drift and chieftain visits), in milliseconds.</summary>
    public double DriftSlowestMs { get; set; }

    /// <summary>The sway work of every frame that visited a soldier, added up, in milliseconds.</summary>
    public double DriftTotalMs { get; set; }

    /// <summary>Runs of the team board's ticker.</summary>
    public long BoardTicks { get; set; }

    /// <summary>Teams the board published at least once.</summary>
    public long BoardTeams { get; set; }

    /// <summary>The largest finite numbers ratio any team showed.</summary>
    public double BoardMaxRatio { get; set; }

    /// <summary>Generals removed whose death the board applied.</summary>
    public long LeaderDeaths { get; set; }

    public long WardRolls { get; set; }

    public long Warded { get; set; }

    public long KnockdownRolls { get; set; }

    public long Knockdowns { get; set; }

    public long Pierced { get; set; }

    public long ShieldBreaks { get; set; }

    /// <summary>Branch A horse charges held by a shield wall with chargeDefence.</summary>
    public long ChargesHeld { get; set; }

    /// <summary>Crushing swings held by a foot soldier's holdBlock trait (#1727).</summary>
    public long BlocksHeld { get; set; }

    /// <summary>Swings marked as crushing through by a wounded attacker's frenzy trait (#1727).</summary>
    public long FrenzySwings { get; set; }

    /// <summary>Crushing verdicts the held-block hook saw (#1727), on any man; the held ones and the misses below are those on a man who can hold his block.</summary>
    public long Crushes { get; set; }

    /// <summary>Crushing verdicts that <c>holdBlock</c> did not hold on a man who can hold his block: his company stood in no Shield Wall (the conditional row did not act).</summary>
    public long HoldNoWall { get; set; }

    /// <summary>The same, because he was sent away from his company.</summary>
    public long HoldDetached { get; set; }

    /// <summary>The same, because he rode or was no man.</summary>
    public long HoldMounted { get; set; }

    /// <summary>The same, because the attacker was no man or a listed monster.</summary>
    public long HoldBeast { get; set; }

    public long MarksmanPasses { get; set; }

    /// <summary>True when a longbowman's range was read (#1680), at the gate or by the probe of a soldier built after it: one soldier with a range percent and a missile weapon in hand.</summary>
    public bool RangeProbed { get; set; }

    /// <summary>That soldier's native missile range before the stat update, in metres: at the gate the engine's own values, after it the values of an update without his range percent.</summary>
    public float RangeBefore { get; set; }

    /// <summary>His native missile range after the stat update, in metres.</summary>
    public float RangeAfter { get; set; }

    /// <summary>His range percent, after his culture's tier.</summary>
    public float RangePercent { get; set; }

    /// <summary>His <c>WeaponInaccuracy</c> plus <c>AiShooterError</c> after the stat update, in radians.</summary>
    public float RangeSpread { get; set; }

    /// <summary>The missile speed of the weapon in his hand: the item's, with its modifier.</summary>
    public float RangeSpeed { get; set; }

    /// <summary>The range probe stood down after a throw (<c>RangeProbeQueue.StandDown</c>): no longbowman built after that was read this mission.</summary>
    public bool RangeStoodDown { get; set; }

    public long RallySources { get; set; }

    public long RallyPulses { get; set; }

    public long RallyAllies { get; set; }

    public double RallyMorale { get; set; }

    /// <summary>The slowest frame of rally work, in milliseconds, among the frames on which a source was due to pulse, the first such frame excepted.</summary>
    public double RallySlowestMs { get; set; }

    public double RallyFirstMs { get; set; }

    public long RallyNearby { get; set; }

    /// <summary>Seconds after the gate opened at which the slowest rally frame ran.</summary>
    public double RallySlowestAt { get; set; }

    /// <summary>The rally work of every frame on which a source was due to pulse, added up, in milliseconds.</summary>
    public double RallyTotalMs { get; set; }

    public bool RallyStoodDown { get; set; }

    /// <summary>Distinct leaders with hearten registered this mission (#1760).</summary>
    public long HeartenSources { get; set; }

    /// <summary>Hearten rolls drawn by living leaders this mission (#1760).</summary>
    public long HeartenRolls { get; set; }

    /// <summary>Hearten rolls that won (#1760).</summary>
    public long HeartenWins { get; set; }

    /// <summary>Soldier cleanses that removed at least one bad effect (#1760).</summary>
    public long HeartenCleansed { get; set; }

    /// <summary>Total bad effect slots removed by hearten (#1760).</summary>
    public long HeartenEffectsRemoved { get; set; }

    /// <summary>The hearten runner threw and stopped for the mission (#1760).</summary>
    public bool HeartenStoodDown { get; set; }

    /// <summary>Aura sources (#1652 slice 7) that are not plain rally rows: a soldier with an aura row of his own, or a banner bearer, counted once however often he took a standard up.</summary>
    public long AuraSources { get; set; }

    /// <summary>The aura sources that were banner bearers: they carried a standard while their culture had a banner aura.</summary>
    public long AuraBearers { get; set; }

    /// <summary>Pulses of a source that had an aura row (a pulse that also served a rally row counts here too).</summary>
    public long AuraPulses { get; set; }

    /// <summary>Morale the aura rows gave, in morale points.</summary>
    public double AuraMorale { get; set; }

    /// <summary>Blows a melee aura changed the damage of.</summary>
    public long AuraMeleeBlows { get; set; }

    /// <summary>Blows a charge aura changed the damage of.</summary>
    public long AuraChargeBlows { get; set; }

    /// <summary>Looks at a soldier at rest in which a stamina recovery aura changed his rate (not every look is a regeneration: Stamina's own pause and band apply).</summary>
    public long AuraStaminaBoosts { get; set; }

    /// <summary>The highest grown strength any aura of the data reached.</summary>
    public double AuraMaxStrength { get; set; }

    /// <summary>The slowest frame of pulse work, in milliseconds, the first pulsing frame excepted. The pulse is one for the rally and the auras, so this is the rally line's number.</summary>
    public double AuraSlowestMs { get; set; }

    /// <summary>The pulse work of every frame on which a source pulsed, in milliseconds (the rally line's number too).</summary>
    public double AuraTotalMs { get; set; }

    /// <summary>Aura rows past the per-pulse limit, summed over every pulse.</summary>
    public long AuraRowsDropped { get; set; }

    /// <summary>Poisoning missile hits accepted (#1652 slice 9).</summary>
    public long PoisonHits { get; set; }

    /// <summary>Poisoning melee hits and spider bites accepted.</summary>
    public long PoisonBlades { get; set; }

    /// <summary>Distinct victims poisoned: entries started, a refresh not counted.</summary>
    public long PoisonVictims { get; set; }

    /// <summary>Entry ticks that lowered a victim's health.</summary>
    public long PoisonTicks { get; set; }

    /// <summary>The total health the poison removed, in health points.</summary>
    public double PoisonHealth { get; set; }

    /// <summary>The strongest poison, in health a second.</summary>
    public float PoisonMax { get; set; }

    /// <summary>The role effects ran this mission (#1690): the option is on and the data names an effect. A stand-down clears it, and <see cref="EffectsStoodDown"/> says so.</summary>
    public bool EffectsOn { get; set; }

    /// <summary>The role effects threw and stopped for the mission.</summary>
    public bool EffectsStoodDown { get; set; }

    /// <summary>Hits the effect inbox took, melee and missile.</summary>
    public long EffectHits { get; set; }

    /// <summary>Hits lost because the inbox was full.</summary>
    public long EffectsDropped { get; set; }

    /// <summary>The slowest frame of the role effects, in milliseconds, of the frames that had work.</summary>
    public double EffectSlowestMs { get; set; }

    /// <summary>The role effects' main-thread time over the mission, in milliseconds.</summary>
    public double EffectTotalMs { get; set; }

    /// <summary>Bleeds started: a man who stopped and bled again counts twice, a hit on a man who bleeds does not count.</summary>
    public long BleedVictims { get; set; }

    /// <summary>Payments that lowered a man's health.</summary>
    public long BleedTicks { get; set; }

    /// <summary>The total health the bleeds removed.</summary>
    public double BleedHealth { get; set; }

    /// <summary>The strongest bleed, in health a second.</summary>
    public float BleedMax { get; set; }

    /// <summary>Hits with a puncture that the inbox took, melee and missile, before the main thread refused any.</summary>
    public long Punctures { get; set; }

    /// <summary>Those of them that were missiles.</summary>
    public long PunctureBolts { get; set; }

    /// <summary>Men whose armour was dented, counted as the bleeds are.</summary>
    public long SunderVictims { get; set; }

    /// <summary>The strongest dent, in percent of the armour.</summary>
    public float SunderMax { get; set; }

    /// <summary>Armour questions answered with less, because the victim was dented.</summary>
    public long Sundered { get; set; }

    /// <summary>Missiles that left a dent in the effect inbox, before the main thread refused any.</summary>
    public long SunderBolts { get; set; }

    /// <summary>Rolls drawn for a stun.</summary>
    public long StunRolls { get; set; }

    /// <summary>Stun rolls that won; the blow may still be too weak for the man.</summary>
    public long StunsWon { get; set; }

    /// <summary>Men a stun knocked down.</summary>
    public long Stuns { get; set; }

    /// <summary>Morale drains started, counted as the bleeds are (#1690).</summary>
    public long MoraleVictims { get; set; }

    /// <summary>Payments that lowered a man's morale.</summary>
    public long MoraleTicks { get; set; }

    /// <summary>The total morale the effects drained.</summary>
    public double MoraleTaken { get; set; }

    /// <summary>The strongest drain, in morale a second before the man's rank lessens it.</summary>
    public float MoraleMax { get; set; }

    /// <summary>Mounts slowed, counted as the bleeds are (#1690 slice 3).</summary>
    public long SlowVictims { get; set; }

    /// <summary>The stat updates the slows asked of the engine: one at the start, one at each rise and one at the end of a slow, none for a mount that is gone.</summary>
    public long SlowRefreshes { get; set; }

    /// <summary>The most any mount lost, in percent of its speed.</summary>
    public float SlowMax { get; set; }

    /// <summary>Rolls drawn for a rider's unsteady trait (#1719).</summary>
    public long ChargedRolls { get; set; }

    /// <summary>Unsteady rolls that won, counted before the post: a full inbox is in it.</summary>
    public long ChargedWon { get; set; }

    /// <summary>Men Unsteadied on the main thread.</summary>
    public long ChargedShaken { get; set; }

    /// <summary>Total morale taken by Unsteadied hits.</summary>
    public double ChargedMorale { get; set; }

    /// <summary>Melee blows dealt weaker by an Unsteadied attacker.</summary>
    public long ChargedWeaker { get; set; }

    /// <summary>Suppressing missiles that the inbox took, from a body or a shield, before the main thread refused any.</summary>
    public long SuppressArrows { get; set; }

    /// <summary>Those of them that a shield stopped.</summary>
    public long SuppressShields { get; set; }

    /// <summary>Suppressing missiles shut out by a shield wall.</summary>
    public long MoraleWalled { get; set; }

    /// <summary>Suppressing missiles on an enemy man whose morale the effect store may change, whose company stood in no Shield Wall (#1719).</summary>
    public long WallOpen { get; set; }

    /// <summary>Suppressing missiles on a man in a Shield Wall company who was sent away from it.</summary>
    public long WallDetached { get; set; }

    /// <summary>Suppressing missiles on a man in a Shield Wall who held no shield, when no shield stopped the missile.</summary>
    public long WallNoShield { get; set; }

    /// <summary>Suppressing missiles on a rider.</summary>
    public long WallMounted { get; set; }

    /// <summary>Heroes a career led in this mission (#1690 slice 5): the player, another co-op player, or a former main hero.</summary>
    public long CareerHeroes { get; set; }

    /// <summary>Soldiers a career led in this mission, reinforcements included.</summary>
    public long CareerTroops { get; set; }

    /// <summary>Hits of the men a career led that the inbox took and the career's share adds to: a blow, a missile, or both, by the theme.</summary>
    public long CareerHits { get; set; }

    /// <summary>Men no career led at their spawn because the careers block has no rows.</summary>
    public long CareerNoRows { get; set; }

    /// <summary>The same, because no hero leads them: a Custom Battle, a party with no hero leader, or a hero character with no campaign hero.</summary>
    public long CareerNoLeader { get; set; }

    /// <summary>The same, because their hero has no career, or one the game no longer has.</summary>
    public long CareerNoCareer { get; set; }

    /// <summary>The same, because the career has no theme for their share.</summary>
    public long CareerNoTheme { get; set; }

    /// <summary>The same, because reading the share threw.</summary>
    public long CareerFault { get; set; }

    /// <summary>Distinct war machine carts seen alive on a war machine mount during the battle (#1719).</summary>
    public long WheelCarts { get; set; }

    /// <summary>Drivers who spawned with every place of the wheel store taken (#1719).</summary>
    public long WheelsRefused { get; set; }

    /// <summary>Wheel knockdown rolls drawn against eligible enemies on foot beside a moving cart (#1719).</summary>
    public long WheelRolls { get; set; }

    /// <summary>Wheel knockdown blows delivered (#1719).</summary>
    public long WheelFloored { get; set; }

    /// <summary>Wheel sweeps resisted by roll, immunity or refused before delivery (#1719).</summary>
    public long WheelResisted { get; set; }

    /// <summary>The wheel knockdown runner threw and stopped for the mission (#1719).</summary>
    public bool WheelsStoodDown { get; set; }

    /// <summary>Blows a set spear raised the damage of (#1652 slice 10).</summary>
    public long SetBlows { get; set; }

    /// <summary>Rolls made for a set spear's chance to rear a mount.</summary>
    public long RearRolls { get; set; }

    /// <summary>Rolls that reared a mount.</summary>
    public long Rears { get; set; }

    /// <summary>Knock-back decisions in which a reach raised the engine's penetration. It counts decisions, not men pushed: the engine decides after the seam has answered.</summary>
    public long ReachKnockbacks { get; set; }

    /// <summary>Melee polearm thrusts by a troop with a reach on a man on foot, counted in the damage hook.</summary>
    public long ReachThrusts { get; set; }

    /// <summary>Asks for the knock-back penetration of a troop with a reach and a polearm, counted before the thrust and tip tests.</summary>
    public long ReachAsks { get; set; }

    /// <summary>Times an AI formation set its spears against a charge.</summary>
    public long AiBraces { get; set; }

    /// <summary>Times an AI spear formation began to screen friends from enemy horse.</summary>
    public long AiScreens { get; set; }

    /// <summary>Times an AI spear formation closed a ring round the friends it screens.</summary>
    public long AiRings { get; set; }

    /// <summary>Blows whose non-tip thrust damage a reach raised.</summary>
    public long NonTipBlows { get; set; }

    public long Placed { get; set; }

    /// <summary>Troops placed by role, by formation class index.</summary>
    public long[] Slots { get; set; } = new long[0];

    public long RoutedBack { get; set; }

    public PlayerFormationGate FormationGate { get; set; }

    public long Commanders { get; set; }
}
