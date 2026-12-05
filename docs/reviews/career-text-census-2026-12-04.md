# Career text census, 2026-12-04

A player read "the waters heal you" on the Warden of Lorien root passive, cast Nimrodel's Blessing in an
arena, and gained no health. #1747 adds the heal. This census asks how many other career texts promise
something the game does not do, or hide something it does.

Scope: every `<Choice>` description in `Main/_Module/ModuleData/career_system/taom_career_choices.xml`
(2,773 choices, 91 careers) and every ability tooltip in `taom_ability_templates.xml` (91), at commit
487078ea5, before the #1747 text changes.

## Result

**567 of 2,773 choices (about 20%) and all 91 ability tooltips** mislead in at least one way. The
choice count is a union by choice id, so a choice that breaks two rules counts once.

| Rule | Choices | What the text says | What the game does |
|---|---:|---|---|
| Cooldown keystone says "charge" | 170 | "charge reduced", "charge cost -20", "nearly always available" | Abilities run on a 30s cooldown (`taom_ability_tuning.xml:7`); the mutation cuts 6 or 9 seconds, floored at 5s (`CareerAbility.cs:97`). The #104 script rewrote the mutations from `MaxCharge` to `CooldownReduction` and left the text. 26 of these also print a wrong number (-20 or -30 for a 6 or 9 second cut). |
| Duration keystone promises another buff | 81 | "grants additional defensive buffs", "gains additional penetration", "boosts mount resilience" | The only effect is `Duration` +2 or +3 seconds (`AbilityEffectExecutor.cs:61`). |
| Keystone hides its passive | 78 | Names only the ability change ("Bloodrage radius +3") | 13 careers give each of their 6 keystones a passive too (for example +6% melee resistance) that no text states. |
| Armour penetration | 85 | "+N% armour penetration" | A damage multiplier on every hit, reading no armour (`CareerAgentStatService.cs:373-374`). |
| Stealth bonus | 68 | "+N% stealth bonus" | Never reaches the player's party: the hook is the player spotting others. Open code bug #614, not a text fault. |
| Mechanic with no effect | 75 | 43 roots with a second clause ("the waters heal you", "spreads fear", "drains enemy life force", "scales duration with Bow skill") and 32 keystones ("the toxin lingers", "fear spreads further", "granting additional evasion") | Each root has one passive, the numbered one. No toxin, fear, life drain, evasion or skill scaling exists for these careers. |
| Hero health regeneration | 19 | "+N% hero health regeneration" | A factor on the daily hero healing rate on the campaign map (`TaomPartyHealingModel.cs:55`); nothing in battle. This is the player's second confusion in the report. |
| Class named, not filtered | 15 | "Your archers...", "Your infantry..." then "+N% troop damage" | No `troop_class`, so every troop gets it (`CareerConfigProvider.cs`, absent class keeps All). |
| Wrong ability name | 31 | "Career Ability" (three Arnor careers, three Gondor f6_c), "River Navigator" (Watchman of Stangard, whose ability is Stand Fast) | Placeholder or stale names. |

**Ability tooltips (91).** Every tooltip says "+N% melee damage" (Infantry, TwoHanded, Cavalry) or "+N%
ranged damage" (Ranged). The bonus is `DamageMultiplierBonus` (`CareerAgentStatService.cs:556`, `:570`),
which the engine applies to every hit with no melee or ranged filter
(`SandboxAgentApplyDamageModel.ApplyDamageAmplifications`, installed v1.5.7). The Ranged and Cavalry
tooltips also omit that allies within 50m and the caster get the buff. Some openers add a mechanic the
buff does not have (desert toxins, cave fungus toxin, ancient fear, a marked target).

**Minor wording, not counted:** "horse" for any mount (130 choices), "movement speed" that is the hero
on foot in battle (79), "renown" that is battle renown only (3). The text is narrower or looser than the
code but leads no player to expect a missing effect.

## Method and who did what

| Step | Who | Result |
|---|---|---|
| Flatten the XML into tables; number check (text numbers against magnitudes) | Claude, script | 26 "charge cost" rows, then 78 hidden-passive keystones once the check read `value` as well as `magnitude` (`CareerConfigProvider.cs:389`) |
| Census of every `PassiveEffectType` reader, mutation property and `operation` | Codex | All load-bearing rows checked against the code: correct |
| Ability tooltips against executors and tuning | Kimi | Main claim (damage bonus on every hit) confirmed in the engine source |
| Judge all text against effects | Gemini | 480 rows; its large groups match the script counts exactly (81, 170, 78) |
| Same question, blind | Grok | Agreed on every category; missed one duration keystone (80 of 81) |
| Union by rule, from the XML | Claude, script | 567 |

Every rule above was checked against the code line it names. A claim only one model made is not in the
table unless the code confirmed it.

## Fixing them

Each fix is a text change and stales the row in all 12 languages (`check_stale_loc_rows.py`). 567 keys
and 91 tooltips are about 7,900 language rows for the project lead to redo. The stealth rows need #614,
not a text change. The 78 hidden passives need a decision: state them, or remove them.
