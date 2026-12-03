"""Every number the troop duel calculator chose itself (#1670), in one place.

The engine gives most of the arithmetic (tools/troop_duel_engine.py cites it). These numbers it does
not give: where a blow lands, how often a shield is up, how far apart two troops start, how fast a
man runs. Each is a named constant with the reason it has its value, and ASSUMPTIONS lists them for
the report. Change a number here and the report says the new value. The pauses and the two-handed
share are measured on recorded battles (#1678: troop_duel_sim.py --battles prints the measures again);
the others are choices.
"""

# Where a melee blow or a missile lands: the share of hits on each armour region. Native picks the
# bone (Agent.cs:3125-3150 maps it to an armour region); no managed code gives the spread. The
# research's first guess, to be fitted against real battles.
HIT_WEIGHTS = (("head", 0.20), ("body", 0.55), ("arm", 0.15), ("leg", 0.10))

# The point along the blade a swing lands, as a share of the weapon length. The engine samples five
# points from here (MissionCombatMechanicsHelper.cs:585-597); where the collision is, native decides.
# The calculator averages over this even spread, which is the tooltip's own range (0.5 to 0.93).
IMPACT_POINTS = (0.55, 0.65, 0.75, 0.85, 0.93)

# The speed graph value at impact (SpeedGraphFunction): 1 is the peak of the curve. A blow that
# lands early or late is weaker; native timing decides, so every blow is taken at the peak.
PROGRESS_EFFECT = 1.0

# Share of an opponent's melee blows a shield stops while it has hit points. The AI's block choice is
# native. Plan B fits this from shield against no-shield pairs.
SHIELD_BLOCK_SHARE = 0.40

# Share of missiles a shield stops when it is in the hand (a man walking in with it raised).
MISSILE_SHIELD_BLOCK_SHARE = 0.50

# Share of a troop's missile shots taken while its target holds a shield in the hand, for the
# missileWard trait (TroopRoleService.WardsMissile needs the shield in the hand). A target that
# closes on foot or on a horse with a shield is taken to hold it up the whole way.
WARD_SHIELD_IN_HAND_SHARE = 1.0

# The cap on a merged missileWard chance in the roles-ranged build (#1670: TraitValidator.MissileWardMax,
# applied in TroopTraitsBuilder.Build). This tree's C# clamps it at 1.0. The merge port keeps the raw sum;
# the cap acts where the chance is used: the duel and the ward score.
MISSILE_WARD_MAX = 0.75

# Range in metres at which a missile troop opens fire on a troop that walks or rides at it.
ENGAGE_RANGE_M = 60.0

# Range in metres at which a missile troop shoots once the fight is hand to hand and it has no
# melee weapon (it keeps shooting at point blank).
POINT_BLANK_RANGE_M = 5.0

# Running speed of a man on foot closing on a missile troop, metres a second. The engine's run
# speed is native (MaxSpeedMultiplier and the animation); this is a round guess.
FOOT_RUN_SPEED = 4.5

# The speed a man on foot hits with when his role has a chargeImpact trait (shock, berserker):
# he runs into his first blow. Metres a second.
FOOT_CHARGE_SPEED = 4.5

# The speed of a rider's blows after the opening charge, while he fights from the saddle, m/s.
MOUNTED_MELEE_SPEED = 3.0

# How much of the rider's speed goes into a charge blow or a horse bump: the dot product of the
# charge direction with the line to the victim (MCMH ComputeBlowMagnitudeFromHorseCharge). 1 is
# straight on.
CHARGE_DOT = 1.0

# Share of the blows aimed at a mounted troop that hit the animal instead, while it lives.
MOUNT_HIT_SHARE = 0.30

# MountSpeed is 0.22 x (1 + num2), where num2 = speed + the harness speed_bonus + 1, so 0.22 x (2 + speed +
# bonus) (SandboxAgentStatCalculateModel.cs:857, :905; CustomBattleAgentStatCalculateModel.cs:368, :391).
# The rider's Riding skill factor and the campaign's 10% cut with no harness (:889-892) are left out.
MOUNT_SPEED_PER_POINT = 0.22

# Seconds per shot of a bow and a crossbow whose launcher has speed_rating SPEED_RATING_REF. Draw
# and reload times are native animation; a shot takes this times SPEED_RATING_REF over the item's
# speed_rating, over the agent's reload factor. Rates are an index, like melee.
BOW_SHOT_SECONDS = 2.5
CROSSBOW_SHOT_SECONDS = 4.5
THROW_SECONDS = 2.0
SPEED_RATING_REF = 90.0

# Seconds the AI waits before a blow or a shot, on top of the swing, the draw or the reload. Measured in recorded
# 30 against 30 battles (#1678): the living men's seconds at the enemy over their blows or shots, less the model's own
# time. Melee 4.75 (24 pairs, standard error 0.30); bow 3.36 (5 pairs, 0.32); crossbow 0.30 (2 pairs, 0.27). No
# recorded pair isolates a thrower: he takes the bow's pause. The wait is random in the game; these are its mean.
MELEE_PAUSE_SECONDS = 4.8
BOW_PAUSE_SECONDS = 3.4
CROSSBOW_PAUSE_SECONDS = 0.3
THROW_PAUSE_SECONDS = 3.4

# The share of its computed magnitude a swing of a two-handed weapon (sword, axe, mace, polearm) lands with. Measured
# (#1678): a landed blow of these weapons does 0.80 of the arithmetic's damage (16 pairs, standard error 0.04), one of any
# other weapon 0.97 (20 pairs, 0.03). The cause is native and not found; the impact point alone does not explain swords.
TWO_HANDED_SWING_SHARE = 0.8

# The share of missile shots that the AI aims well enough to be inside the spread cone at all. The
# AI's aim error is native (AgentStatCalculateModel.SetAiRelatedProperties scales it with skill).
AI_AIM_SHARE = 0.60

# Half the width of a man, metres: a shot inside this of the aim point hits.
TARGET_RADIUS_M = 0.35

# The arrow drag constant of ranged_ladder.AIR_FRICTION_ARROW: speed falls as exp(-k x distance).
# Native drag is closed; ranged_ladder's flight_range uses the same constant.
MISSILE_DRAG_PER_M = 0.003

# Missiles in a crafted thrown weapon's stack: the blade's stack_amount is not read.
THROWN_STACK = 3

# A duel that neither side wins in this many seconds is a draw at the cap.
DUEL_TIME_CAP = 600.0

# Reference blows for "blows to die": one of each damage type at this magnitude, and an arrow.
REF_MELEE_MAGNITUDE = 60.0
REF_ARROW_MAGNITUDE = 70.0

# Light, medium and heavy reference armour for the damage-a-second scores: these percentiles of each
# region's armour over every troop with a role.
REFERENCE_PERCENTILES = (20, 50, 80)

# Loadouts: the engine draws each slot from an independently chosen battle set
# (.claude/rules/troops.md). The calculator enumerates the weapon-slot combinations up to this many,
# else it takes the battle sets as written, and keeps the most likely MAX_LOADOUTS.
LOADOUT_ENUM_CAP = 256
MAX_LOADOUTS = 4

# The cross-function round robin takes this many top troops of each function.
TOP_PER_FUNCTION = 5

# Pairs to check in a real battle: men a side, and the functions they are drawn from.
CHECK_PAIR_COUNT = 30
CHECK_PAIR_FUNCTIONS = ("line", "bowman", "spear", "shock_cavalry", "shock")
LOPSIDED_MARGIN = 2.0
NEAR_EVEN_MARGIN = 1.15
# Two troops whose duel is this close to even (log2 of the time ratio) carry the same numbers: a clone
# pair measures only the battle's noise, so it is not offered as a near-even pair.
CLONE_LOG2 = 0.01

# A role's factor "changes little" when the rare tier moves its duel numbers less than this.
LITTLE_CHANGE_SHARE = 0.05

# The rare factor the "changes little" table tries when the data has no specialtyTiers (the trunk data of this tree): the
# old specialist tier of DESIGN_V2, which the roles-ranged data calls rare (1.3).
RARE_FACTOR_FALLBACK = 1.3

# The troops each row of the tier by opponent table names: those whose log2 margin the tiers move most.
TIER_EFFECT_TOP_TROOPS = 3

ASSUMPTIONS = (
    ("HIT_WEIGHTS", HIT_WEIGHTS, "share of hits on head, body, arms, legs; native picks the bone"),
    ("IMPACT_POINTS", IMPACT_POINTS, "points along the blade a swing is averaged over; native collision"),
    ("PROGRESS_EFFECT", PROGRESS_EFFECT, "speed graph at impact; every blow at the peak of the curve"),
    ("SHIELD_BLOCK_SHARE", SHIELD_BLOCK_SHARE, "melee blows a shield stops while it lasts; AI block is native"),
    ("MISSILE_SHIELD_BLOCK_SHARE", MISSILE_SHIELD_BLOCK_SHARE, "missiles a raised shield stops"),
    ("WARD_SHIELD_IN_HAND_SHARE", WARD_SHIELD_IN_HAND_SHARE, "shots taken while the target holds its shield, for missileWard"),
    ("MISSILE_WARD_MAX", MISSILE_WARD_MAX, "the roles-ranged build's cap on a merged missileWard chance (#1670); this tree's C# caps at 1.0"),
    ("ENGAGE_RANGE_M", ENGAGE_RANGE_M, "range missile troops open fire at, metres"),
    ("POINT_BLANK_RANGE_M", POINT_BLANK_RANGE_M, "range of shots once hand to hand, metres"),
    ("FOOT_RUN_SPEED", FOOT_RUN_SPEED, "closing speed on foot, m/s; run speed is native"),
    ("FOOT_CHARGE_SPEED", FOOT_CHARGE_SPEED, "speed of a foot troop's first blow for chargeImpact, m/s"),
    ("MOUNTED_MELEE_SPEED", MOUNTED_MELEE_SPEED, "speed of a rider's blows after the charge, m/s"),
    ("CHARGE_DOT", CHARGE_DOT, "charge straight on: dot product of charge and victim line"),
    ("MOUNT_HIT_SHARE", MOUNT_HIT_SHARE, "blows at a rider that hit his animal while it lives"),
    ("MOUNT_SPEED_PER_POINT", MOUNT_SPEED_PER_POINT, "MountSpeed 0.22 x (2 + speed + harness bonus), Riding factor left out"),
    ("BOW_SHOT_SECONDS", BOW_SHOT_SECONDS, "seconds per bow shot at the reference speed_rating; draw time is native"),
    ("CROSSBOW_SHOT_SECONDS", CROSSBOW_SHOT_SECONDS, "seconds per crossbow shot at the reference speed_rating"),
    ("THROW_SECONDS", THROW_SECONDS, "seconds per throw at the reference speed_rating"),
    ("SPEED_RATING_REF", SPEED_RATING_REF, "the launcher speed_rating the shot seconds are for"),
    ("MELEE_PAUSE_SECONDS", MELEE_PAUSE_SECONDS, "seconds the AI waits before each melee blow; measured, 24 pairs"),
    ("BOW_PAUSE_SECONDS", BOW_PAUSE_SECONDS, "seconds the AI waits before each bow shot; measured, 5 pairs"),
    ("CROSSBOW_PAUSE_SECONDS", CROSSBOW_PAUSE_SECONDS, "seconds the AI waits before each crossbow shot; measured, 2 pairs"),
    ("THROW_PAUSE_SECONDS", THROW_PAUSE_SECONDS, "seconds the AI waits before each throw; not measured, the bow's"),
    ("TWO_HANDED_SWING_SHARE", TWO_HANDED_SWING_SHARE, "share of its magnitude a two-handed swing lands with; measured, 16 pairs"),
    ("AI_AIM_SHARE", AI_AIM_SHARE, "shots the AI aims inside the spread cone; aim error is native"),
    ("TARGET_RADIUS_M", TARGET_RADIUS_M, "half the width of a man, metres"),
    ("MISSILE_DRAG_PER_M", MISSILE_DRAG_PER_M, "speed falls as exp(-k x metres): ranged_ladder's drag constant"),
    ("THROWN_STACK", THROWN_STACK, "missiles in a crafted thrown weapon's stack; stack_amount is not read"),
    ("DUEL_TIME_CAP", DUEL_TIME_CAP, "a duel neither side wins by this many seconds is a draw"),
    ("REF_MELEE_MAGNITUDE", REF_MELEE_MAGNITUDE, "the reference cut, pierce and blunt blow for blows-to-die"),
    ("REF_ARROW_MAGNITUDE", REF_ARROW_MAGNITUDE, "the reference arrow for blows-to-die"),
    ("REFERENCE_PERCENTILES", REFERENCE_PERCENTILES, "percentiles of region armour over all troops: light, medium, heavy"),
    ("LOADOUT_ENUM_CAP", LOADOUT_ENUM_CAP, "weapon-slot combinations enumerated before falling back to whole sets"),
    ("MAX_LOADOUTS", MAX_LOADOUTS, "most likely loadouts kept per troop"),
    ("TOP_PER_FUNCTION", TOP_PER_FUNCTION, "top troops of each function in the cross-function round robin"),
    ("CHECK_PAIR_COUNT", CHECK_PAIR_COUNT, "men a side in a pair to check in a real battle"),
    ("CHECK_PAIR_FUNCTIONS", CHECK_PAIR_FUNCTIONS, "functions the pairs to check come from"),
    ("LOPSIDED_MARGIN", LOPSIDED_MARGIN, "a pair is lopsided from this time ratio up"),
    ("NEAR_EVEN_MARGIN", NEAR_EVEN_MARGIN, "a pair is near even under this time ratio"),
    ("CLONE_LOG2", CLONE_LOG2, "a pair this near even (log2 time ratio) is a clone, not offered as near even"),
    ("LITTLE_CHANGE_SHARE", LITTLE_CHANGE_SHARE, "a role factor changes little under this share"),
    ("RARE_FACTOR_FALLBACK", RARE_FACTOR_FALLBACK, "the rare factor tried when the data has no specialtyTiers"),
    ("TIER_EFFECT_TOP_TROOPS", TIER_EFFECT_TOP_TROOPS, "troops named in each row of the tier by opponent table"),
)
