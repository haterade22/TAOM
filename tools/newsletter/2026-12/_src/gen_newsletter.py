"""Build the Patreon newsletter: paste page, preview page, Markdown copy, and numbered upload images.

Facts come from the commit bodies, feature docs and troop_roles.json read on 2026-12-01
(sources in ../SOURCES.md). Prose rule: no em or en dash.
"""
import html
import re
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
IMG = ROOT / "images"
UP = ROOT / "upload"

TITLE = "The Road Goes Ever On: December 2026"

# Block kinds: h2, h3, p, ul, img, quote, note, hr, button
B = []
img_no = [0]


def h2(t): B.append(("h2", t))
def h3(t): B.append(("h3", t))
def p(t): B.append(("p", t))
def ul(*items): B.append(("ul", list(items)))
def short(*items): B.append(("short", list(items)))
def quote(t): B.append(("quote", t))
def note(t): B.append(("note", t))
def hr(): B.append(("hr", None))


def img(stem, alt):
    img_no[0] += 1
    B.append(("img", (img_no[0], stem, alt)))


# ---------------------------------------------------------------- opening
p("Friends of the Free Peoples, and servants of the Shadow,")
p("It has been a while. Our last newsletter went out in October, and the team has not stopped since. "
  "This issue covers everything we built in <b>v2.0.42 and v2.0.43</b>, the work that reaches our supporters in "
  "the <b>December development build</b>, and a deep dive into the new battle systems. "
  "It is long on purpose. Bookmark it, and come back whenever you want the numbers.")
p("The public build stays at <b>v2.0.42</b>, and new builds now go to supporters only. Everything marked "
  "<b>Supporters' build</b> is in v2.0.43 and in the development build around 11 December. "
  "The few items marked <b>Public</b> are in v2.0.42, for everyone.")

short("<b>Supporters' build:</b> defend <b>Minas Tirith</b> in The Long Defeat, on Normal or Hard",
   "<b>Supporters' build:</b> two story battles from the books: <b>the Breaking of the Fellowship</b>, and Helm's Deep from Isengard's side",
   "<b>Supporters' build:</b> Erebor's first <b>war chariots</b>, pulled by armoured rams",
   "<b>Supporters' build:</b> every troop gets a <b>role</b>, 24 kingdoms their <b>specialists</b>, and every people its own way of war",
   "<b>Supporters' build:</b> <b>Trolls v1</b>, nine chariot troops, and command of the whole battle with your mouse",
   "<b>Supporters' build:</b> the <b>Mirkwood armour revamp</b>")

# ---------------------------------------------------------------- dev build
h2("The December development build")
img("devbuild", "The December development build")
p("Around <b>11 December</b>, supporters get a development build. It holds everything marked "
  "<b>Supporters' build</b> in this newsletter, and the <b>revamp of the Mirkwood armour</b>.")
p("A development build is exactly that. It is work in progress. Some of the new work below ran in our own test "
  "battles, but you will be the first people to play most of it. "
  "Numbers will change, some things will feel wrong, and your reports decide what we fix first. "
  "We post the install notes with the build.")

# ---------------------------------------------------------------- troop roles
h2("Deep dive I: every soldier has a purpose")
note("Supporters' build. In field battles and sieges, on from the start. Not in the Training Grounds or tournaments. "
     "You can switch it off in Mod Options.")
p("Until now, Bannerlord knew four kinds of soldier: infantry, archer, cavalry and horse archer. A Gondor spearman and an Uruk "
  "berserker were the same thing to the game. Not any more. <b>Every one of more than 1,100 troops now has a role</b>, "
  "and the role decides what that soldier is good at.")
h3("How a troop gets its role")
ul("Most roles come from the gear the troop carries. A spear in the main hand makes a spearman. A two-handed weapon, "
   "or a one-handed weapon with no shield, makes shock infantry. A bow on a horse makes a horse archer.",
   "A few elite roles we chose by hand, because gear alone cannot show them: pikemen, shieldbearers, guards, "
   "berserkers, longbowmen, cataphracts, outriders and more.",
   "Every troop also has a <b>weight</b>: light, medium or heavy, measured against the usual armour of its tier. "
   "Trolls and the great beasts are extra heavy or colossal.",
   "A role belongs to the troop. When you upgrade a soldier, he takes the role of his new troop.",
   "You can read the role on each troop's encyclopedia page. Hover over it to see every bonus. In the troop tree, "
   "a short code (SP, G, HA and so on) sits on each card.")
img("roles_1", "Troop roles, part 1: on foot, bows and crossbows")
img("roles_2", "Troop roles, part 2: riders, beasts, leaders and weights")
h3("Three things to try")
ul("<b>Spears against horse.</b> A spearman who stands still with his spear set hits a charging rider 40% harder, "
   "and may make the horse rear. Halt your spear line before the charge lands.",
   "<b>Shock troops at a run.</b> Shock infantry and berserkers hit hardest when they run into the enemy. "
   "Order the charge from a distance, not from a standing start.",
   "<b>Guards hold the line.</b> Guards steady the nerve of every friend within 8 m. Put them where your line will bend.")
p("<b>The shield breaker.</b> Players asked for a troop that answers a shield wall. Shock infantry and berserkers now "
  "do 40% more damage to a shield that blocks them. A kingdom that specialises in them raises that to 46, 52 or 60%. "
  "Our duel calculator says a typical shield now breaks after about five blocked blows instead of seven. Isengard's "
  "berserkers and Umbar's shock troops break shields fastest. The calculator is our only measure so far: tell us how it feels in battle.")

# ---------------------------------------------------------------- kingdoms
h2("Deep dive II: the kingdoms and their specialists")
note("Supporters' build.")
p("The kingdoms of Middle-earth are now known for their own soldiers. Isengard's pikes and berserkers. Dale's "
  "longbowmen. Rohan's lancers. Rhûn's cataphracts and chariots. Dunland's light hill-men. "
  "We set the specialties of 24 kingdoms by hand, troop by troop. Khand fields Rhûn's troops and Âbanissa Harad's. "
  "Rhudaur, South Rhovanion, the Misty Mountain Orcs and the Goblins of Blue Craig have no specialty yet.")
h3("How a specialty works")
ul("A specialty has a tier: <b>Uncommon</b> (green), <b>Rare</b> (purple) or <b>Legendary</b> (orange).",
   "The tier multiplies that role's bonuses for that kingdom's troops: <b>×1.15, ×1.3 or ×1.5</b>. "
   "Shock infantry charge 25% harder. Isengard's Legendary berserkers charge harder still.",
   "Stamina bonuses grow with the tier. Penalties never do.",
   "You see a kingdom's specialties on its kingdom page, and on the kingdom selection screen before you start a campaign.",
   "The role code on each troop card takes the colour of its tier, so you can read a troop tree at a glance.",
   "Bandit peoples (the Dunland raiders, the Rhûn raiders, the Corsairs and the others) share their parent kingdom's "
   "specialties and its bonuses.")
p("<b>The assassin mark.</b> 84 named troops carry an extra mark, orange on their troop page: the Black Númenóreans of Mordor's temple, "
  "the Rangers of Ithilien, and others. They do 15% more damage, cut through 15% of armour, and the shooters among them "
  "reload faster. In the troop tree, their code takes the colour of their kingdom's tier. Gondor, Harad, Mordor and Dol Guldur have the Legendary mark.")
img("kingdoms_1", "Kingdom specialties: Elves, Dwarves and the Men of the West")
img("kingdoms_2", "Kingdom specialties: the East, the South and the Shadow")

# ---------------------------------------------------------------- peoples
h2("Deep dive III: every people fights its own way")
note("Supporters' build. Field battles and sieges.")
p("A role says what a soldier does. His people say how he does it. Each people now takes its dead, its numbers, "
  "the fall of its general and the ground under its feet in its own way.")
ul("<b>Orcs and goblins</b> (not the Uruk-hai of Isengard or Dol Guldur) fight worse under the sun and better at night. Their arrows are poisoned. They care "
   "little for their own dead, grow bold when they are winning, and lose heart when their general falls. So kill the chieftain.",
   "<b>Elves</b> feel every death, and fight best under the trees. Elven arrows in elven hands, and the named elven "
   "blades in any hand, bite deeper into orcs.",
   "<b>Dwarves</b> are stubborn. In the mountains and the snow they take less damage, and when they are outnumbered "
   "their shield line does not break.",
   "<b>Rohan's riders</b> are strongest on open ground. When Rohan's general falls, every Rider rages and hits harder for 30 seconds.",
   "<b>Gondor</b> takes less damage in a siege and in a shield wall. <b>Dale's</b> bowmen shoot harder on the plain and the snow.",
   "<b>Gundabad</b> fights best in the snow and the mountains. Its banner bearers, like Rohan's, drive the charge harder the longer the battle lasts.")
img("peoples", "Every people fights its own way")
quote("Try this: the next time a troll walks at your line, send spears, not swords. A troll takes half again as much damage from a spear thrust.")

# ---------------------------------------------------------------- tactics
h2("Deep dive IV: the enemy thinks too")
note("Supporters' build. The square, the screen and the ring are for field battles, not sieges.")
p("Roles are not only for you. The game's own captains use them.")
ul("<b>The square.</b> When enemy horse ride at a company with enough spearmen, it halts and forms a square, spears out. "
   "Spearmen in a square take less piercing damage.",
   "<b>The screen.</b> Cavalry rides at the nearest company, so spearmen at the back never met a charge. Now an AI spear "
   "company moves into the path between the enemy horse and its own archers.",
   "<b>The ring.</b> With enough men, the spearmen close a ring around their archers, and the archers stand inside it. "
   "In our last eight test battles against 61 Rohan riders, the ring formed every time and 235 of 240 archers lived.",
   "<b>The right weapon.</b> A soldier who carries a spear and a sword now draws the spear when cavalry charges, leans "
   "toward the sword on the walls, and otherwise fights with the weapon he is better at. This goes for your own soldiers too.",
   "When you lead the army, your own soldiers also form up by role: beast riders and chariots together, apart from the horsemen.")
img("tactics", "The captains of the field: square, screen and ring")
p("A warning from our own tests: in one battle, 61 riders charged 40 AI spearmen and 30 archers, and the AI side lost "
  "nobody. The spear rows together may be too strong. Tell us what you see.")

# ---------------------------------------------------------------- trolls
h2("Deep dive V: Trolls, version 1")
note("Supporters' build.")
p("Hill trolls finally have a full set of their own animations, and the code to fight like trolls. This is version 1. "
  "Version 2 will refine the animations and add more detail.")
ul("<b>Troll strike.</b> One swing hits up to five men in its arc for 50 to 70 damage. It cannot be blocked, and it throws "
   "riders from their horses. A shield halves the blow and keeps its bearer on his feet, but each strike costs the "
   "shield 30% of its strength. The fourth strike breaks it.",
   "<b>Stomp.</b> The troll's kick is now a stomp. It floors every man in a 3 m ring, and nothing interrupts it.",
   "<b>Ground slams.</b> Overhead, left and right. The overhead slam floors up to ten men.",
   "<b>Roar.</b> Every enemy within 12 m loses heart. Once a minute.",
   "The game's trolls use their slams and roar on their own. A troll you play uses them with V and a direction. Those keys will change.",
   "New troop: the <b>Gundabad mountain troll</b>.")
img("trolls", "Trolls v1: the move set")

# ---------------------------------------------------------------- chariots
h2("The chariots roll")
note("Supporters' build: Erebor's first chariots (v2.0.43) and the nine chariot troops.")
p("In v2.0.43, Erebor's first war chariots rolled out: two armoured war rams pulling a dwarven car, with a dwarf "
  "on board who fights with spear, shield and axe.")
p("In the supporters' build, <b>every chariot is its own troop</b>: six for Rhûn and three for Erebor.")
ul("<b>Rhûn</b> gets a full line of five, from the Raider-Chariot to the Warlord Chariot, starting from the Wain Footman. "
   "Rhûn's chariots run at speed 75. The fastest horse in Middle-earth has 68.",
   "<b>Khamûl's Black Chariot</b> stands alone. It wears Khamûl's own armour. You buy it from the Rhûn emissary, or earn it as a vassal of Rhûn.",
   "<b>Erebor's</b> Ram-Breaker now becomes a Ram Chariot, then a War Chariot, then the Steel Chariot, the lord's car. "
   "The ram chariots have a lower manoeuvre than Rhûn's (20 against 25): a heavier machine, harder to steer.",
   "Chariots ram what they run into, and Rhûn and Erebor are Legendary at it. But their animals take three times the "
   "damage from arrows. Archers, aim for the team.")
img("gal_chariots", "The chariots: in battle, and from concept to model")
img("chariot_lines", "Nine chariots, two lines")
p("Next in the chariot workshop: more dwarven ram chariots, then <b>orc warg chariots for Gundabad</b>.")

# ---------------------------------------------------------------- seat
h2("Command from above")
note("Supporters' build. Single-player battles.")
p("Press <b>Q</b> in battle, and the Seat of Seeing lifts your view off your hero into a commander's camera. "
  "In the supporters' build, you can run the whole battle from there with your mouse, like a strategy game.")
ul("Click a company to select it. Drag a box to select several. Right-click to move, or to charge the enemy under the cursor.",
   "<b>Company cards</b> along the bottom show each company's men, strength, morale and arrows.",
   "<b>Paths of the Host:</b> green arrows on the ground show where a company marches, red ones where it charges. Hold Space to see every road.",
   "<b>Range arcs</b> show how far your selected archers reach. The enemy under your cursor glows ember, so you know what a right click attacks.",
   "Two new stances: <b>Ride to Ruin</b> (march, and charge anything that comes near the road) and <b>Keep Watch</b> (hold a point, "
   "and charge whoever comes within 40 m).",
   "<b>Keep the Shape:</b> a circle, square or column keeps its shape when you move it.",
   "Time buttons: slow the battle down, pause it, or speed it up to ten times.")
img("seat", "The Seat of Seeing: controls")
h3("Bigger battles, if your machine can take them")
ul("<b>Large Battles</b> (optional, off at first, in Mod Options): about twice as many foot soldiers in a field battle or a Custom Battle.",
   "<b>Lighten the Host</b> (optional, off at first, in Mod Options): when a field battle grows past a size you set (1,500 at first), five of your "
   "graphics options step down for that battle, and come back after it.",
   "The battle screen now wears the TAOM look: stone, gold and cream, in place of the base game's neon green.")

# ---------------------------------------------------------------- campaign
h2("A living Middle-earth")
p("All of the campaign work below is in the supporters' build.")
ul("<b>Realm power</b> (supporters' build): when you start a campaign, make the Shadow or the Free Peoples 50% stronger, "
   "or set each realm yourself, from half to double. It changes the size of their lords' parties and garrisons, their militia "
   "and volunteers, their wages, and how hard they fight in auto-resolve. Your own clan is never scaled. "
   "(A console command also sets the scaling of parties and garrisons.)",
   "<b>The hosts live off raids</b> (supporters' build): Gundabad, the Misty Mountain Orcs, the Goblins and Blue Craig take "
   "double loot from every village they raid, and their lords raid more often. Play one of them, and so do you.",
   "<b>The war takes time</b> (supporters' build): with victory switched on, the War of the Ring now lasts at least two years. "
   "Before, it could end minutes after the Full War began.",
   "<b>Events of Middle-earth</b> (supporters' build, single-player): 98 of the game's 101 random map events now read as "
   "Middle-earth, for your side and your people, and one is gone. Elves never fall sick. No more Calradia.",
   "<b>Old friends know you</b> (supporters' build, single-player): take a hero of the books with Player Switcher, or bring a "
   "lore companion, and old friends greet them. "
   "Thranduil greets Legolas as his son, and Elrond calls Aragorn \"Estel\".",
   "<b>Voices</b> (supporters' build): Sauron, Saruman and the Nine speak to you in their own words, and every realm's ruler speaks "
   "in its own voice. Dwarf, elf and orc notables join them.",
   "<b>Wanderers</b> (supporters' build): wanderers stay on their own side. No more orcs drinking in a Free Peoples tavern.")
img("campaign", "A living Middle-earth")

# ---------------------------------------------------------------- new battles
h2("Supporters' build: new battles to fight")
note("Supporters' build, in v2.0.43. Needs Bannerlord v1.5.7 (Steam beta branch). Your v2.0.42 campaigns still load.")
ul("<b>The Long Defeat: Minas Tirith.</b> The second fortress. You are Prince Imrahil, holding the first circle against "
   "Mordor, and Gorbag, Gothmog and the Witch-king lead every fourth wave. Choose Normal or Hard. Hard sends a quarter more "
   "enemies, and each difficulty keeps its own best run.",
   "<b>The Breaking of the Fellowship.</b> For 10 days, the War Chronicle offers the fight at Parth Galen. Free Peoples players "
   "stand with the Fellowship and keep Boromir alive. Shadow players lead 20 Uruk-hai and hunt him. <b>Boromir can live.</b>",
   "<b>Helm's Deep from both sides.</b> Shadow players can now storm the walls with 350 Uruk-hai and men of Isengard. "
   "If the Deep falls, Rohan raises fewer volunteers for the rest of the campaign.",
   "<b>The Training Grounds.</b> The town arena has a new name, wave fights where you bet on yourself, and team practice in Free Peoples towns.")
img("play", "New battles to fight")
h3("Also in the supporters' build")
ul("<b>Elven voices:</b> male elves fight and shout in their own voice. Legolas speaks when he joins the defence.",
   "<b>Battle Gear Loot</b> (optional, off at first, in Mod Options): beaten enemies can drop the gear they fought in, "
   "but never heavy, elite or lord armour.",
   "<b>Birth and Aging</b> is now a switch on the new campaign screen. You no longer need a separate module.",
   "<b>Isengard</b> fields bigger parties and armies. Its bigger clans come with a new campaign.",
   "The faction screen shows every faction's character in 3D.",
   "The giant spider has its own animations, and wargs and dire wolves move their legs at the right pace.",
   "<b>Public, in v2.0.42:</b> caravan guards cost about a third less, and your own caravans travel faster.",
   "TAOM's pop-ups now pause the campaign map.",
   "<b>Co-op:</b> your TAOM career is saved on the server.")
h3("Fixed in the supporters' build")
ul("The crash after \"X has been eliminated\" (<b>public</b>: also fixed in v2.0.42).",
   "The crash when you clicked a battle that had half ended.",
   "Battles that froze during dwarf attacks.",
   "The Elite Emissary charged twenty times the price.",
   "Promoted companions lost the gear you gave them.",
   "And many smaller fixes to names, gear and text.")

# ---------------------------------------------------------------- art workshop
h2("From the art workshop")
p("None of this is in the game yet. It is the work that will rebuild the great cities of the Elves and the Dwarves. "
  "The paintings are concept art: the target we build toward. The grey pictures are our real models, before stone and carving.")
h3("Rivendell")
p("A full set of walls, halls and gardens for the Last Homely House. The building forms are approved for our scene "
  "builders. The carved parts (gables, brackets, leaf windows and the rib-domed pavilion) are sculpted. Next: the great "
  "gable, the hall front, and the breach in the wall.")
img("gal_rivendell", "Rivendell")
h3("Lothlórien")
p("Houses and walks high in the mallorn trees. The first tree house, with its stair winding up the trunk, is approved. "
  "Now the mallorn itself gets the detail it deserves: real bark, roots, moss, and a golden crown.")
img("gal_lothlorien", "Lothlórien")
h3("Mirkwood")
p("Thranduil's realm: walls of root and stone, a gate in the hill, and a throne in the deep. The form of the siege wall is "
  "approved. Now every bay gets carved by hand, until it looks like the work of a master.")
img("gal_mirkwood", "Mirkwood")
h3("The Gate of Erebor")
p("The great gate of the Lonely Mountain, built for sieges. We will be honest: our first model did not look like the work "
  "of dwarven master masons, so we are rebuilding it, concept by concept. The layout of the broken walls is approved, and "
  "the new model stands in clay. Every picture of the gate below is our own model, not concept art.")
img("gal_erebor", "The Gate of Erebor")
img("gal_battle", "Battles this month: screenshots from our test battles")

# ---------------------------------------------------------------- closing
h2("Built in the open")
img("philosophy", "Built in the open")
p("Everything in this newsletter is a work in progress, and we will keep polishing it as we go. We ship early, we play "
  "it with you, and we fix what you find.")
p("This team cares deeply about one thing: the ultimate Lord of the Rings experience in Bannerlord. Our way of building "
  "it is not for everyone, and that is okay. If you want a finished, perfect total conversion today, we wish you luck. "
  "If you enjoy the journey, the speed, and the way this mod grows in front of you, thank you. Your support is what keeps us going.")
h3("Thank you")
p("REDACTEDSTUFF for the command view, realm power, the Middle-earth map events and a long list of fixes. KEYforcez for "
  "the trolls. TierOneTemplar for the elven voices and Legolas's lines. MinimalCash63 for co-op careers and many fixes. "
  "Thyrell for the stats plate art. And every one of you who sent a bug report: several changes above started with yours.")
h3("Your turn")
p("When the build lands, post every bug in our Discord's bug channel, with what you were doing when it happened. "
  "See you in Middle-earth.")
p("Which part of the supporters' build will you try first? Tell us in the comments.")


# ---------------------------------------------------------------- render
def plain(t):
    return re.sub(r"<[^>]+>", "", t)


def md(t):
    return re.sub(r"</?b>", "**", t)


DASHES = re.compile("[–—]")


def build():
    for kind, val in B:
        text = " ".join(val) if isinstance(val, list) else (val if isinstance(val, str) else "")
        assert not DASHES.search(text), text

    UP.mkdir(exist_ok=True)
    for old in UP.glob("*.png"):
        old.unlink()
    shutil.copy(IMG / "header.png", UP / "00_header_MAIN_MEDIA.png")

    paste, prev, mdl = [], [], [f"# {TITLE}", ""]
    for kind, val in B:
        if kind == "h2":
            paste.append(f"<h2>{val}</h2>"); prev.append(f"<h2>{val}</h2>"); mdl += [f"## {plain(val)}", ""]
        elif kind == "h3":
            paste.append(f"<h3>{val}</h3>"); prev.append(f"<h3>{val}</h3>"); mdl += [f"### {plain(val)}", ""]
        elif kind == "p":
            paste.append(f"<p>{val}</p>"); prev.append(f"<p>{val}</p>"); mdl += [md(val), ""]
        elif kind == "note":
            paste.append(f"<p><i>{val}</i></p>"); prev.append(f'<p class="note"><i>{val}</i></p>'); mdl += [f"*{val}*", ""]
        elif kind == "quote":
            paste.append(f"<blockquote>{val}</blockquote>"); prev.append(f"<blockquote>{val}</blockquote>"); mdl += [f"> {val}", ""]
        elif kind == "short":
            items = "".join(f"<li>{i}</li>" for i in val)
            head = "<p><b>The short version</b></p>"
            paste.append(head + f"<ul>{items}</ul>"); prev.append(head + f"<ul>{items}</ul>")
            mdl += ["**The short version**"] + [f"- {md(i)}" for i in val] + [""]
        elif kind == "ul":
            items = "".join(f"<li>{i}</li>" for i in val)
            paste.append(f"<ul>{items}</ul>"); prev.append(f"<ul>{items}</ul>"); mdl += [f"- {md(i)}" for i in val] + [""]
        elif kind == "img":
            n, stem, alt = val
            name = f"{n:02d}_{stem}.png"
            shutil.copy(IMG / f"{stem}.png", UP / name)
            paste.append(f'<p class="marker">[IMAGE {n:02d}: {name}]</p>')
            prev.append(f'<figure><img src="../upload/{name}" alt="{html.escape(alt)}"><figcaption>{n:02d} · {html.escape(alt)}</figcaption></figure>')
            mdl += [f"![{alt}](upload/{name})", ""]

    style = """body{background:#111;color:#eee;font:17px/1.55 Georgia,serif;max-width:760px;margin:30px auto;padding:0 20px}
h1{font-size:34px}h2{font-size:26px;margin-top:38px}h3{font-size:20px}
.marker{background:#3a2a10;color:#f0d68f;border:1px dashed #d9b45f;padding:8px 12px;font-family:Consolas,monospace;font-size:15px}
.help{background:#1d2a1d;border:1px solid #4d6b33;padding:12px 16px;margin-bottom:26px;font-family:Segoe UI,sans-serif;font-size:15px}
figure{margin:18px 0}figure img{width:100%}figcaption{color:#aaa;font-size:14px}blockquote{border-left:3px solid #d9b45f;margin:12px 0;padding:4px 14px;color:#f0d68f}
.note{color:#bbb}"""
    help_ = ("<div class='help'><b>How to use this page:</b> 1. Put <code>upload/00_header_MAIN_MEDIA.png</code> in Patreon's "
             "main media box. 2. Click <b>Copy title</b> and paste into the title field. 3. Click <b>Copy post body</b>, click in "
             "Patreon's body, and press Ctrl+V. 4. At each gold [IMAGE] line, insert that file from the <code>upload</code> "
             "folder, then delete the line.<br><button onclick=\"cp('t')\">Copy title</button> "
             "<button onclick=\"cp('body')\">Copy post body</button> <span id='ok'></span></div>")
    script = ("<script>function cp(id){const r=document.createRange();r.selectNodeContents(document.getElementById(id));"
              "const s=getSelection();s.removeAllRanges();s.addRange(r);const ok=document.execCommand('copy');"
              "document.getElementById('ok').textContent=ok?'Copied. Now paste it in Patreon.':'Copy failed: select the text by hand.';}</script>")
    (ROOT / "newsletter_PASTE.html").write_text(
        f"<!doctype html><html><head><meta charset='utf-8'><title>{TITLE}</title><style>{style}"
        f" button{{margin-top:10px;padding:8px 16px;font-size:15px;cursor:pointer}}</style></head><body>"
        f"{help_}<h1 id='t'>{TITLE}</h1><div id='body'>{''.join(paste)}</div>{script}</body></html>", encoding="utf-8")
    (ROOT / "newsletter_PREVIEW.html").write_text(
        f"<!doctype html><html><head><meta charset='utf-8'><title>{TITLE} (preview)</title><style>{style}</style></head><body>"
        f"<figure><img src='../upload/00_header_MAIN_MEDIA.png'></figure><h1>{TITLE}</h1>{''.join(prev)}</body></html>"
        .replace("../upload/", "upload/"), encoding="utf-8")
    (ROOT / "newsletter.md").write_text("\n".join(mdl), encoding="utf-8")
    words = len(" ".join(plain(" ".join(v) if isinstance(v, list) else (v if isinstance(v, str) else "")) for k, v in B).split())
    print(f"blocks={len(B)} images={img_no[0]} words={words}")


if __name__ == "__main__":
    build()
