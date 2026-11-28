# Lothlorien kit: design language, version 2

Written 2026-11-27 by the kit lead session, after the maintainer's answers to concept review round 1 and the teardown of
the licensed elven building kit. It replaces `lothlorien-design-language.md` and its amendment, which belong to four
rejected rounds. Nothing is built from it yet: each number is a target until the maintainer confirms it on a build.

Sources, in the order in which they rule:

1. The maintainer's words of 2026-11-27 (work folder `lothlorien\kit_v2\OWNER_ANSWERS_R1.md`, as written).
2. The picture that he chose ("This!"): `lothlorien\kit_v2\concepts_r1\img\look2_b_pale_lace_day.png`, and the concept
   pictures that he kept.
3. His seven reference pictures (`lothlorien\refs\owner_2026-11-26`; they go to no outside service).
4. The teardown [2026-11-27-elven-building-composition](../knowledge/teardowns/2026-11-27-elven-building-composition.md)
   and its ten entries in the knowledge store.
5. [lothlorien-kit-handover-2.md](lothlorien-kit-handover-2.md): the engine's needs and the exclusion list.

## What he said

- The look: the pale lace picture. "This!"
- The roof: "Should blend in with the trees and forest feel. Maybe cream, brown, tan, etc."
- Light: "We will put this in bannerlord, not needed for lights, you can create lamb posts for us to use and put light
  in!"
- The method: "You of course can use the licensed kit parts. If we change one or two things on them they will be fine! We
  can always start from a finished product and understand how it works and why it works and then redo it for ourselves."
- The bar: "The previous Lothlorien kitbash look way too much like a high fantasy game and not JK Tolkien. Like a kid did
  them."

## The method: a kit bash from made parts

A Lothlorien building is composed from the parts of the licensed elven building kit, each with one or two things
changed, plus the few parts that the kit does not have. It is not drawn by a generator from nothing.

- **Start from a finished building.** Take a bay, a gable, an arcade or a rail of a reference building as it stands
  (its parts in their places), then change it: the material, the tile tone, a proportion, a removed emblem.
- **Few parts, placed many times.** One building uses one small family of parts. A new mesh for each place is the fault
  of the rejected rounds.
- **New parts only where the kit has none:** the trunk with its roots, the collar and the bracket ring on a trunk, the
  platform deck with its trunk hole, the stair round a trunk at our trunk sizes, a wall panel of pale boards, the tile
  tones, the lamp post's light point.
- **The engine's needs are ours to add:** far levels, collision bodies, triangle budgets, closed meshes where a gate asks
  for them. The kit's parts have none of these.
- The source kit is never named in a file. Its data stays out of every `tools` folder.
- **The kit bash is measured by what the eye sees.** Each round reports the share of the building's pixels from the main
  camera that are donor parts, and the count of placed against distinct parts. Round 5 of form 1 showed why: five rounds
  of requests for curled tips, a fringe, crockets and modelled tracery brought the donor share down to 0.144 and put 16
  hook curls on the form, and an independent critic's verdict was "do not show it". Those requests were the lead's, and
  they broke this document's own row on the roof's edge. From round 6: ornament comes from the kit's trims first; an
  independent critic judges a form after its second round.

## The look: pale lace

Read from the chosen picture, and held against the teardown where the picture does not decide.

| Rule | Value | From |
|---|---|---|
| The tree is the structure | A house leans on or wraps a great trunk; a walk hangs from it on brackets; nothing stands on stilts beside it | The chosen picture |
| The trunk | Vast, pale silver grey, fluted bark, buttress roots. No smooth cylinder, no spike roots | The chosen picture; the exclusion list |
| The body | Tall and narrow: a gabled house of two or three storeys, each about two figures tall | The chosen picture |
| The wall | A solid panelled wall of pale boards frames the openings. Opening share of a facade: 0.33 to 0.54. No glass slab as a wall | The teardown; the chosen picture agrees |
| The windows | Lancets about 0.75 m wide and 1.8 to 2.4 m tall, in pairs and threes under one pointed head, in tiers. Plain glass, not lit | The teardown; the chosen picture |
| The roof | Steep swept gables, one pitch for all main roofs of a building, a concave kick at the eave. The pitch is set on the first form against the chosen picture | The chosen picture; the teardown (one pitch) |
| The roof skin | Tiles in three tones of cream, brown and tan (a mix near 64, 28 and 7 percent). Modelled courses at the eave, the verge and the ridge over a plain plane. No dark slate, no pearl grey | His words; the teardown |
| The roof's edge | A carved barge board and a crest trim on every gable. One finial at the apex, in front of the roof and never through it. One restrained curl at most: no spike, no horn | The chosen picture; his rule for Rivendell finials |
| The eave | Carried on brackets or on an arcade; its depth as the chosen picture shows it | The teardown (carried); the chosen picture (depth) |
| Columns and posts | A stout order: height 6.5 to 9.5 times the width, with a base and a capital. Never a thin tube | The teardown |
| The walk | A covered arcade of pointed arches on such posts, with a rail of small pointed arches | The chosen picture; the kit's rail |
| Ornament | On trim along the members only: barge board, crest, rail, bracket, door frame. A few small pendants at bracket feet. No loose leaf, no circle or ring motif, no gold hoop, no emblem in a window | The teardown; the exclusion list |
| Joints | Every junction of parts has a cover piece. A carved strip ends on a straight stop and a block takes the corner. Wood grain runs along every member | The teardown; his marks on a Rivendell house (2026-11-27) |
| Edges | The arrises that a player sees from 3 m are chamfered (3 to 14 mm) | The teardown |
| Colours | Few: pale wood, pale bark, the three tile tones, a little white stone on the ground, a muted bronze for straps | The chosen picture; his words |
| Light | None in a piece: no glow, no lit window texture. A lamp post is a prop, and the scene builders put the light in | His words |
| Stone | A few pieces on the ground only: the hall, the court, the steps, the gate | His letter B on the stone question |

Changed against the handover: its trait 5 said "More opening than wall". It now reads "a solid frame round tall narrow
openings". The four reference buildings keep an opening share of 0.33 to 0.54, the rejected pilot house had 0.76 with
no wall at all, and the chosen picture shows panelled walls between its lancets. This is the lead's reading; the
maintainer has not confirmed it.

## Kept out

Each was in a rejected round or is dropped by his answers: glow slabs that fill a frame; circle motifs in rails; gold
hoops on roofs; smooth cylinder trunks; spike roots; thin single roof shells; stone drums round a tree; dark slate
roofs; the dark crown, warm timber and valley craft looks; the plain timber spiral stair; a wall of a trunk row with a
palisade ("Unrealistic for Lothlorien.").

## Forms, round 1

Each form is a kit bash by the method above, shown first as one sheet and one orbit file. The tree city forms come
first; the siege set follows (his letter B on the order).

| # | Form | From his kept pictures |
|---|---|---|
| 1 | The tall house on a trunk with a covered walk | The chosen picture |
| 2 | A platform ring round a trunk on a bracket ring | `tree_flet_ring` |
| 3 | A house that wraps a trunk | `tree_house_round_trunk` |
| 4 | A hall between two trunks | `tree_hall_between_trunks` |
| 5 | A lantern pavilion on a platform | `pavilion_lantern` |
| 6 | The arcade spiral stair round a trunk | `stair_arcade_spiral` |
| 7 | An arched footbridge between two platforms | `bridge_arched_footbridge` |
| 8 | A long ramp on slender arches | `bridge_ramp_on_arches` |
| 9 | A covered walk segment, straight and curved | The chosen picture |
| 10 | Steps between roots | `ground_steps_between_roots` |
| 11 | A fountain court | `ground_fountain_court` |
| 12 | The round council hall of white stone | `ground_council_hall` |
| 13 | The kit trunk with its roots and its collar seats | `kit_trunk` |
| 14 | A lamp post | His words on light |

Form 1 is built first and alone, to the level of a close look at every junction, because it is the picture he chose.
The other forms follow when he has seen it.

## Open with the maintainer

- The wall of the siege set. His letter says the bank with a trunk row; his note on the trunk row picture says
  "Unrealistic for Lothlorien." The lead's reading is a hedge on an earth bank behind a dry ditch, with the walk behind
  the hedge. Asked before the siege set starts.
- The gate. His note: a white stone gatehouse is "probably the best idea just because of Bannerlord". He has not seen
  the two redrawn gates.
- The changed trait 5 and every number of the table: confirmed or corrected on form 1.
