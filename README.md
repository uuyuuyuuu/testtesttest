# Re:Zero — Authorities of the Witch (RimWorld 1.6 / 1.7)

## Install (Windows)
1. Unzip anywhere.
2. Double-click **build.bat**. It finds RimWorld, builds against your game's own DLLs, and copies the mod into `RimWorld\Mods\ReZeroAuthorities`.
3. In RimWorld, enable the mod (needs **Harmony** from the Workshop; load after Harmony and Biotech).

If it says .NET is missing, run `winget install Microsoft.DotNet.SDK.10` once, then double-click again.
Prebuilt DLLs are already in `1.6/Assemblies` and `1.7/Assemblies`, so you can also just drop the folder into `Mods` without building.

## v1.10.1: Fixes for the Sphinx's seal and the Sanctuary

- **Dimensional seal no longer spams pocket maps.**
  - The cause: the seal moved things out of an area while it was still reading that area's contents, which threw an error partway through. The cast then never finished, and the game retried it every tick, making a new pocket map each time.
  - It now collects everything first, then moves it. Sealing runs once, inside a loading screen (the way the game makes any new map), and a second seal by the same pawn at the same moment is ignored. If anything does go wrong, the pocket is still registered, so "put it back" always works.
  - The dev tool uses the same path.
- **The Sanctuary's houses are proper cottages**: whole wooden walls, a plank floor, a full roof, a door with a path to it, a bed against the back wall, a table and a torch (plus an end table and chair in the bigger ones). This applies to Sanctuary maps generated from now on.
- **Garfiel's rage is only for your people.** When he smells the Witch on someone, he's hostile to your colonists and nobody else, so the villagers no longer turn on him.
- **The trials are harder.** Choosing the brave answer isn't enough any more. Whether your pawn can actually bear it is a roll (the chance is shown on the choice), and it depends on:
  - mood;
  - the Nerves and Natural mood traits;
  - which trial it is (each is harder than the last), and, for the Past, a dead family member;
  - a bonus for each time they've already failed.

  Other changes to the trials:
  - Only one trial per pawn per night.
  - After every attempt the pawn wakes on the tomb floor wrung out: rest drops, and for half a day they're dazed and find the next trial even harder.
  - Failing can break someone who's low.
- **It snows at the end.** When the barrier falls, a condition forces snow and a cold snap over the Sanctuary for a day and a half. Before, the forest's own weather took over again straight away.

## v1.10: Factorless Authorities, a real castle, Minerva's fists

- **The Kugelschreiber is a castle now.** It has:
  - a curtain wall with a three-door gate;
  - four corner towers with guest beds;
  - a courtyard with flagstone paths, oaks and flowers;
  - a keep with a pillared hall and a control room (the black sphere and the map);
  - a dining room, a library, two bedrooms and a laboratory.

  Beds and furniture only go where they fit, so nothing clips into walls, and the cloud stair leads in from the south edge. This applies to newly generated castles; a castle you've already visited keeps its old map.
- **Gluttony**
  - **People from another world remember.** Return by Death holders (Subaru, Al) keep their memories of pawns whose Name was eaten. They have a new button, "Tell them who it was":
    - the listener doesn't get the memories back, but knows;
    - the hole the void leaves stops tearing at them and fades faster.
  - **Lunar and Solar Eclipse are toggles.** At Authority level 6 or higher they don't wear off, and you can switch between them freely.
    - Lunar gives part of the power; Solar gives all of it and wears at the eater's sense of self.
    - A Solar Eclipse user who goes down and pulls through is anchored (like Lye): Solar stops wearing at who they are.
  - **Spitting someone out restores everything**, however far digestion has gone. Digestion only decides how long you have to kill the eater and get everything back.
  - **What the world has forgotten carries no penalty.** If a pawn's Name is eaten:
    - their faction doesn't hold harm to them against you;
    - nobody grieves them;
    - goodwill you already lost on their account comes back.

    The new **Eat a dead Name** ability (all Gluttony variants) works on corpses up to two days old.
- **Small fixes**
  - The fell-tree button only shows for a drafted pawn who can cut plants, with a fellable tree within 8 cells.
  - Lion's Heart now freezes the user exactly as they were the moment it started: every stat, capacity, need and condition.
- **Minerva (Wrath: Mending Fist): five new arts and a fist barrage.** Every punch she throws is now drawn in her own colour: a flurry of fists from every side, glowing afterimages and a last big one straight on. Mending Blow and Mercy Barrage use the fists too. The new arts:
  - **Fist barrage**: completely mends the target. An enemy is left stunned and knocked back without a scratch.
  - **Knock out cold**: mends, then they sleep it off. A way to take someone alive unhurt.
  - **Sky punch**: a shockwave in a line that does four things:
    - mends allies;
    - bowls over and stuns enemies;
    - blows out fires;
    - repairs your buildings.
  - **Mend the land**: within nine cells, removes pollution, blight and filth, makes plants whole and repairs buildings.
  - **The world's mana**: mends everyone on your side on the whole map. A great deal of world debt.

  Higher Authority levels mean more fists and stronger healing.
- **Factorless Authorities (the inheritance theory).** An Authority is a door, and a Witch Factor isn't the only way through it.
  - **The half-open door**: living close to someone who holds an Authority slowly opens the same door for your colonists. That someone can be a Witch Factor bearer, Al's Domain, or another factorless holder. What counts:
    - shared blood;
    - love or a bond;
    - their influence (opinion 60+);
    - plain time together.

    A door that's opened far enough passes on, more faintly, to the people close to that person.
  - **Awakening**: once the door is half open, it can give way when the pawn nearly dies or has an extreme mental break. What comes through is an Authority of their own, composed like a Stand from their life:
    - skills and passions, traits, kills, wounds taken and mood decide its shape: Ruin, Ward, Mercy, Passage, Voice, Sight or Hunger;
    - the sin it came from leans it one way;
    - it has a name ("Authority of Severance", "Authority of Return"...), three techniques from 21, and six letter grades (Power, Speed, Range, Durability, Precision, Potential) that scale everything it does.

    "Read the Authority" opens its page, drawn as a leaf of a Gospel.
  - **Echidna's price**: rarely, a pawn whose door came from Greed and is nearly wide open is chosen at the edge of death by the Witch Factor of Greed itself. It costs them the ability to love: their lover is a stranger, and romance is closed to them.
  - **Unassigned factors (Clind and Petra)**:
    - anyone the Vainglory factor didn't choose can now pay Od Lagna for clean uses, as with Melancholy;
    - the factor box descriptions explain it, and that Hector and Pandora took their factors in on purpose.
  - Settings: "Factorless Authorities" (on by default) and how fast the door opens. Dev tools: "awaken an Authority" and "open the door (90%)".
- **More requests**:
  - **Shinobi purge**: kill the shinobi band sent for the colony.
  - **Lay the dead to rest**: destroy marching corpse soldiers.
  - **Field hospital**: wounded travellers of the requesting faction are brought to you. Keep every one alive until they can walk home.
  - **A champion's challenge**: a lone, skilled fighter who won't run.
- **Royal Selection: court affairs.** A new button in the Register, each option with its own cooldown:
  - **Banquet**: goodwill and standing.
  - **Public debate**: Social decides how it goes.
  - **Tourney**: Melee decides; losers come home cut up.
  - **Scandal**: dig into a rival camp. Get caught and the Kingdom remembers.
  - **Alliance**: with your own candidate, persuade a weaker camp to withdraw and back you.
- **Four new oaths** for the oath-bound curse mark. Breaking one brings the purifying flame, as before.
  - **Never kill.**
  - **Never let the oath's maker die while you stand by.**
  - **Never cast a spell.** It can be loosened for enemies, like the Authority oath.
  - **Never leave or turn on your own.**

## v1.09.2: Leaving the Kugelschreiber (and the tower, and the Sanctuary)

- **No way to leave**: the Kugelschreiber castle, the Pleiades Watchtower and the Sanctuary had no "Reform caravan" button, so a caravan that went in couldn't come back out.
- **The fix**: all three now have it, like any other place you visit. Select the map on the world screen (or use the button on the map) and the caravan walks out.
  - For the castle, the way out is down the cloud stair to the south edge. You can't step off while it's flying: land it first.
  - For the tower, use the great door to get back out to the dunes first.
- **Existing saves** get the button too.

## v1.09.1: Fixes

- **Kugelschreiber, error on landing (with Odyssey)**: when the castle landed, it measured its distance to every settlement, including ones in orbit, and measuring between the surface and orbit throws an error ("Attempted to access a tile ... out of range"). It now only considers settlements on its own layer. The same guard covers its travel time, choosing where to steer it, and Loveless shadow placement.
- **Mask of cognitive disruption**: "is smeltable but does not give anything for smelting". It's no longer smeltable.

## v1.09: The forbidden Ol rank, what Gluttony leaves behind, a tidier satchel

- **Five new forbidden spells**, one for each element that didn't have an Ol art. Each comes only from its own forbidden grimoire (found the same ways as Ol Shamak's), needs a gifted Gate (aptitude 3+), and burns the caster's Od.
  - **Ol Goa** (fire), the second sun: it forms over the target and swells for three seconds (time to run), then falls. Everything near where it lands burns.
  - **Ol Huma** (water), the deep sea: a sphere of water swallows every enemy inside and holds them, unable to breathe, for ten seconds. Then it bursts and puts out every fire around.
  - **Ol Fura** (wind), heaven's cut: one stroke of wind forty-five cells long. It cuts flesh, fells trees, splits walls and throws people aside. It hits friend and foe alike.
  - **Ol Dona** (earth), the mountain grave: the ground heaves, whoever is at its heart is crushed and stunned, and a ring of living rock rises to wall them in.
  - **Ol Jiwald** (yang), the endless dawn: a pillar of light for six seconds. Friends inside are healed and cleansed of miasma; enemies burn, and the undead, witchbeasts and Witch Factor bearers burn three times as hard.
- **What Gluttony leaves behind**:
  - **Memories carry feelings.** A memory eaten carries who that person loved. Every Gluttony bearer (the siblings share one library) feels some of that love too, shown as "someone else's feelings" in the social tab: Rui falling for Subaru through Rem's memories.
  - **Discarded memories can show themselves.** When memories that loved someone are thrown away, the person they loved most may see them, once (nobody else does). "Stand up! You're my hero!" It gives a mood boost, steadies them against pain for a day, and gets them back up if they're down.
  - **A Name eaten leaves a hole** in everyone who was close to that person, as deep as they were close:
    - It shows as "a gap", "an ache" or "a hollow", with a mood penalty to match, and it closes slowly as the mind rewires itself.
    - Seeing the forgotten person brings on a splitting headache, and those who were closest drop to their knees (Ram and the silver-haired girl).
  - **The gap fills with whoever is left.** Their regard for the person they're next-closest to swells ("everything to me"), as Ram's devotion to Roswaal did once Rem was gone.
  - **When the Name returns**, the hole closes, and in its place comes shame at having forgotten and lived on, worse the closer they were ("how heartless...").
  - **Subaru (and Al) are strange to Gluttony**:
    - **Name**: his can't be eaten.
    - **Memories**: they can be (Rui did), but he's oddly calm about it and they come back by themselves after a few days, as if from a copy.
    - **Remembering**: those from another world go on remembering the people others forget.
- **Setting**: whether other mods' abilities show in the Grimoire's satchel. Off: the satchel only manages this mod's abilities, and others stay on the command bar as usual.

## v1.08: Cor Leonis, the Castle of Dreams, Sphinx's pocket dimension

- **Cor Leonis is a switch**:
  - Second Shift has no cooldown and no timer. Turn it on, and it stays on until you turn it off.
  - While it's on, harm meant for you is split with every willing colonist on the map, with no limit on how many.
  - Shoulder the Burden has no cooldown either. The strain cost on each use is what holds it back.
- **Echidna's Greed is a boost, not a library**:
  - The Book of Wisdom no longer hands its bearer every element and every spell.
  - Instead it opens the Gate a step wider (or opens one), makes spell practice three times as fast, and makes everything else twice as fast to learn.
  - The spells themselves are learned like anyone else's, or read from grimoires. Pawns who already had it keep what the old version gave them.
- **The Castle of Dreams**, a real place:
  - Echidna can make her dream world and go in and out at will (Castle of Dreams, a new ability). It's a pocket map: a green hill under a blue sky, with a white table set for tea under a lace parasol, and chairs around it.
  - **Drawing people in**: she can draw anyone she can see in (the Castle of Dreams art on someone: "Draw into the Castle of Dreams").
  - **Inside**: people are there only as souls. They don't hunger or tire, and nobody wakes until she lets them: "Let someone wake" from her, or "Ask to wake" from them if she's yours.
  - **Reshaping**: she can reshape the dream into a void of darkness and back.
  - **Tea**: sitting at her table while she's there gives the tea-party mood, a little joy, and knowledge (Intellectual).
  - If she dies (or loses the Witch Factor), the dream comes apart and everyone wakes where they were taken from.
  - It works without Anomaly: pocket maps are part of the base game.
- **Sphinx's pocket dimension**:
  - **Dimensional Seal**: take a piece of the world, radius 6 (ground, walls, roof, furniture, items and everyone standing in it), and put it away in a pocket dimension. Shimmering severed space is left behind.
  - **Pocket Dimension**: step into a sealed piece, step back out, or put it back (everyone in it comes back with it).
  - Anyone sealed inside is stuck there until she puts it back, the way she held Priscilla. If Sphinx dies, every piece she sealed falls back into place.
  - Spatial Distortion (the white-light burst when she's killed while it holds) was already in.
- **Dev tools**:
  - Draw a pawn into the Castle of Dreams; wake everyone.
  - Seal the area under the mouse; put every sealed piece back.

## v1.07: Weaponkin, a fair Reid, a passable Maia, Biotech and Odyssey

- **Weaponkin rebuilt**:
  - **Parts**: which parts are metal is now three genes:
    - iron arms (like Harlein of the Iron Arms);
    - iron legs (like Breznon of the Iron Legs);
    - a silver tail (like Oulouzo's).
    Each can be spliced into a xenogerm on its own, but needs the weaponkin metal gene. A weaponkin born with only the core grows its own parts.
  - **Reforge** (granted by the gene): draw a metal part into another shape. It aches for a few hours afterwards.
    - Arms: blades, iron hammer-fists (they stagger), spears, claws (fast), or shields (armour).
    - Legs: spiked, bladed, springing (much faster), or anchored (planted, heavy kicks).
    - Tail: blade, mace, spear, or coiled to guard.
  - **The cold**:
    - Weaponkin feel the cold sooner. Below their comfort the metal stiffens, then seizes, then locks.
    - Warm clothes keep it off, and frost and ice magic bite them half again as hard. They can't reforge while seized.
    - In Odyssey's vacuum, without warmth, they lock up.
  - Weaponkin raiders and visitors arrive already shaped.
- **Reid fights at your level**:
  - **Landing a clean blow** on him comes down to the examinee's own Melee skill: about 15% at 0, up to 65% at 20. Hit-chance and attack-speed stats from gear or other mods don't change it, and only one clean blow counts every 1.5 seconds.
  - **He can't be wounded or downed by damage.**
  - **His blows** are scaled to how tough the examinee is (health, damage reduction) and ignore armour.
  - **He stays faster**: he's always a step quicker than whoever he faces, and sees through modded dodge.
  - Bringing in an overpowered pawn from another mod no longer makes the exam trivial.
- **Maia is passable**:
  - **Everyone can go up**: once anyone has passed Reid, anyone may climb to Maia. Other pawns can also take Reid's exam afterwards, for his lesson.
  - **The tail only targets climbers**: it strikes whoever is actually climbing the pillar (or standing at its foot). Walking past to reach the dragon is safe, and the dragon keeps a little way back from the pillar.
  - **The reverse scale** can be touched from a bit further away. Touch it, then climb while the dragon is in agony: one pawn can do it alone.
  - **Farsale's blood is never struck by the tail.**
  - **Dev tools:** a new "Watchtower: pass Maia (conquer the tower)".
- **Biotech**:
  - The demi-human, oni, half-elf and weaponkin genes can now turn up in genepacks (rarely), so you can collect and splice them.
  - Witch Factors stay unextractable archite genes, as before.
- **Odyssey**:
  - Ice soldiers, golems, spirits (and spirits in human form), the Great Spirits, the crystal colossus, shadows and the undead don't breathe, so vacuum doesn't harm them.
  - The watchtower, the sanctuary and the Kugelschreiber are never placed in orbit, even when your home is a station.
- **Fixes and performance**:
  - The Spirit Princess and Magia Railgun buttons no longer search the whole world every frame.
  - The flower-lover's thought counts plants once an hour instead of constantly.
  - A liuyedao crumbles after the blow that breaks it, not in the middle of it.
- **Dev tools:** a new "Weaponkin: give this pawn metal arms, legs and tail".

## v1.06: Legendary arms, and new race emblems

- **New sprites** for the Flying Winged Blade and Rem's Morningstar. The Winged Blade is folded shut when carried and spreads its wings when thrown.
- **New weapons**, each with a reason to exist:
  - **Liuyedao**: Al's plain willow-leaf saber. Light, quick and cheap, but it chips with every blow (three times as fast in a master swordsman's hands, as when Cecilus broke one) and crumbles when it's spent. Craftable, and stocked in Vollachia.
  - **Earthen Liuyedao**: a new El-rank earth spell. Forge a liuyedao out of the ground, into your empty hand or at your feet, the way Al does. A mage who fights with a sword never has to go without one.
  - **Lamia's fan**: Priscilla's fan, taken from her sister. A sharp-edged fan in anyone's hand, but in a hand with Vollachian imperial or Lugunican royal blood, every cut goes much deeper. It also lends its holder some presence. Rarely found with Vollachian traders.
  - **Spiked club**: Old Man Rom's. A giant swings it one-handed. It wrecks doors and walls, and anything wooden three times over. Craftable.
- **Heavy weapons work as described**:
  - The Morningstar and the spiked club slow whoever isn't strong enough for them. Oni, giants, dragonkin and master fighters (Melee 16+) carry them as if they weighed nothing.
  - Before, the Morningstar slowed everyone, oni included.
- **Race and demi-human icons redrawn** (the round face with a coloured cap): each race is now an emblem of what defines it, shaded properly.
  - An oni's ringed horn.
  - An elf's ear with a leaf earring.
  - A dwarf's anvil and hammer.
  - A giant's fist, with a person beside it for scale.
  - A dragonkin's slit eye among scales.
  - The cyclops's single eye, the Evil Eye's violet stare, the Glow People's radiant crystal, the Weaponkin's blade-arm.
  - The beastfolk's paw, the leopard's rosettes, tiger claws, the wolf, the bat, the lizard, the snake, the mole's digging claw, the centaur's horseshoe and spear.
  - The oni horn abilities (Manifest, Lend, Shackles) and Beastify to match.

## v1.05: Sound and spectacle

Taking lessons from how the best-looking RimWorld mods build their moves: every effect plays in beats, each beat has a sound, and each element looks and sounds like itself.

- **Sound for everything**:
  - 46 new sound effects made for the mod, three takes of each so repeats don't grate: charges, releases and impacts for fire, water, wind, earth, darkness, light, ice and lightning; thunder, explosions, shockwaves, sword swishes, clashes, punches, dashes; and the Unseen Hands, Gluttony's bite, heartbeats, the time-stop, spirit chimes, healing, barriers, dragon roars and breath, curses, flesh, miasma and shattering.
  - Every ability in the mod now has a sound, worked out from what it is. While a spell winds up, its element's charge builds; as it goes off, it releases; and the moment its burst, pillar or shockwave appears, the impact plays on that same frame.
  - Abilities that already had their own sound (Lion's Heart, Shaula's snipes, the Star Beam, Gluttony eating a name) keep it.
  - Story moments have sound too:
    - a dragon descending roars; a great witchbeast arrives in a wave of miasma;
    - a spirit stepping into human form chimes; Ezzo's duel rings;
    - Libre's heartbeat as he comes back, and the curse as he turns to ash;
    - Farsale's protection hums as it turns a blow aside;
    - a Gate going in or coming out.
  - There's a setting to turn the mod's sounds off.
- **Effects**:
  - **Winding up**: while a caster charges a spell, light gathers around them in their element's colour: motes drawn in, a turning ring of runes at their feet, a core that brightens until it flares.
  - **Every burst** (hundreds of moves use it) is rebuilt in three beats:
    - a sharp, hot flash;
    - a broken shockwave and streaks;
    - then what the element leaves behind. Fire throws embers upward, earth cracks the ground and throws stone, ice shatters, water splashes, darkness bleeds black smoke, light glitters, and wind leaves nothing at all.
  - **Shockwaves** have a ragged leading front, kick up dust where they pass, and start with a flash.
  - New particle art behind all of it: flashes, twinkles, three kinds of smoke, three kinds of shard, a broken shock ring, a splash, ground cracks and embers.
- **Icons**: the dark haze and drop shadow around every spell and ability icon are gone, so they sit crisp on the button.

## v1.04: Farsale's blood, spirit princesses, Ezzo, Libre, Gate organs

- **Farsale's blood**:
  - Volcanica sees anyone of royal blood as Farsale. Its breath and claws pass them by, even when Al or anyone else has filled its husk.
  - If someone hurts a royal within sight of it, the Divine Dragon turns on them.
- **Spirits in human form** (the Six Spirit Princesses):
  - After 45 days with a true spirit, its contractor can let it step out of its crystal as a girl. She has her element's colour in her hair, her spirit name and her contractor's family name.
  - She holds that one element as deep as a Gate goes, and she never ages.
  - If her contractor dies, she lives on as a great spirit.
- **Personalities**: 20 more traits for the people named so far:
  - Ezzo's craft pride, Yae's crimson sakura, Libre's moral heart and Fourier's lion's intuition (it warns of raids, like royal blood).
  - Wilhelm, Theresia, Grimm, Olbart, Madelyn and Ricardo.
  - Elsa, Roy, Petelgeuse, Sirius, Minerva, Sekhmet, Daphne, Typhon and Carmilla.
  - Flam and Grassis.
- **Ezzo Cadner** comes looking for your best mage and a colour title:
  - Beat him and he can join (six elements, a dwarf, proud of his craft), or leave you his unpublished notes so every mage here learns.
  - New magic:
    - **Composition Rewriting**: magic thrown at you becomes mana. It even gets past Reinhard's Excess Mana Circulation.
    - **Silencing Magic**.
    - **Cognitive-disruption masks**: whoever wears one can't be recognized or have their name eaten.
  - **The White Fox's Nest**: a meteor that shuts up to two people in a trial. They come out tested, for better or worse. While a trial runs, whoever holds the Nest can't cast without letting them go.
  - **Al Sextet** now shatters a dragon's halo and halves its scales.
- **Al's arsenal**:
  - **Al Karum** (Yin): a gravity point that drags enemies in and crushes them. There's a grimoire for it.
  - **Magia Railgun**: whoever has filled a dragon's husk can fire a blade of its scale along a rail of purple lightning (40 cells, through everything).
- **Grimm's tower shield**:
  - Reflects half the ranged magic that hits it back at the caster, and blocks some arrows and shots.
  - Made at the smithy.
- **Libre Fermi**:
  - Sphinx's puppet, with a poisoned twin blade, at the head of a war band. His snake body regenerates.
  - Beat him down far enough and the man himself comes back long enough to turn on the people he came with. Then he's ash, and his sword is yours.
- **Mezoreia's thundercloud funnel**:
  - Ten seconds of gathering, then sixteen bolts.
  - Hurt it badly, stun it or down it first, and the storm scatters.
- **Gate organs**:
  - A surgeon can cut out someone's Gate and put it into someone else, who gets its aptitude, elements and quirks (not the old owner's practice). Sometimes the body rejects it a little; elves rarely do.
  - Gates are worth a great deal, more the deeper they are. Kararagi traders sometimes have one.
  - Taking one counts as organ harvesting, with everything that comes with that.
- **Fixes and smoothing**:
  - The Witch Cult's gospel never asks you to kill or capture people of a nation you're at peace with. Lust and Gluttony may ask for a Gate instead.
  - A strong Ol Shamak orb can be opened once whoever sealed it is dead.
  - Time with true spirits now counts toward the spirit bond. Before, it stopped once spirits bloomed, so some contracts could never grow further.
  - The Magia Railgun check runs once every ten seconds instead of once per colonist.
  - Removed two duplicate spell definitions (El Shiha, Al Sextet).
- **Dev tools**:
  - A spirit taking human form.
  - Ezzo's challenge.
  - Libre's attack.
  - Spawning a Gate organ.
  - Cutting out a Gate without surgery.

## v1.03: Ol Shamak orbs, Arc 9, joining the Witch Cult, becoming a Witch

- **Fixes**:
  - **Duplicate definitions**: the "multiple defs named RZ_NightBanisher / RZ_DragonInsignia / RZ_DragonMaiden" errors are gone. The build now checks for duplicates.
  - **"BodyPartsArtificial"**: the sonic magic crystal pointed at a category that doesn't exist. It's a prosthetic now.
  - **Alpha Memes crash on a summon's death**: ice soldiers, spirits, golems and demi-beasts were spawned with no name at all, which breaks mods that read names. They get ordinary numbered names now.
  - **The Great Nations are medieval for real**:
    - No sandbag-and-turret perimeters around their towns, and no siege camps.
    - No shield belts, flak, rifles or other modern kit on their people; a gun becomes a bow, anything else a blade.
  - **Far fewer spirit users**:
    - Only casters with spirit affinity can seek a spirit contract: about 1 in 8 by default, nearly every elf and half-elf, three times as many Gustekans, and anyone a spirit already answers.
    - There's a setting for it.
- **Ol Shamak makes orbs**:
  - Whoever it seals becomes a small black orb: carried, stored, caravanned, or stolen by raiders. Inside, no time passes.
  - On a Witch Factor or Authority bearer, anyone right beside them is taken in too.
  - Such an orb can't be broken by force: only someone who knows Ol Shamak, or a stroke of the Dragon Sword Reid, opens it. Anyone else's orb breaks easily.
  - Long seals leave people weak, up to bedridden.
- **Arc 9**:
  - **Steel thread rings** (Vollachian traders): each ring carried strengthens thread arts, up to 21.
    - Practising with them (Melee 8+) can teach the full Steel Thread Technique: thread web (cut and hold everyone in an area), threads from every side (strike someone out of sight), thread suture (sew bleeding wounds shut) and burning threads.
    - Shinobi learn fastest. Al's Domain helps: loop after loop.
  - **The poison packet**: a Domain holder can bite down inside their Domain and go straight back to the Matrix.
  - **Fill the husk**: read a carried Book of the Dead to a dragonhusk and it fills with that person's mind, joining whoever read it (Al and Volcanica).
  - **A change of names**: someone with Social 10+ can take a colonist into their family. Od Lagna takes the new true name, and Gluttony can't eat it for about two months (the Leyte adoption).
- **The Witch Cult, from inside**:
  - **Joining**: a Gospel may find someone in the colony (much sooner if they carry a Witch Factor). Keep it and the cult's raids stop.
  - **The Gospel**: a black book with its own look, opened by whoever carries it. It writes instructions:
    - offer a tithe, kill people of a nation, put a prisoner to death, kill a Divine Protection holder, take a prisoner, or let a Witch Factor find a home.
    - Keeping them raises devotion and brings gifts; failing them lowers it.
    - Every deed risks exposure, and the nations think worse of you.
  - **Politics**: six Archbishop seats (one of them Pride's, empty).
    - Your patron Archbishop decides what kind of instructions you get, and you can switch patrons.
    - Archbishops quarrel and make you pick a side; slight one badly and they send people.
    - Pandora sometimes wants something.
    - Kill an Archbishop and their seat is empty until someone new takes it.
  - **Claim a seat**: a colonist carrying that sin's Witch Factor, with devotion 50+, becomes a Sin Archbishop. The cult's faithful come to follow them.
  - **Leaving**: nobody leaves. Leave, or fall below zero devotion, and you're an apostate; the Fingers come first.
  - **Become a Witch**: any Witch Factor bearer, cult or not, can become a Witch (or Warlock) of their sin.
    - The factor becomes truly theirs, at Echidna's price: their capacity for love, and every romance they had.
    - Miasma leaks from them (they can hold it in).
    - The cult reveres them and leaves the colony alone; the nations do not.
- **Dragons**:
  - **New arts**: Volcanica gains its tail and fists of stone; Mezoreia gains its tail and a volley of weaker breaths. Dragonkin get all three while wearing a husk.
  - **The inverse scale**: a blow up close can find the scar under the jaw. It ignores scales and halo, and the dragon goes mad trying to kill whoever touched it. Dragonkin find it more often.
  - **Farsale's blood**: someone of royal blood can speak to Volcanica. It calms, and stands with them for three days, as it did with Felt.
- **The royal line and the side stories**:
  - **Looks**: most royal-blood people have the family's golden hair.
  - **The Lion King's intuition**: a royal-blood colonist sometimes feels a raid coming. It arrives hours later, with a warning.
  - **Filore**, Saintess of the Divine Dragon Church, joins the Royal Selection as its sixth candidate a year in.
  - **Cecilus Segmunt** crosses the border without the paperwork, looking for a proxy match with your best fighter. Nobody dies; almost nobody wins; everybody learns.
  - **The Iron Fang** ride Ligers now: two come with every hire.
- New settings for Ol Shamak orbs, cult membership and spirit affinity. Dev tools for the cult, orbs and threads.

## v1.02: Royal and imperial blood, the selections, Gusteko, Kararagi and Vollachia

- **Bloodlines** (two rare traits):
  - **Royal blood**: kin of Lugunica's royal family.
    - A Royal Selection candidate with it gets +15% support.
    - The Dragon Insignia looks for them first.
    - Lugunicans like them more (+15 opinion).
    - Slightly better socially; slightly slower to fight off disease, because the plague runs in the line.
  - **Imperial blood**: kin of the Vollachian imperial family.
    - They can **manifest the Yang Sword Vollachia** out of the sky, from wherever it is: the ground, the sky, or someone else's hand. The only exception is another heir it has already chosen.
    - The first time, the sword weighs them. Social and Melee skill make it likelier to answer (rank, a Divine Protection of the Sun or the Pride Witch Factor nearly guarantee it); if it refuses, it burns them.
    - **It burns brighter the fewer people alive share the blood**: up to 220% damage for a sole heir, barely more than normal among many. Heirs also get tougher and faster as their number drops.
- **The Register of Thrones**: a second leather-bound book beside the Royal Registry. Open it from a ribbon on the ledger, or from any selection letter. One silk bookmark per realm.
  - Each candidate's standing is tallied in pen strokes; fallen candidates are struck through in red.
- **The Royal Selection, reworked**:
  - The Council announces it around day 8. Crusch, Anastasia, Priscilla, Felt and Emilia compete for three years.
  - **Back a camp** with silver from your stores. If your camp wins: twice your money back, its own gift, and a share of the Kingdom's tribute. Felt also sends two people from the slums to join you.
  - **Or put forward your own candidate** (royal blood helps, but isn't required). On the day, the Council crowns whoever has the most support.
- **The Imperial Selection Ceremony** (Vollachia, from about day 30–70, and again a few years after each emperor):
  - Four to six imperial heirs, real people out in the world, kill each other off one by one. Each death makes the Yang Sword stronger for the rest.
  - **Back an heir** with silver. If they win, they pay back double, plus gold and something from the imperial armoury.
  - **Or put forward your own heir**, once the Yang Sword has chosen them. Rival heirs then send killers, and sometimes come themselves leading hired swords; kill them and there's one fewer.
  - If your heir is the last alive, they become **Emperor**: tribute every 15 days, two imperial guards, the Empire's alliance, and the sword at its brightest.
- **Vollachia**:
  - Some Vollachian elites are **Nine Divine Generals**: much stronger, often with a Divine Protection. Beating one earns the Empire's goodwill and renown.
  - **Ginunhive**: send a fighter to a Sparka on the Gladiator Island. Win silver and the Empire's respect, or come home cut up.
- **Gusteko**:
  - **Odglass chooses a Holy King** from your people with two or more spirit contracts (heretics included, to the Church's annoyance). The Church then sends a tithe.
  - **The Church's services**, unless the colonist is a heretic or the colony is on bad terms with Gusteko: bind a spirit (900), learn the curse arts (1400), or take the Church's seal (600).
  - **The Featherrun Sisters**: if the Church thinks poorly of a colony that shelters heretics, curse-doll assassins with purple flowers at their collars come for one of them.
  - **Temple Knights** refuse death once, sometimes twice.
- **Kararagi**:
  - **The League of Cities** picks a chief every year, and votes are for sale. If your mayor wins: double your money back, goodwill, and a League caravan.
  - **Hire the Iron Fang**: three mercenaries (mostly beast-folk) for 30 days at 1200 silver. They go home when the contract ends.
  - **Daisukiyaki** (a fine meal, cooked at a stove) and **sais**; Kararagi traders carry both.
- Settings toggle each part separately. Dev tools can start each selection, force its events, and grant the bloodlines.
- **Fixes**:
  - v1.01's night-banishing stone shared its internal name with the older Night Banisher ammunition, so only one of them existed. They're separate items again.
  - The Dragon Insignia and the candidate status were each defined twice (v0.86 and v1.01), and the older insignia code stripped the Royal Selection candidate's status within seconds. Each is now one definition. The candidate keeps their status, and gets the insignia in their inventory instead of on the ground.

## v1.01: Valga, the Dragon Kingdom, Kugelschreiber, Pooka and Tiga

- **Valga Cromwell**:
  - **Giant's ancestral bone**: a magic circle makes whoever uses it a giant for half a day, drawn about twice their size, hitting nearly twice as hard and much harder to hurt. A giant demi-human gets a whole day.
  - **Night-banishing stone**: six hours of daylight at night.
  - **Protection-slayer** trait: +30% damage against anyone with a Divine Protection.
  - Lugunican traders sell the bone and the stone.
- **The Dragon Kingdom of Lugunica** (needs the Four Great Nations):
  - **The Royal Selection**: a Dragon Insignia shines in one of your people's hands. They become a candidate and you choose a knight, who fights better beside them.
  - Support (shown on the candidate) comes from Lugunica's goodwill, your renown, and the Archbishops and great witchbeasts you've killed. Nobles send silver every 15 days if support is high enough. The Witch Cult or the Beloved Children try to kill the candidate.
  - Losing the insignia ends the candidacy. After three years, the Dragon Ceremony crowns the candidate at 60% support: permanent alliance, the Dragon's blood, and tribute every 15 days.
  - **Color titles**: master an element (2500 practice) and the Kingdom names you its Blue, Red, Green, Yellow, Black or White. Only one holder of each.
  - **The Dragon History Stone**: the Council warns you of a raid a day or so before it comes.
  - **The Saintess's sacraments**: Filore of the Divine Dragon Church visits and heals up to three colonists' worst lasting conditions, plus curses and eaten names. They're left dragon-touched.
  - **Replacement Dolls**: one envoy in a visiting party is an impostor.
    - It's caught if someone with Wind Reading, Evaluation, First Sight, Insensitivity, a preacher's seal or the All-Seeing Eye is around, or Melty or Black Dog. A Social 12+ talker has an even chance. The Pride or Marking eye exposes it too.
    - If nobody catches it, it steals silver and Mama's children come within days.
  - **Six Tongues letters**: an avian carrier brings a letter. Opened by someone with a curse mark, it's either a raid warning or a supply drop. Anyone else gets burned.
  - Lugunican knights wear red or black capes; elites are Royal Guard in white. Marcos Gildark sometimes appears.
- **Kugelschreiber, the floating castle** (from about day 45):
  - Its cognitive disruption hides it. A colonist with sharp senses (keen hearing, Far Sight, the All-Seeing Eye, bionic eyes), or anyone who's seen it before (Black Dog, White Sheep, Beatrice, Omega), makes it far likelier to be spotted.
  - Climb the cloud stair with a caravan: a castle on a floating rock with a library, a laboratory, bedrooms, and sometimes Beloved Children who got there first.
  - Someone with Intellectual 6+ (a Gate helps) attunes to the black sphere and claims it as a home.
  - **Steer it**: pick a tile in range (wider and faster the cleverer the operator), and the castle flies there with everything on it.
  - **Cognitive disruption** toggle: while on, most raids and visitors can't find it.
  - **Docking**: land beside a friendly settlement and traders climb up; beside a hostile one with the disruption off, and they may attack.
  - **Od-preserving crystals**: press one to a corpse to keep its Od's structure. It brings nothing back. Studying the imprint (three times) gives research and Medicine and Intellectual experience; a Gate-bearer's imprint teaches every caster something.
  - **Witch-era tomes** give a large chunk of research.
- **Pooka and Tiga Rauleon** (from day 45, once):
  - If White Sheep is with you, Tiga stops by unable to say why, and can join with Pooka.
  - Pooka, a Great Spirit of fire, bonds to Black Dog if he's there (their forgotten contract), otherwise to Tiga.
  - Pooka is a small squirrel that grows to five metres in a fight. It eats fire, magic fire included, mends on it and spits it back. Its contractor takes much less fire damage.
  - If White Sheep isn't with you, Tiga comes as an enemy Executor with Pooka.
  - Tiga fights with a **shamshir** and has the Divine Protection of Insensitivity.
- **35 new personalities**, for everyone from the pages you sent who didn't have one, plus Serena, Satella and Filore. Highlights:
  - Serena: **scorching**.
  - Satella: **two hearts**, "I love you".
  - Ryuzu copies: **diligent copy**, given automatically to new copies.
  - Omega: **wandering witch**, starts fires.
  - Goz: **lion knight**, nearby allies fight better.
  - Vague: **six seconds**, a burst at the start of every fight; hates spirit contractors.
  - Salum/Wolf: **two souls**, alternating days.
  - Eugard: **king of thorns**, wrathful for a day when a loved one dies.
  - Reborn: **hates noise**.
  - Valga: **hate breeds hate**.
  - Stride: **destruction wish**.
  - The named characters spawned by events get theirs automatically.
  - My v1.00 "observation: required" trait duplicated Sphinx's existing personality, so it's gone.

## v1.00: Side stories — Omega's party, Mama's children, the Six Tongues and the Gustekan Church

I went through the wiki pages you sent (Ryuzu's copies, Omega, the Castle of Dreams, the Omega Party, Sphinx, Lamia, Berstetz, Moguro, Goz, Palladio, Hector, Clind, Frederica, the Six Tongues, the Beloved Children, Tiga, Salum, Melinda, Eugard, Carol, Valga, Stride and the Witch pages). A lot was already in: Ryuzu copies, Omega, Sphinx, Lamia's copies, Moguro's core, Eugard, Hector's field, Clind's lineage, Frederica's leopard, curse dolls, the Six Tongues' curse mark, the Beast Protection Bracelet, the concealment cloak, Berstetz-style fire rings and the Hubristic rings. New:

- **Six rarer evil eyes.** The Evil Eye Tribe can now be born with:
  - **Bewitchment** (Melty): a touch and a request. Friends snap out of breakdowns and like you more, prisoners' resistance falls, weak-willed enemies leave.
  - **Magic Absorption** (Black Dog): ten seconds of drinking every spell that hits you, mana included.
  - **Pride** (Melinda's right eye): sinners stand frozen facing their sins. The more people they've killed, the worse it is.
  - **Vainglory** (Melinda's left eye): fifteen seconds of a counterfeit world, fighting whoever is nearest.
  - **Avarice** (Salum): pull mana out of a Gate, or Od out of anyone.
  - **Marking** (Palladio): a day-long brand. Your side hits the target harder.
  - Very rarely, Melinda's pair: Pride and Vainglory both.
- **The Beloved Children** (a big threat from day 30): Capella's "children" come together.
  - **Dandon**, a strategist, leads them.
  - **Clarissa** breaks pebbles that shatter walls and floors.
  - **Reborn** has giant shears and a Silence that stops every spell in his sight.
  - **Tornel**'s Detour keeps your people walking the wrong way.
  - **Bellaris**'s Ring Finger: sulfur fireworks, then emotions with the limiter off.
  - **Arbalest**, an old craftsman with a club.
  - **Tiga**, with the new Divine Protection of **Insensitivity**: nothing gets into his head.
  - Sometimes **Sithonia**, an imperfect curse doll.
  - They barely feel pain and don't break.
- **White Sheep and Black Dog**: two defectors now working for the Six Tongues ask to join, sometimes days after you beat the Children. Each has their evil eye, a curse mark and a concealment cloak.
- **The Gustekan Church**:
  - Gustekan knights can carry the **Silver Blessing** (magic hits them far softer).
  - Some fighters are **Itinerant Preachers**, with a **seal** (nothing gets into their head, spells do half, drugs barely work) and **steel gloves** that hit 40% harder with mana behind them.
  - **Muskrim pouches**, thrown sleeping powder, are made at a drug lab and sold by Gustekan traders.
  - **Witch Hunts**: the Church names a half-elf, black-haired or Witch Factor colonist a Witch. You can hand them over to be burned, demand a Witch Trial with your best talker defending, or refuse and face the Temple Knights.
- **The Omega Party passes through**: Omega, Colette (bracelet and all), Palmyra and Noelle visit for a day. Omega can't help teaching: colonists with a Gate gain mana experience, and your best mind gains a lot of Intellectual. She sometimes sets something on fire.
- **Goz Ralfon's golden mace**: its **Howl** hurts only enemies within ten cells. Vollachian traders sell it, plus the Pruning Corps' **pruning shears**.
- **Remendis Style** (Carol), a new martial-tree art at melee 12: fight in the air, much harder to hit, and parry a quarter of melee blows.
- **Ryuzu copies** have pink hair now, as they should, and can **self-destruct** on order.
- **New traits**:
  - **strategist** (Valga, Berstetz): nearby drafted allies fight better.
  - **keen hearing** (Goz): nobody hides near them.
  - **poisoner** (Lamia).
  - **miasma-resistant** (Colette and Palmyra).
  - **"observation: required"** (Sphinx).
- The whole batch has one setting ("Side stories").

## v0.99: The remaining IF routes

I went through Azamuku, Ayamatsu, the Kararagi IF, Sasageru and the game routes. Ayamatsu's Pride, Kararagi's quiet life with Rem (and Rigel and Spica), Oboreru's Purge King and Pandemonium, Kasaneru, Halibel, Zarestia, Chisha's masks and the Witch of Melancholy were already in. New:

- **The Mad Prince, Vague Adgard** (Sasageru). A rare big threat from day 80, at 2000+ threat points:
  - A Spirit-Human: half spirit, nearly immortal, barely feels pain, and gets back up from fatal wounds 2–6 times.
  - Holds the Divine Protection of Usurpation, plus Adaptation, Isolation, Repetition and Fortitude.
  - Wields the **Cursed Sword Aion**, twin blades of light. Against spirit contractors it hits half again as hard, and each hit has a chance to sever one of their spirit contracts. The sword stays behind if you beat him.
- **Madelyn's dragon bone flute** (Azamuku): blow it once and a flying dragon comes down to the player, tame, trained and bonded to them. Vollachian traders sometimes carry one.
- **Tartar sauce** (Otto's route): the product after mayonnaise. Fold vegetables into mayonnaise at a stove. Kararagi traders sell it too.

## v0.98: Arc 4 — the Sanctuary and the mansion

I went through all of Arc 4. The Sanctuary and its trials, Ryuzu's copies, the Witches, Echidna, Beatrice's Door Crossing, the Great Rabbit, the rock pigs, Frederica, and Elsa's blades, cloak and keen nose were already in. What was missing was the attack on the mansion itself:

- **The Bowel Hunter** (a big threat from day 25):
  - **Elsa Granhiert** comes for the colony with her kukri, her keen nose and her magic-warded cloak.
  - She has a **stock of lives** (2–5, by threat): fatal wounds close up and she gets back up, until the stock runs out.
  - With her come a pack of witchbeasts (a guiltylowe, wolgarms, black-winged mice). With Biotech, Meili Portroute, the girl who commands them, comes too.

## v0.97: Arc 5 — the Watergate City of Priestella

I went through all of Arc 5. The Sin Archbishops (Sirius, Regulus, Capella and Gluttony's brothers), the Divine Protections of the Death God and of Triplets, the Great Rabbit, Wilhelm, Reinhard and Heinkel were already in. Missing:

- **The songstress** (Liliana's trait):
  - Can sing **the Sword Demon's Love Song**. Everyone friendly within nineteen cells is pulled free: Wrath's shared sorrow and soul-links fall away, most mental breaks end, and they get recreation and +8 mood.
  - Liliana's song is what broke through Sirius's Authority over Priestella.
- **Water dragons:** the third kind of lesser dragon, the gentle swimmers that pull Priestella's boats.
  - Docile, easy to tame and train, and pack animals.
  - Found in swamps and bogs, and sold by animal traders. They're mounts under Giddy-up.
- **The Blue Dragon Sword:** Al's sword from Priestella.
  - A broad, finely made single-edged Vollachian blade.
  - Vollachian traders sometimes carry one.

## v0.96: Arc 6 — the Augria Sand Dunes

I went through all of Arc 6. The Watchtower, Sand Time, the Centaur, Courtesan Bears, Hungry Horse Kings, the Gyras earth dragons, Shaula, the floors' trials and the Books of the Dead were already in. Two of the witchbeasts weren't:

- **Sand earthworm:**
  - A colossal witchbeast that lurks under the sand. While buried it's invisible and takes a quarter of the damage.
  - It bursts up beneath its chosen prey, bites and stuns, fights above ground for a few seconds, then sinks again. Hit it hard while it's up.
  - Lives in deserts and the Augria dunes, and comes as a threat on its own.
- **Feathered moles:**
  - Small horn-headed witchbeasts with feathers that fly in flocks.
  - They dive onto their prey from up to fourteen cells away like thrown spears, then need a moment to pick themselves up.
  - Found in deserts and arid shrubland, and arrive as flocks.

## v0.95: Arc 7 — the Land of Wolves

I went through all of Arc 7. Most of it was already in the mod: Yorna and the Crimson Lapis Castle, Natsumi Schwartz, Chisha, Cecilus, Olbart, Groovy's curse tools, Medium's Divine Protection of Morale, Otto's Soul of Language, Garfiel's Earth Spirits, Madelyn's flying dragons, Ginunhive, and the Pleiades Battalion's cry. What wasn't:

- **The People of Shudraq**, a fifth faction:
  - A forest tribe of women warriors with great bows and deadly aim, led by their chief. They settle in warm forest.
  - Requests from them can be **the Lifeblood Ritual**: they choose the forest's greatest danger, an Elgina, and you hunt it. Pass it and they count you as their own (+40 goodwill).
- **Sparka**, a Vollachian request: Gladiator Island's trial. A gladiator beast is loosed on the colony to prove you're strong citizens of the Empire; kill it.
- **Magical Shroud Excitation:** the Pleiades Battalion's cry forces mana through the bodies of everyone who raises it.
  - Each of them now has a chance to awaken the Flow, which lets them learn the Flow Method in the martial arts tree at any skill.

## v0.94: Arc 8, chapters 1–49

What the first half of the arc had that the mod didn't:

- **Two more of the Empire's dead in the Great Disaster:**
  - **Izmail, the "Giant Eye"** of the Cyclops Tribe, with a golden eye that sees every blow coming: far better hit and dodge, and heavier blows.
  - **Lamia Godwin, the Poison Princess**, Vincent's sister. She keeps diluting her soul into more vessels during a fight (up to five of her at once), and her touch poisons. Star Eating ends every Lamia together.
- **Rowan Segmunt comes as a squad of himself.** "Next." His soul is spread over four bodies, and Star Eating ends all of them.
- **Vollachia rules the sky:** its raids now bring war-tamed flying dragons.
- **Vollachia hates wolfpeople**, because of Iris's betrayal four hundred years ago: −20 opinion from Vollachians towards wolf beastfolk.
- **The Galewind Horse:**
  - A red Vollachian horse that the wind never slows: very fast, a pack animal, and a fast caravan mount.
  - Found wild in temperate forest and arid shrubland, and sold by animal traders.
  - It's a mount under Giddy-up, and the Giant Magic Crystal Soldier is now marked as not ridable.

## v0.93: Arc 8 — the Great Disaster in the Imperial Capital

What the end of the Vollachia arc had that the mod didn't. The Great Disaster now plays out much more like the book:

**Spica and Star Eating:**
- The girl who came out of the white world can be **named Spica** by a Return by Death holder. That wakes **Star Eating**, a reborn Gluttony.
- Touched by Star Eating, an undead loses its Escape by Death: it falls, along with every vessel holding the same soul, and never re-forms.
- She needs her Return by Death holder beside her to aim it.

**Subaru's poison capsule:**
- A capsule kept behind a molar, crafted from herbal medicine at a crafting spot or drug lab.
- A Return by Death holder with no blade to hand can **Start Over by biting it**: a minute of agony, then back to the checkpoint.
- Works downed or held. The "Summoned" start comes with two.

**The Empire's dead** (in the Great Disaster, 1–3 depending on threat):
- **Eugard Vollachia, the King of Thorns:** painless. Thorns pierce the hearts of the living near him, and his blade sets what it cuts alight.
- **Balleroy Temeglyph:** the Magic Bullet Sharpshooter, with his sharpshooter spear and deadly aim, riding back with his flying dragon **Carillon**.
- **Rowan Segmunt:** burning his own soul for the Heavenly Sword. Fire around him, a burning blade, immune to fire.

**The Giant Magic Crystal Soldier:**
- A colossus of magic crystal wrapped in mana-woven cloth: a crystal-pillar greatsword and a long-range beam of destruction.
- Joins the Great Disaster at 3000+ threat points (or by chance).

**The five-pointed star:**
- The Witch lays five glowing points around your colony. Break them all within 18 hours (+3 renown).
- If it closes: every Gate on the map runs dry, half your magic stones and crystals crumble, the Witch is fed, and starlight falls on your buildings.

**Al Shamak, swallowing the light:**
- Anyone who knows Al Shamak can open it over their people.
- For ten seconds, every shot fired at them within ten cells is swallowed and flung back at the shooter.

**Settings:** an Arc 8 toggle, with sub-toggles for the colossus and the star.
**Dev mode:** spawn the colossus, lay the star, turn a pawn into one of the Empire's dead, grant Star Eating, give capsules.

## v0.92: Balance — rarer Gates, a martial arts tree, a gentler Witch Cult, difficulty settings

**Gates are rarer:**
- The chance that someone can cast drops from 20% to 7% by default. If you never changed that setting, it's lowered for you too.
- Gates that do open are weaker on average: half are weak, and only 4% are prodigies (was 8%).
- The nations' soldiers and nobles cast far less often. Only their mages are reliably casters.

**A martial arts tree** in the grimoire, for anyone who fights in melee (not just mages):
- **The Flow Method** (needs melee 8, 1 point), then **Fa Jin** (melee 12, 1 point), then **the Distant Palm** (melee 16, 2 points).
- Martial points come from melee skill: one for every four levels.
- Colonists no longer get them automatically from skill.
  - Nearly dying can still awaken the Flow. Now that only lets them learn it at any skill; it doesn't grant it outright.
  - Colonists who already had them keep them.
  - Raiders and NPCs still get them from skill as before.

**A gentler Witch Cult, and a difficulty setting:**
- **New "Difficulty" section** at the top of the General tab:
  - **Re:Zero threat difficulty** (25%–200%, default 100%). Scales how hard everything this mod sends at you hits your colonists (the cult, witchbeasts, dragons, hostile Witch Factor bearers, Great Spirits, the undead), plus witchbeast pack sizes.
  - **Witch Cult strength** (25%–200%, default 65%). On top of the difficulty, scales cult raid size, how many cultists can cast, and how hard they hit.
- **Only one Sin Archbishop per raid has a real Witch Factor.** Any others are lieutenants without an Authority. Archbishops are also half as likely to show up in a raid.
- Far fewer cultists can cast (12–20% before strength, was 30–45%), and the Archbishop's Gate is a little weaker.

**Fixes (from Mod Doctor):**
- On 1.7, no more missing `Pawn_Melee_Punch_HitBuilding` sound or `HungerRateMultiplier` stat. They're only added when the game version has them.
- Zarestia has a proper resistance and will range.
- Otto's fire-stone mines are proper traps.
- Mayonnaise can actually rot.

## v0.91.4: Every spell costs points

With progression on (the default), nothing is learned for free any more:
- **Every spell is bought with mana points**, including Al-rank spells and forbidden arts.
  - Reading a grimoire no longer teaches the spell. It opens it in the pawn's grimoire to be learned with points.
  - Forbidden arts get their own tree, showing the ones you've read.
- **Costs are steeper at the top:** 1 for a first-rank spell, 2 for El, 4 for Ul, 6 for Al. Compound arts cost 1 more; forbidden arts cost 2 more.
- **Gates start with 1 point** (a prodigy gets 2), instead of 2–5 by strength. You still earn 1 point per mana level.
- **New settings:**
  - Spell point costs (0.5×–3×).
  - Starting mana points (0–6).
  - Together with the existing progression XP slider, these set how fast mages grow.
- Spells your colonists already know are kept. Raiders and other non-colonists are unaffected: they still know everything.

## v0.91.3: Gate editor (dev mode)

A proper Gate editor, so you don't have to use "make prodigy" for everything. Open it from the pawn's dev menu (Magic… → Edit Gate) or the debug action "Magic: edit Gate…". It sets each of these on its own:
- **Strength:** none, weak, average, gifted or prodigy. "None" removes the Gate and its spells.
- **Elements (affinities):** tick any of the six.
- **Practice:** a 0–2000 slider per element. 300 unlocks El spells and 1200 Ul spells, if the strength allows that tier.
- **Quirks:** Wide, Swift, Efficient, Spirit-touched, Narrow, Leaky, Starved, Volatile, Pseudo.
- **Damage** and **broken**.
- **Spirits:** a quasi-spirit or full contract per element.
- **Mana:** fill it.

Spells update as you change things, so you only get what that Gate would really know.

## v0.91.2: Al's Domain fixes

- **The Domain now snapshots Al's body when the Matrix is set, and a reset restores him to exactly that.**
  - Damage that merged into a wound he already had is now wound back too. Before, it stayed, so he could reset and still die, and a double death threw errors.
  - Parts lost since the Matrix grow back.
  - New conditions, chronic ones included, are removed.
- **Any death with a cause now resets inside the Domain:** illness, a failing heart, the health system's own re-checks while a reset is pending, and many blows landing in one tick.
  - Before, a shotgun or explosion that "killed" him more than five times in a single tick got through.
- **What still kills him** (intended):
  - Being outside the Domain's radius or on another map.
  - Domain recoil at its limit (about eight loops in quick succession).
  - A bare forced kill with no cause.
- If the Domain was already up in your save from before this version, release and re-expand it so it takes a snapshot.

## v0.91.1: Fixes

- **Gusteko no longer settles on the ice sheet.** Its towns could land on tiles with no growing season, which crashed Rim Embark's tile info panel when clicked.
  - Gusteko now prefers tundra and boreal land.
  - Existing Gustekan towns on such tiles are moved somewhere with a summer when the save loads.
- **The nations now use vanilla cultures** (Rustican, Sophian, Corunan…), so they can't draw another mod's culture whose naming rules are broken.

## v0.91: The Four Great Nations, anime mod integration, Al's Start Over

**The Four Great Nations** are now real factions. Each is added to new worlds, and to existing saves when you load them.
- They're built from the vanilla outlander factions, so groups, caravans and balance follow vanilla. But they fight with swords, spears, bows and magic, never guns, and their towns have names from the story (Priestella, Lupgana, Banan, Pardochia...).
- **The Dragon Kingdom of Lugunica** (crimson and gold, led by the Council of Elders):
  - Knights, court mages and Royal Guard captains, some with Divine Protections.
  - Warms slowly to a colony sheltering a Royal Selection candidate.
  - Its requests come countersigned by the camps.
- **The Sacred Vollachian Empire** (iron and blood red, starts hostile):
  - Might makes right: its soldiers are far better in melee, and its generals are formidable.
  - Every Vollachian soldier your colony kills raises its opinion of you (up to +40). Fight your way to peace.
- **The Kararagi City-States** (gold):
  - Merchant princes, ronin blades and Iron Fang mercenaries, many with the Kararagi merchant trait.
  - Prefers warm lands, and its caravans sell magic stones, grimoires and mayonnaise. Its requests pay 25% more silver.
- **The Holy Kingdom of Gusteko** (snow white, led by the pontiff):
  - Spirit priests and church knights, many bound to spirits. It settles in the coldest lands and sells magic ore in bulk.
  - Its faithful think much less of half-elves and black-haired people, and the Church slowly cools on a colony that shelters them.
- Everyone pays for witchbeast horns.

**Kindred, Jujutsu Kaisen and Isekai RPG Leveling** (soft integration; it only switches on if the mod is loaded):
- **Kindred:**
  - Vampires take 40% more fire damage, refill mana at half speed (but hold a little more), and spirits avoid them.
  - Garou hit witchbeasts, the Witch Cult and Witch Factor bearers 25% harder ("the Wyrm"), and spirits like them.
- **Jujutsu Kaisen:**
  - Cursed energy speeds mana regeneration.
  - The Six Eyes cut spell costs by 40%, improve spirit contracts, and strip shinobi presence erasure from nearby enemies.
  - Cursed spirits count towards witchbeast bounties.
- **Isekai RPG:**
  - The White Whale, Black Serpent and Volcanica are Nation-rank; other true dragons are SSS.
  - Intelligence deepens a Gate, and wisdom refills it.
  - Kept requests give the whole colony experience; slaying Archbishops, Witch Factor bearers, dragons and great witchbeasts gives the killer a lot.
- The registry shows vampire, Garou, sorcerer grade, Six Eyes and Isekai level and rank.

**Al's Start Over:**
- Al gets his own Start Over button. Inside his expanded Domain, he ends it and resets to the Matrix.
- No weapon needed, and it works while downed.

**New option (on by default):** enemies finish off a downed Return by Death holder instead of kidnapping them, so the loop resets.
- A chance slider controls how often they do it.
- With the option on, the holder is never kidnapped.
- It only applies while there's a checkpoint to return to.

## v0.90: The fun update (requests, renown, registry, scenarios, traits, Ideology)

**Requests, in the vanilla Quests tab:**
- Every week or so, a friendly faction posts a request, countersigned by one of the story's camps (Crusch, Anastasia, Priscilla, Felt, Emilia, the Council of Elders...). Accept it from the Quests tab like any other quest.
- **Witchbeast bounty:** a pack comes within a day; kill the number asked.
- **Root out a cult cell:** a Witch Cult raid comes; kill enough cultists. Its Archbishop is worth renown of their own.
- **One of them, alive:** hold a Witch Cult prisoner.
- **Supplies for the camp:** deliver medicine, meals, steel, witchbeast horns, mayonnaise, magic crystals, plus hemogen packs (Biotech) or bioferrite and shards (Anomaly). An alert tells you when you have enough; hand it over from the registry.
- **Shelter an envoy:** keep a faction's envoy alive and free for a few days. Halfway through, assassins or the cult come for them.
- **Hunt the White Whale:** rare, needs renown. It comes; you kill it.
- **Rewards:** silver by drop pod, goodwill, renown, and often a grimoire, magic crystals or a book. Requests from the Empire (Royalty) also give **honor** to whoever accepted them. Broken requests cost goodwill and a little renown.

**Renown in the realm** (shown as a wax seal in the registry):
- Earned from kept requests, slain Sin Archbishops, great witchbeasts (White Whale, Great Rabbit, Black Serpent) and dragons.
- **Tiers:** Known in the Capital → Esteemed → Renowned → Heroes of Lugunica. Each tier:
  - raises request pay by 15%, gives goodwill with every friendly faction, and adds a small permanent mood bonus.
  - Esteemed: a friendly caravan every 15 days.
  - Renowned: allied knights may ride in when the cult raids.
  - Heroes: a royal gift (a grimoire of every element and 3000 silver).

**The Royal Registry** (new "registry" button on the bottom bar):
- A leather-bound book of iron-gall ink on vellum, not another dark panel.
- **Left page:** your standing (wax seal, tier, renown pips), deeds on record, and what each tier brings.
- **Right page:** open requests with wax-stamp buttons ("see quest", "hand over"), and every colonist the registry has to write down: Witch Factors, Gates, contracted spirits, Divine Protections, half-elves, the Dragon's chosen.
- Return by Death is an ink blot; the clerk's ink runs every time.

**Witchbeast horns:**
- Every witchbeast drops horns when butchered (bigger ones drop more). Exotic traders deal in them, and deliveries ask for them.
- Burn 8 in a **horn brazier** (Misc tab) and witchbeasts come half as often.

**Four new scenarios:**
- **Summoned:** one colonist has Return by Death, a tracksuit and mayonnaise.
- **The Emilia Camp:** a Return by Death holder; a half-elf ice prodigy with Puck's crystal and the robe; and an oni mage.
- **Fallen Archbishop:** a lone runaway Archbishop with a random Authority, a Gate and the cult's robe.
- **Knights of the Realm:** everyone is knightly with a longsword, many can cast, and you start Known in the Capital.

**Seven new traits for anyone:**
- **Witchbeast hunter:** +30% damage to witchbeasts, mood on each kill.
- **Witch-fearing:** uneasy around silver-haired half-elves and the Witch's stench.
- **Od-sensitive:** much better spirit contract odds, likes living among mages.
- **Knightly:** happy drafted, tougher.
- **Mayonnaise devotee:** you know.
- **Kararagi merchant:** better trade prices.
- **Augria-born:** shrugs off heat, minds the cold.

**Ideology** (only with the DLC). Three new issues you can add to any ideoligion:
- **Witch Factors:** abhorrent (bearers are a torment; slain Archbishops a joy) or revered.
- **Half-elves:** feared or cherished.
- **The Dragon's covenant:** revered (mood while the Dragon's chosen, a dragon or dragonkin is with you; mourning when a dragon dies) or dragonslayers.

**Performance and bugs:**
- Pawns with no hediffs now skip the body-swap render check entirely. That's most animals, each frame.
- Spread out two hourly checks that fired on the same tick as other systems.

**Dev mode:**
- Post any request.
- Complete accepted requests.
- Renown +10.
- Spawn horns.

## v0.86: Odds and ends from the story's history

**The Dragon Insignia** (from the Loot House):
- A golden dragon-winged badge with a great jewel. Exotic traders sometimes sell it.
- Its jewel glows only for someone fit to rule. That means a silver-haired half-elf, or anyone with the slum survivor (Felt), upright (Crusch), merchant's greed (Anastasia) or sun-proud (Priscilla) trait. About 1 in 12 other people qualify too, fixed per pawn.
- Carried by someone it chooses, they become a **Royal Selection candidate**: +15% social impact, +10% negotiation, a steadier mind, and a little golden sparkle.
- **A thief from the slums:** while you have an Insignia, a quick blonde girl may come for it. She sprints at whoever carries it (or wherever it's stored), snatches it, and runs for the map edge.
  - If she gets away, it's gone.
  - Bring her down and you get it back. She has the slum survivor trait, so it glows for her too if you recruit her.

**Valgren, the Blight Dragon** (sprite made with SpriteCook):
- A black, three-headed dragon with purple-black breath. A rare big threat after day 60.
- It arrives hostile and never leaves on its own. It's a true dragon, with hide and halo pools and breath, shockwave and wing-blade arts.
- It never turns up as a peaceful visitor the way other dragons can.

**The covenant** (from Picoutatte):
- A Royal Selection candidate carrying the Insignia can **call upon the covenant** while a Blight Dragon is on the map, once per dragon.
- If the Divine Dragon is still alive, Volcanica comes down and breathes on the Blight Dragon three times, which destroys it.
- Then its mana puts out every fire on the map and heals up to 60 points of injuries on each friendly pawn. Volcanica leaves a day later.

**Flugel's Tree** (from the White Whale):
- Any drafted colonist can **bring a tree down on them**: pick a grown tree, then where it should fall.
- After four seconds of work, it crashes down along that line. Everything under it takes 28 crushing damage and is stunned for 5 seconds; buildings take 60.
- Anything huge (body size 4+) is **pinned** for 20 seconds instead and takes 35. The White Whale loses its mist while pinned.
- The logs are left where it fell.

**Otto's fire stones:**
- Buried fire magic stones: a trap built from 2 magic stones (Security tab).
- Stepping on it sets off a burst of flame in a radius of about 3.4 tiles.

Dev tools: Blight Dragon now, Insignia thief now.

## v0.85: Natsuki Subaru

Most of this belongs to whoever holds **Return by Death**. The morning exercises and the speech also work for anyone with the "carries it alone" trait. Toggle "Natsuki Subaru's extras" in settings.

**Things he does** (buttons on the pawn):
- **Radio calisthenics:** once a morning (5 to 10), everyone nearby gets up and stretches. Children get +5 mood. Adults get +2, or -1 if they found it mortifying (about a third do). Everyone gets some recreation.
- **The speech:** "I'm the weakest one here..." Everyone on the map gets +8 mood for 3 days and a better opinion of him. Every 15 days.
- **The Pleiades Battalion's cry** (needs Cor Leonis, the Greed Authority): every drafted ally nearby gets an hour of +6 melee hit, +4 dodge, faster aim and +0.6 move speed, plus a little less pain. He carries the strain of all of them for a few hours. Every 2 days.
- **Say it on purpose:** the Witch squeezes his heart (it hurts, and stuns him for a moment). Her scent floods out, and every wild witchbeast on the map charges straight at him, so lure them where you want them. Witchbeasts someone controls aren't affected. Once a day.
- **Check the time:** a phone from home turns up in his pockets. It still tells the time, including how many hours since the last save point. It's also worth a fortune to a trader.

**Things that happen to him:**
- **From zero:** when he hits rock bottom (or breaks down sadly), someone who loves him (opinion 60+) tells him everything they love about him. The break ends. He gets +20 mood for 5 days, and they get +6. At most once a season.
- **She doesn't share:** anything that possesses him (an evil spirit, for example) is torn straight back out by the Witch's shadow. It costs him a squeeze of the heart.
- **Gluttony can't eat his name:** an Archbishop who tries just tastes death, over and over, and gets sick from it.
- **Cor Leonis senses allies:** when an ally on another map or in a caravan goes down, he feels it.
- **Spirits like him:** +15% chance to contract a spirit.
- **Never said goodbye:** -2 mood, until he passes the first trial at the Sanctuary and gets to say it properly (+3 after).
- **The stars:** skygazing, he gets +5 ("named for the Pleiades"). Anyone skygazing near him gets +3, because he knows a story for every star.
- **Nicknames:** people with certain personality traits greet him by name. Own pace (Ram's) turns his name around ("Barusu"). The shield (Garfiel's) says "Captain!", the leading actor (Cecilus's) "Boss!", devoted (Shaula's) "Master!", atoning (Rem's) adds "-kun", and numb to death (Al's) says "Hey, brother."
- **Pride:** Witch Cultists who see him sometimes murmur about the empty seat of Pride.

**Things to make:**
- **Natsumi Schwartz's dress:** a white and orange dancer's dress, made from fabric (art made with SpriteCook). Anyone wearing it is "in character": +25% social impact, +15% negotiation, better trade prices. On a Return by Death holder it also counts as "dressed for the part".
- **Mayonnaise:** 4 eggs make 4 bottles at a stove. A recreation food that gives +2 mood ("ate mayonnaise"). For him it's +6 ("taste of home").
- **Hand-sewn panda:** sewn at a tailoring bench from 25 cloth. Kept in someone's bedroom it gives +2 mood, or +6 for a child.

## v0.84: Personalities

**Thirty-five personality traits**, one for each character from your notes plus Arakiya. They turn up on anyone, at about a quarter of a vanilla trait's frequency (the darker ones rarer). Toggle "Personality traits" in settings.

**Kindness and conscience**
- **Haven-maker** (Yorna): +4 mood while children or demi-humans live here; likes demi-humans (+15 opinion); killing a person weighs on them.
- **Promise-keeper** (Emilia): better at negotiating and arresting; never flies into a murderous rage; killing weighs on them.
- **Knight amongst knights** (Reinhard): respected, better at arrests, never berserk, tantrums or murderous rage; killing weighs on them.
- **Small but brave** (Petra): more social impact, steadier.

**Rulers and schemers**
- **Sovereign** (Vincent): commanding, rational and learns fast; despises Stargazers (-20 opinion).
- **Sun-proud** (Priscilla): commanding, fearless, never sinks into sad wandering; boredom hurts (-6 when recreation is low).
- **Clown's mask** (Roswaal): a hard negotiator; fond of demi-humans.
- **Cold strategist** (Chisha): clever, a poor fighter, socially clumsy.
- **Merchant's greed** (Anastasia): better trade prices; loves fluffy demi-humans.
- **Pawns and pets** (Pandora): very steady, manipulative, never angry (no tantrums, berserks or murderous rage). Rare.

**Fighters**
- **Leading actor** (Cecilus): +6 mood when fighting on stage, -3 with no audience nearby.
- **Sword-mad** (Rowan): a better swordsman; enjoys enemies on the map and a good drink.
- **The shield** (Garfiel): goes into a protective fury when a woman, child or friend goes down nearby; blames themselves when a colonist dies; shouts idioms.
- **Hot-blooded** (Kafma): +5 mood in a worthy fight.
- **Strong because strong** (Reid): a better swordsman, worse manners.
- **Careful coward** (Todd): aims faster, moves faster, a little cold.

**The damaged**
- **Carries it alone** (Subaru): takes pain better, but blames themselves for every colonist's death; hates the Witch Cult and anyone carrying a sin (-30 opinion).
- **Healer's contempt** (Ferris): a better doctor who takes each death personally.
- **Bitter** (Heinkel): unpleasant company and a slightly shorter fuse, but hard to put down; drinks to cope.
- **Numb to death** (Al): seeing death and corpses doesn't touch them; says "Your stars were bad." after every kill.
- **Self-satisfied** (Regulus): very steady, but hates anyone better than them at their best skill. Rare.
- **Must be adored** (Capella): +6 mood if most of the colony likes them, -8 if not. Rare.

**Devotion and bonds**
- **Devoted** (Shaula): +6 mood with their master on the map, -8 when the master's away; works harder but learns slower.
- **Atoning servant** (Rem): works 15% faster; better mood with their hero on the map.
- **Needs a pillar** (Arakiya): steady with their "sun" around, falls apart without them.
- **Waiting for that person** (Beatrice): lonely until they have someone they really love (+8 with them).
- **Gallant** (Julius): happy with three or more friends, miserable with none.
- **Admirer** (Halibel): everyone thinks a little better of them (+10 opinion).

**Clever ones**
- **Insatiable curiosity** (Echidna): researches and learns much faster, socially off.
- **Own pace** (Ram): 15% slower at work, 25% faster at learning, unflappable.
- **Observation: required** (Sphinx): researches faster, barely feels anything, narrates their own actions aloud.

**Survivors**
- **Born under an unlucky star** (Otto): a shrewd trader, but little mishaps keep happening; furious when a friend goes down.
- **Slum survivor** (Felt): quick, adaptable, good with money.
- **Beast-raised** (Meili): much better at taming and training animals, hard to hit.

## v0.83: The Four Great Spirits, Stargazers, and twelve outfits

**The rest of the Four Great Spirits** (rare events; toggle "The Four Great Spirits" in settings; a dev tool fires each one):
- **The Stone, Muspel**: a heap of black rock that turns up and sits still for 6–10 days.
  - While it's on your map, the land is a **Sanctum**: crops grow about a third faster by day, and your people and animals heal faster and fight off sickness better.
  - **Bind a prisoner to it** (select a colonist), the Vollachian way: the prisoner's mind is crushed for good, and the Stone stays wherever they are, following them to other maps. Your colonists don't like it (-4 mood; psychopaths don't care).
  - A **spirit eater** can try to swallow it whole, the way Arakiya did. There's a 45% chance they burst (15% with a pillar). If they survive, the Sanctum follows them, but now and then the Stone's will to survive sends them berserk.
  - Kill it, or burst while eating it, and the ground quakes and nothing grows half as well for 20 days.
- **The Sacred Beast, Odglass**: a great white bear who visits for a few days, bringing heavy snow (a little colder, -6°C).
  - She knows everything under her snow: the map's fog lifts, and enemies are "seen" (worse dodge and aim).
  - Anyone with a contracted spirit (or Puck) can **ask her to choose them as Holy King**, once per visit. She mostly doesn't listen.
  - A **Holy King** sees everything whenever snow falls on them, and every 15 days she sends snow.
  - Strike her and she turns on you; if the Holy King does it, they lose the title.
- **The Arbitrator, Melakuera**: only if you have a **silver-haired half-elf**.
  - First his little red eyes watch them for a day or two. Then seven fiery winged horses arrive, all of them him.
  - He goes for the half-elf (and will finish them if they go down), plus anyone who hurts him. Fireballs, and a burning wave from his wings up close.
  - **Ice does 60% more damage to him.** Destroy all seven and he's gone for good, and the half-elf makes him a grave anyway.
- **The Slasher, Zarestia**: if you keep her **Light Sphere**, she comes for it.
  - Wind tears at your buildings, and every colonist who isn't drafted is lifted up as a **hostage**: unhurt but out of play until it's over. She hunts whoever carries the sphere.
  - She can't really be beaten. Bring her low and she scatters into the wind, back in 15 days.
  - Instead, **sit down and take it** like Ricardo (select a colonist). She won't kill someone doing that, but if anyone else hits her, she stops listening. Take enough and she'll talk:
    - **Give the sphere back**: she leaves for good, and the one who took it gets her favour for a month.
    - **Keep it**: she'll be back in 20 days.
  - **Throwing alcohol** at her (any alcoholic drink carried in inventory) puts her into shock.

**Stargazers:**
- **The Observers' voices:** a Stargazer under a commandment now and then hears ■●■■. Cecilus hears them as cheering: in a fight they boost his concentration and his mood.
- **Rowan's exception:** when a commandment is what someone wanted anyway (for example, slay foes for someone with a burning passion for combat), the letter says so. If they fail it, the stars don't abandon them.
- **Relinquish:** a new commandment asks a Stargazer to give up the one they love, or their burning passion. You decide whether they obey (ending the relationship or the passion, no tragedy to them) or defy.

**Twelve outfits** from the new sheets, fitted to every body type. Each can be crafted from fabric or leather with its own small bonuses:
- Anastasia's dress, Crusch's uniform, Ram's cape dress, Reid's kimono, Reinhard's coat, Roswaal's cloak
- Roy Alphard's tunic, Rui Arneb's dress, Subaru's travelling cloak, Vincent's coat, Wilhelm's tailcoat, Zarestia's kimono

Wearing the clothes of someone like you gives "dressed for the part" (+3 mood):
- Reid's or Reinhard's on a Sword Saint
- Crusch's with Wind Reading
- Ram's on an oni
- Roy's or Rui's on a bearer of Gluttony
- Subaru's on a Return by Death holder
- Zarestia's while carrying her sphere

**Fix:** a duplicated text key from v0.81 (the reverse scale) logged an error on load.

## v0.82: The Sanctuary of Kremaldy

- **A letter from House Mathers** arrives after day 20 and marks the Sanctuary on the world map, in a forest within a few days' travel. Send a caravan. (Settings: "The Sanctuary". Dev tool: "Sanctuary: appear now".)
- **The village:** a forest clearing with a short wooden fence and an old stone gate. Inside are run-down huts, a stone cathedral with benches and an altar, and small fields. The residents are half-bloods (demi-human xenotypes with Biotech), plus three pink-haired Ryuzu copies: Alma, Delma and Shima.
- **The barrier:** any half-blood (a demi-human xenotype or gene, or a half-elf) who crosses it faints and wakes up back in the village. That works both ways, so half-bloods who go in **can't leave** until it's down. The air shimmers violet when you get close to it.
- **Garfiel Tinzel**, the Sanctuary's "shield", smells the Witch on a Return by Death holder and attacks. Knock him down and he backs off.
- **Echidna's tomb** stands at the north edge. Only half-bloods and Witch Factor holders may enter. Anyone else gets nausea and the tomb's backlash, which hits harder the bigger their Gate is.
- **The trials** are held at night only (8pm to 5am), in the circle in the tomb's great room. Each one opens a dialog in its own colours:
  1. **The past** (sepia): the pawn's own childhood, and any family who died since. Let it go to pass.
  2. **The present that cannot be** (pale green): a present where things went differently, or where someone they lost lived. A Return by Death holder has to see one world per death (up to 3), one each night. After the last one comes Echidna's tea party and her offer. Accept and you get the Greed IF contract. Refuse and she revokes your right to the trials for good, and Satella breaks up the party.
  3. **The disaster to come** (ash grey): sometimes Minerva punches the vision in half.

  Passing gives a good memory. Failing gives a bad one and can break a pawn whose mood is already low. You can try again after a couple of hours.
- **Liberation:** after the third trial, the sealed wall at the back of the tomb opens on Echidna's coffin. Break the spells on her body and the barrier falls. In the white laboratory, Shima gives herself to Ryuzu's crystal and both are gone. Garfiel and two villagers join you.
- **The Great Rabbit:** soon after, it starts snowing out of season, and a Great Rabbit swarm comes out of the trees for the leftover mana.
- The Sanctuary stays freed if you leave and come back. Trial progress and revoked rights are kept per pawn.

## v0.81: Maia, the five obstacles, and Start Over

**Fixes**
- **Maia has its stair back down** to Electra (v0.79's Electra-stair fix removed it by mistake). Saves missing it get it back on load.
- **Louis only talks to the one who dies and comes back.** Anyone else in the white world gets a bored "you're not the one we want", and wakes up in the library.

**Start Over.** A Return by Death holder with something sharp (a blade in hand or carried, or, while downed, one on the ground within reach) can end it themselves and go back to the last checkpoint. It asks first, and it's greyed out when there's no point to return to.

**Maia, as the Divine Dragon's trial really goes**
- Volcanica is senile. It says the same words over and over ("Thou, who hath reached the top of the tower...") and hears nothing anyone says back. It doesn't hunt anyone.
- It **guards the central pillar**: anyone near it gets the tail and is thrown back, which knocks a climber off. Bring others to draw the tail (it strikes whoever it can reach), or...
- ...**touch the white scale.** Stand beside the dragon and touch its one reverse scale. It howls in agony and writhes up into the sky for a couple of hours (it throws you off as it goes). Nothing guards the pillar then.
- At the top, the **black monolith with six handprints**. If the one who lays a hand there is a half-elf, Volcanica comes down and speaks fondly to someone called Satella.

**The five obstacles.** Once the holder has met Louis (in the white world, or by falling through Reid's empty book), Gluttony moves on the tower. Some hours later (8 by default), five things happen at once:
1. **A witchbeast horde**, commanded by Gluttony, across the flower field. If they reach the gate they're inside. A colonist with **Meili's protection** takes them over two at a time.
2. **Ley Batenkaitos**, inside the tower, eating the names of whoever he gets his teeth into, and leaping to whichever floor you're on. Beat him and the names come back.
3. **Shaula, as the Crimson Scorpion.** A rule was broken. If she's with you, she turns; if not, the scorpion comes out of the field. It doesn't turn back until it's brought down. (Rewrite the rules from Maia first, and for a moment it's Shaula again.)
4. **Reid Astrea in Roy Alphard's body**, fighting anyone, anywhere in the tower. The body cracks under him and won't hold for more than most of a day.
5. **The shadow.** A deadline (24 hours by default). Deal with the other four first, or it swallows the tower: the holder dies in it, and everyone else inside is thrown out onto the field barely alive.
- Completing Maia during it rewrites the rules, and the horde stops being driven at the tower.
- A **scrap of paper** in the corner of the screen keeps the five, crossed off as they fall, with the shadow's clock.
- **Beat all four in time** and the shadow comes anyway, up through the Green Room floor: Louis appears there (if you beat her in the white world), and the shadow takes the holder, Louis and whoever lies there without a name far away, into the Loveless Loops.

New settings: the five obstacles on or off, hours before they begin, hours until the shadow. Dev tool: "Five obstacles: begin now".

## v0.80: Books you can actually pick, fog that clears a whole room, and the dunes' animals

- **Books of the Dead in the same cell:** every book offered the same option, "Read the Book of the Dead", and the game shows only one of any options that read the same. With several books on one shelf, or one on top of another, only the first could ever be read; the rest looked missing. Each book now says whose it is: "Read the Book of Emilia".
- **Reid's book** can always be found: it's on the library desk's search list whenever it isn't on the shelves.
- **Fog of war:** stepping into a room now clears the whole room. (The search that reveals it treated corner-touching cells as already done, so rooms came out in patches.)
- **Performance:**
  - **The Hungry Horse King's stinger** checked every pawn within 22 cells, line of sight included, four times a second, even with nobody there. Now it checks the closest first, does line of sight only for the nearest candidates, and waits two seconds when there's nothing to shoot.
  - **Horse Kings** skip their regrowth pass when they have no injuries.
  - **Courtesan Bears** asleep in the flower field really sleep now: the flowers feed them, so they never go hunting for prey that isn't there (most of what they cost). They still wake when someone comes close.
- **Fixed:** the missing "CritterDessicated" textures for this mod's animals (they have their own skeletons now), and the "PAWN_labelShort" error when someone fails Electra.

## v0.79: Books of the Dead turning up, Shaula, and the tower put right

**Books of the Dead for people who knew you**
- Every death of someone who said yes (or who knew a memory-eaten pawn some other way) now reliably puts their book on the Taygeta shelves. On a full shelf, the book goes to the next shelf with room, then onto any free spot of the library floor. Two people with the same nickname no longer count as one. Nobody needs to leave the tower.
- A message every time: shelved, waiting for a library (if there isn't one yet), soul destroyed (the Yang Sword, Zeam), or **"never knew you"**. Killing someone who said **no** never gives a book: there's nothing of you in it.
- The register says where each book is: on the shelves, waiting for a library, no book (soul destroyed), or search for it at a library desk. The desk's search now finds the books of people who knew a memory-eaten pawn.
- The mod's death effects now run each on their own, so if one goes wrong for an odd pawn it can't stop the Books of the Dead (or anything else) from happening.
- **The clouded eye** comes from where it did in the IF now: after reading, they beat their head against the wall (a light knock to the head). After the third time, the left eye clouds over. The patchwork self no longer lowers sight by itself.

**Shaula shoots her Master too.** She's completely sure Flügel can't die, and could beat anyone in the world, her included. When the holder gets close she recognises the scent, is delighted, and keeps shooting.

**The tower**
- **Electra's stairs:** after Taygeta is passed, "something odd" in the hall on Shaula's floor turns into the stair up to Electra. Passing Taygeta could fail to show it (the library rebuild went wrong first), so it now shows first. Towers where it's still "something odd" get the stair on load.
- **No more roof collapses** inside the tower or the Sand Palace (passing Taygeta rebuilds the hall into the library, and the ceiling used to come down).
- **Fog of war, room by room:** step next to something hidden and the room shows, up to its walls and doors, as with ancient ruins. Nothing stays fogged forever.
- **Lamps** in the side rooms off the hall on Shaula's floor, and round the library.
- **Beds** in Shaula's quarters (the room left of the dining room).
- **The walls between the rooms** off the hall are solid now (the one beside the room with the keyhole niches had holes in it).
- **The crawl-through gap** sits on a straight stretch of the hall's wall with its face toward the hall, and joins the stone either side, so it looks like the wall it's pretending to be. The balcony's way back in is set into the middle of the tower wall behind it.
- **Narrow windows** are set into the walls instead of standing on the floor.
- **Balustrades** run the right way: a rail seen from above along every side, balusters only where you can see their face.
- **New stair sprites:** stone steps up into the light, and steps down into the dark.
- **Low bookcases** line the library's walls, so there's room for many more books.

## v0.78: The white world, Louis, Loveless Loops, and fixes

**Fixes**
- **Sand Time's birds** have a proper sprite now: white gulls seen from above, wings beating as they fly to the gap.
- **Several pawns at once:** select a group and right-click the Sand Time rift (or any of the tower's stairs, doors and features) to send them all.
- **Shaula's glint** shows up on the balcony, where she's shooting from. The three red dots settle on whoever she's aiming at.
- **The Sand Palace's iron walls** no longer spill over the brick or stand sideways. They're iron blocks set flush into the wall, joining it the way the brick does, and the brick redraws with an open end when one fades.
- **Doors in the tower:** the openings off the hall on Shaula's floor are real doors now (the Green Room's vines stay as they are). Older towers get them on load.
- **Fog of war** inside the tower and the Sand Palace. Everything inside starts hidden. Arriving somewhere shows the room you're in, up to its walls and doors. Opening a door shows the room beyond it, and a faded iron wall shows what's behind it. The void between the floors is never shown. (Before, the first teleport inside unfogged the whole interior at once.) Older towers are fogged again on load, except where your people already stand.
- **"Exception drawing dynamic things" (DrawSilhouettes):** pawns drawn in another shape (dragon form, a coffin, hidden by a move, the Watchtower's mimics) skipped the game's pre-render, so the zoomed-out silhouette had nothing to draw. They're left out of silhouettes now. (Other mods that patch the same drawing code can also cause this error.)

**The white world (Arc 6).** Past the light at the end of the Corridor of Memories is the white world: white floor, white walls, nothing else, the place Louis Arneb was born in and never left. Ask the girl in the Corridor and she takes you there.
- **Your own Books of the Dead come in order.** A Return by Death holder can only find the next one after reading the one before. Each one is one of your deaths, lived through again: phantom pain with that death's cause, a little more loop trauma, "relived my own death".
- **The last one takes you into the white world**, where the self who lived all those deaths is waiting. You talk. If Gluttony ate your memories, they all come back then. Either way, the past and present selves are the same person again: +12 mood, some loop trauma lifted.
- **Louis** is there, and she wants to talk. "You're not them. Whatever you do, we'll forgive you."
  - **Answer well,** and she looks into your deaths, panics, and the two halves of her turn on each other. The girl in the Corridor is gone.
  - **Answer badly,** and a piece of her attaches to you. It takes three levels from your three best skills, and now and then it takes over and walks you around. It lets go if you beat her later, or meet yourself at the end of your own books.
  - **If someone you love is lying senseless, or Gluttony has their name** (as Rem was), they kick you out of the white world before she can.
- **Identity bleed:** living someone else's life blurs the edges of your own. It's worse with full books and with books read close together, and it fades over a few days. "...Was that me, or Emilia?"
- **Infant Louis:** a few hours after you beat her, a girl appears in the Green Room with Louis's face and a mind like a baby's. She joins you. She says "Uau", learns very fast, and **can teleport**: hold her hand (stand right beside her), point, and you're both there. The one holding her hand feels sick for a while.

**The shadow, and Loveless Loops (Arc 7).** Some hours after Louis comes out, **the shadow** comes for the holder. It takes them, Louis, and whoever's lying there without a name, and puts them down **far away, as a caravan**, somewhere none of them know. **The Witch loses sight of them** (10 days, in the settings).
- While she can't see them, **death isn't Return by Death.** When danger arrives, that moment becomes the point they return to, and nothing moves it until they're past it. Every death in it throws them straight back there, with no arms and no whisper, just a red screen: "Pain, red, scary, why, death." Each one costs extra trauma and "this isn't Return by Death" (-12).
- **Getting past it:** survive an hour after that moment with the danger gone, and the loop lets go.
- **"If everyone else were here, what would they do?"** Every 5th loveless death, the people they love answer in their head ("Otto: There must be a better way." with your own colonists' names). For a day they're sharper, faster and much harder to break.
- **When the Witch finds them again:** "Where are you?" She half-possesses them, and for two days shadows pour out of their body with what they feel. They strike at anyone threatening them, and, when the holder is in despair, at anyone close.
- **Sudden displacement** (rare, can be turned off): the holder, and whoever's right beside them, is suddenly somewhere far away, with no known cause, the way Subaru went from Chaosflame to Ginunhive.

New dev tools: send a pawn to the white world, bring Louis out, the shadow takes the holder now, the Witch loses sight (1 day), everyone's here, the Witch finds them.

## v0.77: Patching Together, closer to the chapter

**No one walks beside you any more.** The dead whose books were read aren't drawn at all now. The reader just **talks to them**, out loud, as if they were right there: "Mayonnaise goes on everything, Beatrice. Everything." "Hey, Emilia. Was I like this before?" Nobody answers. Anyone nearby who can see it gets "talking to no one" (-2 mood, -5 opinion). **Shaula** only teases her Master ("Is your grumbling-to-yourself fun-time over yet?"). When a fight starts they stop mid-sentence: "――". Right after reading a book, they apologise to whoever it was.

**The register.** A sheet of paper with every name known to know who they used to be, in ink. The dead already read are **crossed out**, the dead whose books are waiting on the shelves are marked, and so are the living who said yes. "...And that makes 23."

**Thin pieces.** Someone who barely knew them ("a guy who came along with his older brother") is only **half a piece**. Family, lovers, people who thought a lot of them, and anyone they killed are whole pieces.

**White hair, a clouded eye.** Living the whole life of someone who loved them, right to the end, **turns their hair white** (once). As the patchwork grows, the **left eye clouds over** (sight -8%, then -12%).

**New trait: murder became a habit.** Read the books of **three people you killed** (yourself, or Shaula on your order) and it stops being a last resort. Killing a person *lifts* their mood ("the only answer", +4), and they feel nothing about executions, innocent prisoners dying, or killing a friend. Slightly steadier and more precise. It replaces Kind. It never appears on generated pawns.

**Arc 6, the other ending.** A Return by Death holder whose memories were eaten who finds **their own Book of the Dead** in Taygeta meets the self who lived the lost year in the Corridor of Memories, and **gets everything back at once**. The patchwork and the voices go with it.

- The violet ring under people who said yes is gone too (they're on the register instead).

## v0.76: The IF routes

**Re:Patching Together (Gluttony IF).** Someone whose memories were eaten can go looking for who they used to be in the Books of the Dead of the people who knew them.
- **Each book of someone who knew them is a piece.** It doesn't matter whether *they* remember the dead; what matters is that the dead remembered *them*, so memory-eaten pawns can read those books even when they couldn't otherwise. Each piece brings every skill back to part of what it was. After **5 pieces** (in the settings) the memories are whole again, as a permanent **patchwork self** (stronger social impact, faster learning at higher stages, a little less steady). "Even pieced back together, the new form doesn't understand the old one."
- **A book of someone you killed** (or that your Shaula killed for you) is always read in full: you were there for the end.
- **"Hey, do you know my name?"** A memory-eaten pawn can walk up to anyone and ask. If they say yes, their book will hold a piece. If they say no, there's nothing to find, and you let them be. Either way it unsettles them.
- **When someone who knew them dies, their book is shelved in the Taygeta library** by itself (or as soon as a library exists), with a message.
- **The read dead walk beside you** (changed in v0.77: they're no longer drawn; the reader just talks to them).
- **"Shaula. That one."** Shaula's Master can point, and she shoots: Hell's Snipe, or a head shot at a person. She doesn't ask why, and she'll do it to anyone.
- **"You'll be the last one."** A memory-eaten Master can tell Shaula she'll be the last to die. She takes it as a declaration of love (+15 mood, +40 opinion, a month).

**Re:Accreting (Greed IF).** A Return by Death holder can make a **contract with the Witch of Greed** (with Echidna on the map and not hostile, or anywhere once they've had tea with her).
- **Tea in the castle of dreams**, once a day: a good mood and a day of her advice (+25% learning, +20% research, better negotiating).
- **Move the save point here**, once every three days: Return by Death will send you back to this moment from now on.
- **The cost is the smile.** Every loop and every moved save point makes it more practised: more convincing to everyone else (social impact up, harder to break), and emptier behind it (up to -10 mood: "Why does it always fade?"). It's carried back through every death.

**Re:Erring (Pride IF).** "A counter for everything." Each time the holder is killed, the killer's kind and faction are remembered through the return. Against any kind that has killed them before, **their blows land harder and the enemy's land softer** (8% per death to that kind, 4% per death to that faction, up to half). The hediff lists what they've learned.

**Re:Drowning (Wrath IF).**
- **The Purge King's coin.** With the Return by Death holder in the room, a prisoner has a button: heads, they're released; tails, the holder executes them on the spot. The ledger keeps count.
- **The Pandemonium throne** (Furniture): a tall black throne with the Pleiades star. Once a day, the first blow aimed at whoever sits on it comes to nothing, as it took the Sword Saint's first strike.

**Re:Natsuki Rem (Sloth IF).**
- **The Return by Death holder married to an oni**, both at home: "a quiet life" (+5), and with children, "the Natsuki household" (+9).
- **Their first son is named Rigel and their first daughter Spica**, with the holder's surname.

New settings: pieces needed, the walking dead on or off, the coin on or off, the Natsuki names on or off. Dev tools: "IF: eat this pawn's memories" and "IF: contract with Greed", for trying it out.

## v0.75: Three places outside the tower, the episodes, and Od Lagna

**The outside is now three places**, as in "Overcome Sand Time":
1. **The Augria Dunes**, where you arrive. Sand, the miasma, Hungry Horse Kings. Shaula can't reach you here. To the north, the tower's silhouette, never any closer.
2. **Sand Time**, a band of folded space right across the map. Nothing gets through it, except at one gap.
   - The gap only opens **during a sandstorm**, and it opens **somewhere different each time**. **White birds fly to it out of the dunes: follow them.**
   - Clairvoyance (reading the birds) keeps the gap open to you for a day.
3. **The flower field**, beyond the fold: the great ring of flowers round the foot of the tower, the Courtesan Bears sleeping in it, Shaula on the balcony, and the gate.
   - A way back out through Sand Time is always open from the inside.
   - The field's outer edges are closed off, so the only way in is through Sand Time.

**Unravelling Sand Time.** Magic that cancels magic (EMT/EMM), cast in the flower field or right up against the fold, tears the warped space apart, and **the ground goes with it**. Everyone in the field falls into the Sand Palace and wakes in the dark **in twos and threes, scattered** through its rooms. Sand Time stays open after that. (The sinkhole entrance from v0.73 is gone: this is the way in, as in "Keeper of the Watchtower".)

**The Sand Palace, after "Keeper of the Watchtower"**
- **The doors on the right path are iron walls** to most eyes. Touch one holding enough keys (Witch Factors and Authorities) and it **fades away**. One you can't open sends you back to the tower. (The separate iron wall is gone: the doors are the walls.)
- **The miasma down the right path drives people mad**: past a point, they turn berserk on each other.
- **The left path smells of burning.** Down in the pit is a pile of burning Courtesan Bear carcasses.
- When the Hungry Horse King goes for a Return by Death holder in the pit, **Shaula's white lights come down and take it apart**: "I found you."

**Od Lagna**
- The Corridor of Memories is described as the wiki has it: the cradle of Od Lagna, where souls rest and are filtered. Their memories are cleared off so the soul can be used again, and sent to the library as Books of the Dead.
- **Nothing that happens in the Corridor gets out, not even to the Witch:** a Return by Death holder can tell the girl there the whole truth, with no punishment (unburdened, +12 mood for three days).
- **The registry of souls:** Od Lagna keeps the name given at birth, and marriage or adoption changes it. Someone married whose surname changed is no longer known by Gluttony until their true name is revealed.
- **Destroyed souls:** someone killed by the **Yang Sword Vollachia** or the **Life Sword Zeam** never returns to Od Lagna; their Book of the Dead is empty, and it can't be searched for.

Built on newly generated dunes maps. A tower you've already visited keeps its old single outside until it's generated again.

## v0.74: The empty room, and the Corridor of Memories

- **The empty room** on Shaula's floor (north-west, off the hallway). It's a small dark room of big grey-green tiles and tall panelled walls, with two keyhole niches glowing faintly and nothing else but **one heavy desk**. The hollow under it is just deep enough to hide something in; someone did, once, in another life.
- **The Corridor of Memories is a real place now.** Opening Reid's empty book (if you've met him) no longer just knocks you out: your mind falls through the blank pages and you're **standing in the Corridor**.
  - It's Od Lagna's own halls: a long tunnel of interlocking lilac and blue arches over a pale, glassy floor, with memories pressed into the walls (engravings and shards) and scattered on the floor.
  - At the far end is a light, and **a girl in it**, who has been there since before she could have been born. **Speak with her**: she wants to hear everything about the outside, and the first time she leaves the speaker inspired.
  - The **door of waking** at the near end takes you back to the library.

Built on newly generated dunes maps (older towers still send the mind there while the body sleeps, as before).

## v0.73: The tower, true to the wiki

A pass over the whole Pleiades Watchtower against the wiki, plus the storeroom and the hidden balcony.

**Floors**
- **Asterope** (the basement) is the floor at the foot of the great stair: the spiral staircase on its outer edge leads up to Celaeno, with magical lamps and luminous moss on the stones. A crack in the floor leads down into the Sand Palace. (The old separate basement isn't built any more.)
- **Celaeno**, the ground floor, is deep in sand blown in from the desert. Its great door is now properly huge (ten metres) and opens at a touch.
- **Alcyone**, Shaula's floor:
  - **The stair to Electra is here, hidden by magic.** No one notices it until Taygeta is passed (the spot only shimmers faintly now and then). Then it simply appears. Taygeta has no other exits. Existing saves have the stair moved back here.
  - **The storeroom**, after the stills: crates stacked against the wall, barrels, a table and chairs, a narrow pointed window.
  - **The balcony:** in the hallway, the wall is false in one place (warped space, or an illusion) and slopes oddly at its foot. **Crawl through** and you come out on one of Alcyone's balconies: a stone balustrade, the dunes far below, and white birds everywhere, which seem to be watching. Shaula perched here to shoot. Colonists enjoy the view (+5 mood).
  - **The Green Room** holds only four at a time; the vines won't part for a fifth.
- **Taygeta:**
  - The single monolith stands right after the stairs.
  - Touching it, you hear your own voice: "Touch upon the greatest splendor of the hero destroyed by Shaula." The hero is Orion and his greatest splendor is his brightest star, Rigel.
  - **Failing has no penalty:** the monoliths vanish and the room resets to one monolith, so the answer can't be found by touching them all in a row.
  - A Return by Death holder still recognises the sky.
- **Electra:**
  - At first it's a **white room with only the sword**. Drawing it starts the exam, and the white is replaced by the grassland under an open sky.
  - Overcoming Reid brings **a great spiral stair down out of the sky** to Maia.
  - **Only those who overcame Reid themselves may climb it**; everyone else has to face him on their own.
  - Electra's way down leads back to Alcyone.
- **Maia** has no walls, no ceiling, no railing: past the edge of the summit is only sky.

**The Sand Palace**
- **Unlit:** no torches in the tunnels (only down in the pit).
- **Hungry Horse Kings** infest it, the left path most of all.
- **The right path is thick with miasma**, and thicker for every door opened. It comes from **a door that stands on its own, with no wall, in the middle of the upper layer**; standing near it is worse.
- A door you can't open sends you **back to the tower** (Celaeno).
- **A sinkhole in the dunes** (out past Sand Time's fold) leads down into the Sand Palace; a rope in its entrance hall climbs back up.

**Books of the Dead**
- A stranger's book: **the words scramble and scatter across the pages** as soon as it's opened.
- **The closer you were, the more it shows, and the more it takes.** A relative, a lover or someone you felt strongly about gives their whole life (full skills, a full life page, a higher risk of their **presence** staying with you: you see and talk with them for a few days). An acquaintance gives a rough outline: less learned, less risk, and a blurred life page.
- **Read one too soon after another and you may black out**, as Ezzo did.
- **Ezzo's way:** anyone dead you meet inside a book (their family, friends and enemies) can then be read too, even if you never met them yourself.
- **Reid's book is empty** while his soul serves the Electra exam (until the tower is conquered). Someone who has met him there falls through its blank pages into **the Corridor of Memories**, where someone who was never born is waiting.
- **The Return by Death holder's books:** one per death, in strange characters. Reading one **summons the Witch of Envy**, whose hands close on the reader.

**The rules** are now the tower's five, including **"It is forbidden to disrespect the library"**: destroy a Book of the Dead in the tower and the keeper sees to you when you leave. And "It is not forbidden to destroy the exams."

These changes apply to newly generated dunes maps; the Electra stair and the Books of the Dead rules also apply to existing towers.

## v0.72: Feeling how they died, Reid's meadow, the dining room

**Feeling how they died.** For about an hour after living a Book of the Dead, the reader feels the death they lived. There isn't a mark on them.
- **Phantom burns** if the dead burned (strong pain), **phantom wounds** if they died hurt (cuts, shots, bites, crushing, lost limbs), or **phantom fading** if they went slowly (sickness, hunger, old age): mild pain, and heavy and faint.
- Living a death always sours the mood for half a day ("felt how they died").
- A bad death can **traumatize** the reader: about 40% for burning, 28% for violence, 10% for fading. Half the chance with Intellectual 12+, none for psychopaths. That's −18 mood for four days, and they may wander off in a daze.

**Electra, Reid's floor,** rebuilt after the anime.
- The stair from Taygeta comes up out of a stone stairwell in the grass, into an **open meadow under the sky**, ringed by distant trees that never get closer, with field stones and cloud shadows drifting slowly across.
- In the middle, wrapped in white mist, the **dragon sword Reid** stands point-down in its block of stone. Draw it and the trial begins, as before.

**The dining room** on Shaula's floor, after the stills:
- a long wooden table with dining chairs (your colonists can eat and sit at them)
- tall cupboards of plates and jugs, barrels and a sack of grain
- blue crystals glowing in pointed niches
- a great arched door of iron-bound planks at the back
- the well, now in the corner

Electra and the dining room are built on newly generated dunes maps.

## v0.71: Living a Book of the Dead

Reading a Book of the Dead you can live is now a moment of its own, set to its own sound:

- **The cinematic:**
  1. The camera settles on the reader, and the world goes black.
  2. The book appears and its cover swings open, then a few pages flutter over.
  3. The letters on its pages light up white, line by line.
  4. The view falls into the page until the letters stand up round you like dripping white columns, and the reader, small and violet, falls in among them.
  5. On the hit of the sound, everything goes white.
- **Then the dead person's life opens**, drawn as the book itself: black pages, glowing white letters.
  - Their portrait, how long they lived, their background, their traits, and how they were at the end.
  - Their skills, as threads of light.
  - Who they were to others (dead relations marked †).
  - **The last of their days:** their most recent social interactions and fights, as the game's log recorded them.
  - Historical figures and the old Witches get the story of how they began instead.
- Click or press Escape to skip straight to the life. **"Look back at the life"** on a book you've already read opens the page again.
- Reading a book now takes a little less time.
- Settings: "Book of the Dead cinematic" (under the watchtower settings) turns the cinematic off. The life page still opens.

## v0.70: Taygeta, the white room and the library

**The exam.** Taygeta is now a room of seamless white (floor, walls and light), as in the anime, with a single black monolith in the middle.
- **Touch the monolith** and it splits into dozens of black monoliths standing across the white like the stars of a night sky. The words on it read: "Seek the origin of Shaula."
- Shaula is a star of the Scorpion that killed the hunter Orion, and Orion is standing in the field, if you know the sky of another world. **Touch the monolith at his foot**, where the Scorpion struck.
- A **Return by Death holder** who touches the first monolith recognises Orion at once (nobody born in this world could), and is told as much.
- Touching the wrong monolith throws the toucher down. After three misses, the right one stands a shade darker.

**The library.** Pass, and the white evaporates: a round room carved of stone, with shelves beyond counting.
- It's laid out like the overhead shot: a white dais in the middle, four curved reading desks round it, eight pairs of tall bookcases turned toward the centre, and the walls tier upon tier of shelves with gilt railings. A stair beside the dais leads up to Electra.
- **Every book is a dead person's whole life.** You can only live it if you knew them face to face: a relative, someone you had dealings with, or a colonist from your own colony. To anyone else it's just an ordinary book, and a dull one.
  - The great names of history can only be lived by someone caught up in that history: Witch Factor holders, Return by Death holders and the divinely protected.
  - The old **Witches' books** (Typhon, Minerva, Daphne, Camilla, Sekhmet) can only be read by a Return by Death holder, the only one who ever sat at their tea party. Each comes with a glimpse of how that Witch began.
- **Coming back out tears at the soul:** a few hours of pain and fog (new "torn out of a book" condition), on top of the skills you take with you and the risk of losing yourself.
- **There are more books than anyone could count**, nearly all of them strangers', in no order at all. To find someone in particular, sit at one of the reading desks and **search the shelves**. It takes hours, tires you, and succeeds better the sharper the searcher is. Anyone dead you knew and whose book isn't out yet can be searched for.

Built on newly generated dunes maps. Older towers keep the star floor.

## v0.69: The Green Room

The Green Room is now a room of its own, reached through the curtain of vines in the north doorway of Shaula's hall. The vines draw aside as you come close; go through them ("Go through the vines") and you're inside.

- **The clearing:** a round paved clearing in the middle with four **stone slabs** round it. They're beds, and your colonists can sleep or be laid on them.
- **The floor:** old lilac-grey flagstones, cracked and lifted, with moss in every crack and great twisting roots lying across them. Rest anywhere on it (on the slabs included) and wounds close and miasma lifts, up to four people at a time, as before.
- **The great tree** (redrawn, bigger) stands at the back on its roots. Beside it is a **spring** running down a heap of pale boulders into two turquoise pools.
- **The walls** are a blue-grey colonnade of dark arches. Ferns crowd thick along them, with young trees here and there.
- **The way back** is a mossy stone stair between two pillars, up to Shaula's floor.
- **The light:** soft green light, shafts of light falling across the room, and **fireflies that rise slowly out of the ground** all over the room, drift, twinkle and fade. Now and then a big bright one.

Built on newly generated dunes maps.

## v0.68: The entrance hall, the great stair, and Shaula's floor

The lower tower, rebuilt after the anime:

- **The foot of the great stair** (a new floor): a sand floor at the bottom of the stairwell, with tall horn-shaped lamps, rubble and two sand-buried chests.
  - The great stair spirals up the wall with no rail. You can only step onto it at its foot. Its open edge is a drop you can see and shoot across but can't walk off.
  - At the top of the stair, a landing leads up to the entrance hall.
  - Stairs also lead down to Asterope, and from there to the Sand Palace. The pit's stair now comes up here.
- **Celaeno, the entrance hall:** grey flagstones, cold blue niche lights, cream pillars and the rules tablet.
  - The tower's great door (its one way in and out) is in the north wall, and has a new sprite. The dunes gate brings you in in front of it.
  - Stairs lead up to Shaula's floor and down to the great stair.
- **Alcyone, Shaula's floor:** a round hall with the open stairwell in the middle (the stair is far below), pillars round it, and arched doorways to the rooms around the outside:
  - **The Green Room** (north), behind a curtain of vines that draws aside when anyone comes close. Inside are healing moss, ferns and the great tree with its rope-twisted roots, and fireflies drift round it.
  - **The stair room** (east): up to Taygeta, down to the entrance hall.
  - **The dining room** (south-east), with the well.
  - **Shaula's quarters** (south-west), with her chests of keepsakes.
  - **A storeroom** (west).

Like the Sand Palace, these are built when the dunes map is generated. Towers you've already visited keep their old layout.

## v0.67: The Sand Palace, rebuilt

The Sand Palace is now a warren of rooms and corridors under the tower, reached down the stairs from Asterope. It's dark down there: a few old torches burn, and sand-buried chests lie in some of the rooms.

- **The fork:** explore far enough and a long corridor runs east, then splits in two.
- **The right path** runs down another long corridor to a plain iron wall. Touch it and it fades away. Beyond is another long corridor and the seven doors, one after another.
  - The doors still open to Witch Factors (and Return by Death, and the Domain), one more needed for each door, and each gives its reward.
  - Behind the seventh is the palace's hoard: gold, dragon jewels, time and magic crystals, dragon's blood and two grimoires.
- **The left path** ends in a dead end with a crack of light in the wall.
  - Go near the crack and the sand gives way. Everyone close by falls into **the pit**.
  - The pit is a great round hollow with steep sand sides and a gallery of pillars far above. Bones and dead Courtesan Bears lie scattered over its floor, and torches burn round it. It is also where a **Hungry Horse King** lives.
  - **Climbing the sand is very hard.** There are a few places to try (about a 10% chance for most people). Failing tires you out and can bruise.
  - A stair on the north side of the pit leads up into the tower.
  - **Shaula:** if her "master" (a Return by Death holder) is stuck down there for a couple of hours, she drops in and hauls everyone up to her floor. She won't if she's already out with your colony or if the tower's setting for her is off.
- **Dev mode:** "Sand Palace: send pawn to..." jumps to the fork, the iron wall, the hoard or the pit.

The new palace is built when the dunes map is generated. Towers you've already visited keep their old round palace hall.

## v0.66: Watchtower fixes

- **One Puck.** The green crystal pendant is now unique:
  - Tower chests no longer hand them out by the stack. There's a small chance of finding the pendant, and only while no other exists anywhere.
  - Traders and loot no longer generate it.
  - If a save already has more than one, the extras turn out to be green glass and become plain magic crystals. The one Puck is bound to is kept.
- **Chests:** sand-buried chests are now only in Celaeno, the sand hall. The other floors have plain old chests.
- **Dubs Bad Hygiene:** with that mod on, the tower well is a clean water source that never runs dry, for washing and drinking. Drinking from it on purpose still clears miasma. The bridge is a separate small DLL that only loads with Dubs Bad Hygiene.
- **Upside-down fixtures fixed:** the monolith, gates, chests, doors, stairs and the rest now stand the right way up. This also fixes ones already built in existing saves.
- **No sandstorm indoors:** the storm's dust and "sand in the eyes" stay outside the tower, including on the open summit.
- **Tower walls connect:** each wall piece now joins its neighbours, turns corners, and shows a face only on open sides.
- **The way up after Taygeta:** the stairs to Electra now appear at the far end of the Taygeta library when the exam is passed, instead of hidden down on Shaula's floor. Electra's stairs lead back down to Taygeta. Existing saves are moved over.
- **Flower field:** the ring of soil and flowers is now wide enough (about 22 to 40 cells out) that the tower stands inside it instead of cutting through it. The flower bears sleep further out to match. This applies to newly generated dunes.

## v0.65: Each element has its own look

**Fixes:** the Magic Stone Cannon and the Kusarigama no longer log a "forcedMiss" config error at startup.

**Each element has its own casting circle**, used when a spell is cast and while one is charging:
- **Fire:** a sun-wheel with flame tongues licking off it.
- **Water:** a six-spoked frost star over deep blue.
- **Wind:** three spiral arms whirling round an open centre.
- **Earth:** two squares of stone locked at forty-five degrees. Earth's circle doesn't spin.
- **Yin:** a disc of dark with a violet rim, a crescent, and runes turning backwards.
- **Yang:** a gold halo with pulsing rays.

**Every base spell now has its own look:**
- **Fire:**
  - Goa: a small sun-wheel.
  - El Goa: flames and embers at the target.
  - Ul Goa: a fire pillar with heat waves.
  - Al Goa: a ring of fire racing outward, a central pillar, five smaller pillars, and a column of embers.
- **Water:**
  - Ice spells: the Huma line raises a crown of ice crystals and spreads frost, ending with Al Huma's freezing fog.
  - Healing: Water Healing is a spiral of water with falling droplets. El Shiha is a double spiral with ripples.
  - Gate Rupture: pulls inward.
  - Anesthesia: a cold mist.
  - Spell impacts now splash in their element too.
- **Wind:**
  - Fura: a spiral.
  - El Fura: a gust.
  - Ul Fura: a whirl of crescent blades.
  - Al Fura: a full tornado with blades spinning round it.
- **Earth:**
  - Dona: one stone spike.
  - El Dona: a ring of four.
  - Ul Dona: cracks with a ring of spikes.
  - Al Dona: three rings of spikes bursting outward one after another.
  - Fertile Earth: green and gold motes. Barren Earth: cracks and falling dust.
- **Yin:**
  - Shamak: dark fog, gaining more grasping tendrils at each tier.
  - Vita: crushing gravity rings. Murak: rings that lighten and float up.
  - El Minya: a crown of violet shards.
  - Blind Spot: a shimmering hollow ring.
- **Yang:**
  - Jiwald: bursts of rays.
  - Healing: Yang Healing and Yang Blessing put a halo over the target. Ul Yang Healing calls down a shaft of light.
  - Al Yang: a great pillar of light and rays.
  - Mana Transfer: a stream of light from caster to target.

Authority, Divine Protection and other moves keep their own effects. Those will get their turn in later updates.

## v0.64: Puck, the Beast of the End, and two outfits

**Puck, remade.** He's still bound to his crystal: carry it with a Gate and he's your contracted spirit, awake from nine to five.
- **New look:** your sprite of him floats at the contractor's shoulder and turns the way they do.
- **His arts** (only while he's awake):
  - **Icicles:** five, thrown from the shoulder.
  - **Shamak:** over an area of enemies.
  - **Soothe:** halves someone's pain for six hours. He's no healer.
  - **Lift a curse** that hasn't activated yet.
  - **Draw mana:** a touch drinks up to 0.6 from someone's Gate and passes it to you.
  - **Cat form:** he fights on his own at a real cat's size for two hours, with claws and thrown icicles.
  - **Star Beastification:** the Beast of the End fights for you for an hour. It takes all your mana (you need nearly full mana to start) and leaves him exhausted for three days. Long cooldown.
- He still doubles mana regeneration, cuts spell costs, throws ice at whoever hurts you, sulks near deep water, and plants Ice Flowers.

**The Beast of the End** is a real creature now:
- Twenty metres of cat, very hard to bring down.
- Everything around it freezes.
- If Puck's contractor dies, it appears where they fell and rampages:
  - It goes after everyone in reach. You can make it spare the contractor's people in the settings.
  - It leaves after 8 hours (adjustable).
- There's a dev tool to loose one anywhere.

**New apparel:**
- **The Witch of Greed's dress** (Echidna's): middle layer, +15% global learning, +10% social impact.
- **The Archbishop of Greed's suit** (Regulus's white coat): shell layer, +20% social impact and a slightly shorter temper (+3% mental break threshold). A bearer of Greed wearing it is "dressed for Greed" (+4 mood).

## v0.63: resprites and Subaru's tracksuit

- **New Witch Cult robe and hood** for every body type and facing, and a new **Witch Cult dagger**.
- **Subaru's tracksuit jacket**, a new piece of clothing made from cloth at a tailoring bench:
  - Middle layer, torso.
  - Light, warm, +0.1 move speed.
  - A Return by Death holder wearing it gets "a piece of home" (+4 mood).
- **The Pleiades Watchtower:**
  - A new sprite, drawn far bigger (about 44 by 77 cells) on a wider 23 by 23 base.
  - Its upper half is lost in a bank of sandy haze.
  - The great arches come down to the sand either side, and you can't walk through their feet.
  - The world-map icons use the new art too.
  - If you have a tower map open from an older version, leave it and let it close before updating, so it's rebuilt at the new size.

## v0.62: fixes, the satchel, Earth Brand Arts

**Fixes**
- **The watchtower can be entered now.**
  - It used to build its inside as a separate pocket map. That crashed inside RimWorld's own map generator (with MapPreview and EncounterFramework both patching it), and left a broken half-made map behind.
  - The inside is now part of the dunes map instead: a fogged, walled-off region to the east.
  - The gate and the exit teleport you, and bring along the drafted colonists and animals next to you.
  - Saves from v0.61 that already have a tower map open: leave it and let it close before updating, or delete that map with dev mode.
- **Shaula's balcony shots** are a direct hit now, not a projectile, which fixes the `Projectile_HellNeedle` error.
  - She only shoots what she can see: walls and rock hide you completely, and cover can make her miss.
  - She fires about every 20 seconds (adjustable) and not at all during sandstorms.
- **Dunes miasma** builds much more slowly (adjustable, 0 turns it off).
- **Watchtower art:**
  - The tower now draws over the flowers, nothing grows behind it, and the two sand lumps are gone.
  - The world-map icon no longer lies on its side, and the thin line at the top edge is gone.
- **Hungry Horse Kings** faced the wrong way walking east and west. Fixed.
- **Al's Domain:**
  - **Loops:** dying inside it now resets the body to how it was when the Domain went up, and that includes lost limbs.
  - **Counting:** one death is one loop. Before, a single killing blow could count several times, which looked like loops firing mid-fight.
  - **Forced kills:** a tool that keeps trying to kill the pawn (like Character Editor's kill) now gets its way instead of looping forever and freezing the game.
  - **Dev menu:** the Domain is now in the Grant Witch Factor menu.
- **Return by Death:**
  - The holder dying away from home (an enemy base, a caravan) now always starts the return. There's a second, independent trigger, and the camera skips a map that has already closed.
  - The random camera jumps came from Clairvoyance, which snapped the camera whenever anyone cast it. It no longer moves the camera.
- **"Make like..." dev options** now give and mark as learned the spells that the progression system used to block.

**The grimoire's satchel** (the first ribbon in every colonist's grimoire):
- Tick or untick abilities to carry them or set them aside (off the gizmo bar). You can also carry or set aside everything at once, or all Divine Protections at once.
- **Raise buffs on their own when a fight starts** (on by default):
  - Enemies within about 18 cells make the colonist cast their carried self-buffs that are marked with the red drop.
  - A buff isn't recast while it's still active, and the colonist never casts while you're walking them somewhere.
  - Turn it off per colonist, or per buff with its drop.
- **Cast attack spells on their own while drafted** (off by default, on for Shaula):
  - While drafted and standing still, they throw carried attack spells at the nearest enemy and heal badly hurt allies.
  - They won't burn their whole Gate or push an Authority past heavy strain.
- There's a global switch in the mod settings.
- Colonists without trees still get the book button once they have a few abilities.
- **Flow Method** is a toggle now (use it again to release it). It lasts 60 seconds, or 5 minutes for masters, both adjustable.

**Earth Brand Arts** (Aldebaran's technique), with a new Earth spell pair:
- **Earth Brand:** a stone blade, spear or maul in your hands. Sturdier than ice, it crumbles in two days, and sometimes knocks the wind out of whoever it hits.
- **Arm an Ally:** a brittle stone weapon straight into an ally's hands.
- **Stone Arm:** rebuilds a lost arm or hand out of stone, yours or an ally's.
- **Stone Mantle:** blows land a third softer for 1.5 hours, at a small cost to speed.
- **Gliding Wings.**
- Holders of the Domain who use earth magic learn it outright. Other earth mages with Crafting 8+ and a lot of practice may invent it.
- **Fertile Earth** (El): sand to soil, soil to rich soil, plants shoot up.
- **Barren Earth** (Ul): the reverse, and enemies on it go hungry and weak.

**Ice Brand: Arm an Ally** conjures a fragile ice weapon (about six blows) into an ally's hands.

**Balance**
- **Dragonhusk possession:**
  - It lasts 2 hours (was 6).
  - Afterwards there's a 10-day wait (was half a day) and two days of husk strain.
  - All three are adjustable.
- **Shaula's Hell's Snipe** is an ability now, not a weapon she holds:
  - Three red dots, one needle (30 damage, high penetration).
  - 8 seconds between shots, adjustable.
  - Cover can make her miss.

**Visuals**
- **Maximum Power Slash and Heavenly Slash** now throw crescent slashes that fly out and leave a cut in the air, instead of beams. So do Cecilus's cloud-cutting swing and the demi-human Roaring Wave (as rolling arcs of sound).
- **Rat Scatter** turns the bearer into a stream of running rats that pull back together at the destination.
- **Earth Diving** sinks into cracking ground, tunnels across as a racing mound of earth, and bursts up at the far end.

**Compatibility**
- **Combat Extended:** this mod's spells and arts used vanilla's 0-2 armour penetration, which bounces off almost everything under CE. With CE loaded, their hits are rescaled to CE's millimetres and megapascals (adjustable in settings). Weapons and natural attacks are left to CE.
- **Giddy-Up 2:** ground dragons (Diana, Gyrus) and bound flying dragons can be ridden. Divine dragons, witchbeasts, golems, demi-beasts and summons can't.
- **Vanilla Combat Reloaded:** it keeps vanilla-scale armour numbers, so nothing needed changing.

**Also:** 20 loading-screen tips; Learning Helper pages (grimoire, satchel, mana, Witch Factors, Return by Death, miasma, the watchtower, the Domain) that appear once they're relevant; a new description and thumbnail.

## The Pleiades Watchtower (v0.61)

**A mirage in the desert.** About a month into a game, the Pleiades Watchtower shimmers into view on the world map, on a desert tile within reach of your colony (extreme desert first, then desert, then arid shrubland). It stays **one week** and is then gone. It turns up again somewhere else 10 to 25 days later, until someone conquers it. The tile shows how long the mirage has left. To go, send a caravan and choose **Approach the watchtower**.

**The Augria Sand Dunes** (the map you arrive on):
- **Sand Time.** Space around the tower is folded. Within about 42 cells, your colonists are turned back without noticing. There are three ways through:
  - Wait for a **sandstorm**. One comes every few hours and lasts about an hour. It also blinds anyone caught outside.
  - Cast **E.M.M. or E.M.T.** near the fold, which shatters it for good.
  - Use **Clairvoyance**, which reads the rift and opens it to you for a day.
- **Miasma** builds the longer you stay and can drive people into a psychotic wander. The tower's well clears it.
- **The flower field** at the tower's foot is real flowers plus nine **Courtesan Bears** that look exactly like flower clumps. They wake when someone comes within about 6 cells. **Hungry Horse Kings** roam further out.
- **Shaula on the balcony.**
  - She marks a target with a red crosshair, then fires a needle of light about every 10 to 15 seconds at anyone out in the open within about 58 cells.
  - She can't see through the sandstorm, so storms are the time to cross.
  - If a **Return by Death** holder is with you, she stops shooting ("MASTER!?").
  - She doesn't fire at all if she has already joined you.

**Inside** the tower is bigger than outside: seven floors joined by stairs, in a walled-off part of the dunes map that stays hidden until you step through the gate. Right-click the gate, stairs, stars, doors, pillar and so on to use them; drafted colonists and the colony's animals standing near whoever uses the gate or stairs come along.
- **Celaeno**, the sand hall. This is the way in and out. A tablet here carries the tower's four rules.
- **Asterope**, the basement. Buried chests to dig out, and the passage to the Sand Palace.
- **Alcyone**, Shaula's floor:
  - The **Green Room**: its moss heals up to four people lying on it.
  - Shaula's cluttered quarters.
  - A **well** that clears miasma and feeds you.
  - A hidden staircase that only appears once Taygeta is passed.
- **Taygeta**, the star exam. Orion is set into a night-black floor, and the monolith gives the riddle.
  - Touch the right star to pass. A wrong one knocks you down, and after three misses the right one pulses.
  - Passing opens the **library of the Books of the Dead**: one book for each of your dead colonists, dead relatives of colonists, a few names from history, Reid, strangers, and (if a Return by Death holder lives with you) one that shouldn't be there.
  - Reading a book teaches you that person's best skills.
  - You can only read books of people you knew. Strangers' pages stay blank.
  - Living someone else's life can leave you unsure who you are for a few days. Intellectual 12 or higher makes that much less likely.
- **Electra**, Reid Astrea. Draw the sword and set your own condition: **land three hits** on him, or **stay on your feet for one minute**.
  - It's one examinee at a time.
  - His blows land as capped bruises, so he isn't trying to kill.
  - Pass to unlock the stairs to Maia and become a far better swordsman.
  - Fail and you can try again in about half a day.
- **Maia**, the summit. The Divine Dragon **Volcanica** is the examiner, held back to half strength with no breath, no shockwave and no tearing of space.
  - **Climb the pillar** (a long climb) and touch the monolith to become the tower's **administrator**.
  - The administrator gains the **Call Volcanica** ability (the dragon fights beside you for about six hours, with a long cooldown) and a reward cache.
  - The tower stops being a mirage, Sand Time and the miasma lift, and **Shaula joins** if she isn't already with you.
- **The Sand Palace**, seven doors. Each needs that many **keys**. A key is a Witch Factor held by anyone in your party on the tower map, plus one for a Return by Death holder or for Al's Domain.
  - The rewards escalate: crystals, a grimoire, dragon's blood, a Book of Wisdom, a Witch Factor box, a Dragon Jewel, and behind the seventh door a whisper from Merope, the zeroth floor.
  - Each opening stirs up miasma, and from the fourth door on it wakes another Hungry Horse King.
  - Without enough keys you're thrown back to the hall.
- **Rules.** Walk out mid-exam and the exam is failed. Shaula will be waiting outside the door with one shot.

The tower remembers which exams you've passed if you leave and come back.

**Settings:** *Pleiades Watchtower* turns the mirage on or off. *Shaula guards the tower* turns her sniping and her joining on or off. The tower's miasma follows the main miasma setting.

**Dev tools** (Re:Zero category):
- make the mirage appear now
- open a sandstorm rift
- pass Taygeta / pass Electra
- make a pawn administrator
- send a pawn to any floor

## Progression: mana levels, spell trees, Authority trees (v0.60)

Colonists no longer start with everything: they learn it, through a **grimoire** (the book button on any mage or Witch Factor bearer). This only applies to colonists. Raiders, cultists and visitors still have every spell and art, so enemies stay as dangerous as before.

**Existing saves**: any colonist who already knew a spell or art keeps it. Turning **Progression trees** off (Settings → Magic → Progression) puts everything back to how it was before.

**Mana level** (1–25): the Gate deepens.
- **How it rises**: every bit of mana a colonist spends, plus time at a **mana training spot** (Architect → Misc).
- **Each level** gives about +3% capacity, +2% regeneration, and **one point** to spend on magic.
- **Mana level 10**: the Gate can reach one rank higher than it was born to.
- **Starting points**: mages begin with points to spend (Gate aptitude + 1).

**Spell trees** (one per element in the Gate, plus compound magic, spirit arts and the general arts):
- **What a spell needs**:
  - It has to be within the Gate's reach, as before: aptitude, rank, and enough practice in its element.
  - At least one spell of the rank below learned.
  - Points: Base costs 1, El 2, Ul 3, compound spells +1.
- **Al-rank** magic still comes only from grimoires.

**The Gate's tree** (passive refinements, in four circles):
- Deep Gate I–III (capacity) and Steady Breath I–II (regeneration).
- Thrift I–II (cheaper spells).
- Quick Study (+30% practice).
- Od Ward (40% less harm from running dry).
- Widened Gate: reach one more rank.
- Gate Unbound.
- Each circle needs a higher mana level and something from the circle before.

**Authority trees** (one per Witch Factor):
- The first art comes with the Factor. The rest sit in circles of three.
- **Authority level** (1–15) rises every time the bearer uses one of its arts, and a little while training. Each level gives **one point** for that Authority.
- Each circle needs a higher Authority level and an art from the circle before.

**Training** at the mana training spot:
- Deepens the Gate, practises its elements in turn, refills a little mana, and grows Authorities slowly.
- Colonists do it as **recreation**, or as the new **Mana** work type. That work never runs out, so keep it low on the list.

**The grimoire window**:
- **Look**: a parchment page with a silk bookmark ribbon for each tree, in its element's or sin's colour.
- **Node states**: wax seals are learned, inked rings can be learned now (click), faint rings are out of reach. Hover a ring to see why.
- **Header**: mana or Authority level, an XP bar, and points left.
- The button shows how many points are waiting.

**Settings**: Progression trees on/off, and progression speed.

**Dev tools**: +5 mana levels, +3 Authority levels, max out practice, reset a pawn (refunds everything).

## Assassins, generals and knights (v0.53)

Already in the mod, so built on rather than duplicated: Elsa's Curse Doll, Balleroy's Magic Bullets spell and the optical camouflage spell, the shinobi steel thread and survival technique, the Sacrament of the Immortal King, Al's armour, Al Shario, Ol Shamak, El Dona and lightning magic, Heinkel's immortal knight, and most of Groovy's gear (v0.51).

**Al: the Domain** (trait, an Authority with no Witch Factor)
- **Expand Domain**: set the Matrix where you stand. While you stay within 25 cells of it, dying resets time for you alone.
  - You come back whole at the Matrix.
  - Enemies around you are briefly stunned.
  - You gain foreknowledge that stacks every loop: dodge, melee hit chance and aim.
- **Limits**:
  - Each loop adds Domain recoil (pain, then lost consciousness). At full recoil the Domain won't hold and the death is real.
  - Recoil eases over a few days.
  - Leaving the Domain ends it.
- **Aggressor**: trap someone in the loops. They come out barely conscious for hours and haunted for two weeks. It does nothing to anyone who has lost their sanity, and it costs a lot of recoil.
- **How to get it**: it can wake on its own in someone who is the spouse, lover or sibling of a Witch Factor bearer (Echidna's theory of inheritance), or through dev tools.

**Keen nose** (trait): smells out anyone hiding within 15 cells, like Elsa, Groovy or Todd.

**Elsa**
- **Kukri**: craftable.
- **White blade**: heavy and bone-crushing. Unique, from traders.
- **Black blade**: serrated, tears extra-wide wounds. Unique, from traders.
- **Throwing needles**: three per throw.
- **Yang-warded cloak**: swallows one harmful spell, then is destroyed.

**Balleroy: the sharpshooter's spear** (unique)
- Fires long-range yang magic bullets, out to 45 cells, very accurate.
- Grants Scope (aim and sight), Wind Shroud (speed, softer hits) and the existing optical camouflage (lasts until you move).

**Groovy**
- **Blood hatchet**:
  - Now craftable (Crafting 10, needs a miasma stone).
  - Can be thrown. Anyone who hurt its wielder up close carries their blood, so the throw locks on, can't miss, and explodes.
- **Grappling cuffs**: drag a target in, hurt their shoulder, and stun them.
- **Poison dagger**: "Numb yourself" removes all pain for about three hours. The poison sets in afterwards.
- **Urumi**: a snakewhip sword.

**Yae** (jonin shinobi)
- **Steel Thread Iaido**: cuts everyone in an 11-cell line.
- **Thread Step**: a 16-cell leap.
- Jonin take 30% less blunt and crush damage (impact redistribution).

**Moguro: crystal golem core**: wakes three bronze golems that follow and fight for you for a day, then needs five days to recharge. The golem sprite is a placeholder.

**Ferris**: the Divine Protection of Water gains three arts:
- **Perpetual Healing**: fast regeneration for a whole day.
- **Seize the Body**: paralyses someone for six seconds.
- **Shut Off Pain**.
- Seize the Body and Shut Off Pain only work on someone you've healed, since healing lets you touch their mana. Any healing spell cast by a Water holder counts.

**Heinkel**: the immortal knight is now also immune to disease and poison, and takes even less damage.

**Ricardo: Roaring Wave** (all beastfolk): a mana blast in a line that knocks enemies back. It tears your mouth unless a beastfolk sibling stands nearby to share the load, like the Pearlbaton triplets.

**Todd**: battle axe (craftable) and throwing knives. He's a werewolf, so beastification and Ambushing are already covered.

**Dev tools**: give the Domain, and spawn one of everything new.

## Demi-humans, Garfiel, and Stargazers (v0.52)

**Demi-human genes and xenotypes** (Biotech). Biotech's own genes handle looks (ears, tails, fur, horns, body size, skin). Where they exist they're added to the matching xenotype automatically. The new genes add what makes each race itself:
- **Elf**: stops ageing once grown, and has a Gate twice as deep. Nearly every elf can cast.
- **Giant**: strong, tough and slow. Lives about 150 years.
- **Dwarf**: weak, with a small Gate, but half of them are born with a Divine Protection.
- **Evil Eye Tribe**: each is born with one eye power:
  - Binding Eye: holds a target in place.
  - All-Seeing Eye: reveals anyone hidden nearby.
  - Withering Eye: leaves a target sluggish and aching.
- **Cyclops**: sharp sight and aim. Sees heat and mana, so nobody nearby stays hidden. Reads feelings, giving better social and negotiation.
- **Weaponkin**: a metal arm-blade and tail.
- **Steelfolk**: heavily armoured, barely bleeds, slow, and strange to talk to.
- **Glow people**: the glintstone in the brow grows brighter and stronger with every person they kill.
- **Beastfolk**: keener senses, a nose that finds hidden people, and tougher and stronger than humans.
- **Beast traits** (on top of Beastfolk):
  - Snake: regeneration and a venomous bite.
  - Lizard: camouflage.
  - Mole: night vision and fast digging.
  - Bat: night vision and sharp hearing.
  - Centaur: fast, carries a lot, and has a cannon-strong javelin. Drawn as a human.
- **Beastification** (half and quarter bloods). Partial beastification turns just the arms. The full forms use vanilla animal sprites, tinted and scaled:
  - Garfiel's golden tiger: huge strength and toughness, slower, and it may go berserk in a fight.
  - Frederica's leopard: fast, and never loses its reason.
  - A werewolf's great wolf. Every werewolf is also born with the Divine Protection of Ambushing.
- **Multi-Arm Tribe** (Kurgan's people). The extra arms aren't drawn.
  - Extra fists in melee and faster work.
  - Nearly no magic.
  - Many-Arm Flurry: four blows at once. With a demon cleaver, like Kurgan, they're great cuts that throw up a gale.
- **21 xenotypes**: elf, giant, dwarf, Evil Eye, cyclops, weaponkin, steelfolk, glow people, and cat, dog, pig, wolf, snake, lizard, mole, bat and centaur people. Also werewolf, tiger halfbeast, leopard halfbeast and Multi-Arm.
  - They turn up now and then in the world's factions. There's a setting for this.
  - Pick them for starting colonists, or set them in dev mode.
- Beastfolk, giants, steelfolk and the Multi-Arm Tribe feel only a quarter of a Divine Protection's bodily backlash.

**Garfiel**
- The Divine Protection of the Earth Spirit gains two earth arts:
  - **Earth Shield**: a 90-damage barrier.
  - **Earth Burst**: a cone of debris that knocks enemies back.
- **Twin shields**: a metal melee weapon that hits hard and blocks a quarter of incoming blows and shots.

**Stargazers**
- **Commandments**: only one stands at a time, shared by every Stargazer in the colony.
  - The possible commandments:
    - Slay a witchbeast.
    - Strike down enemies.
    - Take someone in.
    - Keep a colonist alive.
    - See a colonist dead. This one is rare, and dark.
    - Come through a disaster the stars send without losing anyone.
    - Seek the Heavenly Sword (melee 18, or the Sword Saint).
  - Sometimes two Stargazers get opposite commandments: one must protect someone the other must see dead.
- While a commandment stands, the Stargazer is steadier and colder.
- **Fulfilled**: a mood boost. Sometimes a Divine Protection, sometimes the stars fall silent and they're free.
- **Failed**: a bad mood hit, and often the Observers abandon them.
- **Shared knowledge**: Stargazers pick up each other's skills.
- **Succession**: when a Stargazer dies, the stars may choose another colonist, who inherits the commandment.
- **"The stars choose"**: a rare event that makes a colonist a Stargazer.
- Cecilus (Blue Lightning) counts as one but never hears them.

**Fixes**: some hediffs with components were missing the class that lets them run, so they'd have caused load errors. Affected: the dragonkin body (v0.50) and latent battle craze (v0.51). The Observers' Divine Protection gift now also grants that protection's abilities.

**Dev tools**: set a demi-human xenotype, make a Stargazer, issue a commandment now.

## Odds and ends from across the world (v0.51)

Already in the mod, so not added again: lagmite, Night Banisher, crystal lamps, magic and anti-mana crystals, Evil Sealing Stones, miasma stones, the Magic Crystal Cannon, Hexcel, Meteors, the Enchanted Swords, kunai, the curse orb, the morningstar, the Flying Winged Blade. Gluttony already covers "sleeping beauty".

**Lugunica**
- **Dragon Jewel** (belt slot):
  - It shines for someone fit to rule: Social 10+, a royal title, a Witch Factor or a Divine Protection.
  - While it shines: better social impact, negotiation and trade prices, and a red glow at the chest.
  - **Volcanica's covenant**: Volcanica won't aim its breath or arts at someone whose jewel is shining.
  - Rare from traders.
- **Dragon History Stone**:
  - Volcanica's lithograph. Every ten days its carving shifts and foretells exactly what's coming and in how many days, good or bad. Then it really happens.
  - It can't be built. Leave Volcanica untouched until it flies off and it leaves the stone and a Dragon Jewel behind (once per game).

**Vollachia**
- **Stargazer** (rare trait):
  - Now and then the stars give vague word that something good or bad is coming in a few days, and it comes.
  - Very rarely, the Observers grant a Divine Protection.
- **Battle Craze Syndrome** (disease event):
  - A dangerous first stage. Survivors keep it: much less pain, occasional berserk breaks, and it slowly kills over a few years.
  - The **battle craze remedy** (herbal medicine, drug lab or crafting spot) cures it at any stage.
- **Blood hatchet** (curse tool):
  - Its vibrating blade sometimes breaks bones and organs behind armour.
  - While the wielder is bleeding, it locks on and ignores armour completely.

**Mana goods and Costuul magicreation tools**
- **Warning stone**: warns you when anyone hostile comes within 13 cells, including invisible ones.
- **Bird mail roost**: no power needed. Costs silver per letter and has a 3-day rest between flights.
  - Send a letter to a friendly faction for a little goodwill.
  - Or ask a faction to send a trade caravan.
- **Magicreation heater and stove**: run on fire lagmite instead of wood or power. The stove cooks everything a fueled stove does.
- **Sonic magic crystal**: surgically set in the throat. It gives a Sonic Scream: a cone that bruises and stuns enemies.
- **Magic knuckles** (Groovy's): armoured gauntlets that can fire a bolt of plain mana, no Gate needed.
- **Werewolf cloak**: carries the Divine Protection of Ambushing (vanish from sight, then a double-strength first blow). It isn't drawn on the wearer.

**Weapons**
- Unique, from traders:
  - **Holy Sword Astrea**
  - **Twin Swords Trias**: fast, better dodge.
  - Kurgan's **demon cleaver**: huge, slows you down.
  - **Onibami**
- Craftable:
  - **Sai**: a parrying weapon.
  - **Gusteko crossbow**
  - Groovy's **kusarigama**: a sickle, plus a thrown explosive weight.
  - **Poison dagger**: numbing, slowly lethal poison. Tending drives it back.
  - The **Guiltywhip**: stuns. Made from guiltylowe hide, which guiltylowes now drop when butchered.
  - **Magic stone cannon**: explosive shells that knock people back.
  - **Jiranme dart**: single use. Kills within seconds unless cured at once.

**Dev tools**: spawn one of everything new, and force a History Stone prophecy.

## Dragons and dragonkin (v0.50)

Volcanica and Mezoreia sprites are from the player's sheets. The flying dragon is a recolour of the black dragon sprite until it gets its own.

**True dragons** (Volcanica, the Divine Dragon; Mezoreia, the Cloud Dragon). Each is unique, and both are dragonhusks: only instinct is left, and they only defend themselves.
- **Scales** stop physical blows and the **halo** stops magic. Each soaks up a set amount before it breaks, and both grow denser with the dragon's age.
  - Volcanica (1,200 years old) blocks 97% of each. Mezoreia blocks less.
  - The dragon itself shows how its guard is holding: the halo glow above its head thins out, gold glints come off the scales, and a red glow beats in its chest once the Heart Stone shows.
- **Heart Stone**: once both scales and halo are broken, it's exposed for 30 seconds and every hit lands for 150%. Then the scales and halo knit back.
- **What cuts through**: Reid's sword (drawn) and Reinhard cut straight through both. A Divine dragonkin past the third shackle goes through the scales.
- **Breath and arts**: after charging, telegraphed by a glow at the mouth and a faint line on the ground for the breath.
  - Volcanica: mana-lance breath, freezing mist, a fire-and-water shockwave, wing blades, tearing space open, and purifying mana that heals it and its allies.
  - Mezoreia: a white breath, a gale that throws people back, and a storm whose lightning picks out its enemies.
- **Mezoreia hovers**: it's drawn floating, with a shadow underneath.
- **Dragon's blood**: a slain dragon leaves two vials, which heal every wound, cure any ailment and regrow lost parts. Butchering it gives **raw dragon's blood**:
  - 3 in 4 of those who drink it get a lethal overload. Tending slows it.
  - 1 in 4 become an **immortal knight**, like Heinkel: about half damage taken, half pain, bleeding all but stopped, and fast healing.
- **Arrivals**:
  - *Dragon descends* (after day 20): a husk lands and leaves after 2–4 days if left alone.
  - *Raging dragonhusk* (after day 80, big threat): it arrives attacking everything.

**Flying dragons** (lesser dragons):
- Big, fast, tough and nearly impossible to tame by hand. Tamed, they make superb mounts and pack animals.
- Rare in the wild, and they come as manhunter flocks (a big threat).

**Dragonkin** (gene and xenotype, Biotech):
- Ageless once grown, with claws, sharper sight and hearing, much stronger and tougher.
- Each gets a dragon lineage (chosen at random if none is given).
- **Possess dragonhusk** (both lineages):
  - You become the dragon for about six hours: its sprite, its scales and halo, its breath and arts, and flight.
  - If the husk is on the map you take it up; otherwise it comes down from above the clouds.
  - A husk driven by something else can only be taken back while its Heart Stone is exposed.
  - Being downed throws you out.
- **Divine lineage** (Clind's, from Volcanica):
  - Lightning Step: a dash that strikes enemies along the way.
  - Thunder Kick: knocks even a dragon down.
  - Lightning Mantle: a damage-absorbing barrier.
  - Soul Perception: shows a target's Witch Factors and divine protections, and strips any concealment.
  - Shackles: loosen them in stages. The second makes you stronger and tougher and boosts the lightning arts. The third pierces dragon scales but burns food and closes again after about a minute.
- **Cloud lineage** (Madelyn's, from Mezoreia):
  - Wind Strike: a claw-wind that sends people flying.
  - Body Heat: immune to cold, a quarter damage from ice and frost, and snow boils away around you.
  - A nose that finds hidden people nearby.
  - Dragon Command: instantly calms and wins over an earth or flying dragon.
  - Call the Flock: 3–4 flying dragons fight for you for a day, with attack, follow and release buttons.
- **Flying Winged Blade**:
  - A heavy thrown boomerang-blade that flies back to the thrower. Anyone who isn't dragonkin fumbles 70% of throws.
  - Smithy-craftable. Some Cloud dragonkin arrive carrying one.
- **Where to get one**:
  - Pick the dragonkin xenotype for a starting colonist.
  - Wait for the rare *Dragonkin joins* event.
  - Use the dev tools.
- **A dragonkin's death kills their dragon's spirit too**: the husk is pure instinct after that.

**Settings and dev tools**:
- Setting: "Dragons" (under beasts) turns all of this off.
- Dev tools: bring a dragon down, spawn a flying dragon flock, break scales and halo, make a Divine or Cloud dragonkin, and spawn dragon's blood and the blade.

## Elgina, double-headed serpents, rock pigs, and Gyrus earth dragons (v0.49)

Sprites are from the player's sheets.

**Elgina** (witchbeast, jungle and tropical swamp): a 10 m green snake from Vollachia's Buddheim Jungle.
- **Venom**: its bite injects *elgina venom*. Untended, it worsens fast and kills; tending it reverses it. More bites stack.
- **Tail**: a heavy, armour-piercing blow.
- **Pit organ**: it senses heat, so invisible or hidden pawns within about 13 cells are revealed.

**Double-headed serpent** (Abonsconda; witchbeast, temperate and tropical forests and swamps): an arm-thick, dark, red-eyed snake.
- Its two heads each bite with venom on fast cooldowns.
- It's small but nimble, and turns manhunter when hurt.
- Found alone or in groups of up to three.

**Rock pig** (Wagpig; witchbeast, temperate forest, arid shrubland and boreal forest):
- Its black skin is as hard as rock, with very high sharp armour and good blunt armour.
- A huge biting maw and crushing front legs.
- **Soft belly**: about 1 in 4 hits find the pale belly and ignore its armour ("soft belly" pops up).

**Earth dragon, Gyrus species** (Joseph's): a tan, green-eyed desert breed.
- A heat-tolerant pack animal (comfortable up to 65 °C), wild in deserts, extreme deserts and arid shrubland, and sold by traders.
- Easier to tame than a Diana, but tenacious and easily agitated, so it's more likely to turn on whoever hurts it.

## Hungry Horse Kings, the Centipede Coffin, and Diana earth dragons (v0.48)

Sprites are from the player's sheets.

**Hungry Horse King** (witchbeast, very rare in extreme deserts and deserts): a blind, 6–7 m centaur-shaped horror.
- Horn, split maw and hooves in melee.
- Its burning back hurls fireballs (El Goa bolts) at enemies within 22 cells.
- **Regeneration**: it regenerates wounds and regrows lost parts, except burns. Cauterised wounds don't come back, even from its own fire.
- **Hardening**: every hit it takes hardens it further (up to −35% damage taken and +30% melee). This fades after the fight.

**Centipede Coffin** (Witch Factor of Gluttony: Devourer, Daphne's):
- A toggle to ride inside it: she's drawn as the coffin, nearly twice as fast, barely gets hungry, and takes 45% less damage.
- Pride can't judge her inside it.
- Her hands are bound, so manipulation is capped.

**Earth dragon, Diana species** (Patrasche's):
- **Tameable pack animal**: fast, pride makes taming hard, and Advanced trainability.
- **Riding**: a good caravan riding speed.
- **Where**: wild in temperate forest, arid shrubland, desert, boreal forest and tundra, and from traders.
- The other earth dragon species, and the true dragons, come with the dragon update.

## New sprites, and Courtesan Bears (v0.47)

All the new art is from sprite sheets supplied by the player, cut into RimWorld's south, north and east views.

**New sprites:**
- **Crimson Scorpion**: the old sprite is replaced. The tiny scorpion uses the same art, scaled down.
- **Demi-beasts**: four kinds now, each with its own stats. Capella makes one at random from a corpse.
  - **Crawling**: fast, bites.
  - **Bloated**: a huge maw, slow and tough.
  - **Bladed**: a hooked back blade, a spike-lined spine and a spear tail.
  - **Armoured**: twin blades, a maw and a spear tail; the toughest.
- **Capella's black dragon form** now draws an actual black dragon (big) instead of a hulking person.

**Courtesan Bears** (new witchbeast): bear-shaped, covered in parasitic flowers, with long arms, hooked claws and a mummy-like face.
- **Where**: wild in deserts, arid shrubland and extreme deserts. They can also arrive in manhunter packs.
- **Hooked claws**: may seed a **parasitic blossom** in the wound, which makes the victim hungrier and more tired for a few days. Tending helps.
- **On death**: their flowers take root around the body (rose plants).

## Pandora's Vainglory and Capella's Lust, reworked (v0.46)

**Vainglory (Pandora)**: she narrates, and it comes to pass. Each rewrite shows her line of narration floating over her.

New rewrites:
- **Never Came**: an enemy was never here. They vanish to their home, and every wound they dealt here never happened (for everyone they hit, anything suffered since their first blow). This is the Regulus scene.
- **Mistaken** (1 hour): half the attacks aimed at her land on one of the attacker's own nearby, or on nothing.
- **Deceived**: a target sees their own side as her and goes berserk.
- **Narration**: the fire never started (within 25 cells), the sky was always clear, or her walls were never broken (repaired within 15 cells).
- **Witchbeasts**: a Wolgarm pack arrives and heads where she points. Witchbeasts often can't bring themselves to bite her, as with Gluttony.

**Self-resurrection** is closer to canon: it works while Strain is under 75% (was 50%), it can happen twice a day (was once every 5 days), it costs less Strain, and she comes back without a scratch.

**VFX**: every rewrite, the old ones included, plays a page-turn sweep of light, rising lines of narration and settling ivory rings. Mistaken shows doubled ghost outlines.

**Lust: Transmutation (Capella)**

New:
- **Battle form** (1 hour): stronger, tougher and faster, with regeneration.
- **Make a demi-beast**: a corpse becomes a crimson beast with blades growing from its back. It follows and fights for her, and dies with her (new sprite).
- **Lump of flesh**: someone helpless becomes a living lump with no senses. Restore Form undoes it.
- **Their beloved's face**: she wears the face of whoever the target loves most. The target is shaken (worse aim and melee) and may go berserk.
- **Flesh pocket**: carry one item stack inside her body. It drops out if she dies.
- **Call a beloved child**: a loyal cultist who calls her Mother arrives (once a week).

**She grows back**: killed with Strain under 80%, she re-forms whole after a few seconds (every 3 days), as Capella grew back from her head.

**VFX**:
- Every transmutation, old and new (beast limbs, dragon form, regenerate, transfigure, mimic, rats, dragon's blood, and all the new ones), heaves with crimson bulges of flesh.
- Battle form throbs.
- People cursed with dragon's blood show pulsing black veins.

## Minerva's Wrath and Carmilla's Lust, reworked (v0.45)

**Echidna merged**: the separate Memories of the World factor is gone. Everything it had (the Witch's Gate and spells, Memories of the World, Teleport, Castle of Dreams, miasma, Ryuzu copies, meteors, artificial spirits, the charm, transcription into a Ryuzu) is now part of the **Book of Wisdom** Greed variant, alongside Consult the Book, Read a Person and Copied Pages. Its "knowledge" reading was dropped because Consult the Book already does research. Existing bearers pick up the new abilities automatically.

**Wrath: Mending Fist (Minerva)**
- **Can't hurt a fly** (setting, on by default): every blow the bearer lands (fist, knife, arrow or bullet) heals the target instead, adding a little world debt.
- **Wounds only**: the Mending Fist now heals injuries, scars and lost limbs, plus the Death God's wounds and Typhon's judgment (rot, strangling). It no longer touches disease, curses, age, the mind or Lust transformations.
- **Fast and strong**: +0.8 move speed and carrying capacity.
- **New: Barrage of mercy**: dash between up to 6 wounded allies, punching (and mending) each.
- **New: Mending throw**: a stone thrown up to 30 cells that heals whoever it hits.
- **New: Run**: ×2.4 speed for about 10 seconds, with a dust trail.
- **New: Dig a pitfall**: the only way she can kill. A hidden pit (up to 5); the first enemy to step on it takes 30 damage and is stunned. It isn't an attack by her, so it hurts.
- **VFX**:
  - Mending blows land with a flash, a double shockwave and cracks of gold light, and mana streaks in from far away (pulled out of the world).
  - The quake cracks the ground in every direction and shakes the screen.

**Lust: Faceless Bride (Carmilla)**
- **New: Bride's gaze**: one target starts already deep in captivation, so their heart stops fast unless they look away.
- **New: Faceless veil** (8 hours): half of all humanlike attacks on her falter ("couldn't strike"), and her allure triggers far more often.
- **New: Choose a guard**: up to 4 guards with tough hearts, immune to captivation and fiercer.
- **New: Last heartbeat**: everyone she's captivated who is already forgetting to breathe dies on the spot; the rest sink deeper.
- **Captivation rules**:
  - Iron-willed pawns only go halfway.
  - Captivating anyone soul-linked by Sirius's Wrath captivates everyone in the link (the worst match there is).
- **VFX**:
  - A rose veil of light rolls out from her.
  - Each captivated person has a thin rose line locked on her and a heartbeat ring that slows as they sink; it flatlines when the heart stops.
  - Empathic Understanding draws threads of light between everyone it touches.
  - The veil shimmers around her, and guards glow with a steady warm beat.

## Echidna, the Witch of Greed (v0.44)

A new Greed Witch Factor: **Memories of the World**, the Witch's own Authority. The existing Book of Wisdom variant is now described as the imperfect copy she gave Beatrice. It can be granted with the usual "Grant Witch Factor..." dev tool, and only one person can hold it.

**Passive:**
- The Witch's Gate: all six elements at aptitude 4, and every grimoire spell there is (the lost and forbidden ones too, Ol Shamak and Al Shario included).
- Learns and researches much faster, and has strong foresight (sidesteps some shots).
- Physically hopeless: weak melee, slow.

**Abilities:**
- **Memories of the World** (strain):
  - **The past**: instantly know a skill (+6000 XP), with a small "how dull" mood penalty.
  - **The present**: clears the map's fog and reveals every hidden enemy and hidden magic circle.
  - **The future**: for a day, +25 dodge and 45% of shots sidestepped.
  - **Knowledge**: a large chunk of the current research project.
- **Read a person**: the Book of Wisdom's existing ability.
- **Teleport**: anywhere visible within 45 cells.
- **Castle of Dreams**: tea in her dream. Either seal away every painful memory the target has, or rummage through their memories and learn from their best skill.
- **Let out miasma** (toggle): everyone within 10 cells not on her side retches, then loses their mind, then dies. Sage candidates are immune.
- **Make a Ryuzu copy**: an obedient copy girl, made from an artificial Od.
- **Forge a meteor**: a conversation mirror, a Star Staff, or a random experiment.
- **Create an artificial spirit**: give anyone with a Gate (herself included) a full spirit contract of any element, as she made Puck and Beatrice.
- **Make a charm**: Petra's handkerchief. For 3 days the holder's melee cuts through Authorities and Satella's shadows.

**On death**: if she dies while a Ryuzu copy lives, her soul is written over the copy (Omega): name, mind, skills and magic carry over. This uses the Soul Transcription setting; the transcription code is now shared with Roswaal's.

Dev tools: *Echidna...*

Not adapted: the floating island, her clumsiness, and the "half-open door" inheritance theory.

## Fixes, and more Shaula (v0.43)

**Load errors fixed:**
- Duplicate `RZ_Buried` hediff (the dragged-under one is now `RZ_DraggedUnder`).
- Four Colors had four comps of the same class; it now throws all four bolts from one comp.
- The horn wand, the eater wand and Sphinx's staff had a recipe but no cost (they're uncraftable now, as intended).
- The black gloves and those three weapons were set as smeltable but gave nothing (no longer smeltable).
- The ration ball's prisoner-feeding warning.

**Shaula:**
- **Hell's Snipe** is now one strong shot: 44 damage, high armour penetration, with a streak of light along its path. It no longer appears in her hand.
- **Three red dots** sit on whatever you aim Hell's Snipe, the head shot or Infinite Hell's Snipe at. They also settle on her target while she aims, alongside the crosshair flash.
- **Needles** are much smaller, and the one left standing at the impact point is slimmer.
- **Wounds** are "needle wounds" (burned off and burned out, needle scars), not gunshots. Her needles count as yang-ish magic.
- **New: Hell's Snipe head shot**: a long, careful aim (60 cells) and 55 damage to the head.
- **Crimson Scorpion**:
  - It's always female now.
  - Its pincers sometimes snip whoever's beside it.
  - Its legs grip the ground, so nothing staggers it.
  - (Regrowth, the exploding parts, Attack Hue and the tiny scorpion were already in.)

**Lion's Heart** no longer ends on its own: you end it with a button on the hediff. The safe time is the same as before (about 5 s, plus 20 s per host's heart).
- Past the safe time, strain builds every second.
- The heart restarts worse the longer it was held. Held far too long, it fails and kills.
- Without a host, it always restarts badly.
- Enemy Regulus lets go about 10 s after the safe time ends.

**Gluttony:**
- Spica is Rui, so **Astral Eclipse** and **Earth throw** moved from the Devourer to Rui (Satiation); older saves are corrected automatically.
- Rui's splits have their own health entry.
- **Erasing blast** now hits the first pawn not on her side along the line (or whoever you targeted), not just hostiles.

**Other:**
- Enemy pawns' spells and Authorities can no longer be clicked, even in god mode.

## Gluttony, told apart (v0.42)

**Every Eclipse now borrows techniques, not just skills** (Lunar from several eaten people, Solar from the one being worn):
- **Technique traits**: shinobi rank, shinobi master, Ice Brand Arts, curse arts, Soul Marriage, infantilization, blue lightning, heavenly sword, explosion formulas, dream arts, otherworldly magic. Abilities come and go with the Eclipse.
- **Gate know-how**: the victim's elements and practice, if the eater has a Gate. Lore-accurate: their mana pool doesn't grow.
- **Never** Divine Protections (this also fixes an old bug where the borrowed trait could be a DP), spirit arts, or Authorities.
- **Power**:
  - Lunar Eclipse gives a portion: borrowed spells and techniques work at 60%, or 80% for Lye (Gourmet).
  - Solar Eclipse gives everything, at full power.

**Named techniques** absorbed from the right kind of victim:

| Technique | Comes from | Effect |
| --- | --- | --- |
| Palm of the Fist King | melee 16+ | armour-drilling punch |
| Serpent of the Twin Swords | melee 12+ with a light blade, or nimble | 5-slash flurry |
| Snow Vallum | tough | no stagger, more melee, less damage taken |
| Compactor | construction 14+ or mining 15+ | earth crushes an area |
| Saintess of a Thousand Visages | shooting 15+ | 360° sight, reveals the hidden, no sneak attacks |
| Blighted Love Balladeer | social or artistic 14+ | song that freezes a target in place |
| Twilight Mage | water mage | twin water serpents plus Dead Spot dispel |
| Magic Manus Magister | 3+ elements | fire, ice and earth spears at once |
| Blood-Weeping Oni | bloodlust, or oni | stops own bleeding, blood binds nearby foes |
| Lord of Phantasmal Rainbows | strong artistic mage | six-element butterflies; a witchbeast corpse as catalyst doubles them and refunds mana |

These join the existing Carnivorous Beast, Precision, Gospel, Ultimate Palm and Leaper (Warp, renamed).

**Each sibling's own:**
- **Lye (Gourmet)**: Leaper as his own ability; stronger Lunar Eclipse.
- **Roy (Bizarre Eating)**: **Eclipsing Binary**: blended memories of agony thrown at an area. Everyone relives their own worst pain, and it gets worse the more people Gluttony has eaten.
- **Rui (Satiation)**:
  - **Split**: a copy of herself for about an hour.
  - **Attach a split**: another Gluttony bearer is taken over and joins her side for about 4 hours. Anyone else carries her for 3 days: their memories trapped, and now and then they go berserk.
  - **Erasing blast**: only while in Solar Eclipse.
- **Spica (Devourer)**:
  - **Astral Eclipse**: an undead stops coming back for good; a clone or split comes apart.
  - **Earth throw**: peel the ground up and throw it.

**Big souls**: eating a Sword Saint, Reid, Cecilus or Halibel has a 50% chance to overwrite the eater.

**Witch Cult dagger**: a new weapon, craftable at a smithy. Witch cultists now carry it.

Dev tools: *Gluttony's techniques...*

Not adapted: life creation (they never bothered), the Black Serpent, and the oath-bound curse mark (Roy's from Arc 9; the Oath curse art already covers it).

## The undead, and Sphinx (v0.41)

These are separate from Anomaly's shamblers and don't need any DLC. Undead need nothing except mana (no food, sleep, joy or mood), feel no pain, and can't bleed out.

**The Sacrament of the Immortal King** (trait, very rare aptitude, two levels):
- **Incomplete:**
  - **Raise corpse soldier** from any corpse. It joins the caster's side, soulless. It's weaker than in life and only does simple labour and fighting. It withers over about two weeks and falls to ash when destroyed. If its maker dies, it's just a corpse again.
  - **Name the core**: one soldier fights almost as it did in life. While the core stands, each soldier that falls makes the rest stronger.
- **Perfected** (adds the following):
  - Corpse soldiers come back in their prime.
  - **Call the soul (corebug)**: an exact copy of the dead in a vessel of earth, beside their corpse. It keeps their skills, traits, Gate and gear (copies), has pale skin, and its golden eyes glow.
    - A corebug sits in one body part. Hits there crumble the zombie; hits anywhere else do about a third of the damage, and it regenerates (missing limbs too).
    - Fire does double damage and yin magic triple; wind and ice do little.
    - While its maker lives, a crumbled zombie re-forms after about 25 seconds, costing the maker some mana.
    - It's ended for good by the Yang Sword, by Gluttony eating it, or by the Fiend Sword, which cuts it back to life so it burns out within a day.
  - **Spread the soul**: up to three copies of one zombie.
  - **Seed parasites**: see below.
- An enemy necromancer raises corpses near them on their own.

**Parasites:**
- A disease-like infection you can tend and fight off.
- If it finishes growing in a grown man or an animal, they take over the body: hostile, bloodless, tentacled, slowly rotting. In women and children they go dormant.
- **Contaminated water** incident: 1 to 3 colonists are infected.

**Sphinx** ("Echidna's replica" trait plus the perfected Sacrament). She already had her spells (the Goa line, Ul Huma, the Jiwald line, Al Shario, flying, the Od Lagna blind spot). New:
- **Magic circles** (up to 6), hidden unless your pawns can sense mana:
  - Blast: goes off when activated.
  - Ring of power: buffs her side while standing in it.
  - Snare: goes off when stepped on or broken.
- **Spatial distortion**: if she's killed while it's on, a white explosion goes off.
- **Wind grip**: catches 1 in 4 melee blows and shatters the weapon.
- **Her staff**: glows, and spells cost 15% less while holding it.

**Incidents:**
- **Corpse soldiers**: a necromancer leads soldiers who are already dead.
- **The Great Disaster** (rare, day 60+):
  - Two undead copies of Sphinx lead an army of corebug zombies that re-form while any Sphinx stands.
  - Anyone killed by a zombie may rise on her side, except someone who died content.

Settings cover each part. Dev tools: *The undead and Sphinx...*

Not adapted: Muspel, the pocket dimension, projecting images through water or her staff, parasite queens, and zombies melding together.

## Odd arts, Shaula's shot, and sound effects (v0.40)

**Shaula's Hell's Snipe** now looks and sounds like the anime:
- As she takes aim, a white crosshair flash appears where she stands (bright core, closing ring, long slanted spike, dashed line), with the shoot sound.
- When the needle leaves, the beam sound plays.
- Where it hits, the needle is left standing in the ground at a slant, glowing, then fades away in motes.
- The trail is now white-blue instead of red.
- Infinite Hell's Snipe and her scorpion form's volleys get the flash and the sound too.

**Sound effects** (setting, on by default): Shaula's shot and beam, Lion's Heart activating, and Gluttony eating someone. You hear them in the map, from where they happen.

**Explosion technique** (trait, Faust's):
- Hang up to 8 invisible explosion formulas in the air. Each goes off (26 damage, radius 2.4) when an enemy steps next to it or a flame touches it, and sets off any other formulas within 6 cells.
- **Detonate formulas** sets off all of yours. You can see your own, faintly.
- Anyone who can sense a disturbance in the air's mana takes only a third of the blast: Gate aptitude 3+, oni, Halibel, Cecilus, or Crusch's Dragon Eye.

**Mana poisoner** (trait, Sergei's; occasionally rolled on anyone): within 15 cells, spells cost 50% more and hit 40% softer, whoever casts them. Oni near him choke: worse consciousness, movement and melee.

**Dream arts** (trait, Lilac's). How likely an art is to take hold depends on the target's psychic sensitivity.
- **Hypnosis**: the target sleeps for about 3 hours.
- **Dream of a town**: everyone not on your side in a wide area sleeps for about 6 hours.
- **Implant a thought**: the target joins your side for about 4 hours, then goes back to their own.
- **Scour memories**: you learn from their best skill. A prisoner's resistance drops by 40% (and will by 20%).

**Otherworldly magic** (trait, Shion's): **Musa** and **El Musa**, grey spheres that break barriers and ice fields: Huma veils, magic barriers and domes, yin barriers, EMM. El Musa bursts over a 2.9-cell radius.

Dev tools: *Faust, Sergei, Lilac and Shion...*

## Halibel and Cecilus (v0.39)

**Shinobi master** (trait, Halibel's). A jonin with melee 19+ and 100 kills can very rarely earn it. It gives strong melee, speed and dodge, plus:
- **Cloning** (once a day): become four. Each clone copies your looks, skills, traits, armour and weapon, and acts on its own (your colonists can draft them). Clones last about an hour. When beaten, killed or out of time, they vanish along with everything they carry: no corpse, no copied items left behind.
- **Strike the dead spot**: the same effect as Crusch's Dead Spot. A spell being cast falls apart; barriers, ice fields and fire break; a foe's veil, camouflage or Flow Method is undone.
- Passives:
  - 1 in 5 blows is caught on a finger and runs off into the ground.
  - A big hit (15+) may be taken by a log instead, at most once an hour; he reappears a few cells away.
  - His nose finds hidden enemies within 10 cells.
  - Extra melee and speed at night (8pm to 5am).
  - His killing curse (from the curse arts) now also rides his thrown blades.

**Every jonin** now also gets:
- **Afterimage walk**: for about 25 seconds, half the blows and shots aimed at you hit an afterimage.
- **Drag into the earth**: the target is buried to the neck and helpless for about 25 seconds. Big or strong targets go in only to the waist and can still fight.

**Blue lightning** (trait, Cecilus's): the fastest person alive (×1.6 move speed, much faster melee).
- Born with the Flow Method: no cost, twice as long.
- Knows the **maximum power slash** (from v0.38).
- **Cloud Cutting**: a 24-cell soundless cut that splits any enemy arrows, bullets, spells or fire in its path. It cuts anyone on the line, and nearby foes with melee under 12 may freeze for 2 seconds.
- **Kick off the sky**: a thunderclap jump of up to 45 cells. It knocks back whoever is beside you and badly bruises a leg.
- **Concentration** builds the longer he fights: focused, then serious, then "the instant stops", with big dodge and attack-speed bonuses.
- **Intuition**: 35% of shots miss him, up to 75% at full concentration. Hidden foes within 14 cells are revealed.
- In a fight, his mana burns off ice, freezing and hypothermia.
- The Fiend Sword and the Dream Sword never take their price from him.

**Change to the maximum power slash:** Enchanted Swords and masterwork or legendary blades now survive it.

Dev tools: *Halibel and Cecilus...*

Not adapted: the kiseru, poison smelling, the undrawn katana, and Cecilus running on magma.

## Reinhard and Reid (v0.38)

**The Sword Saint** (the existing Divine Protection) now comes with:
- **Request a Divine Protection** (once every 5 days): choose any protection you don't have. About 1 time in 7 the request comes back garbled: you get a minor protection instead, or nothing. A unique protection someone else already holds can't be asked for.
- **Discard a Divine Protection**: drop any one except the Sword Saint itself.
- **Maximum power slash** (needs a melee weapon, 2 days): a 3-second wind-up, then the mana is pulled out of the air (casters within 12 cells are left at 30%), and a 50-degree wedge 15 cells long takes 90 damage (buildings 180). The weapon shatters. With **Reid drawn** the sword survives, the wedge is 30 cells long, it does 200 damage and it cuts through Authorities.
- **Sword Saint's leap**: jump up to 40 cells.
- Passive: anyone hidden or invisible within 20 cells is revealed. Lesser spirits around him now sometimes grow back a lost limb (not ones removed by surgery).
- There's only ever one Sword Saint: when someone new gets it, the old holder loses it, as Theresia did (setting).

**Excess mana circulation** (trait, Reinhard's constitution): his Gate only takes mana in, so he **can't cast any spell**, but magic does only 15% damage to him and his body is much stronger (melee, dodge, speed, toughness). He has two abilities:
- **Draw in mana**: a toggle. While it's on, nobody within 10 cells can cast.
- **Drain to sleep**: a touch empties someone's Gate and puts them to sleep for about 2 hours. A spirit drained this way dies.

**Heavenly sword** (trait, Reid's): big melee bonuses, and his melee blows go straight through Authorities and barriers. About 60% of spells aimed at him are cut apart before they land, and blunt blows run out through his feet harmlessly. **Heavenly slash**: an 18-cell line of light, sword or no sword, that also cuts through Authorities. Enemy AI uses it.

Dev tools: *Reinhard and Reid...* (make like Reinhard, make like Reid, give or draw Reid, reset cooldowns).

Not adapted: the moon, hostage sensing, hearing everything for miles, Reinhard's laws, and other plot-armour feats.

## Chisha's Noh, and the spirit eaters (v0.37)
**Noh** (a trait):
- ***Steal colours***: a touch, and you keep a mask of that person. Up to six; they never know.
- ***Wear a mask***: you take their exact looks (and name), 80% of each of their skills, and their technique traits (shinobi rank, Infantilization, Divine Protections, Soul Marriage, Ice Brand Arts, spirit eating), with the abilities those give.
- ***Tear off the mask***: you go back to yourself, and the mask is dust; steal their colours again to reuse it.
- Infantilization used through a mask also **seals the target's memories**: their skills drop to a quarter until undone.

**Spirit eaters** (a trait; Arakiya's art):
- **Eating:**
  - ***Devour lesser spirits*** (outdoors, never near miasma): a little of an element you choose.
  - ***Devour spirit***: eat a wild spirit, an evil one or anything not bound to you, for days of its power. Evil ones may set off a berserk.
  - **Zarestia's Light Sphere** can be eaten too: a quarter of the time the body bursts; otherwise every element at double strength, while the acclimation takes you over.
- **Each element gives its own powers** while digesting (using them digests faster):
  - fire: *body of fire* (melee does a third, attackers burn), *flames* (an area alight), *fist of flame* (huge hit and knockback);
  - wind: *gale* (everyone in an area hurled away), *into the wind* (invisible);
  - water: *water jet* (cuts a line), *body of water* (fast, slippery);
  - yang: *body of light* (half of everything passes through and flashes back), *belt of light*;
  - earth: *crystal storm*, and crystal wings and armour when full;
  - yin: *shadow dive*.
- **Spirit saturation:** every spirit eaten paints over the self. It fades in days; too much and they go berserk ("ceasing to be human").
- **Mana flood:** eight or more magic stones (or a few crystals) piled nearby makes them sick.
- ***Choose a pillar***: imprint on someone. Near them, stronger and saturating less. If they die, -30 mood for a month.
- **Three-pronged wand** (exotic traders): less saturation, powers last longer.

Dev menu: *Chisha and Arakiya...* (Noh, steal every colour on the map, make like Arakiya).

## Shinobi (v0.36)
- **Ranks** (a trait): *genin*, *chunin*, *jonin*, each faster and harder to hit than the last.
  - **Genin:** *kunai* (2 to 4 by rank), *erase presence*, *set a trap* (an instant spike trap), *survival technique* (bleeding closed, pain down).
  - **Chunin:** *exploding shuriken*, *fire-stone bombs*, *steel thread* (cuts and binds everyone along a line), *steel body*, *shadow crossing* (to any dark spot), *interrogation* (a prisoner's resistance and will drop).
  - **Jonin:** *earth diving* (through walls), *poisoned palm* (steaming, spreading poison; tending holds it back), *pressure points* (out cold, unharmed), *burial* (a corpse sinks into the ground). Passively, a jonin turns a fifth of melee blows back into their thrower, and their kunai don't break concealment.
- **Erase presence:** invisible until you attack. The blow out of hiding lands 3 to 5 times as hard (by rank). It also hides you from the Curse of Thorns.
- **Infantilization** (Olbart's, a separate trait; needs Biotech): a touch turns an adult's body back into a ten-year-old's. Their adult clothes fall off and their mind slowly slips. *Undo infantilization* gives the years back.
- **Becoming one:** study a **Book of Techniques** (melee 8+, 13+) for five days of brutal training. 25% plus a bit per melee level come out as genin; the rest are just beaten up. A jonin studying it may learn Infantilization.
  - **Promotion:** genin to chunin at melee 13 with 8 human kills; chunin to jonin at melee 17 with 40. Even then, only a small chance each day.
- **Gear:** *kunai* (smithy, 25 steel), *ration balls* (cooked from raw food; a day's nutrition, never spoils, tastes awful).
- **Shinobi assassins:** a raid of a small group that arrives already hidden. Mostly genin, some chunin, now and then a jonin.

Dev menu: *Shinobi...* (any rank, make like Olbart, Book of Techniques, ration balls, undo infantilization, send assassins).

## Spirits (v0.35)
- **Wild spirits:** now and then a spirit wanders in for a couple of days: an animal of light in its element's colour.
  - Any mage can ***Seek a spirit's contract*** if they carry a crystal to anchor it (a glintstone, magic crystal or green crystal pendant) and have a free slot.
  - The odds:
    - better with the spirit's own element, Social skill, or the favour of spirits;
    - without the affinity, only a prodigy or a spirit-favoured mage has a real chance;
    - each different element already bound makes it harder;
    - black hair counts against you (Gusteko's belief).
  - Refused, it may walk off, or take offence and attack.
- **Full spirits** (as opposed to quasi-spirits): a contracted one makes every spell of its element 30% stronger. ***Manifest spirit*** calls it out of its crystal to fight beside you. It costs your mana while it's out and goes back when that runs low, after about four hours, or if you leave. Bloomed spirits (Julius's) can be manifested too.
- **Dead spirits:** a wild spirit struck down leaves a **magic crystal** (the Crystal Palace was built from such).
- **Lesser spirits** gather round those they love and close their wounds, outdoors and never near miasma: a little for spirit-favoured mages and Gathering Spirits, a lot for a **Sword Saint** (as Reinhard).
- **Too many contracts:** holding more spirits than your Gate has slots (losing a glintstone, say) makes it **blow apart**, and the excess spirits are lost.
- **Evil spirits** come as a small threat.
  - They can **possess** anyone with a Gate and no spirit contract, driving them berserk for a day.
  - Dead Spot or the yellow eye drives the spirit out early; killing the host does too.
  - Either way the spirit comes back out and has to be fought.
- **Zarestia's Light Sphere** (exotic traders): carried, the Slasher's power: faster, deadlier, spells 30% cheaper. With it come her bloodlust (it can take over near enemies) and her fear of alcohol.

Dev menu: *Spirits...* (spawn wild or evil spirits, contract a full spirit, glintstone, Light Sphere, possess).

## The Insect Cage Tribe (v0.34)
Nobody outside the tribe knows what the insects look like, so they show only in what they do (and as the larva-like **Abyss insect** item, sold by exotic traders).
- **Taking one in:** someone 12 or older uses an Abyss insect and spends three days in a **chrysalis** (downed, in pain). Then it accepts them, or dissolves and eats them.
  - Tribe-born: about 92% for the first insect, dropping with each one after. Anyone else: about 30%.
  - A Tough trait helps. A rejected tribe-born host survives half the time, without the insect.
- **Insect Cage blood** (gene): a vessel prepared from birth. Insects accept it far more often, it feeds them more cheaply, it suffers less when they fight, and it resists pain.
- **Feeding:** every use feeds the insects: mana first, then hunger. Starved, they eat the host from the inside (pain, then organ damage) until fed again.
- **Cannibalism:** in a host of three or more insects, they sometimes turn on each other.
- **The insects:**
  - **Attacks:**
    - *Purple thorns*: six arm-length thorns.
    - *Thorn vines*: binds everyone in an area for about 5 s. Something huge breaks free sooner, and that hurts you.
    - *Golden ribs*: a ray that hollows out everything in a line, walls included. Hard on the body, and slow to recharge.
    - *Red antennae*: snapped off and fired like a cannonball with knockback. Agony; they grow back in a day.
    - *Wind blades* and *light bullets*.
  - **Wings:** six of them: fly anywhere in range, a dodge bonus, and edges that cut.
  - **Passive:** *black carapace* (armour and gauntlets), *compound eyes* (sight), *sickles* (blades).
  - **The white egg-layer:** lays an egg in a wounded enemy. It hatches within a day and transfigures them; most die, a tribe-born body may adapt. Healing magic can't stop it; fire on the host burns it out.
  - **Elcain's mana-devouring insects:** a long-range shot that burrows into a mage's Gate and eats their mana for two days.
- **The organ:** a host of six or more insects grows an organ of their own. Its shockwave crushes every enemy around from the inside.
- **Insect Cage assassins:** a raid of a small group from a hostile faction, each carrying one to three insects (sometimes five). They use them.

Dev menu: *Insect Cage...* (tribe blood, make like Kafma or Elcain, give any insect, spawn an Abyss insect, implant an egg, send assassins).

## Ram and Rem (v0.33)
- **Oni blood** (gene): stronger body, more carrying, a higher pain threshold.
  - Oni smell the Witch's miasma: they think much less of Witch Factor bearers, cultists and anyone the Witch keeps sending back (as Rem did of Subaru).
  - Oni with an intact horn get ***Manifest horn*** (40 s):
    - far stronger and faster, with claws for nails and wounds closing as they're made;
    - a chance to sense an unseen shot or spell coming and slip it;
    - three times the mana drawn from the air.
    - Afterwards comes recoil, and an oni in a black mood may go berserk.
  - A heavy cut to the head while the horn is out can sever it.
- **A severed horn** (Ram):
  - ***Loosen a shackle***: a tenth more of her power at a time, for blood from the stump. Three is the limit alone; five (half her power) with her twin's horn lent or a Return by Death holder beside her (Cor Leonis). When it ends she collapses.
  - The stump needs ***Mana Transfer*** every week or so. A master (prodigy, or a spirit user with 4 spirits) does it smoothly; anyone else leaves her drained. Left 8+ days, mana storms out of it.
- **Twins** (oni siblings): Synesthesia means one feels it when the other is badly hurt. ***Lend horn*** lets the whole-horned twin be the other's horn for a day; her own legs barely work for two.
- ***Clairvoyance*** (all oni): see through anyone's eyes anywhere on the map. Prodigies or Witch Factor holders who don't trust you can close their heart. It costs blood tears and shaking legs, and you can't defend yourself while looking.
- **Ram's wind:**
  - ***Wind Cladding***: faster, blows cut with wind, arrows and bullets a third stronger.
  - ***Hidden Wind Blades***: invisible blades in an area for 4 hours that cut enemies moving through.
  - ***Flower Illusion***: a hallucinogenic scent that ruins enemies' aim. Fire on them burns the flower and ends it.
  - Her **horn wand** makes spells a fifth cheaper.
- **Rem:** ***Blood Spikes*** (water): freeze a bleeding enemy's blood into spikes that impale them and everyone around. The **morningstar** (smithy, 120 steel) hits hard and stuns, but slows anyone who carries it. Her Huma barrier and ice were already in.

Dev menu: *Ram and Rem...* (oni blood, make like Ram or Rem, sever or restore the horn, infuse, make two oni twins).

## Roswaal (v0.32)
Already there: rewriting spells, twofold casting, the Goa line, Flying Magic, weather, the six-element barrier, Lightning, Infinite Corridor (now yang casters can use it too), and Psychopaths not healing. Added:
- **Al multicasts** (prodigies who've mastered enough Al spells from grimoires):
  - ***Al Duet*** (fire + water, 2 Al): a water sphere brought to the boil, scalding through armour.
  - ***Al Trio*** (3 Al) and ***Al Quartet*** (4 Al): storms of three or four elements over a wide area for 6 to 8 seconds that batter and burn buildings too.
  - ***Al Quintet*** (5 Al): a white ray through walls, everything and every Authority.
  - ***Al Sextet*** (5 Al, plus a second prodigy beside you): an aurora pillar that hits harder the mightier its target is (Gate, Witch Factor, Divine Protection) and strips their magic.
- ***Sixfold Casting*** (a prodigy with 4+ elements): for 20 s every ordinary spell goes off once per element, up to six at once. Each extra casting costs some Od.
- **Rewriting** is surer the more elements you hold: up to 50% with all six.
- ***Four Colors of Mana*** (fire, water, earth, wind): four orbs that burn, freeze, crush and tear. ***Magic Bullets*** (yang): six fast, piercing bullets of light.
- **Divine Protection of Sorcery** (the web novel's, unique): every element, and the ***Yellow Eye***. After 3 s of concentration it takes magic apart in an area: fields, barriers, E.M.T., enemy buffs, and magic holding your allies down.
- ***Fa Jin*** (melee 14) and ***Distant Palm*** (melee 17, 8 cells): a blow into the organs that ignores armour; a fire mage's also scorches.
- **Black gloves** (exotic traders): 30% of the time the wearer catches a cut or thrust in the hand, even from an Enchanted Sword.
- **Soul Transcription** (Roswaal's own, as a trait): on death, the soul overwrites a blood relative (a child first): name, mind, skills, magic.

## Beatrice, and spells of Puck's and Echidna's (v0.31)
- **Minya:** each stake bursts where it strikes into 4 smaller stakes that fly on after other enemies nearby. **El Minya** is now a volley of ten stakes, each bursting into 2. **Ul Minya:** a ring closes and binds the target, then a huge light comes down on them (about 45 crushing damage plus light).
- **Murak** on an enemy throws them off balance (their dodge and accuracy drop, and they're dazed for a moment); on an ally it's as before. **Murak: Spring** is a gravity-light leap over walls.
- **Master healers** (a gifted Gate, 3000 practice in their healing element) grow back one lost part per heal, organs included, though not one a surgeon removed.
- **Barrier:** an invisible dome; nothing fired in from outside reaches your side for 15 s.
- **Door Crossing:** step through a door you're beside and out of any other door within 50 cells, with up to three people. **Infinite Corridor:** for a day, enemies who walk through a door come back out where they went in (each try has about a 1 in 4 chance of finding the way).
- **E.M.M.** (absolute defence): you and the one beside you can't be touched by anything, Authorities included, but can't move. It lasts until you let go (button) or your mana runs out.
- **E.M.T.** (absolute negation, prodigies): a 15-cell sphere in which only you and the one beside you can use mana.
  - Nobody else in it can cast, and magic coming in comes to nothing. Barriers and magic buffs on others are stripped.
  - It does nothing to Authorities or to fighters who don't use mana.
  - It lasts until you cast it again or your mana runs out.
- **The Yin Seal** works between Beatrice and Julius: each is the other's yin partner.
- **Book of Wisdom (replica):** consult it for 2000 research on the current project, up to five times. Each time there's a 1 in 5 chance it goes blank for good. It burns. Exotic traders sell it.
- **Puck: Ice Flower seed** (while you carry Puck's crystal; he must be awake): a seed that feeds on unhappiness and eventually blooms into ice flowers across the body.
- **El Jiwald** now sweeps its five rays down like a claw, burning everything in the fan.

## Julius (v0.30)
Julius already had his quasi-spirits, Al Clarista, Al Clauzeria, Al Cranvel, Ul Gora and Nect. Added:
- **Calling on one spirit** (spirit arts, each needs that spirit): *In: Strength* (an ally or yourself: harder, faster, surer blows), *Nes: Weaken* (an enemy's blows, feet and hands), *Kua: Mend* (healing), *Aro: Gust* (El Fura: knocks back everyone in an area and raises a blinding dust cloud).
- ***Clarista***: clad your blade (or fists) in every spirit for a minute: +2.5 damage per spirit per blow, and with all six armour stops none of it. Needs 3 spirits.
- ***Al Clarista*** is now a beam: it cuts every enemy along its whole length and half-melts the target's weapon.
- ***Al Clauzeria*** now also throws back every enemy around you and burns away any unseen hands they have out. ***Al Clauzeria: Dome*** (six spirits) protects your side from anything fired in from outside for 30 s.
- **Weaving two at once:** with 4+ spirits, a single-spirit art sometimes casts twice (15%, or 30% bloomed).
- **Spirits bloom.** If Gluttony eats a spirit user's name, their spirits forget them and leave. Win them all back and they return as true spirits. Six spirits kept for 60 days also bloom.
  - Bloomed spirits make every spirit art half again as strong and recover twice as fast.
  - Al Clarista reaches much further, and the dome is nearly twice as wide.
  - Bloomed spirits look bigger, with a ring of light.
- **Gathering Spirits** (Divine Protection): spirit arts cost 20% less and the spirits recover faster.
- ***Yin Seal*** (yin from the Gate or a spirit, plus a second yin mage of your side within 10 cells): the one sealed can't move and can't die.
  - Nothing bleeds, sickness doesn't advance, hunger doesn't grow, and no blow lands.
  - Use it to keep a dying friend until they can be saved, or to take an enemy out of the fight.
  - Only a yin mage can *Open a Yin Seal*.

Dev menu: *Julius...* (make like Julius, bloom or un-bloom, sever the contracts, seal or unseal). Settings: under *Mana & Magic → Advanced*.

## Crusch (v0.29)
**Wind Reading** (Divine Protection, now unique: one holder in the world). Besides seeing through lies and anything hidden nearby (which it already did), it now:
- **sharpens swordsmanship:** +3 melee hit, +6 dodge;
- **sees through the recognition robe;**
- **grants *Read the wind*:** someone's real mood, how they feel about you, and whether they're in a mental state; a Witch Factor shows as a black wind. A prisoner read this way loses resistance (once a day);
- **makes its holder a wind caster** if they weren't one.

**One Blow, One Hundred Felled** (wind spell, only for the holder of Wind Reading): an invisible blade of wind at anything in sight, up to 45 cells. It's strongest up close (×1.6, down to ×0.35 at full range), a quarter stronger indoors, and a little stronger with a sword in hand. It knocks over huge creatures and cuts buildings. ***Gale*** lets it loose in every direction: every enemy nearby is hurled away and dazed.

**Updraft** (wind spell, El rank, any wind mage): carry an ally to your side, or toss an enemy and drop them dazed.

**Dragon Eye.** Anyone who survives the Dragon's Blood curse at its worst (bedridden or beyond) gets a dragon eye when it's finally gone, and is ravenous and weak for five days afterwards.
- ***Open the Dragon Eye*** (30 s): +25 dodge, +10 hit chance, but no faster. Hidden enemies within 15 cells show themselves and illusions fall away. With a melee weapon in hand, 60% of incoming spells are cut apart before they land (not Authorities). Closing it is exhausting, and overdoing it knocks you out.
- ***Dead Spot*** (eye open): put out fire, break a barrier or a field of magic ice, or unravel a spell being cast. On an enemy it cuts away their protective magic; on an ally, the magic holding them (ice, Ol Shamak, magic sleep).

**Take the curse:** anyone carrying cursed dragon's blood can draw some out of another carrier, at about ten times the cost to themselves.

Dev menu: *Crusch...* (make like Crusch, give a dragon eye, curse, lift the curse). Settings: under *Blessings & Curses*.

## Emilia's ice (v0.28)
**The Huma family, as Emilia uses it.** *Huma (barrier)*: a water shell on you or an ally for 30 s that stops bullets, blasts and spells until it runs out; anything stronger goes through. *El Huma*: a barrage of four ice spears. *Ul Huma*: pillars of ice erupt under every enemy in an area, one after another. *Al Huma* (grimoire): one enormous pillar dropped on the target, crushing what's under it (buildings too) and half-freezing everything around.

**Freezing.** Enough ice freezes a body solid: downed but alive, so it can be captured. Fire thaws it at once; it melts off in a few hours otherwise.

**Emilia's spells** (water or fire mages):
- *Ice Flower* (Ul rank): flowers of ice bloom in everyone's wounds in an area, drink their blood and feed you mana. Below 2000 practice it takes allies too. Tending breaks them off.
- *Ice Age* (prodigy, mana capacity 3+): an hour of killing winter over an area; enemies go numb and slow, fires go out, snow piles up.
- *Absolute Zero* (prodigy, mana capacity 3.5+, 3 mana): the trump card. Almost no enemy inside survives; the rest freeze solid. For 15 s the area is a vacuum: no fire, and nothing fired into it arrives.
- *Cocytus*: needs a yin mage of your side within 10 cells (they pay part of the mana). An ice cage lifts the enemies into the air and comes down in pieces.

**Ice Brand Arts** (rare trait, about 1 in 330; a gifted ice mage with 1200 practice and Artistic 8 can come up with it on their own):
- *Ice Brand*: choose a sword, halberd, spear or hammer of ice. It breaks after about 12 blows and you make another on the spot. Quality follows your Artistic skill; with 1500 practice (or Artistic 14) it freezes what it hits.
- *Armory*: six ice weapons scattered for allies (they melt within a day).
- *Icicle Line*: a cage of ice particles around the enemies at the target. Nobody gets out for 10 s, blades strike from every side; the tighter the cage, the colder.
- *Ice Soldiers*: soldiers of ice that follow you, mend from your mana, take double from heat and melt in warm weather. Up to 7 whole and 10 half-formed with a Gate as deep as Emilia's. Order them with the buttons on the caster: attack a target or hold a place, follow, release.
- *Ice Wings*: glide over walls to anywhere in range.

**Half-elf blood** (gene): half again the mana capacity, almost always a caster, barely ages once grown. Others distrust half-elves, and a silver-haired one badly (the Witch's likeness); kind pawns don't mind.

**Recognition obstruction robe** (+ matching hood, tailored): while switched on, nobody can see the wearer unless they're strong enough (a Witch Factor bearer, a prodigy mage, a powerful psychic). Attacking gives them away for a few seconds. It also hides a half-elf from the distrust.

**Puck** (green crystal pendant, exotic traders): carried by a mage, it's a contract with the great spirit. Awake 9:00 to 17:00: double mana regeneration, spells a quarter cheaper, and he throws ice at anyone who hurts his contractor (a little grey cat at the shoulder). He sulks for hours if his contractor goes near deep water, or is a half-elf hiding under the robe. If the contractor dies, he becomes **the Beast of the End**.

Dev menu: *Emilia's ice...* (make like Emilia, teach Ice Brand Arts, half-elf blood, Puck's crystal, robe, freeze/thaw). Everything has a switch under Settings → Mana & Magic → *Emilia's ice*.

## Soul Marriage technique (Yorna, Priscilla)
A rare trait (*Soul Marriage technique*, about 1 pawn in 250; incompatible with Psychopath; dev menu: *Teach the Soul Marriage technique*):
- **Soul Marriage:** give a share of your Od to someone who loves you back (lovers, spouses, the betrothed, bonded animals, or 40+ opinion both ways). They become far stronger (up to ×1.9 melee, +0.8 speed, 30% less damage, less pain), heal fast, and once a day survive a killing blow. How strong depends on how deep the love runs and on your own mood. It ends a day after the love does. Up to 6 at once; use it again on them to release.
- **Your own power** follows your self-love and conviction (mood): convinced, you're formidable; doubting, your strength collapses.
- **Beloved articles:** pour the technique into up to 5 things you wear, hold or carry. A killing blow breaks one instead. With none left, you can spend one of your bonds to survive.
- **Detonate** one of your own buildings or a beloved article (bigger thing, bigger blast). **Bend the world:** one of your buildings tears itself apart and hurls itself at up to 4 enemies.
- Anyone under it shows a painless flame in their eyes.
- (The old curse art that drags a dead soul into a living body is now called *Soul Transcription*.)

## Al's outfit
*Al's helmet* (black iron great helm with a red crest; smithy, 70 steel; high sharp armour), *shaggy cloak* (golden fur mantle, very warm), *fur-hemmed vest* (middle layer) and *ragged trousers*. All tailored or smithed, fitted to every body type.

## Settings
Mod settings are split into tabs: **General** (strain, fitting, effects, enemy magic), **Authorities** (turn whole sins on or off, plus Greed/Sloth/Gluttony/Wrath tuning), **Return by Death**, **Mana & Magic** (mana, spell cost/damage/practice multipliers, Gate and Od rules, overflow, spell rules, compound/spirit/forbidden arts, Flow Method), **Blessings & Curses**, **World** (cult, miasma, witchbeasts, visitors) and **Items & Trade**. *Reset everything to defaults* is at the bottom.

## Dev tools
Dev mode, then select a pawn and use its **Witch Factor (dev)** button. On top of factors and strain, it has:
- **Magic...:** make a caster at any aptitude (or a six-element prodigy), add elements, fill or empty mana, max practice, learn every grimoire spell, contract all six spirits, break, tear or mend the Gate, trigger a magic overflow.
- **Conditions...:** miasma, mana poisoning, Od drain, Hexcel, Ol Shamak seal, awaken the Flow Method, clear them all.
- **Divine Protection...**, and **Reset every ability cooldown**.

Debug actions → *Re:Zero Authorities* also has: make prodigy, fill mana, reset cooldowns, add miasma, spawn mana goods / every grimoire / cult apparel / any witchbeast, drop a star, place a Night Banisher.

Re:Zero abilities on pawns you don't control (raiders, visitors, prisoners) no longer show buttons. God mode shows them.

## Quick test (dev mode on, select a pawn → **Witch Factor (dev)** button)
**Greed**
- *Lion's Heart* variant: Little King on a prisoner or slave (never a colonist), then Lion's Heart. While it runs, Regulus's tricks open up: *Stopped Wind* (a 22-cell flying slash that takes off limbs through any armour and cuts walls), *Stopped Earth* (a cone of time-stopped stones that go through armour and walls), *Breath Trap* (up to 3 invisible traps that take a leg off the first enemy to step in; your side sees a shimmer) and *Send Flying* (touch someone: they fly up to 40 cells through walls, and off the map if they reach the edge). You're immune for 5 s + 20 s per host. Kill a host mid-use and it's cut short. With no hosts you get a *stalled heart* afterwards.
- *Cor Leonis*: Second Shift for 45 s. Colonists with opinion ≥ 20 of you take 60% of your damage as bruises. Shoulder the Burden moves an ally's tiredness and pain onto you.
- *Book of Wisdom*: Consult adds research to the current project. Read a Person opens their page and reveals aliases. Foresight: +12 melee dodge and a 15% chance to sidestep shots. *Grant a Tome* gives up to 3 allies +8 melee dodge, a 10% shot sidestep and faster learning for 3 days. Also +social impact, negotiation and trade prices.

**Sloth**
- Unseen Hands / Invisible Providence go through walls, armor and shields. High psychic sensitivity can dodge; the psychically deaf never can.
- Seize stuns. Press the Wound tends bleeding from range.
- The hands are drawn flying from the bearer to the target (Mod settings: always / only when a sensitive or Witch Factor colonist is present / never).
- Passive: every Sloth bearer's hands can catch bullets and parry blades (Unseen Hands 15%/10%, Providence 8%/5%, Crushing Weight 25%/15%). Each catch costs 1% strain.
- Unseen Leap (Unseen Hands variant): your own hands cup you, throw you and catch the ground, landing you anywhere within 18 cells.
- More hand arts. Unseen Hands gets all of them, Providence gets Fist/Chop/Slam/Cocoon/Manifest, Crushing Weight gets Slam/Joined Hands/Cocoon/Manifest:
  - **Unseen Fist**: a cannonball punch, knockback (worse into a wall). **Unseen Chop**: an edge-first hand that cuts a limb. **Unseen Slam**: grab, lift, smash down, with a splash.
  - **Unseen Barrage**: every hand you have punching an area. **Joined Hands**: the hands merge into one giant hand that sweeps a 110° arc and knocks everyone back.
  - **Hand Cocoon**: hands wrapped round you for 20s. Catches up to 8 shots or blasts, and adds armor.
  - **Manifest Hands** (toggle): leave the hands out. Sloth arts wind up 60% faster, recover 40% sooner and catch more. Strain won't ease while they're out.
  - **Mental Contamination** (web-novel only): a black wave that floods hostile minds with pain and hallucinations, sometimes madness. Gates and Witch Factors resist it.
  - Hand count: seven for Unseen Hands while fingers carry pieces of the factor, plus three for each empty finger slot. One for Providence, two (huge) for Crushing Weight.
- **Invisible Providence** is one gentle hand:
  - **Soothe Beast**: calms manhunter or berserk animals up to about bear size (bigger ones only hesitate). They stay soothed for half a day. Witchbeasts can't be calmed.
  - **Gentle Taming**: a taming attempt from range, through walls, that never triggers a revenge attack. Much likelier on a soothed animal.
  - **Fetch**: carries a fallen pawn (friend or foe), an ally, or an item up to 60 kg to your side, through walls.
  - Passive: +15% tame and train animal chance.
- **Crushing Weight** variant (lazy pawns get it): Witch's Hands (5 long-range hands), Crushing Weight (area crush and stun, hostiles only), Press Down (long pin and slow). Very strong, but the bearer moves at 75% speed, works at 80%, takes 15% more damage, and every use drains rest.
- Choose a Finger (Unseen Hands only, up to 3). Kill the bearer and the Authority, traits, skills, passions (and name) move into a finger.

**Gluttony**
- Down someone (or use a prisoner) → Eat Name (forgotten by everyone, but awake) / Eat Memories (amnesiac). Both together → an endless sleep (*hollowed*). Hover the target first: it shows whether the name is verified, the strength ratio and the overwrite risk.
- About 15% of strangers use an alias. Eating an alias makes you sick. True names come out after 2 days in prison, or with Read a Person.
- Open the **Memory Library** button → mark memories LUNAR (skills, a trait, feats) or SOLAR (name and face) → cast the Eclipse. An active Eclipse has an *End* button; the library has *Clear prepared*.
- Favourite meals (a small mood boost): Gourmet → remarkable people, Bizarre → corpses and beasts, Satiation → well-connected people, Devourer → anything big, Overeating → people who pity them.
- Gourmet: Appraise and +1 Lunar slot; yield depends on how remarkable the victim is. Bizarre: Bizarre Feast on corpses and animals. Satiation: Shared Table, and Solar Eclipse with no identity strain.

- **Devourer** (the Witch's own Gluttony): eats names and memories but has no Eclipses. *Devour* bites anything (people, beasts, mechs, entities, corpses). *Eye of Famine* makes the target binge and gnaw on themselves. *Eye of Apastia* (invented): the body refuses food and stops healing. The bearer is always hungry (2× hunger).
- **Overeating**: pity bites. Pity comes from chatting with the bearer while they're hurt, imprisoned or miserable, from kind words, from tending them, or from *Plead for Pity*. Bites grow about 8% a day and paint the bearer over everyone in the victim's memory, least important first. Bitten prisoners stop resisting and slaves stay suppressed; at 75% outsiders defect. If you hold the bearer captive, your own bitten colonists turn hostile and start a prison break to free them. Followers at 50%+ may take hits for the bearer, and *The Faithful* calls them to the bearer's side.

- **Digestion**: eaten names and memories take 4 in-game hours to digest (setting). Until then, *Spit* in the Memory Library gives them back, and so does killing the eater. Spitting out something already digested just throws it away.

**Wrath**
- **Mending Fist**: *Mending Blow* (touch) heals every fresh wound and rewrites up to 3 worse conditions (scars, lost limbs, disease), or makes a building or item new. *Wrathful Mending* heals and repairs everything friendly in an area. Every use adds **world debt**, which can turn into a disaster on your map, or far away where a faction loses 8–20 goodwill with you. The ability tooltip shows the debt and the current disaster chance.
- **Soulwashing**: *Resonance: Joy* (ally mood, ends breakdowns), *Resonance: Wrath* (enemies go berserk), *Resonance: Sorrow* (enemies drown in grief). These scale with psychic sensitivity; the deaf are immune. *Shared Senses* links enemies so half of every wound spreads to the rest, and one death can kill the others. *Heart of Wrath* reflects a third of damage back and takes every linked enemy with you if you die.

**Lust**
- **Faceless Bride**: *Lethal Captivation*: enemies in an area who can see you freeze, feel no pain, forget to breathe, and die after about 30 s of watching. Break line of sight and it ebbs; the blind are immune. *Beloved Illusion*: allies are delighted, prisoners crumble, enemies wander off lost. *Empathic Understanding*: grudges between nearby friends vanish and fights and breakdowns end. Passive: +2 beauty, and now and then a bystander gets entranced (never lethally).
- **Transmutation**: *Beast Limbs* (bite and claw attacks, 2 h), *Black Dragon* (1 min: under half damage, very fast, huge bites; unlocks *Black Flames*), *Regenerate* (every wound, scar and lost part restored), *Transfigure* a downed person, prisoner or slave into an animal of your choice (*Restore Form* reverses it; if the animal dies, so do they), *Mimic* someone's face for a day, *Scatter* as rats (teleport, breaks stuns), *Dragon's Blood* (a lethal curse disease, or 20% symbiosis buff). Passive: fast regeneration, and if imprisoned there's a ~40%/day chance of escaping as a swarm of rats.

**Pride**
- **Judgment**: hover *Judgment* over anyone to see their verdict. Sin comes from being guilty (killing during a breakdown), humanlike kills, psychopath, bloodlust and cannibal traits, and being hostile to you; kindness and childhood lower it. Guilty means sin 2+. The condemned lose limbs to dust, smallest first, more of them the higher the sin, and their heart at sin 12+. *Mass Judgment* judges a whole area, friend and foe alike. Passive: a guilty melee attacker's hand crumbles, though their blow still lands.
- **Hubristic Ten Commandments**: two each of Jade, Amber, Azure, Scarlet and Amethyst rings. A ringed person is your puppet: outsiders join your side while they wear it, and puppets can't break down. Scarlet rots their limbs to death over about 12 days; Amethyst strangles them near anyone they love. Downed people, captives and your own people can't resist; others have a 50% chance to shake it off. *Draw Out Limit* makes a puppet superhuman for about an in-game hour, then kills them, unless you stop it from the puppet. Release rings from the wearer.

**The lesser-known three** (made up from what the story shows, since their real Authorities are unknown)
- **Envy: Shadow of the Witch** (built from the Witch of Envy's feats):
  - *Shadow Tendrils* seize and impale twice. If the target is already wounded, the shadow goes inside and tears an organ.
  - *Shadow Hand* reaches through walls and chest to squeeze the heart: a long stun.
  - *Devouring Shadow* swallows every item, corpse and filth in an area for good (yours too). It crushes hostiles there, and what it eats makes the bearer tougher and harder-hitting for a few days.
  - *Shadow Veil*: for 20 s, cuts, stabs, bullets and blows dissipate.
  - *Watch Over* marks one person: you're told the moment they fall, and whoever hurts them may get a shadow hand on their own heart.
  - Passive: about half an hour after dying, the shadow drags the bearer back to life (once every 10 days).
- **Vainglory: Rewrite** (Pandora):
  - *It Never Happened* undoes the last hour of wounds, lost limbs, sickness and blood loss.
  - *Buried*: the target was always buried up to the neck.
  - *Never Was* erases a downed person or prisoner from existence, with no body, gear or grief. Never your own people or quest pawns.
  - *Memory* wipes someone's bad memories, makes them think fondly of you, and halves a prisoner's resistance and will.
  - Passive: dying with strain at or below 50% simply doesn't happen (once every 5 days).
- **Melancholy: Compression** (Hector, Clind, Petra):
  - *Crush* hits about 30 point-blank and about 8 at range. *Distance* teleports. *Agony* cuts pain to a quarter for a day. *Thought* gives 1.5× work and 2× learning and research for an hour. *Hector's Field* crushes hostiles around you for 20 s, hardest up close.
  - Nobody but Hector is compatible. Pay **Od Lagna** (button on the bearer) to use it cleanly: give up a trait (+8 charges), a passion (+3/+6), 5 levels of your best skill (+4), any future with your partner (+10) or ever having children (+6). Each use spends 1 or 2 charges. With no charges it fights back like any incompatible factor, but it never changes who the bearer is and never becomes theirs.

**The Great Witchbeasts** (rare big threats. Dev mode: Debug actions → Execute incident → "the White Whale" and so on)
- **White Whale** (from day 40, 2500+ threat points): body size 12 with a very tough hide. Its white hairs resist heat, it's immune to psychic effects and it brings fog.
  - *Mist of Diffusion*: within 14 cells, psychically sensitive people get mana-sickness: pain, lower consciousness, mental breaks, and some claw at their own faces.
  - *Mist of Annihilation*: a burst every 15 s, and anyone it kills is erased: no body, no relationships.
  - *Attack Hue*: below 50% health it splits off two half-strength mist clones and takes only 20% damage until they're dead. The clones dissolve if it dies.
- **Great Rabbit** (from day 25, 900+ points): 12 rabbits arrive on the side of your most psychically sensitive colonist.
  - Each one splits every 15 to 25 s, up to the horde limit (setting, default 100).
  - They strip corpses and multiply on them, and past the limit they eat each other.
  - Their bites are vicious. It's over only when the last one dies. Gluttony bearers can sometimes calm them.
- **Black Serpent** (from day 60, 3000+ points): slow and huge.
  - Touching it, or being touched by it, gives the *hundred plagues*: lethal over about 8 days, slowed by tending. Only Lust's dragon-blood symbiosis protects.
  - Every cell it crosses is *cursed ground* for 6 days: plants die and anyone standing on it sickens.
  - It rains plague over an area and strikes people with *Elder's Blight* (helpless, unconscious, for about 2 weeks).
  - Blunt damage barely affects it, and when hurt it hides in shadow (invisible for 10 s). A Vainglory bearer nearby makes it falter.
- The Witch's scent on a Return by Death holder makes all three likelier. They can be turned off in Mod settings.

**Common witchbeasts** (live wild in suitable biomes and turn up in manhunter packs; all untameable)
- **Wolgarm** (temperate and boreal forests, swamps; packs of 3 to 6): its bite curses. The victim's mana drains into the Wolgarm that bit them (weakness, heavy breathing, nausea, eventually lethal), and it heals them. It ends when every Wolgarm responsible is dead, or a colonist with psylink 3+ standing beside them uses *Dispel curse*. A *Wolgarm pack* event brings a pack and a leader that uses earth magic (stone spikes that stab and stun).
- **Black-winged mouse** (forests and swamps; swarms of 5 to 12): weak, quick and hard to hit.
- **Guiltylowe** (rare, deep forests): the Shadow Lion. It's invisible while stalking, revealed when it strikes or is struck, and hides again after 20 s. About a third of its blows go for the vitals (heart, neck, brain, lungs) and hit harder. Fire does double damage to it.
- **Snow Blight** (tundra, ice sheet, boreal forest; alone): a giant gorilla with a horn. Wherever there's snow or frost it hurls giant snowballs at range, and its skin turns red with murderous intent (+25% melee damage) when it's fighting.
- **Orthrus** (rare, cold forests and tundra): a huge two-headed hound that attacks anything that comes within 8 cells. With two heads and two brains, losing one doesn't kill it.
- Turn off wild witchbeasts, packs included, in Mod settings.

**Mana and Gates**
- Everyone has a Gate, but about 1 in 5 can actually cast (setting). Pirates and savage tribes have far fewer casters, other tribes slightly fewer, the Empire more. Psychic sensitivity nudges the chance.
- A caster's Gate shows in their health tab with its aptitude (weak, average, gifted or prodigy) and element(s): fire, water, wind or earth, rarely yin or yang, and very rarely a prodigy with all six. They get a **Mana** bar in the needs tab that refills on its own.
- Spells rank up through practice. Casting an element's spells unlocks its higher ranks:
  - Weak casters stay at the base rank.
  - Average casters reach El.
  - Gifted casters and prodigies reach Ul. Prodigies learn 50% faster.
  - **Al** spells come only from **grimoires**, for gifted casters and prodigies. Exotic traders carry them 25% of the time, and they rarely turn up in loot.
- Spells by element:

  | Element | Spells |
  |---|---|
  | Fire | Goa, El Goa, Ul Goa, Al Goa |
  | Water | Huma, Healing Water, El Huma (chills), El Shiha (water bind), Numbing Touch (no pain for 6 hours; heals nothing), Ul Huma, Circulation Break (paralyses one target), Al Huma (freezes an area). The Huma line can be cast by fire mages too. |
  | Wind | Fura, El Fura, Ul Fura, Al Fura |
  | Earth | Dona, El Dona (a stone wall for a day), Ul Dona, Al Dona |
  | Yin | Shamak (blinds and deafens), Murak (lighter and faster), Minya, Vita (heavier), El Minya (three stakes), El Vita, El Shamak (body won't answer), Ul Minya (ring and falling light), Ul Shamak, Al Shamak (an area falls unconscious) |
  | Yang | Jiwald (a piercing ray), Yang Healing, Yang Blessing (unreliable: from "someone else's body" to a true blessing, better in a good mood), El Jiwald (five rays), Ul Yang Healing, Sanctuary; Al Jiwald (a wall-erasing beam) from its own notes |

- **Overdraw:** casting without enough mana pulls Od from the body instead. That brings mana sickness (it can kill) and tears the Gate (less mana, slower refill). Tear it all the way and the Gate breaks for good. Torn Gates mend slowly on their own, faster with Water or Yang healing.
- **Quasi-spirits** (average aptitude and up): *Call Quasi-spirit* contracts an orb of one element that circles the caster. Each one adds a little mana and halves the cost of its element's spells. Average casters hold 3, gifted 4, prodigies 6. With 3 or more, gifted casters can use *Al Clarista* (a rainbow strike, after which the spirits rest a day).
- **Ties to the rest of the mod:**
  - The White Whale's hairs halve magic damage, and its mist drains mana.
  - The Wolgarm curse drains the mana bar before the body.
  - The Great Rabbit comes in on the side with the most mana.
  - Od Lagna can take a Gate.

**Gate variants and defects** (casters only. 20% of Gates have a variant and 18% a defect; a Gate can have one of each)
- Variants: *wide* (+50% mana), *swift* (refills much faster), *efficient* (spells cost 20% less), *spirit-touched* (quasi-spirits at any aptitude, plus 2 slots).
- Defects: *narrow* (half the mana, and overdrawing tears it twice as fast), *leaking* (half refill), *volatile* (1 cast in 10 backfires with a burn), *starved* (no natural refill at all; only quasi-spirits or another caster's **Mana Transfer** fill it, like Ram).
- Mana Transfer: any caster of average aptitude or better can pour mana into another caster.
- **Mastery.** At 600 practice in an element its spells come 20% faster, and at 1500 40% faster: no incantation needed. Prodigies with two or more elements sometimes cast a spell twice at once (*twofold*, 15%). They can also rewrite a hostile spell mid-flight and drink it in as mana (25% of magic damage).
- **Yin and Yang pull against each other:** a caster with both learns either more slowly. **Roswaal's rule:** a Psychopath can't learn healing magic. **Healing can't make blood:** it closes every wound, but blood loss only recovers with time.
- **Compound magic** (needs every element listed, from the Gate or contracted quasi-spirits; casting it alone strains the body a little, while spirits weaving it carry the burden and halve the cost):
  | Spell | Needs | Does |
  |---|---|---|
  | Lightning Magic | fire, water, earth, wind (gifted) | three lightning strikes on and around a spot |
  | Flying Magic | earth, wind, yang (gifted) | flies you anywhere within 35 cells |
  | Optical Camouflage | yang, wind (average) | invisible while you keep still |
  | Multi-Elemental Barrier | all six (prodigy, or six spirits) | 20 s dome: nothing fired from outside reaches your side inside |
  | Weather Manipulation | water, wind, fire (prodigy) | pick the weather; spends a carried glintstone |
- **Spirit arts** (need the matching contracted quasi-spirits): *Ul Gora* (fire + wind: a burning, blinding firestorm), *Nect* (yin + yang: up to five allies share senses for 6 hours, with better aim and sight), *Al Clauzeria* (all six: a rainbow blast through everything in line that tears through Authorities, Lion's Heart included; the spirits rest a day), *Al Cranvel* (all six: a 45 s rainbow body boost).
- **Forbidden arts** (only from forbidden grimoires, far rarer than ordinary ones): *Ol Shamak* (gifted yin): a Witch Factor bearer is sealed in a black orb for a day. They can't move, can't be hurt and can't use an Authority; anyone else is only bound for a few seconds. *Al Shario* (prodigy): a star falls on a spot (an 8-cell blast), once every 5 days.
- **The Flow Method:** any fighter with melee 10+ (enemies too) can run mana through the body for 30 s: +1 move speed, ×1.35 melee damage, 25% less damage taken. It costs some rest; masters (melee 18+) pay nothing and hold it twice as long. Someone with melee 5+ who is badly hurt sometimes has their Gate burst open and learns it on the spot.
- **Magic out of control:** a gifted caster who watches someone they love die may lose control (30%), like Emilia at Elior Forest. Their first element breaks loose over 12 cells, hitting friend and foe (water freezes and buries the ground in snow, fire burns, earth quakes, and so on), and leaves them unconscious for 2 days with a torn Gate.
- **Mana and the body.** While a caster's mana is at least half full it flows: +15% healing, +10% immunity gain. Magic paid for out of Od now also ages the body (half a year per mana overdrawn).
- **Mana poisoning** (setting): a broken Gate still drinks mana in with no way out, and it builds up in the Od until it kills (about 40 days). It's held off by any quasi-spirit contract or an anti-mana crystal nearby. Past 20% the pawn can **vent it into a stone** (once a day, painful), which makes a magic stone. A Pseudo-Gate cures it.
- **Pseudo-Gate** (surgery, Medicine 8: 2 medicine, 2 magic crystals, 1 glintstone): a built Gate for someone whose Gate is dormant or broken. It's weak, base spells only, at 80% mana.
- **The Od remembers.** El-rank healing or better puts back body parts severed in the last 3 days: one part at El, two at Ul, all with a full heal. Surgical removals and internal organs don't come back.

**Miasma** (setting)
- *Magical miasma stones* leak miasma: anyone within ~4 cells (worse if carrying one) goes uneasy, then gets nightmares, then madness (psychotic wandering, berserk), then despair and self-harm. Plants near them wither. It drains away at 40% a day once the source is gone.
- Witch Factor bearers and cultists take a quarter dose; Return by Death holders (Sage candidates) feel nothing. Cultists carry the stones and drop them when they fall. Satella's Devouring Shadow fills its victims with miasma.
- Animals that soak in it go manhunter. Saturated, or force-fed a stone (the animal must be down, tame or soothed), they die about half the time; otherwise they become a witchbeast (Black Winged Mouse, Wolgarm, Guiltylowe or Orthrus by size).
- Every Authority bearer carries a trace of the Witch's scent, making witchbeasts a little likelier.

**Lagmite, crystals and the trade in mana** (exotic and bulk traders, loot)
| Thing | What it does |
|---|---|
| Glintstone | Carried: +2 quasi-spirit slots, and when you'd overdraw it pays for the spell instead and shatters. |
| Magic crystal | 8 magic stones condensed (crafting spot or machining table). Draw 3 mana at once. Fuel for the cannon, material for Pseudo-Gates and anti-mana crystals. |
| Fire lagmite | Magic stone + chemfuel (makes 2). Carried, you can throw it (blast and fire). A stack that's burned or shot explodes. Some cultists throw them. |
| Lagmite mine | 2 fire lagmite: Otto's trick. A trap that explodes under enemies. |
| Night Banisher | Fired at a spot: a second sun for ~4 hours. Enemies under it see illusions (-30% sight). If the firer is a gifted caster or on Hexcel, 30% of them lose themselves in it. |
| Crystal lamp | Unpowered lamp that only shines at night. |
| Time crystal | Decoration whose light changes colour with the hour. |
| Anti-mana crystal | Within 10 cells: no mana refill, spells cost double, magic damage halved, mana poisoning stops building. |
| Evil Sealing Stone | Within 5 cells no Authority works (abilities, Lion's Heart, bullet-catching, the cocoon). Built from stone plus a glintstone; for keeping a Sin Archbishop. |
| Magic Crystal Cannon | 2x2 turret, one magic crystal per shot: a 45-cell beam through everything in line. If it's destroyed while loaded, it explodes, bigger with more crystals. |

**Bokko fruit and Hexcel**
- Bokko bushes can be sown (Plants 5). The fruit gives a caster 0.1 mana when eaten.
- Hexcel (drug lab: 6 fruit + 1 neutroamine makes 2) gives a caster's Gate +50% mana, ×4 refill and spells at 60% cost for about half a day. Meanwhile, every few hours, vessels and organs rupture and bleed, and a Gate kept full tears.

**Divine Protections** (rare traits from birth, about 3% of people by default)
- Rarity follows the lore's tiers: minor ones are the most common, and each rarer tier is about 3× less likely. Unique ones exist once in the world. 1 holder in 100 gets a second protection.
- Rules:
  - Authorities ignore protections: evasion never stops an Authority.
  - A Witch Factor entering a protected body either devours the protection (50%) or ends up incompatible.
  - The Yin spell **Blind Spot** switches protections off in an area for an hour.
  - Using a protection is a burden. Body ones strain the body (halved for big or Tough pawns); mind ones bring headaches and nosebleeds. Healing magic eases both.
- The 29 protections:

  | Tier | Protections |
  |---|---|
  | Minor | Evaluation (better trade prices), Reminiscence (read an object's memories for research), Mindspeak (a mood message to anyone, once a day), Earth Attributes (imbue a building: half damage), Durability (worn apparel slowly self-repairs while they have mana) |
  | Useful | Water (healing magic ×2, adds the water element, better tending), Gathering Spirits (quasi-spirits at any aptitude, plus 2 slots), Morale (stronger in good spirits, weaker in bad), Wind Evasion, Linguistics, Telepathy (friends nearby get a mood and opinion boost), Far-Sight (lift fog anywhere and reveal anything concealed), Ambushing (vanish for 20 s; the first blow does double damage), Repetition (melee keeps improving through a fight), Adaptability (wider comfortable temperatures, faster immunity, toxic resistance, less damage from repeated hits of the same kind) |
  | Rare | Arrow Evasion, Earth Spirit, Sun (×1.5 under the open sky by day), Isolation (stronger and tougher fighting alone), Coercion (a command makes someone drop their weapon and freeze), Trisection (siblings split damage three ways), Wind Reading |
  | Very useful | Phoenix, Death God, Demon Manipulation, Indomitability (gets back up a second after dying, then feels no pain for a while; every 20 days), Mind-Changing (recruit a prisoner, make an enemy flee or end a breakdown; every 3 days) |
  | Unique | Sword Saint, Usurpation (steal a protection from someone downed or captured; every 5 days) |

**More Divine Protections** (most of Reinhard's list, plus the odd ones from the story; 87 in total now)
- The Sword Saint gets 3 extra random protections, because the world dotes on Reinhard.
- New rule: Arrow Evasion fails at point-blank range, and it cancels out against **Arrow Striking**.
- New protections:

  | Kind | Protections |
  |---|---|
  | Coming back | Phoenix: Next (revives every time; the protection renews about 2 months after each use) |
  | Defence | First Sight (the first attack from each new opponent misses), Second Coming (after two hits from someone, most of their attacks miss), Initiative (the first blow on each opponent does +50%, and they're never ambushed), Sunburn (no burns of any kind), Fireplay (explosions do less than a third), Lightning Cloud (lightning never hits them), Ball Balancing (turns aside most magic bolts) |
  | Against magic | Fire Avoidance, Mud Slippage, Darkness Nullification (80% less), Wind Absorption (80% less, and the rest refills mana), Water Drainage (reflects 80% back at the caster), Water Avoidance and Waterplay (half), Light Disentanglement (passes healing on to a wounded ally nearby), Anti-Malignance (no magic buffs, debuffs, curses, Whale mist or Blind Spot) |
  | Body | Panacea (no diseases), Child of Wind (most diseases fail), Detoxification (no overdoses, hangovers or addictions), Nightmares (immune to Whale mist, harder to break) |
  | Conditional strength | Teary, Blue, Night and New Skies (stronger under rain, clear day, night or morning), Unarmed Combat (×2 damage bare-handed), Shedding Blood (stronger the more they bleed), Drafts (run faster when badly hurt), Fog (aim through fog), Lakes and Sandplay (water and sand don't slow them) |
  | Skill | Weapon God, Handling, Arrow Striking, Swift Running, Air Dashing (fly-jump ability), Training, Instruction (people of their faction nearby learn faster), Vegetation (nearby plants grow), Gardening, Flavor King and the cooking ones (Roasted, Boiled, Steamed, Fried, Baking, Fresh Sashimi, Plating), Photo-Realism, Fashion, Hairdressing, Arithmetic, Makeup, Laundry (worn clothes stop counting as taken from a corpse), Shoelaces, Wearing Layers, Tea Ceremonies, Doubt |

- Left out: Riding Vehicles and Riding Animals (RimWorld has no riding), Clouds (no clouds to walk on), Joking (the author says it can't exist).

**Curses** (curse arts from Gusteko)
- About 1.5% of people are **curse arts users** (setting). They're more common among tribes and pirates and rarer in the Empire. Curses need contact: the target must be downed, captive, or not hostile.
- **Removing curses:** someone who can remove curses (a gifted mage or prodigy, a caster with 2+ quasi-spirits, a psycaster of level 3+, or a curse arts user) standing next to the cursed pawn can draw a curse out. That only works before it **activates**, and not once **5+ layers** have piled up. Anti-Malignance is immune to curse arts.
- The curse arts:

  | Curse | What it does |
  |---|---|
  | Carve Curse Mark (Six Tongues) | Wake it from any distance for crippling pain (once a day) or death, or release it. A marked slave's suppression falls half as fast. |
  | Bind to Curse Orb (distance-surpassing killing curse) | Build a **curse orb**. Anyone bound to it dies if they go more than 60 cells away or leave the map. Destroying the orb frees them. |
  | Oath-Bound Curse Mark | Once per lifetime, and it burns the caster too. Choose the oath: never harm your people, never escape or rebel, or never use their Authority. Breaking it burns them to death, and the soul is tainted: no revival of any kind. The caster can loosen the Authority oath to "except on enemies", which costs Od each time. |
  | Make Curse Doll | Pick a target. Until the target dies, the doll regenerates fast and comes back from every death, hits the target harder, and has a fractured heart (mood penalty, breaks). It perishes when the target dies. 20% keep their self: less regeneration, no coming back, but they outlive the target. |
  | Curse of Thorns | Unseen thorns pierce the hearts of everyone near the carrier who they love and who doesn't scorn them, worse up close. Halved by poison or drugs, resisted by a strong Gate. The carrier struggles to breathe until, after about 45 days, the body adapts and becomes much stronger. It can only be drawn out into someone else. |
  | Soul Transcription | Drag a dead person into a living vessel (a downed or captive outsider within 4 cells of the body). The vessel takes their name, face, traits, skills and relationships. A month without a death nearby releases them. Every 60 days. |
  | Killing Curse (Halibel) | Costs a little blood. The next 3 people you hit in melee die within 2 days unless it's removed in the first 6 hours. Doesn't work on the bloodless or mutants. |
  | Draw Out Curse | Take a curse into yourself even after it has activated: dragon's blood, a Wolgarm or killing curse at 1/10 strength, or the Curse of Thorns in full. |

- The **Wolgarm curse** now follows these rules. Each bite is a layer. It activates once it takes hold. If the Wolgarms die it goes dormant (harmless) instead of vanishing. Draw it out before it takes hold.

**The Witch Cult** (Dev mode: Debug actions → Re:Zero Authorities → *Witch Cult raid*)
- A hidden faction, always hostile, with no towns. Its people just walk in and attack: robed cultists with knives, zealots with guns and, in bigger raids, a **Sin Archbishop**.
- Archbishops carry a real Witch Factor (any sin with room for another bearer) and use its Authorities against you. Kill one and the factor is left behind in a box for that sin. The same goes for any outsider who dies holding a factor.
- Raids get likelier with every Witch Factor in your colony and with the Witch's scent. They can be turned off in Mod settings. Old saves get the faction added on load.
- Cultists and zealots wear the **Witch Cult robe** (floor length, red stitching, medallion) and the **Witch Cult hood** (tall and pointed, covering the whole face with red eye slits). You can strip them off the dead or tailor your own: robe 80 cloth (warm, light armour), hood 25 cloth (-15% social impact).

**Gluttony and the witchbeasts** (the Witch of Gluttony made them)
- Witchbeasts often can't bring themselves to hit a Gluttony bearer: 40% of a lesser beast's hits miss outright, 15% of a great beast's.
- *Command Witchbeast* (every Gluttony variant): lesser witchbeasts obey outright, up to 3 at once. The White Whale and the Black Serpent only once they're below half health, and only one great beast at a time. The Great Rabbit won't listen. If the bearer dies, the beasts go wild again.
- Eating a witchbeast with Bizarre Feast gives *devoured witchbeast*: speed, melee damage and toughness for a few days, more for bigger beasts. It also refills some mana. A Guiltylowe leaves its stealth behind for a while.

**Shaula** (once per game. Dev mode: Debug actions → Re:Zero Authorities → *Shaula arrives*)
- A witchbeast made by the Witch of Gluttony, shaped like a girl. She walks in and joins, sure that one of your colonists is her **Master**: the Return by Death holder if there is one, otherwise someone at random. She thinks the world of them.
- Very strong (4× carrying capacity, hits hard), but bad at melee (lower hit and dodge chance). She heals over time, and witchbeast mists and plagues don't touch her.
- **Hell's Snipe** is her weapon: needles of light in bursts of 4, range 45, high armor penetration. It's made from her mana: dropped, it fades, and a new one comes back to her hand.
- **Infinite Hell's Snipe**: 18 needles from a fan of magic circles rain onto every enemy in an area.
- **Crimson Scorpion**: she becomes a giant scorpion for about 2 hours (placeholder sprite). It has a carapace that turns most blows, pincers that cut, and a stinger that fires needles as fast as Hell's Snipe. Lost parts grow back, and torn-off parts burst into needles. Below half health it goes into *Attack Hue*: faster and harder-hitting.
  - **Shaula isn't in control.** It attacks whoever is nearest, colonists included, though its needles go for enemies first. You're asked to confirm before it starts.
  - If it's killed or downed, she shrinks into a **tiny scorpion** for good: a weak sting and nothing else.

**Meteors** (magic tools anyone can use. Dev mode: Debug actions → Re:Zero Authorities → *Spawn every meteor*, then click the map)
- Where they come from: exotic traders (always magic stones, often a Conversation Mirror, 40% chance of a rarer meteor), bulk-goods traders (stones, sometimes a mirror), ancient sites, item stashes and quest rewards (4% meteor, 16% stones), and Witch Cult raiders (mirrors and stones; archbishops sometimes something better). Both chances are in Mod settings.
- **Magic stones** run meteors. A caster can also use one to get 0.5 mana back.
- Small meteors are *carried*: use one and it becomes a health entry with its own buttons. *Take off* gives the item back, with its charges and registered owner.

| Meteor | What it does |
|---|---|
| Conversation Mirror | Carried: *Call through the mirror* opens comms with any faction you know, from anywhere. A Fabrication bench can copy one (300 silver, 25 gold, 4 magic stones, Crafting 10). |
| Star Staff | Melee spear. *Shario's starlight*: a 34-cell beam that burns everyone in line, blasts holes through walls and trees, and leaves people scalded. Costs 0.6 mana, or Od without a caster's Gate. Once a day. |
| Collar of Subservience | Fit on a prisoner, slave or downed pawn. Slower, −10% consciousness, no Divine Protections, spells cost +50%. Never joins a prison break, and a slave stays cowed. *Shock*: stun, small burn, ends any mental break. *Remove collar* gives it back. |
| Void Garb | Apparel (shell layer). *Weave shadows*: 3 hair-shadows fight for you for half a day. You take recoil from every wound they take and a big hit when one dies, and enough recoil kills. *Tear the garb* destroys it and stops it all. |
| Beast Protection Bracelet | Carried. When the wearer is badly hurt or downed with enemies near, it turns them into a beast: heals half their wounds, fills their mana, much stronger and faster, attacks on its own and ignores orders until things are calm. It binds to its first wearer. Anyone else gets a torn Gate and vomiting. |
| Cloak of Concealment | Apparel (shell layer). *Conceal*: invisible for an hour. Breaks if an enemy gets within 3 cells or you attack. Twice a day. |
| Broadcast meteor | Building (2×1), fuelled by magic stones. *Rally* (colony buff), *Calm* (ends non-violent breaks), *Call for aid* (3 stones: allies send fighters, every 10 days). |
| Fireball-spewing ring | "Kiss the ring" to wear it: 6 El Goa fireballs, then it crumbles. |
| Amplifying tube | Carried. Once a day: the next spell is ×5 (bolts, damage, healing, wider blasts) for ×2 mana. |
| Dull silver cup | Pour beer through it (from inventory or within 12 cells): a strong painkiller. It cures nothing. |
| Affinity pearl | Place it on someone to see their Gate's elements and strength. The first reading gives a caster a practice boost. |
| Protective meteor | Building. The walls, doors and floor of its room take 10% damage and nothing from fire, and fires inside go out. Doesn't work outdoors. |

**Enchanted Swords** (each exists once per world. Exotic traders 6%, ancient sites/stashes/rewards 1%, both in Mod settings. Dev: *Spawn every Enchanted Sword*)
- All of them want blood. Kill with one and the wielder gets *blood-fed blade* (+4). Go 5 days without a kill and it's *the blade's hunger* (−6); 10 days, *starving* (−14).

| Sword | What it does |
|---|---|
| Dragon Sword Reid (your sprites) | Indestructible. **Sheathed** it hits as a club. It only **draws itself** for a Sword Saint (the divine protection) facing a worthy foe: a Melee 15+ swordsman, another Enchanted Sword, a dragon form, the Black Serpent, the White Whale, or once the Sword Saint is below 45% health. Never for a Greed bearer. Drawn, it ignores armour and every damage-blocking power in the mod (Lion's Heart included), and the world holds its breath (camera shake, nearby enemies stunned). It won't go back in until it has cut something, and the sprite switches between sheathed and drawn. |
| Yang Sword Vollachia | It chooses its wielder. Anyone without a noble title (Baron+), the Sun's protection, Pride, or Social 10 with Intellectual 8 or Melee 10 is burned when they take it up. Wielded: big melee/dodge/speed boost, immune to fire, every hit adds *Yang flame* (burns the soul, lethal at 100%). *Throw*, and it comes straight back. *Sheathe in the sky* / *Draw from the sky*, from anywhere. Drains mana while out. |
| Fiend Sword Murasame | Cuts through armour. *Sever the point*: strips curses, collars, Gluttony/Demon bonds, rings, bites and soul links off someone, or cuts an enemy clean through. *Flying slash*: a 30-cell line through enemies and walls. Every swing has a price: exhaustion for Melee 12+, the lethal *Fiend's toll* for anyone else. |
| Dream Sword Masayume | +75% learning, +20% work speed. Every 5 days it eats a passion, unless the wielder has a burning passion for Melee. *Cut the instability* clears Witch Factor rejection, Od drain, shadow recoil, Yang flame, Gate damage, breakdowns and more. *Sheathe in a dream*; draw it only after recent sleep, or in enough pain. |
| Life Sword Zeam | Feed it mana (yours, or magic stones you carry). Charged hits mark the soul for about 2 hours. Anyone who dies marked can't come back (no Phoenix, Witch Factor revival or Sloth-finger escape), and Yang flame can't touch them. Extra damage to witchbeasts. |
| Curse Swords Aeon | Fast twin blades. Every hit drains the target's mana into you (more from witchbeasts). *Blades of light*: ignores armour, damage scales with your Gate, and burns mana every second. Short fights only. |

**Enemies that fight back** (Mod settings: *Enemies use magic and Authorities*, on by default)
- Hostile casters, Sin Archbishops, curse users and enemies holding a sword or meteor with a power now use them, about every 5 to 9 seconds each. Offensive spells and Authorities go at whoever they're fighting, self-buffs (Lion's Heart, Heart of Wrath, Dragon Form...) come out once a fight starts, healing when they're hurt, and Gluttony eats the names and memories of anyone who goes down. They won't cast a spell they can't afford or push their strain past 80%.
- Every caster now has a real mana pool (before, enemies cast for free).
- Witch Cult raids: cultists don't flee, have *cult fervour* (half pain, harder to stop), and 30–45% of them can cast. The Sin Archbishop is always a gifted caster, and a letter tells you which sin is coming.
- Counterplay: anyone an enemy Lust bearer turns into an animal is left wild, not on the enemy's side, and turns back when that bearer dies.

**Visual effects** (Mod settings: *Visual effects*: Full / Lighter / Off)
- Every move is drawn in code, live: shapes built each frame, layered with glow, so they move and follow their targets. Nothing is a flat sprite.
- **Unseen Hands**: shadow arms grow out of the bearer's shoulders, arc up and come down on the target. Hands open as they arrive, close into a fist on contact, and draw back. The arms writhe and smoke at the edges, with a rim of light in the variant's colour (violet, amber for the Witch's Hands). Each blow now lands when its hand arrives. Seize keeps its grip for the whole stun. Press Wound is an open, gentle hand. Crushing Weight and Press Down bring a palm the size of the area down on an arm, cracking the ground. The passive catch is a quick snatch. Whether they're visible still follows the *Unseen Hands* visibility setting.
- **Unseen Hands and Invisible Providence** look like the anime's: solid black arms with a crisp violet outline, a ragged violet glow crawling round the edge and violet flecks. They come from the bearer's shoulders and draw above everyone. Manifest Hands fans them out round the bearer, the cocoon wraps them round them, and Leap cups the bearer in them.
- **Envy** is the Witch of Envy's shadow, in the Return by Death colours. Tendrils rise from the bearer's shadow and impale. Shadow Heart is a hand reaching into the chest while the heart convulses. Devouring Shadow floods the ground with a pool that sprouts grasping hands. Shadow Veil folds hands around the bearer, and each blow it catches is a hand from their shadow. Watch Over rests a hand on the watched; hurt them, and a hand rises from their shadow to crush the attacker's heart. Each blow lands when the shadow arrives.
- **Judgment**: a pair of scales hangs over each accused, weighs, wobbles and settles. The guilty pan sinks red (a pillar of light comes down on them), the innocent pan sinks gold. The sentence falls when the scale settles.
- **Lion's Heart**: a gold clock face under the bearer with a hand that never moves; an attack that should have landed freezes in a ripple. **Little King**: every host has a dark, sickly lump beating in the chest, faster and brighter while it's beating for the holder.
- **Gluttony**: when a name is eaten, the jaws bite, then the eater raises a hand and licks it clean twice. The name hangs above them, coming apart letter by letter as the tongue passes.
- **Quasi-spirits** orbit their caster, wobbling in small circles of their own, dipping behind and coming round in front, trailing light. New ones spiral out from the caster.
- **Everything else**: magic circles (turning rune bands, a star, a bright heart) for spells and Authorities; element finishers (fire bursts and flames, ice, wind cuts, earth slams, Yin darkness); beams and chains; crescent slashes for the swords; Gluttony's jaws closing on whoever is eaten; black flames; auras on anyone buffed; and rings rolling out from area moves. Colours come from the spell's element or the Authority's sin.
- While someone channels a move, a circle gathers under them and motes stream in. Spell bolts and needles leave glowing trails.
- Performance: geometry is batched into a handful of draw calls a frame, only on the map you're looking at. *Lighter* drops the smoke and drifting motes. The effects never touch the game's random numbers.

**Witch Factor boxes**
- A black box for each sin (not Return by Death), worth 22,000 to 30,000 silver. Exotic traders (including modded ones) stock one 15% of the time. Ancient sites, item stashes and quest item rewards have a 2% chance of one. Both chances are in Mod settings.
- Use it to take in the factor. It didn't choose the user, so it's only compatible if their personality fits (see Compatibility). It can't be used if the sin already has as many bearers as it can have.

**Return by Death** (in place of Envy, whose real Authority is unknown)
- Being kidnapped (carried off the map by raiders) also forces a loop, if there's a checkpoint. Without one, they can be rescued as usual.
- When the holder (your colonist) dies, the camera closes in on the body, time slows to a stop and the world turns grey. Then the Witch's arms reach in from off-screen, trailing black smoke, and she whispers. *Return* loads the last checkpoint: the loading screen stays black with the arms still moving and the whisper still playing (no text, no mod list), then a pale flash and the return sound. *…let it end* breaks the loop for good. With no checkpoint yet, there's no return.
- Sounds: the Witch's call at death and on a broken taboo, *"I love you"* at the whisper, the return sound after loading, and the theme when there's no return. The cinematic and the sounds can each be turned off in Mod settings. The clips are from the anime: fine for your own game, but leave the `Sounds` folder out if you ever upload the mod.
- Checkpoints are set silently by the Witch, never during a fight, riding along with normal autosaves (default every 1–4 days). You're never told when.
- Carried back: 50% of skill XP earned since the checkpoint, about half a day of phantom pain from how they died, mood thoughts, stacking loop trauma, more of the Witch's scent, a *loop journal* of what happened, and research déjà vu (2× speed on projects they saw finished).
- The world repeats: last loop's incidents are queued again at the same times, with the same raid seeds. New random events are held back until the replay is over (setting).
- Witch's scent: the psychically sensitive dislike them, wild animals nearby may go manhunter, and a dark haze clings at high levels.
- Mental breaks: *Confession* (they go to their most trusted colonist to tell them; Satella's hand squeezes their heart, and may kill the listener) and *Forcing a reset* (when a lover, family member or close friend dies, or 3+ colonists die in a day, they go somewhere quiet to kill themselves; stop them by force).
- Sin bearers who die on the holder's map may leave their Witch Factor in the holder.
- Disabled automatically with the Multiplayer mod; optional in commitment mode.
- Dev mode → Debug actions → *Return by Death: status* shows exactly why a return is or isn't possible; *set checkpoint now* forces one. A failed return also writes the reason to Player.log.

**Compatibility** (all sins)
- A Witch Factor that chose its bearer (scenario, picked by personality, a Sloth finger) fits them, unless their traits are set against the sin (a Kind pawn with Lion's Heart). One that was taken (absorbed through Return by Death) fits only if their personality already fits the sin well (fit 3+, setting). The gene's stats show *Compatible* or *Incompatible (x% attuned)*.
- Using an incompatible Authority costs 50% more strain and builds *Witch Factor rejection*: pain, then lower consciousness and moving, then mental breaks. Every use can crush an organ from the inside, deeper rejection brings fits of psychotic wandering, and past 50% the factor starts rewriting them: they gain its sin's traits or lose the ones that oppose it. Overflowing rejection squeezes the heart.
- Every use also attunes them, faster with a fitting personality (about 40 uses at 100%). At 100% the factor becomes theirs, and they lose something they had: the trait that stood against it, any other trait, or a passion.
- Dev mode pawn button: toggle compatibility, attune now, or force a personality change.

All of this is tunable in Mod settings (permanence, overwrite mode, alias chance, host and finger limits, strain).

## Layout
| Path | What |
|---|---|
| `Defs/` | Sins, genes, abilities, hediffs, thoughts, damage types, strain, scenario part |
| `Source/Framework.cs` | SinDef, gene class, exclusivity, variant choice, strain API, settings |
| `Source/Strain.cs` | Strain recovery, ability strain-cost comp, strain gizmo |
| `Source/Patches.cs` | Harmony: keeps Witch Factors out of every genepack (modded extractors too), dev-mode pawn button |
| `Source/Greed.cs`, `Sloth.cs`, `Gluttony.cs` | Each sin's abilities, hediffs, library and windows |
| `Source/EnchantedSwords.cs` | The six Enchanted Swords, sheaths in the sky and in dreams, sword arts |
| `Source/Fx/` | Effects engine (FxCore), Unseen Hands (FxSloth), shared pieces (FxLibrary), which move gets what (FxCatalog) |
| `Source/AICasting.cs` | Enemy use of spells and Authorities |
| `Source/Perf.cs` | Per-tick snapshot of the world's pawns |
| `Source/Meteors.cs` | Meteors, magic stones, where they come from |
| `Source/WitchCult.cs`, `GluttonyBeasts.cs`, `Shaula.cs` | Witch Cult faction and raids; Gluttony and the witchbeasts; Shaula and the Crimson Scorpion |
| `Source/Starting.cs` | Scenario part, generated "Witch Factor Bearer" scenario, dev actions |
| `1.6/`, `1.7/` | Compiled DLL per game version (LoadFolders.xml picks one) |

## For later phases
Give any AbilityDef an Authority cost:
```xml
<comps>
  <li Class="ReZeroAuthorities.CompProperties_AbilityAuthorityStrain">
    <strain>0.2</strain>
    <variant>RZ_WF_Greed_LionsHeart</variant> <!-- optional: applies that variant's strainGainFactor -->
  </li>
</comps>
```
Attach abilities to a variant with `<abilities>` on its GeneDef.
