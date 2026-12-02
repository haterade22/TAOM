# Patreon newsletter: December 2026 (v2.0.42 and v2.0.43)

The long newsletter for supporters, published on Patreon on 2026-12-01, with 19 graphics. Each
picture shows here as its number and caption; the pictures are not in git. The kit that builds
it, and the steps for the next one, are in [tools/newsletter/](../../tools/newsletter/README.md).
The Chinese edition for Afdian is [2026-12-01-afdian-newsletter-zh.md](2026-12-01-afdian-newsletter-zh.md).

======== MESSAGE 1 of 1 ========

# The Road Goes Ever On: December 2026

Friends of the Free Peoples, and servants of the Shadow,

It has been a while. Our last newsletter went out in October, and the team has not stopped since. This issue covers everything we built in **v2.0.42 and v2.0.43**, the work that reaches our supporters in the **December development build**, and a deep dive into the new battle systems. It is long on purpose. Bookmark it, and come back whenever you want the numbers.

The public build stays at **v2.0.42**, and new builds now go to supporters only. Everything marked **Supporters' build** is in v2.0.43 and in the development build around 11 December. The few items marked **Public** are in v2.0.42, for everyone.

**The short version**
- **Supporters' build:** defend **Minas Tirith** in The Long Defeat, on Normal or Hard
- **Supporters' build:** two story battles from the books: **the Breaking of the Fellowship**, and Helm's Deep from Isengard's side
- **Supporters' build:** Erebor's first **war chariots**, pulled by armoured rams
- **Supporters' build:** every troop gets a **role**, 24 kingdoms their **specialists**, and every people its own way of war
- **Supporters' build:** **Trolls v1**, nine chariot troops, and command of the whole battle with your mouse
- **Supporters' build:** the **Mirkwood armour revamp**

## The December development build

*[Picture 01: The December development build]*

Around **11 December**, supporters get a development build. It holds everything marked **Supporters' build** in this newsletter, and the **revamp of the Mirkwood armour**.

A development build is exactly that. It is work in progress. Some of the new work below ran in our own test battles, but you will be the first people to play most of it. Numbers will change, some things will feel wrong, and your reports decide what we fix first. We post the install notes with the build.

## Deep dive I: every soldier has a purpose

*Supporters' build. In field battles and sieges, on from the start. Not in the Training Grounds or tournaments. You can switch it off in Mod Options.*

Until now, Bannerlord knew four kinds of soldier: infantry, archer, cavalry and horse archer. A Gondor spearman and an Uruk berserker were the same thing to the game. Not any more. **Every one of more than 1,100 troops now has a role**, and the role decides what that soldier is good at.

### How a troop gets its role

- Most roles come from the gear the troop carries. A spear in the main hand makes a spearman. A two-handed weapon, or a one-handed weapon with no shield, makes shock infantry. A bow on a horse makes a horse archer.
- A few elite roles we chose by hand, because gear alone cannot show them: pikemen, shieldbearers, guards, berserkers, longbowmen, cataphracts, outriders and more.
- Every troop also has a **weight**: light, medium or heavy, measured against the usual armour of its tier. Trolls and the great beasts are extra heavy or colossal.
- A role belongs to the troop. When you upgrade a soldier, he takes the role of his new troop.
- You can read the role on each troop's encyclopedia page. Hover over it to see every bonus. In the troop tree, a short code (SP, G, HA and so on) sits on each card.

*[Picture 02: Troop roles, part 1: on foot, bows and crossbows]*

*[Picture 03: Troop roles, part 2: riders, beasts, leaders and weights]*

### Three things to try

- **Spears against horse.** A spearman who stands still with his spear set hits a charging rider 40% harder, and may make the horse rear. Halt your spear line before the charge lands.
- **Shock troops at a run.** Shock infantry and berserkers hit hardest when they run into the enemy. Order the charge from a distance, not from a standing start.
- **Guards hold the line.** Guards steady the nerve of every friend within 8 m. Put them where your line will bend.

**The shield breaker.** Players asked for a troop that answers a shield wall. Shock infantry and berserkers now do 40% more damage to a shield that blocks them. A kingdom that specialises in them raises that to 46, 52 or 60%. Our duel calculator says a typical shield now breaks after about five blocked blows instead of seven. Isengard's berserkers and Umbar's shock troops break shields fastest. The calculator is our only measure so far: tell us how it feels in battle.

## Deep dive II: the kingdoms and their specialists

*Supporters' build.*

The kingdoms of Middle-earth are now known for their own soldiers. Isengard's pikes and berserkers. Dale's longbowmen. Rohan's lancers. Rhûn's cataphracts and chariots. Dunland's light hill-men. We set the specialties of 24 kingdoms by hand, troop by troop. Khand fields Rhûn's troops and Âbanissa Harad's. Rhudaur, South Rhovanion, the Misty Mountain Orcs and the Goblins of Blue Craig have no specialty yet.

### How a specialty works

- A specialty has a tier: **Uncommon** (green), **Rare** (purple) or **Legendary** (orange).
- The tier multiplies that role's bonuses for that kingdom's troops: **×1.15, ×1.3 or ×1.5**. Shock infantry charge 25% harder. Isengard's Legendary berserkers charge harder still.
- Stamina bonuses grow with the tier. Penalties never do.
- You see a kingdom's specialties on its kingdom page, and on the kingdom selection screen before you start a campaign.
- The role code on each troop card takes the colour of its tier, so you can read a troop tree at a glance.
- Bandit peoples (the Dunland raiders, the Rhûn raiders, the Corsairs and the others) share their parent kingdom's specialties and its bonuses.

**The assassin mark.** 84 named troops carry an extra mark, orange on their troop page: the Black Númenóreans of Mordor's temple, the Rangers of Ithilien, and others. They do 15% more damage, cut through 15% of armour, and the shooters among them reload faster. In the troop tree, their code takes the colour of their kingdom's tier. Gondor, Harad, Mordor and Dol Guldur have the Legendary mark.

*[Picture 04: Kingdom specialties: Elves, Dwarves and the Men of the West]*

*[Picture 05: Kingdom specialties: the East, the South and the Shadow]*

## Deep dive III: every people fights its own way

*Supporters' build. Field battles and sieges.*

A role says what a soldier does. His people say how he does it. Each people now takes its dead, its numbers, the fall of its general and the ground under its feet in its own way.

- **Orcs and goblins** (not the Uruk-hai of Isengard or Dol Guldur) fight worse under the sun and better at night. Their arrows are poisoned. They care little for their own dead, grow bold when they are winning, and lose heart when their general falls. So kill the chieftain.
- **Elves** feel every death, and fight best under the trees. Elven arrows in elven hands, and the named elven blades in any hand, bite deeper into orcs.
- **Dwarves** are stubborn. In the mountains and the snow they take less damage, and when they are outnumbered their shield line does not break.
- **Rohan's riders** are strongest on open ground. When Rohan's general falls, every Rider rages and hits harder for 30 seconds.
- **Gondor** takes less damage in a siege and in a shield wall. **Dale's** bowmen shoot harder on the plain and the snow.
- **Gundabad** fights best in the snow and the mountains. Its banner bearers, like Rohan's, drive the charge harder the longer the battle lasts.

*[Picture 06: Every people fights its own way]*

> Try this: the next time a troll walks at your line, send spears, not swords. A troll takes half again as much damage from a spear thrust.

## Deep dive IV: the enemy thinks too

*Supporters' build. The square, the screen and the ring are for field battles, not sieges.*

Roles are not only for you. The game's own captains use them.

- **The square.** When enemy horse ride at a company with enough spearmen, it halts and forms a square, spears out. Spearmen in a square take less piercing damage.
- **The screen.** Cavalry rides at the nearest company, so spearmen at the back never met a charge. Now an AI spear company moves into the path between the enemy horse and its own archers.
- **The ring.** With enough men, the spearmen close a ring around their archers, and the archers stand inside it. In our last eight test battles against 61 Rohan riders, the ring formed every time and 235 of 240 archers lived.
- **The right weapon.** A soldier who carries a spear and a sword now draws the spear when cavalry charges, leans toward the sword on the walls, and otherwise fights with the weapon he is better at. This goes for your own soldiers too.
- When you lead the army, your own soldiers also form up by role: beast riders and chariots together, apart from the horsemen.

*[Picture 07: The captains of the field: square, screen and ring]*

A warning from our own tests: in one battle, 61 riders charged 40 AI spearmen and 30 archers, and the AI side lost nobody. The spear rows together may be too strong. Tell us what you see.

## Deep dive V: Trolls, version 1

*Supporters' build.*

Hill trolls finally have a full set of their own animations, and the code to fight like trolls. This is version 1. Version 2 will refine the animations and add more detail.

- **Troll strike.** One swing hits up to five men in its arc for 50 to 70 damage. It cannot be blocked, and it throws riders from their horses. A shield halves the blow and keeps its bearer on his feet, but each strike costs the shield 30% of its strength. The fourth strike breaks it.
- **Stomp.** The troll's kick is now a stomp. It floors every man in a 3 m ring, and nothing interrupts it.
- **Ground slams.** Overhead, left and right. The overhead slam floors up to ten men.
- **Roar.** Every enemy within 12 m loses heart. Once a minute.
- The game's trolls use their slams and roar on their own. A troll you play uses them with V and a direction. Those keys will change.
- New troop: the **Gundabad mountain troll**.

*[Picture 08: Trolls v1: the move set]*

## The chariots roll

*Supporters' build: Erebor's first chariots (v2.0.43) and the nine chariot troops.*

In v2.0.43, Erebor's first war chariots rolled out: two armoured war rams pulling a dwarven car, with a dwarf on board who fights with spear, shield and axe.

In the supporters' build, **every chariot is its own troop**: six for Rhûn and three for Erebor.

- **Rhûn** gets a full line of five, from the Raider-Chariot to the Warlord Chariot, starting from the Wain Footman. Rhûn's chariots run at speed 75. The fastest horse in Middle-earth has 68.
- **Khamûl's Black Chariot** stands alone. It wears Khamûl's own armour. You buy it from the Rhûn emissary, or earn it as a vassal of Rhûn.
- **Erebor's** Ram-Breaker now becomes a Ram Chariot, then a War Chariot, then the Steel Chariot, the lord's car. The ram chariots have a lower manoeuvre than Rhûn's (20 against 25): a heavier machine, harder to steer.
- Chariots ram what they run into, and Rhûn and Erebor are Legendary at it. But their animals take three times the damage from arrows. Archers, aim for the team.

*[Picture 09: The chariots: in battle, and from concept to model]*

*[Picture 10: Nine chariots, two lines]*

Next in the chariot workshop: more dwarven ram chariots, then **orc warg chariots for Gundabad**.

## Command from above

*Supporters' build. Single-player battles.*

Press **Q** in battle, and the Seat of Seeing lifts your view off your hero into a commander's camera. In the supporters' build, you can run the whole battle from there with your mouse, like a strategy game.

- Click a company to select it. Drag a box to select several. Right-click to move, or to charge the enemy under the cursor.
- **Company cards** along the bottom show each company's men, strength, morale and arrows.
- **Paths of the Host:** green arrows on the ground show where a company marches, red ones where it charges. Hold Space to see every road.
- **Range arcs** show how far your selected archers reach. The enemy under your cursor glows ember, so you know what a right click attacks.
- Two new stances: **Ride to Ruin** (march, and charge anything that comes near the road) and **Keep Watch** (hold a point, and charge whoever comes within 40 m).
- **Keep the Shape:** a circle, square or column keeps its shape when you move it.
- Time buttons: slow the battle down, pause it, or speed it up to ten times.

*[Picture 11: The Seat of Seeing: controls]*

### Bigger battles, if your machine can take them

- **Large Battles** (optional, off at first, in Mod Options): about twice as many foot soldiers in a field battle or a Custom Battle.
- **Lighten the Host** (optional, off at first, in Mod Options): when a field battle grows past a size you set (1,500 at first), five of your graphics options step down for that battle, and come back after it.
- The battle screen now wears the TAOM look: stone, gold and cream, in place of the base game's neon green.

## A living Middle-earth

All of the campaign work below is in the supporters' build.

- **Realm power** (supporters' build): when you start a campaign, make the Shadow or the Free Peoples 50% stronger, or set each realm yourself, from half to double. It changes the size of their lords' parties and garrisons, their militia and volunteers, their wages, and how hard they fight in auto-resolve. Your own clan is never scaled. (A console command also sets the scaling of parties and garrisons.)
- **The hosts live off raids** (supporters' build): Gundabad, the Misty Mountain Orcs, the Goblins and Blue Craig take double loot from every village they raid, and their lords raid more often. Play one of them, and so do you.
- **The war takes time** (supporters' build): with victory switched on, the War of the Ring now lasts at least two years. Before, it could end minutes after the Full War began.
- **Events of Middle-earth** (supporters' build, single-player): 98 of the game's 101 random map events now read as Middle-earth, for your side and your people, and one is gone. Elves never fall sick. No more Calradia.
- **Old friends know you** (supporters' build, single-player): take a hero of the books with Player Switcher, or bring a lore companion, and old friends greet them. Thranduil greets Legolas as his son, and Elrond calls Aragorn "Estel".
- **Voices** (supporters' build): Sauron, Saruman and the Nine speak to you in their own words, and every realm's ruler speaks in its own voice. Dwarf, elf and orc notables join them.
- **Wanderers** (supporters' build): wanderers stay on their own side. No more orcs drinking in a Free Peoples tavern.

*[Picture 12: A living Middle-earth]*

## Supporters' build: new battles to fight

*Supporters' build, in v2.0.43. Needs Bannerlord v1.5.7 (Steam beta branch). Your v2.0.42 campaigns still load.*

- **The Long Defeat: Minas Tirith.** The second fortress. You are Prince Imrahil, holding the first circle against Mordor, and Gorbag, Gothmog and the Witch-king lead every fourth wave. Choose Normal or Hard. Hard sends a quarter more enemies, and each difficulty keeps its own best run.
- **The Breaking of the Fellowship.** For 10 days, the War Chronicle offers the fight at Parth Galen. Free Peoples players stand with the Fellowship and keep Boromir alive. Shadow players lead 20 Uruk-hai and hunt him. **Boromir can live.**
- **Helm's Deep from both sides.** Shadow players can now storm the walls with 350 Uruk-hai and men of Isengard. If the Deep falls, Rohan raises fewer volunteers for the rest of the campaign.
- **The Training Grounds.** The town arena has a new name, wave fights where you bet on yourself, and team practice in Free Peoples towns.

*[Picture 13: New battles to fight]*

### Also in the supporters' build

- **Elven voices:** male elves fight and shout in their own voice. Legolas speaks when he joins the defence.
- **Battle Gear Loot** (optional, off at first, in Mod Options): beaten enemies can drop the gear they fought in, but never heavy, elite or lord armour.
- **Birth and Aging** is now a switch on the new campaign screen. You no longer need a separate module.
- **Isengard** fields bigger parties and armies. Its bigger clans come with a new campaign.
- The faction screen shows every faction's character in 3D.
- The giant spider has its own animations, and wargs and dire wolves move their legs at the right pace.
- **Public, in v2.0.42:** caravan guards cost about a third less, and your own caravans travel faster.
- TAOM's pop-ups now pause the campaign map.
- **Co-op:** your TAOM career is saved on the server.

### Fixed in the supporters' build

- The crash after "X has been eliminated" (**public**: also fixed in v2.0.42).
- The crash when you clicked a battle that had half ended.
- Battles that froze during dwarf attacks.
- The Elite Emissary charged twenty times the price.
- Promoted companions lost the gear you gave them.
- And many smaller fixes to names, gear and text.

## From the art workshop

None of this is in the game yet. It is the work that will rebuild the great cities of the Elves and the Dwarves. The paintings are concept art: the target we build toward. The grey pictures are our real models, before stone and carving.

### Rivendell

A full set of walls, halls and gardens for the Last Homely House. The building forms are approved for our scene builders. The carved parts (gables, brackets, leaf windows and the rib-domed pavilion) are sculpted. Next: the great gable, the hall front, and the breach in the wall.

*[Picture 14: Rivendell]*

### Lothlórien

Houses and walks high in the mallorn trees. The first tree house, with its stair winding up the trunk, is approved. Now the mallorn itself gets the detail it deserves: real bark, roots, moss, and a golden crown.

*[Picture 15: Lothlórien]*

### Mirkwood

Thranduil's realm: walls of root and stone, a gate in the hill, and a throne in the deep. The form of the siege wall is approved. Now every bay gets carved by hand, until it looks like the work of a master.

*[Picture 16: Mirkwood]*

### The Gate of Erebor

The great gate of the Lonely Mountain, built for sieges. We will be honest: our first model did not look like the work of dwarven master masons, so we are rebuilding it, concept by concept. The layout of the broken walls is approved, and the new model stands in clay. Every picture of the gate below is our own model, not concept art.

*[Picture 17: The Gate of Erebor]*

*[Picture 18: Battles this month: screenshots from our test battles]*

## Built in the open

*[Picture 19: Built in the open]*

Everything in this newsletter is a work in progress, and we will keep polishing it as we go. We ship early, we play it with you, and we fix what you find.

This team cares deeply about one thing: the ultimate Lord of the Rings experience in Bannerlord. Our way of building it is not for everyone, and that is okay. If you want a finished, perfect total conversion today, we wish you luck. If you enjoy the journey, the speed, and the way this mod grows in front of you, thank you. Your support is what keeps us going.

### Thank you

REDACTEDSTUFF for the command view, realm power, the Middle-earth map events and a long list of fixes. KEYforcez for the trolls. TierOneTemplar for the elven voices and Legolas's lines. MinimalCash63 for co-op careers and many fixes. Thyrell for the stats plate art. And every one of you who sent a bug report: several changes above started with yours.

### Your turn

When the build lands, post every bug in our Discord's bug channel, with what you were doing when it happened. See you in Middle-earth.

Which part of the supporters' build will you try first? Tell us in the comments.

======== END ========

## Sources (not for Patreon)

Window: the v2.0.42 and v2.0.43 work, commits 2026-11-17 to 2026-12-01 on `bannerlord-1.5.x`
(origin trunk read 2026-12-01). Built 2026-12-01.

### What is public and what is not

- CONFIRMED by the maintainer on 2026-12-01: v2.0.42 (tag of 2026-11-20) is the public build
  everywhere, and v2.0.43 and later builds are for supporters only. Chinese players on Afdian get
  the new build around 11 to 12 December.
- So the newsletter marks as "Public" only what tag v2.0.42 holds beyond v2.0.41: the
  eliminated-clan crash fix, the enlisted siege fix, the caravan guard wage and faster caravans
  (`docs/releases/v2.0.42-discord.md`). Everything else is "Supporters' build": tag v2.0.43
  (2026-11-25) and the trunk commits after it.
- The first draft called the v2.0.43 tag "Out now". Both editions were corrected on 2026-12-01.
- ASSUMED, not verified: that the development build holds every trunk item named here.

### Sources read

- Commit bodies of every player-facing `v2.0.42` and `v2.0.43` commit (fact sheet:
  scratchpad `features.md`, 159 commits indexed).
- `docs/features/troop-roles.md` and `Main/_Module/ModuleData/troop_roles/troop_roles.json` on
  origin trunk (the kingdom graphics are generated from this file by `_src/gen_kingdoms.py`).
- `troll_skills_config.json`, `combat_mechanics_config.json` (`trollStrikes`) on origin trunk.
- `docs/features/chariot.md`, `horde-plunder.md`, and the feature docs named in `features.md`.
- `docs/releases/v2.0.43-discord.md`, `docs/releases/2026-11-30-progress-discord.md`.
- Art state files: `kingdom_kits/*/STATE.md`, the chariot NIGHT_LOG and MORNING_REPORT.

### UNVERIFIED or owed

Both editions were published on 2026-12-01 with the items below as written. The next edition checks
them again.

- **Mirkwood armour revamp:** no work record and no new pictures found on E: or in git. The
  dev-build card uses `Art Renders/mirkwood armor.png` (the gold set, file date 2026-09-28).
  Replace it with the revamp pictures, and confirm the render may be shown.
- **Credits:** CONFIRMED by the maintainer on 2026-12-01: "Luiz" in the commit bodies and
  REDACTEDSTUFF are the same person. The newsletter uses REDACTEDSTUFF, as the Discord posts do.
- **Erebor gate pictures:** on the maintainer's word (2026-12-01), the gallery shows only our own
  model: `erebor_gate/package/preview/P_rock_three_quarter_far.png`, `P_front_150m_eye.png` and
  `P_close_gate_60m_breached.png` (the stage 5 package, clay renders of 2026-11-30). The concept
  painting is out. No Kit or game picture exists: the gate's state file says Kit and game
  UNVERIFIED, and no Erebor prefab is in the module.
- **Not tested in game** (by their commit bodies): nearly every supporters' build item, including
  troop roles, tiers, role codes, assassin marks, shield breaker, weapon choice, the spear ring's
  shooting, war beast charge, Trolls v1 parts, nine chariot troops and their look, the Seat's
  mouse command and cards, Large Battles, Lighten the Host, realm power screen, horde plunder,
  incidents, lore greetings, the wanderer side rule, the battle screen look.
- All role, culture and troll numbers are start values.
- Concept paintings (Rivendell, Lothlórien, Mirkwood, Erebor gate, chariot concepts) were made
  with an image generator from the team's briefs; the graphics caption them "concept art".
- The chariot art folder name carries an outside author's name. No public text or picture names
  that author.
- "Our Discord's bug channel" stands for the real channel name.
- Patreon's custom button: suggested text "Join us on Discord", with the server invite link.
- **Orc warg chariots for Gundabad** ("next in the chariot workshop", and the chariot gallery's
  "Orc warg chariots: next"): no repo doc or commit names them. The source is the maintainer's own
  plan in the chariot work notes. Confirm before posting, or cut.
- **Role codes in tier colours, and the Troops section on the kingdom selection screen:** never seen
  in a game (`docs/features/troop-roles.md` open checks; RCA `rca-role-list-2026-12-01`). The
  footer of the kingdom graphics says "Tier colours", not "as in game".

### Fact check (2026-12-01)

An independent checker read the text and every graphic against the origin trunk docs, data and
commit bodies (`git tag --contains` for the release split). About 90 claims checked correct. Fixed
after it:

1. Bannerlord's classes: four (infantry, archer, cavalry, horse archer), not three.
2. Thyrell: "stats plate art" (commit 415277404, the v2.0.43 note), not "army panel art".
3. Realm power: the party and garrison scaling with its console command shipped in v2.0.43
   (53e9d6867, `v2.0.42` subject); the new-campaign screen (061ca88c1) and militia, volunteers,
   strikes and wages (c4f97509a) are trunk only. Text and campaign graphic say so.
4. Caravans and the eliminated-clan crash shipped in tag v2.0.42: the headings now read "Also out
   now, in v2.0.42 and v2.0.43" and "Fixed in v2.0.42 and v2.0.43".
5. Ram chariots: "a lower manoeuvre than Rhûn's (20 against 25)", per `chariot.md`; the turn width
   is unmeasured, so "turn wider" is gone.
6. War length: 36d83cd3e says the war "could" end minutes after the Full War; the "ten minutes"
   and "players saw" wording is gone.
7. Events: 98 of 101 reworded, Gnostic Boys disabled, two kept in base-game text
   (`incident-voices.md`); single-player.
8. Kingdoms: "24 kingdoms" have specialties; the text names Khand and Âbanissa (other peoples'
   troops) and Rhudaur, South Rhovanion, the Misty Mountain Orcs and Blue Craig (none yet).
9. Orcs and goblins: the Uruk-hai of Isengard and Dol Guldur have no race row and are exempt.
10. The ring: 235 of 240 archers lived in the eight runs on the engine-based ring, against 61
    riders (`troop-roles.md`, the runs of 2026-11-30). The old "354 of 360 over twelve" summed
    three builds. "The archers keep shooting" is gone: no counter shows it.
11. Lore greetings: a hero taken with Player Switcher, or a lore companion (0ee58c0b6);
    single-player.
12. Assassin mark: orange on the troop page; in the tree the code takes the tier colour.
13. Kingdom footer: "Tier colours" in place of "Colours as in game".
14. The dev-build warning now says most of the work is new to players.

Gate: `python tools/check_discord_post.py <framed copy> --limit 100000` exits 0 (19,629
characters). It first asked for a "The short version" line, a closing question, and no tester
wording; the text was changed, not the gate.
