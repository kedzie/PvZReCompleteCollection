<div align="center">

# Complete Collection 2

**99 new plants and 27 hypnotized zombie cards for *Plants vs. Zombies Replanted*,**
**rebuilt from PvZ2 art, animation, sound and data.**

![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3%2B-8a2be2) ![Plants](https://img.shields.io/badge/plants-99-2ea043) ![Zombie cards](https://img.shields.io/badge/zombie%20cards-27-d29922) ![Game](https://img.shields.io/badge/PvZ-Replanted-blue)

</div>

---

## What it is

Complete Collection 2 (CC2) is a [MelonLoader](https://melonwiki.xyz) mod that adds PvZ2 plants to Replanted and wires them into the game's own mechanics: they cost sun, recharge from the seed bank, show up in the almanac, drop from conveyor belts, get chewed by zombies, and respect the Versus rules. Nothing is faked with overlays; the plants are real `Plant` objects with their own behaviour code.

- **Frame-accurate animation.** Every plant is composited from the original PvZ2 PAM animation, at PvZ2's own 30 fps.
- **Real PvZ2 sounds,** baked into the animations as events, so they follow the game's speed setting.
- **Plant Food: plant the same plant twice.** See below.
- **PvZ2 numbers** (cost, health, damage, rates) ported wherever Replanted has an equivalent.
- **Vasebreaker:** seed vases can hold custom plants and hypnotized zombie cards.
- **Hypnotized zombie cards:** plant a zombie that fights for you, from a Basic Zombie to a Giga Gargantuar, Zomboni, Bobsled Team, Yeti and the Zombotany crew.
- **Conveyor-belt support:** on belt levels (the Dr. Zomboss fight included) the belt also drops custom plants and zombie cards, and a **Belt speed** setting makes every belt level hand you plants up to 100x faster.
- **Matching seed packets:** every plant's packet is its PvZ2 art on the game's own Bloom & Doom card, the same card the Versus zombie packets use.

It runs next to the original *Complete Collection* mod (separate assembly and namespace).

## Plant Food: plant it twice

**Plant the same plant again, on top of itself.** There is no Plant Food pickup, counter or button, and zombies do not drop it.

- The second planting costs its normal sun and recharge. It works with mouse and controller.
- Click-to-fire plants on a controller (Coconut Cannon, Magnifying Grass, Banana Launcher, Missile Toe): the shot comes first. A loaded one fires even with its own seed in hand; that seed is Plant Food only while it reloads. Another seed that fits on the tile is planted as usual.
- Nuts: planting on a **cracked** nut repairs it first. Plant on a **healthy** one to get its Plant Food.
- Peapod (up to 5) and Ultomato (up to 3) stack first: each extra planting makes them stronger. **One more planting on a full stack is their Plant Food:** Peapod fires five giant peas (400 each); Ultomato explodes (1800 to every zombie) and is gone.
- No Plant Food: Tumbleweed, Gold Bloom, Chilly Pepper, Bombegranate, Hurrikale, Thyme Warp, Puffball, Boingsetta, Zoybean Pod, Grapeshot, E.M.Peach, Perfume-shroom, Lava Guava, Pea Vine, Solar Tomato, Heath Seeker, and the four plants of the original Complete Collection.

**The newest 15** (their Plant Food uses their own shots, with no special art yet): Toadstool eats up to four zombies at once; Caulipower tosses five off the lawn; Rotobaga fires four big volleys; Red Stinger and Goo Peashooter pour out a stream; Imp Pear turns five zombies into Imps; Parsnip cuts and throws back three tiles; Strawburst drops a strawberry on every zombie; Electric Currant doubles its shock; Shrinking Violet shrinks the whole lawn; Turkey-pult throws six turkeys; Meteor Flower calls three great meteors; Electric Peel throws a huge peel down the lane.

## Zen Garden (new in 1.36)

**Grow the new plants in your Zen Garden.** Zombies now drop extra presents holding them: water and fertilize the sprout like any other, admire it, and sell it to Crazy Dave.

- Custom presents are a **bonus** on top of the game's own, from any level. They never take the place of a normal present and never count towards the collection achievement.
- **More presents:** both kinds have a multiplier (1 to 100). **Help collect all** (on by default) swaps a plant you already own, in one of the game's presents, for one you are missing from that area.
- Settings are in `Mods/CoreLib/ZenGarden.cfg`, or on the CoreLib page of the BloomEngine menu.
- Your save stays safe: it only ever holds a Marigold for a custom pot, and `Mods/CoreLib/ZenGardenPlants.txt` remembers which plant it is. Keep that file. Without the mod, you have a Marigold.
- As in the base game, presents only drop once Adventure is finished and the main garden has room.

## The plants

| Plant | Sun | What it does |
|---|---:|---|
| **A.K.E.E.** | 175 | Lobs a seed that bounces from zombie to zombie: 60, 50, 40, then 30 damage. |
| **Aloe** | 75 | Heals the hurt plant right next to her, on her right, every 5 seconds. |
| **Apple Mortar** | 250 | Lobs an apple core into each of three lanes every 2 seconds: 30 damage and a short stun. |
| **Bamboo Spartan** | 175 | Spear jabs that hit every zombie in reach; his shield soaks 1400 damage, and without it he hits much harder. |
| **Banana Launcher** | 500 | Tap it, then tap any tile: a giant banana does 1200 damage. Takes 20 seconds to fire again. |
| **Blockoli** | 150 | A 6000-health block that slams the zombies in 3 lanes (95 damage, 3 second stun), then cools down for 13 seconds. |
| **Boingsetta** | 150 | Slams the ground: shatters graves, bounces zombies back and chills them. |
| **Bombegranate** | 150 | Explodes at once, destroying every zombie in a 3x3 area, and leaves nine seed clusters that go off (200 damage) under the first zombie to step on them. You can plant on top of the seeds. |
| **Boomberry** | 225 | Lobs an exploding berry at the last zombie of her lane: 90 damage (more with other Boomberries), splash and a short stun. |
| **Bowling Bulb** | 200 | Rolls bulbs of three sizes (40, 120 and 180 damage) that ricochet between zombies and across lanes. |
| **Buttercup** | 25 | Butters the zombies that reach her (100 damage, 8 second stun) and leaves a puddle that does it again. |
| **Caulipower** | 250 | Every 12 seconds turns a random zombie anywhere on the lawn to your side. |
| **Celery Stalker** | 50 | Hides so zombies walk past, pops up to strike, burrows back down. |
| **Chard Guard** | 75 | Lies in wait, then springs up and shoves a zombie of his lane back, even a Gargantuar. Three springs, then a plain wall. |
| **Chili Bean** | 50 | When a zombie eats him it is stunned and destroyed, and the zombies behind it are stunned for 7.5 seconds. |
| **Chilly Pepper** | 125 | Freezes every zombie in its lane, chills the next lanes, hurts the nearby ones. |
| **Citron** | 350 | Charges for seven seconds, then fires a powerful plasma ball down the lane. |
| **Coconut Cannon** | 400 | Tap him to fire a coconut down the lane: 900 damage to the first zombie, 300 around it. |
| **Cold Snapdragon** | 150 | Frost breath over 2 tiles in 3 lanes: damages and chills. |
| **Corn-fetti Popper** | 175 | Fires a corn cob that goes through every zombie in its lane. |
| **Dandelion** | 275 | Floats exploding seeds into her lane and the lanes beside it, taking turns. |
| **Dartichoke** | 225 | Fires 75-damage darts down her lane (30% critical, 225), six at a time, then reloads for 3 seconds. |
| **Devour Bloom** | 125 | Gobbles up the zombies that walk over it; zombies too big to eat only take damage. |
| **Dusk Lobber** | 150 | Lobs thorn bulbs that splash the zombies around the target. |
| **E.M.Peach** | 25 | Instant. Stuns the mechanical zombies around it for 10 seconds, longer if they are chilled. |
| **Electric Blueberry** | 150 | Every 12 seconds a thundercloud strikes a random zombie. |
| **Electric Currant** | 150 | Zaps and shoves back zombies on it. Two in the same row or column make an electric fence. |
| **Electric Peashooter** | 200 | Electro balls that pass through every zombie in the lane and fork lightning into the lanes above and below. |
| **Electric Peel** | 125 | Throws his peel four tiles out and back, hitting everything both ways. |
| **Endurian** | 100 | Jabs back at any zombie touching him; the more damage he has taken, the stronger he gets. |
| **Explode-o-nut** | 50 | A tough wall that explodes when it is destroyed. |
| **Fire Peashooter** | 175 | Flaming peas, immune to frost. |
| **Ghost Pepper** | 75 | Haunts the zombies near her in her lane for 30 damage every half second, then explodes for 450 damage in a 3x3 area. |
| **Gold Bloom** | 0 | Three bursts of sun, 225 in all. |
| **Goo Peashooter** | 125 | Peas that poison and slow; the poison stacks. |
| **Grapeshot** | 150 | Instant. A Cherry Bomb blast, then eight grapes ricochet around the lawn. |
| **Grimrose** | 75 | Drags the toughest zombie of its lane under the lawn for good (a Gargantuar only gets hurt), then withers away. |
| **Guacodile** | 125 | Spits avocado pits; when something attacks it, it leaps and a chewing crocodile runs down the lane through everything. |
| **Hammeruit** | 200 | Smashes the zombies in 3 lanes for 150 damage; the longer it waits, the harder it hits (up to 300). |
| **Headbutter Lettuce** | 175 | Bashes the zombies in front of and behind him, and sometimes butters them. |
| **Heath Seeker** | 125 | One use: 560 damage to the toughest zombie, then nine homing darts. |
| **Hocus Crocus** | 200 | Teleports the zombie closest to your house back to the far end of the lawn. |
| **Homing Thistle** | 250 | Fires a seeking spike (40 damage) at the zombie nearest your house, in any lane. |
| **Hot Date** | 175 | A tough wall that lures zombies over from the next lanes, and explodes into a lane of fire when it is eaten. |
| **Hurrikale** | 100 | A gust that blows every zombie of the lane back five tiles and chills it, and blows balloons away. |
| **Iceweed** | 150 | Hurts and slows zombies that walk over it. Cannot be eaten. |
| **Imp Pear** | 0 | Free. The zombie that bites it becomes an Imp. |
| **Infi-nut** | 75 | A wall-nut hologram: chewed down, it flickers out and leaves its projector, then is back at full health 15 seconds later; it also heals itself after 15 quiet seconds. |
| **Jack O' Lantern** | 225 | Breathes a long flame while zombies are in reach, on a fuel tank that refills while it rests. |
| **Kiwi Beast** | 175 | Stomps every zombie around her every 2 seconds, and grows (bigger area, more damage) as she takes damage. |
| **Laser Bean** | 200 | A beam through every zombie of its lane, 40 damage each. |
| **Lava Guava** | 75 | Erupts when a zombie touches him (200 damage in a 3x3 area), then is a lava pool that burns his tile for 12 seconds. |
| **Lemon-Aid** | 150 | Makes sun and heals the most hurt plant in its lane. |
| **Lightning Reed** | 125 | Zaps the nearest zombie of three lanes, and the lightning arcs to three more. |
| **Magnifying Grass** | 50 | Tap it to fire a 550 damage bolt. Each shot costs 50 sun. |
| **Mega Gatling Pea** | 400 | A stream of four peas per volley, and now and then a giant pea. |
| **Meteor Flower** | 250 | Calls two meteors down anywhere on the lawn; each leaves a molten pool. |
| **Missile Toe** | 500 | Tap her, then tap a tile: 1200 damage and a long chill in a 3x3 area. |
| **Nightshade** | 75 | Whirls its petals at the zombies right in front of it for a heavy blow (200) every 4 seconds, three times in all. |
| **Parsnip** | 150 | Snips the zombie in front. When nearly eaten, charges down the lane. |
| **Pea Vine** | 150 | Planted on top of another plant: lashes out two vine-wrapped peas per volley. |
| **Peanut** | 150 | A Wall-nut that fires two peas. |
| **Peapod** | 125 | Shoots peas; plant him on himself again to grow up to five heads, then once more for five giant peas. |
| **Pepperpult** | 200 | Lobs peppers that splash the zombies around the target. |
| **Perfume-shroom** | 150 | Instant. Calls up a helper zombie that fights for you for a while. |
| **Phat Beet** | 150 | Thumps every zombie around it, sometimes with a critical beat. |
| **Primal Peashooter** | 175 | Slow, hard-hitting rock peas that can knock zombies back. |
| **Primal Potato Mine** | 50 | A fast-arming mine with a large blast radius. |
| **Primal Sunflower** | 75 | More sun than a regular Sunflower. |
| **Primal Wall-nut** | 75 | A cheap wall that shows its wear as it takes damage, and survives a Gargantuar smash. |
| **Puffball** | 150 | Bursts when planted: stuns the zombies of three columns for 3 seconds and poisons them (50 damage a second, stacking, past armor). |
| **Red Stinger** | 150 | Back columns: two strong shots. Middle: one weak shot, tougher. Front: no shot, very tough. |
| **Rotobaga** | 150 | Shoots diagonally in four directions. |
| **Sakura** | 175 | Slices one zombie in her 3x3 area at a time, ignoring armor. |
| **Scorchoak** | 150 | A tough wall that turns passing peas into fire peas, sets Tumbleweed alight, and burns nearby zombies once lit. |
| **Shrinking Violet** | 50 | Shrinks the zombies in a 3x3 to half health. Imps vanish. |
| **Sling Pea** | 125 | Lobs five peas at the five zombies nearest your house (20 damage, 5 splash). |
| **Snap Pea** | 200 | Burrows under a zombie and swallows it, then spits its head at the next one. |
| **Snapdragon** | 150 | Fire breath over 2 tiles in 3 lanes. |
| **Solar Tomato** | 100 | Stuns the zombies in a 3x3 for 8 seconds; each one drops 50 sun. |
| **Sourshot** | 150 | Spits two lemons per volley that can knock zombies back. |
| **Spring Bean** | 50 | Bounces a zombie back (or into the water), naps for 10 seconds, and does it again. |
| **Stallia** | 0 | Slows every zombie in a 3x3 area for 12 seconds when a zombie bites her. |
| **Strawburst** | 400 | Tap to lob his berry. The longer it grows, the bigger the burst: 200, 400, 900. |
| **Stunion** | 25 | Stalls the zombies in front of him when one gets close, then is spent. |
| **Sun Bean** | 50 | A zombie that eats him drops 1 sun for every 5 damage it takes afterwards (up to 300 sun). |
| **Sweet Potato** | 150 | A tough wall that lures zombies over from the next lanes. |
| **Sweetheart Snare** | 175 | Slows and pricks the zombies that walk over her; cannot be eaten or flattened. |
| **Thorn Whip** | 175 | Whips everything in the two tiles ahead and can stun; hurts whatever eats it. |
| **Thyme Warp** | 100 | Sends every zombie back to the start of the lawn at full health and holds them there for about 8 seconds. |
| **Toadstool** | 200 | Pulls a zombie in with his tongue and eats it for 50 sun. Chews for 30 seconds. |
| **Tumbleweed** | 50 | Launches itself down the lane, bouncing diagonally between zombies; every zombie he hits takes damage and has a 60% chance to be knocked back. Through a Torchwood he catches fire, hits harder and splashes, and may toss a zombie right off the lawn or stun it. |
| **Turkey-pult** | 150 | Lobs a turkey that pecks its way down the lane. |
| **Ultomato** | 250 | A 2 second beam on the first zombie of its lane. Plant it on itself twice more to grow it (350, 750, 1600 damage); once more and it explodes. |
| **Vamporcini** | 100 | A tough wall that drains health from the zombies around it, then naps. |
| **Volt Snapdragon** | 200 | An electric beam that grows stronger the longer it holds a zombie, with chain lightning. |
| **Wasabi Whip** | 150 | Whips the nearest zombie two squares behind her (or ahead of her) over and over. |
| **Znake Lily** | 200 | Its tornado turns a zombie ahead into one that fights for you. |
| **Zoybean Pod** | 200 | Grows a pod that keeps releasing zombies that fight for you: usually a regular one, rarely a Gargantuar. |

Coconut Cannon and Missile Toe fire when you tap them, with a mouse or a controller. In co-op the game lets only one player fire Missile Toe's targeted shot, as it does for the Cob Cannon.

The nuts (Primal Wall-nut, Explode-o-nut, Peanut, Endurian, Infi-nut) count as nuts for Ladder Zombies, as a Wall-nut does.

## Zombie cards

Plant a hypnotized zombie that walks right and fights for you, exactly like one that ate a Hypno-shroom:
Basic, Flag, Imp, Conehead, Buckethead, Screen Door, Newspaper, Pole Vaulter, Jack-in-the-Box, Ladder, Pogo, Dancing, Football, Gargantuar, Giga Gargantuar, Zomboni, Bobsled Team, Snorkel, Dolphin Rider, Yeti, and the Zombotany set (Peashooter, Wall-nut, Tall-nut, Jalapeno, Squash, Gatling Pea).

### Dr. Zomboss (new in 1.35, experimental)

**Bring in your own Dr. Zomboss** for 1000 sun (3 minute recharge). His Zombot arrives at the left edge of the lawn, wherever you plant the card, and attacks to the right. He drops hypnotized zombies, rolls fireballs and iceballs through the enemy and drops his RV on the thickest crowd. He stays for three minutes, or until the zombies bring him down (8000 health).

- Enemy zombies bite his face when it is down and his feet otherwise.
- Your hypnotized zombies can now hurt the enemy Zomboss the same way, and on the Zomboss fight yours goes head to head with his.
- Only one of yours at a time. Not in Versus, and never in a vase.
- A rare conveyor-belt drop (2%): change `ZombossChance` in `Mods/CoreLib/ConveyorBelt.cfg`, or "Belt: Zomboss (%)" in the BloomEngine menu. 0 turns it off.
- He is new and can still glitch: now and then he freezes or is drawn with parts missing until he leaves.

With [VersusPlus](https://gamebanana.com/mods/713795) installed, several cards use its card art; without it they borrow the closest native picture.

## Install

1. Install [MelonLoader](https://melonwiki.xyz) **0.7.3 or newer** into *PvZ Replanted*.
2. Download the latest release zip and extract it into the game's `Mods` folder, overwriting when asked. It contains:
   - `CompleteCollection2.dll` and the `CompleteCollection/` asset bundles
   - `PvZReCoreLib.dll`, the library CC2 is built on (**required**, and the matching version is in the zip)
   - `CoreLib/ConveyorBelt.cfg`, the belt settings (overwriting it resets them; skip it when updating if you changed it)
3. Start the game. The plants appear in the seed chooser and the almanac.

### Using the original Complete Collection too? Install CC2 OVER it

1. Install the original *Complete Collection* mod **first**.
2. **Then** extract CC2 into the same `Mods` folder and choose **Replace / overwrite all**.

CC2 comes with the **latest `PvZReCoreLib.dll`**, and that has to be the one left in your `Mods` folder; the original mod uses an older one. If you install or update the original later, **extract CC2 again on top**. Keep only one `PvZReCoreLib.dll` in `Mods`.

The original mod is **not needed**: install it only if you want its four plants.

**Fixed in 1.35** (thank you to daugis and dino9 for reporting it): releases up to 1.34 only loaded their plants when the original mod was installed too. Without it there were no new plants, or the second seed page would not open. Update to 1.35; if you have to stay on an older one, install the original mod first, then CC2, and make sure `pvzegyptianbundle` and `pvzmintbundle` are in `Mods/CompleteCollection/` (the original zip puts them in the wrong folder).

The zip is large (about 1 GB) because every plant carries its full animation frames.

**Optional:** BloomEngine (by PalmForest) adds an in-game menu page for the belt settings. Note that VersusPlus *requires* BloomEngine; if you run VersusPlus, install BloomEngine too, or the game will lag badly.

## Branches

| Branch | Purpose |
|---|---|
| `dev` | The standalone **Complete Collection 2** build: the release zips are built from here. It is `master` plus one commit that renames the namespace and assembly so it can run beside the original mod. |
| `master` | The same code in the original *Complete Collection* namespace, kept compatible with the upstream project. |

## Building

Requires the .NET 6 SDK, a MelonLoader-installed copy of the game, and a built [PvZReCoreLib](https://github.com/kedzie/PvZReCoreLib). Adjust the `HintPath`s in `PvZCompleteCollection.csproj` to your install, then:

```
dotnet build -c Release
```

The asset bundles are produced separately from the ripped PvZ2 assets and are not part of this repository.

## Credits

- **Draco9990**: the original *Complete Collection* and *PvZReCoreLib*, which this project is built on.
- **VersusPlus** by CougatDaCube: zombie card pictures (read from the player's own install; nothing is shipped).
- **BloomEngine** by PalmForest: the optional in-game menu.
- Plant art, animation and sound are taken from *Plants vs. Zombies 2*.

*Not affiliated with, or endorsed by, EA or PopCap. Plants vs. Zombies is a trademark of Electronic Arts Inc.*
