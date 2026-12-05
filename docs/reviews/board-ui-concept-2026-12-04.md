# The Board Is Set: UI concept debate (2026-12-04)

Issue: #1721. Decision record: `d-20261204210245-0de0`. Raw material (gitignored): `.tmp/debate/board-ui/` in the
`design/board-ui-concept` worktree: facts, the two blind plans, every model's answer, the palettes and the scoring scripts.

## Question

Which one visual concept should every part of the board HUD wear, so that a player reads each number he decides by,
the ground of a hex and the side of a plate in under a second at 1920x1080, the middle of the field stays free, and the
look fits TAOM? The maintainer fixed the frame: concept and tone matter most; the top band must read; the style builds
on the ink brush and linocut role marks; no interlace, flourish, dwarven or elven flavour; tiles matter.

## How it was judged

`judge.py` and `judge2.py` score each palette: WCAG contrast for text (bar 4.5 body, 3 numbers) and the CIE76 distance
after a Machado 2009 colour-blind simulation for colours that must differ (bar 20). The first judge sampled the Rohan
field only. Gemini pointed out that the board also plays on other ground, so `judge2.py` adds the Harondor sand
(`#9D8257`) and the Mordor ash (`#29302F`) from run `20261204-021424`.

| Palette | Fails over 4 fields | Worst ground pair, Rohan | Worst ground pair, all fields | Sides, protan | Lowest body text | Lowest numeral |
|---|---|---|---|---|---|---|
| Change nothing | 17 | 1.8 | 1.8 | 56.2 | 7.28 | 4.52 |
| Plan A, Cut Slate and Cream Ink | 9 | 16.0 | 9.0 | 54.3 | 7.80 | 5.61 |
| Plan B, Ink and Iron | 15 | 4.9 | 4.9 | 67.5 | 5.54 | 3.91 |
| Codex, Woodblock Field Orders | 5 | 20.5 | 5.8 | 46.5 | 8.70 | 5.84 |
| Gemini, Woodblock and Vellum | 5 | 23.1 | 11.1 | 63.2 | 7.17 | 5.81 |
| Kimi, Field Atlas | 4 | 20.1 | 9.0 | 51.4 | 9.25 | 5.61 |
| Grok, Chalk on black iron | 4 | 26.4 | 16.5 | 61.4 | 9.70 | 5.61 |
| **Decided, light set on light fields** | **0** | **20.4** | 20.4 (Rohan, Harondor) | 63.2 | 7.17 | 5.81 |
| **Decided, dark set on Mordor** | **0** | | 24.2 (Mordor) | 63.2 | 7.17 | 5.81 |

A search over natural hues (`gsearch4.py`) found no single tint set that reaches 20 on every field: 12.7 at alpha 0.6,
14.5 at 0.7, 16.0 at 0.8. A near-black woods vanishes on the Mordor ash and a sand barren vanishes on the Harondor sand.
So the ground uses two tint sets, chosen by place, and the ground's name stays the second cue.

## Decided: Woodblock and Vellum

**Tone.** Every panel is a soot-black block cut by hand and printed in warm vellum ink, with one linocut edge. One brass
gold marks the single thing to press. Blue and coral mean "yours" and "theirs" and nothing else. The look is the same
family as TAOM's battle HUD, so a player moves between the two without a change of voice.

**Colours** (`#RRGGBBAA`):

| Use | Value |
|---|---|
| Panel | `#14110EF0` |
| Card well | `#1D1915FF` |
| Cut edge (linocut, 4 px) | `#C49B52C0`; `#F5D47AFF` on the primary action |
| Text / muted | `#F2EAD6FF` / `#C4B9A0FF` |
| Primary action | text and rule `#F5D47AFF`; fill `#E2B65AFF` with ink `#14110EFF` |
| Player / enemy | `#78BDF5FF` / `#F68564FF` |
| Plate body | player `#101E2EF5`, enemy `#33130FF5`, done `#1B1917F5`; the existing frame widget is the 2 px side rim |
| Bar track, health, nerve | `#0A0806D8`; health in the side colour (the lime `#8FB35A` goes); nerve `#BCA6E8FF` |
| Die stones (stone / numeral) | critical `#F2A23C` / `#14110E`; hit `#7C581E` / `#FFF3D4`; shield or ward `#294F73` / `#E2EFFA`; parry `#5A5650` / `#F2EAD6`; miss `#181512` / `#ABA291` |
| Popup values | good `#B8E07AFF`, bad `#E89AB8FF`, each with a sign or word; neither is a side colour |
| Ground, light fields (alpha 0.78) | woods `#1E2E29`, stony `#F4FEFF`, tall grass `#FAE25C`, marsh `#385E8F`, barren `#DF7C2B` |
| Ground, dark fields (alpha 0.65) | woods `#076A06`, stony `#F0F1F2`, tall grass `#C0AA1C`, marsh `#23B3DB`, barren `#E67D7D` |
| Deploy hexes | a rim in the player's blue `#78BDF5`, no fill, so the ground stays visible while placing |

**Type.** `minionpro` for body and numbers, as the battle HUD: minimum 18, body 19 to 21, plate counts and prices 24,
die numerals 26, band points 40, odds 44. Its digits are lining and of one width (glyph metrics in
`Main/_Module/GUI/Fonts/minionpro.fnt`). `ringbearer` for titles, as the battle HUD: band names 22, panel titles 22,
result 44. No `aniron`, no Fira. A black outline only on text over the field.

**Frames and marks.** One linocut 9-slice frame (`bd_cut_9`), a chipped die stone (`bd_die_9`) and a hex chip
(`bd_hex_chip`), all runtime sprites with a `.nine` file (`FrontEndSpriteService.cs:352-355`), so no bake. The role and
effect marks stay as they are.

**Plates and the band.** The band is one block 820 x 52. A plate's top never rises above the band's bottom plus 12. Plates
that overlap by more than a third of their width move apart sideways, keep their offset until another is 8 px better, and
show a 1 px leader to their squad when moved. The plate stays above its squad.

**The ground of a fight.** A hex with a squad has a rim and no fill (`the-board-is-set.md:71`), so in an attack the
strip names the ground of both hexes, with its chip.

**Cost.** Three small runtime sprites. Plates add no widget (the frame and body exist, `BoardHud.xml:22-24`). The popup
becomes a board panel of about 20 widgets while open, in place of the engine tooltip. Per frame: the clamp and push over
12 plates, no allocation. Undo: the colours are constants in `BoardPalette.cs` and `BoardTiles.cs` and brushes in
`TAOMBoardIsSet.xml`; one revert restores today's look.

## Taken from whom

- Gemini: the concept, the panel, side, plate and die colours; the biome trap; the runtime sprite route.
- Grok: deploy as a rim with the ground kept; the ground name for a hex with a squad; the plate clamp in `Place`.
- Kimi: the hysteresis and the leader line for moved plates.
- Codex: the full plate footprint (78 x 66, `BoardHud.xml:13`) for the clamp.
- Plan A: the slate tablet layout per part, used as the starting layout for the mockups.

## Refused and why

- Ground fills at alpha 0.85 to 0.96 (Codex, Grok, Kimi's barren 0.97): they pass the judge by painting over the field and
  hide the flat marsh puddles under the fill (`BoardTiles.cs:46`, fill at 0.17; puddles at 0.04, `BoardProps.cs:118`).
- Good and bad popup values in the side colours (plan A) or in teal (Gemini): an enemy's bonus reads as "yours"; teal is
  10.3 from the player's blue in one view.
- A rose barren on every field (Grok): it holds only where the word is printed; kept only in the dark set, where the
  search chose it.
- Far plates at 85 % (plan B): the numeral drops under its own minimum.

## Owed

- The maintainer's look at the mockup page, then his directions.
- Which places are dark fields. Only the Mordor place is measured dark; Pelennor is unmeasured.
- In a game: the ground reads in under a second on each place; no plate above the band in a run picture; the linocut
  edge holds at 1116 px wide without visible repeats.
