# Lothlorien kit v2: record of the work (issue #1621)

Started 2026-11-27 by the kingdom kits lead session. The design language is [lothlorien-design-language-v2.md](lothlorien-design-language-v2.md); the teardown that it rests on is [2026-11-27-elven-building-composition](../knowledge/teardowns/2026-11-27-elven-building-composition.md). The work files are on the build machine only (`E:/LOTRAOMAssets/_auto_workspace/kingdom_kits/lothlorien/kit_v2`; its `STATE.md` has the newest state at the top). Nothing of this kit is in the game module yet, and nothing was checked in the Modding Kit or in game. This record was written 16:27 on 2026-11-28.

## The maintainer's words

- 2026-11-27, on the concept review: the look is the pale lace picture ("This!"); roof tiles "Should blend in with the trees and forest feel. Maybe cream, brown, tan, etc."; no built in lights ("you can create lamb posts for us to use and put light in!"); the licensed elven building kit's parts may be used with one or two things changed on each; forms into the Kit first, the siege set after.
- 2026-11-28, on form 1 round 7 (a tall house on a sculpted tree): "warm is fine for the roof. You can use this as kit pieces. One thing is this does need a spiral staircase UP the tree to be able to be used from people on the ground".
- 2026-11-28, after round 8 with the stair: "The lothlorien concept is very very nice. I would spend some extra time putting details into the tree also. Lothlorien mallorn trees were also widely regarded for their beauty".

## Form 1, by round

| Round | What | State |
|---|---|---|
| 8 | A spiral stair from the ground to the deck (103 risers, six landings, rails, brackets on the bark) and the cut into kit pieces (527,686 triangles) | An independent check confirmed the walk both ways and found rail openings of up to 0.475 m and missing UVs |
| 9, 10a, 10b | The stair, the deck, the walk bay and the walk end as game assets (13,426, 5,618, 4,340 and 3,094 triangles), bodies, far levels; the rails closed for play by the body; two winder treads | Builders' gates pass; no recheck yet |
| 10 to 14 (tree) | The tree as one asset: bark from two real bark pictures, a root island each, eight knots baked from two sculpts, moss, 33,450 triangles | In work: the moss and the bark's repeat |
| 11 to 13 (crown) | A golden crown as its own asset (33,764 triangles) and leaf litter at the foot | In work: a denser leaf atlas, a wider dome |
| 10 to 12 (house) | The house as one asset (40,936 triangles, from 251,114) | In work: a white gable plate that the game cut lost, the roof's tile size and edge course, far levels |

## Decisions (LL14 to LL47), in short

- **Assets (LL17).** Five assets for this tree: the tree with its supports, the whole stair with its rails, the deck, the walk bay with its end, the house. The crown and the litter are two more (LL29, LL30).
- **Play (LL18).** Rail openings are closed for play by the body; the visible rail keeps its light pattern.
- **Files (LL20).** A game file carries triangles only; equality is checked by reading the file back.
- **The tree as a hero asset (LL25 to LL34, LL42, LL47).** Bark from real bark pictures, not procedural streaks; hero knots by the sculpt and bake process, each in an eye shaped outline along the grain with the trunk's own bark on it; moss as broad dull patches with a rim that fades to the bark. One correction of the lead: a dark blue tone on the shade side came from the render's sky light, not from the bark sets (LL32).
- **The house (LL35 to LL37).** A regular form is rebuilt from its own profile, never collapsed (posts by a lathe, arches as true arcs); the budget is 42,000 triangles; a card or an open sheet that can be seen from behind has two faces.
- **The crown (LL38 to LL46).** A dome wider than tall with sky between its bough masses; alpha test cards with two faces and no reliance on wind (wind, alpha blending on foliage and a card in the Kit are UNVERIFIED).

## Owed

The assembly of the whole tree as game assets in one view file; a recheck; the maintainer's look; a Kit import test (alpha test at 128 on the mips, a card's back face, green down normals, six material slots on the tree); the other forms of the design language; the siege set; lamp posts.
