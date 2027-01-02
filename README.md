# Chop Chop Meow

An isometric woodland survival and production prototype.
Gather nearby materials, build a small settlement, craft parts and tools, pack steel tools into crates and sell them, then hire workers to automate resource gathering and furnace work.
Play alone or with up to three friends at home or over the internet.

The world is rendered in 3D with low-poly models under an orthographic isometric camera: natural woodland, modern DIY buildings and readable silhouettes.
Item and building icons are rendered from the same models, and the menu and panel glyphs are drawn icons.

## Run on Linux

From the project directory:

```sh
./build.py play
```

`play` exports the optimized release build into `build/play/` and runs it, so every launch first spends a little
time exporting.
The game's log says which build runs: `Build: optimized release export`.
The checks, `editor`, `icons` and `tools/environment_review.py` run the debug build from the project folder.

The launcher keeps Godot 4.7.2 .NET, .NET 10, import files, export templates and build output under `.tools/`
and `build/`.
First-time setup downloads missing tools and needs internet access.
To use an installed Godot 4.7.2 .NET binary, set `GODOT_BIN=/path/to/godot`.

Interactive play needs a Vulkan-capable graphics driver.
The project uses Godot's Forward+ renderer, which picks a discrete GPU over an integrated one by itself.

### Launcher commands

```sh
./build.py play     # export the optimized release build and run it
./build.py setup    # prepare local tools, compile C#, and import assets
./build.py editor   # open the Godot editor
./build.py check    # run every check: C# and Python types and format, the docs' code names, then all tests
./build.py test     # run only the tests
./build.py build    # check, export, package, and smoke-test the extracted Linux bundle
./build.py icons    # re-render item and building icons from their models (opens a window)
./build.py record build/recordings/out.avi -- --showcase --frames 120  # record the game to a movie at 60 frames a second
```

### Release bundle

`build` also produces `build/ChopChopMeow-linux-x86_64.tar.gz`.
Extract it and run `ChopChopMeow/ChopChopMeow.x86_64`; keep the adjacent `.pck` and runtime folder together.

The bundle includes the .NET runtime and does not need the SDK.
The extracted bundle is smoke-tested without the development SDK in its environment.

### Developer review options

Play accepts Godot arguments after `--`:

| Option | Effect |
| --- | --- |
| `--showcase` | Load a populated review fixture instead of a fresh game |
| `--showcase --valley-deer browse` | Watch a deer browse a berry bush near camp. Use `slope` to see a deer descend, `climb` to see one climb back up, `hoofprints` to see the browsed bush the next morning, or `wolves` and `fewer-wolves` for the two wolf populations. |
| `--showcase --valley-deer hunt` | Try the loaded shotgun on a valley deer on open ground. Use `flee`, `kick`, `charge` or `impale` to approach a deer and see how it reacts. Add `--deer-auto` to start the encounter for a recording. Use `targeting` to inspect or swing at a deer in front of a worker in first person. |
| `--showcase --valley-deer wolf-hunt` | Follow a wolf's last bite and the deer's fall. Use `wolf-feeding` or `wolf-guard` to watch a wolf feed on or defend a deer the player shot. Use `wolf-eaten` to inspect an empty carcass. |
| `--showcase --valley-deer wolf-recovery --deer-auto` | Load a scratch settlement with five downed deer, recover meat from one carcass, and watch it clear at dawn. Add `--deer-follow-visitor` to follow the deer entering on the freed route. |
| `--showcase --wolves` | Add a night ambush to that fixture |
| `--showcase --food-effects` | Show all four food effects under the needs plate, with second laps on health and hunger |
| `--showcase --lunch` | Show the crew at lunch with the worker overview open |
| `--showcase --idle` | Show the crew with their jobs taken off, sitting at a campfire that has no wood and burns while they sit |
| `--showcase --campfire-music trio` | Show idle workers playing guitar, harmonica and drum at the same campfire, with a listener. Use `guitar`, `guitar-perch`, `harmonica` or `drum` to see one worker get ready to play alone. Add `--campfire-visit` to include the worker's wait before the first solo |
| `--showcase --tools` | Show the camp's tool station; `--panel` opens its page, and `--filters` opens its filter window too |
| `--showcase --strike` | Show the unpaid crew holding protest signs |
| `--showcase --goal-popup` | Reach the bench in the default fixture, with no goods sold yet, so **A start** pops up as completed and then **Road to riches** as new |
| `--showcase --diary` | Show the player on the lake's shore beside its floating page, with a page lying on the ground and three finds in the diary, two of their days unread; `--diary-fall` drops that page off the oak beside them a second in instead, `--panel` opens the Diary, `--diary-day 45` opens that day large, `--diary-find` shows the pop-up of a page found in leaves and `--diary-first` leaves the diary empty and no page on the ground, so the next find is the first |
| `--showcase --firebugs` | Show a night meadow with three nettles, a tool station holding a bug net, firebugs hovering round a player who carries a bug net, and one firebug darting off; `--day-phase 0.3` shows the nettles by day, and `--chase` has the player run the firebugs down and net them |
| `--showcase --rats clearing` | Follow a burrow beside an open berry pile and a covered chest, or use `forest` beside trees without exposed food. `--rat-nights 3` runs three complete nights first, `--rat-seconds` advances into the current night, and `--rat-daylight` shows the morning instead. |
| `--showcase --owls forest` | Watch owls hunt rats beside an exposed berry pile, or use `clearing` to see the same starting burrows and food with the trees cleared. `--owl-nights 4` runs four nights and logs the rat and berry counts. `--owl-seconds` starts the camera partway into the first night. |
| `--showcase --trees`, `--bushes` | Show an oak, spruce and birch, or the berry bushes in their five stages with plain bushes, stumps, a tree about to fall and a shovel to dig with |
| `--showcase --berry-planting growing` | Show a controlled planting fixture. Use `hole`, `first-fruit`, `harvest`, `regrown`, `worker`, `delivery`, `deer`, `hoofprints`, `winter` or `winter-first-fruit` to see the other stages |
| `--showcase --mine` | Open mine with an excavating crew. Choose the cliff with `--mine-ore`, elapsed work with `--mine-seconds`, Wood in Supply with `--mine-supply`, an exterior view with `--mine-exterior`, or a nearby Trading post with `--mine-trade`. Add `--mine-cave-in --panel` to start with two supports fitted and the crew waiting at 15 m. The first two unsupported sections opened in this fixture collapse. Use `--mine-cave-in impact` to start the first fall, `waiting` to show the relief crew waiting for Wood at 10 m, `resupply` to deliver three Wood, or `repeat` to trigger a second fall during clearing. |
| `--showcase --mine --mine-steel-support delivery` | At the timber limit with two available workers and a staged Steel beam. Choose `supply`, `fitting` or `fitted` for the crew, `manual` or `manual-fitting` for the player, `goal`, `metalworking` or `schematics` for the unlock screens, and `recovery` for a cave-in taking a fitted beam. Use `supply-placement` to try building beside the approach or `legacy-supply` to see a delivery past a Stone furnace. |
| `--showcase --environment-review coast` | Fixed daylight view of `coast`, `lake`, `forest`, `terrain`, `den`, `mine` (with `--mine-ore iron`) or `cave`, the cave's mouth with nothing standing in front of it; add `--review-fog` for fog, `--day-phase 0.5` for another time of day, and `--zoom`, `--camera-turn` and `--camera-pitch` for another view |
| `--showcase --environment-review map` | Overhead render of the whole valley with the caves, the cave's mouth and the wolf den mouths |
| `--showcase --cave-play entrance` | Start in front of X1 with a lit torch. In place of `entrance`: `room` for the campfire room, `diary`, `far`, `dead1`, `dead2`, `den1` to `den5` for the low passage before a den's crawl, `crawl1` to `crawl5` for a spot in the crawl two and a half metres from the den, `salt` for the largest saltpeter deposit or `salt5` for the sixth largest, the number of a place on the cave's map, or `t6:22` for 22 metres along passage 6. `--unlit` puts the torch out, `--cave-lantern` gives a full lantern in hand in place of the torch, `--day-phase 0.3` sets the time of day as a share of the day after 6:00, `--cave-build` adds wood, stone and planks to build with, `--cave-walk` walks the player on along their passage, `--zoom`, `--camera-turn` and `--camera-pitch` set the valley camera's view of them, `--cave-survey <folder>` stands the player every two metres along every passage and lists how brightly their light shows the floor, with a picture of each stand, `--cave-tour <folder>` walks every passage end to end both ways, down its middle and near each wall, by holding the movement keys and lists every place the player stops, with a picture of each (`--cave-tour-only 11:1:0.5` walks only passage 11 backward near one wall, `--cave-tour-hitch 120` holds up every frame by 120 ms), `--cave-lit` lights the whole cave evenly, `--cave-facing 90` turns the player |
| `--showcase --cave-play roost1` | Start at the campfire room's bat roost. `roost2` starts at the inland bat roost. Add `--cave-first-person --cave-look-up 65` to look up at the ceiling from the player's eyes. `--bat-nights 8` runs eight dawns before opening the view and reports the valley's bat population and new saltpeter deposits at each dawn. `--bat-logged` clears its trees before the first of those dawns. `--cave-play salt-new` starts beside the last new deposit with a pickaxe. |
| `--showcase --cave-blockage` | Start before the skeleton with a pickaxe and lit lantern. Use `--unlit` to see only the light from outside. Choose the stock with `--blockage-remaining` or hold the mining control automatically with `--blockage-mine` |
| `--showcase --badlands-entrance 1` | Start one metre outside the cleared far cave mouth. Set the distance with the number, `--badlands-across` to stand to one side, and `--zoom`, `--camera-turn` or `--camera-pitch` to inspect the steppe from another angle, or `--badlands-first-person` to look out from the mouth. Add `--badlands-overview` with `--zoom .039 --camera-turn -45 --camera-pitch 79` to see the whole region from above |
| `--showcase --geological-survey order` | Open Land ownership in the Badlands to try a paid survey and a claim purchase with fixture coins. Use `--geological-survey report` to add a published report in Valley Zone 1, or `cabin`, `tent` or `danger` to play a visit from the clearing with shorter days and an example surcharge. The tent fixture supplies a campfire, and both tent fixtures stage one wolf. |
| `--showcase --geological-survey geologist` | Inspect the visiting geologist at the tent. Add `--wolf-chase` to follow him as two wolves approach at dusk. Use `--zoom`, `--camera-turn` and `--camera-pitch` to change the view. |
| `--showcase --blast camp` | Start by a camp with a lit explosive charge. `--blast campfire` starts by a campfire with a worker on every seat, and wolves near it at dusk. `--blast den` starts at the mouth of the den `--den 2` numbers. `--den-down 2` has that den brought down already, in any scene. `--fuse 3` sets the seconds left, `--strike` starts with the charge unlit and has the player squat by it and light it with flint and steel, `--panel` opens the charge's panel and `--blast-near` stands the player in reach |
| `--showcase --world-map valley` | Draw half of the whole world from straight above with the interface hidden: `valley` or `badlands`, at the same scale and under the same line across. |
| `--showcase --cave-remains` | Inspect the cave skeleton, loose bones and skull at the game camera |
| `--screenshot /absolute/path.png` | Capture the running view after startup and exit |
| `--showcase --neighbor` | Show a second player working at the bench |
| `--showcase --brickwork` | Make stone bricks beside a brick pile. Add `--panel` for both bench output slots or `--brickwork-worker` for a worker cutting. `--bench-recipe black_powder` or `--bench-recipe explosive_charge` has the worker make that at the bench instead, with a mortar slotted. |
| `--showcase --pier open` | Show the finished Pier with three boats. Use `dock` to start beside one boat, `marked`, `delivering` or `supplied` for Pier construction, `keel`, `planking` or `launch` to watch the hull take shape, and `row`, `reverse`, `turn` or `passenger` to see the crew afloat. Add `--pier-low-tide` to expose the footings. |
| `--showcase --workshop open` | Show the Workshop and its receiving shelf. Use `steam-engine` for a player assembling a Steam engine with the book read and shelf stocked, or `engine-outside` for a close look at the finished engine. Use `site` for the building plans, or `frame`, `fitting`, `checkout`, `blocked` or `outside` for the mine cart demo at that step. Use `run` to watch the player assemble the chassis, fit the hopper and push out the cart, `worker` for a Skilled worker doing the same, or `haul` for a worker supplying the player from a chest. Add `--panel` to show the Workshop page, `--workshop-turn 0` through `3` to turn the site and `--workshop-pitch` to look from above or from the side. |
| `--showcase --grain-mill` | Start beside a built Grain mill with the Steam technology read milestone and supplies nearby. Add `--grain-mill-powered` to start with one load, one Coal and 4 L of water in the fitted mill. |
| `--showcase --ferry shore` | Bring a crew in on the ferry off the open shore. Use `pier` for the same at a Pier's end, `shore-dusk` or `pier-dusk` to send a crew home, `shore-cart` or `pier-cart` for a trade cart's trip, and `wade` to walk the player along the flooded beach. Add `--ferry-crew 12` to set the crew and `--ferry-low-tide` to uncover the beach. |
| `--showcase --surface-crossing 0.67` | Cross a ledge of the given height in metres. Use a negative height to go down, `--surface-angle 30` to cross it diagonally, `--surface-stop` to let go on commitment, or `--surface-manual` to control the walker. Add `--surface-wolf` for a wolf at dusk hunting the player on the far side. Set its distance from the ledge in metres with `--surface-wolf-start`. |
| `--showcase --mountain-stairs marked\|carved\|supplied\|built` | Show the stages of a stair segment, or two completed segments. Add `--panel` to show the first segment’s page |
| `--showcase --volcano-crater approach\|route\|built\|summit\|quarry` | Start below the peak, walk the finished stairs, see the whole face, or stand beside the Sulfur deposits. With `route`, use `--climb` for a guided ascent or `--flight 12` to start partway up. With `built`, use `--flights 0` to see the untouched mountain or a count up to 26 to see construction. Use `marked`, `carved`, `supplied` or `fitted` with `--panel` to inspect the first segment. With `quarry`, use `--panel` for the crew and output, `--quarry-haul` for a loaded worker on the middle traverse, or `--quarry-delivery` for the valley chest. Add `--quarry-solo` to the delivery to stage one miner in the valley and see two deliveries from that miner. Use `--gather-sulfur` to gather both hand deposits and `--quarry-recipe` to open the Black powder recipe. |
| `--showcase --volcano-crater route --stairway-to-heaven` | Show **Stairway to heaven** at the foot of the built Mountain stairs. Walk up to gather Sulfur or add `--climb` for a guided ascent. The same goal fixture flag works with `summit` or `quarry`. |
| `--showcase --paths` | Show gravel paths in every shape their tiles join into, two staircases, a path under a chest and a pile of gravel; `--top` looks straight down with the tiles square on screen |
| `--showcase --hide-ui` | Hide the interface, leaving only the world in a screenshot |
| `--showcase --steel-vessels` | Show a cabin's ladder and roof barrel, standing and stacked barrels, and vessels on the tool rack, with `--zoom`, `--camera-turn` and `--camera-pitch` for a closer look |
| `--showcase --doorway queue` | Play two players at a cabin's door under the game's rules: `queue` (both walk up, one steps in, the other follows and knocks), `occupied` (one knocks while the other is inside, then stands aside as the other steps out and goes in), `wolf` (wolves tug each out of the doorway at dusk), `wounded` (a badly hurt player tugged out and pinned), `locked` (a wolf scratches at the locked door of a cabin with a player inside and goes away), `forced` (a wolf forces the unlocked door and takes the player out), `pair` (the same with two players inside, seen by the one left inside) `pack` (three wolves, two waiting behind the one at the door), `sides` (three wolves at a player stepping in: one tugs them out and one takes each arm) or `takedown` (the same with a player hurt enough to go down, pinned and fed on; the scene keeps them alive); `--panel` opens the cabin's page beside the scene; `--zoom` brings the camera closer and `--camera-turn 90` turns it that many degrees round the player, and `--camera-pitch 89` looks down from that angle |
| `--showcase --shotgun-scene shoot` | Play a player with a loaded makeshift shotgun on open ground at dusk through the game's own keys and rules: `aim` (the aim swept round), `step` (steps each way under a steady aim), `shoot` (both barrels, the reload and a shot on the move), `empty` (both barrels with no shells left, then R throwing the casings out), `sprint` (the gun lowered in a sprint), `kill` (four wolves shot from 3 m), `people` (a worker and another player shot from 3 m), `butt` (the butt driven at a wolf), `torch` (steps, both barrels, the reload and a sprint with a lit torch in the left hand), `look` (from the player's eyes: a shot at the ground, at a wolf and over the trees), `misfire` (a fatal misfire and the parts it scatters), `service` (a Damaged shotgun serviced, with `--panel` to open the station page) or `press` (three shells pressed at a weapon station); takes `--zoom`, and `--shotgun-first-person` to see it from the player's eyes |
| `--showcase --wolf-scene patrol` | Play wolves by a cabin at dusk under the game's rules, with the camera on them: `patrol` (one turns four times on its patrol), `howl` (two turn to a player who steps out and howl), `feast` (four bring a hurt player down and feed, or patrol on once no room is left), `body` (two smell a worker's body and eat it), `follow` (three a torch scared off spread round the player and circle), `campfire` (four circle the fire until a fifth closes in), `rout` (one following alone runs when the player walks at it), `stand` (one of two growls, and both turn on the player who walks at it), `fight` (two snap at a player who swings an axe at them), `weave` (two chase a player who sprints swapping diagonals), `dodge` (a player steps aside from each bite and chops the wolf that missed), `flee` (two bite a player who sprints straight), `meet` (two come at a player with an axe, left to the keys), `practice` (in daylight two come at a player with an axe and a pickaxe on the hotbar, whose health stays full, left to the keys), `circle` (in daylight one walks round in a circle and never attacks, for trying swings on, and `--wolf-track /absolute/file.csv` writes down every frame of it: where the player and the wolf are and face, where the wolf is drawn, the keys held and the buttons pressed, the pointer, the swing and how near its tool is to the wolf) or `hits` (one stands in one place after another while the player chops, sweeps and swings a pickaxe at it, each verdict said and logged); every scene but `patrol`, `howl` and `body` keeps its player alive; takes `--zoom`, `--camera-turn` and `--camera-pitch` as `--doorway` does |
| `--showcase --straw-bed sleep` | Inspect a straw bed in the clearing: `model`, `sleep`, `wake` or `wake-walk` (hold a movement key as the sleeper wakes). Add `--panel` for its controls, or `--night --torch` for the sleeper by torchlight. |
| `--showcase --industrial-coke-furnace success` | Watch an operator load the pot, pour and tip the cooled beam onto the tray. Add `--mold steam_cylinder` or `--mold steam_flywheel` to cast an engine part. Add `--molten` to start with hot steel in the pot. Choose `production` to follow Coke from the oven to a Steel beam, `player` to work the furnace yourself, or `carry-player` to lift the cast beam with a worker. Choose `defect`, `remelt`, `spill`, `refill-burn`, `skilled` or `carry` to see the other outcomes. Add `--panel` for the furnace page or set `--camera-turn` and `--camera-pitch` for another view. |
| `--showcase --rain-review heavy` | Watch heavy rain set in and put out an exposed campfire. Use `light` or `clear` for the same campfire in light rain or clear skies. |
| `--showcase --tent-review roof` | Watch two campfires in heavy rain. The one under the Tent stays lit beside a Crafting bench and an Anvil. Use `build` to place the Tent from Building plans before the rain begins, `inside` to start under the roof, or `repair` to assign Repair duty at an Anvil with a fixture repair. |
| `--showcase --worker-safety` | Review the warning and worker outcomes at a staged Anvil. F8 triggers the incident. F7 moves the clock close to dusk. |
| `--showcase --cotton --panel` | Finish an autumn cotton harvest beside a crafting bench, a trading post and two bare pipes. The backpack contains Nettle rope and spare Steel pipes. Add `--cave-map` for a comparison of insulated and bare pipe sections or use `--zoom 3` to inspect the cotton plants. |
| `--showcase --winter-pipes-review winter --cave-map` | Inspect a lake pump and two barrel runs underground after winter bursts two wet, uninsulated sections. Use `spring` to give the worker Repair duty and pump through the restored run, or `valve` to inspect a farm with a closed irrigation valve at the end of the burst run. The fixture fits insulation on one run. |
| `--showcase --steam-press setup` | Open a Steam press beside a manual Anvil with materials in your backpack. Use `run`, `worker`, `dry` or `anvil` for powered work, worker operation, missing water or the manual comparison. Use `plans` for Building plans or `map` for the Recipe Map. Add `--panel` for the recipe panel, and `--workers` with `worker` for Worker assignment. |
| `--showcase --day-phase 0.3` | Set the time of day, from 0 at dawn |
| `--showcase --zoom 2` | Set the camera zoom, for a close look at a model |
| `--showcase --resolution 2560x1440` | Render at a given size, such as the player's own |
| `--animation-review` | Show a grid of player and worker actions and seven wolf clips |
| `--frames 240` | Quit after this many frames, to end a recording (`./build.py record`) |
| `--slow 4` | Slow game time this many times, for a recording in slow motion |
| `--animation-review --animation-clip "player run"` | Show one clip close up, moving over marked ground at its speed in the world, with the camera following; a felling clip such as `"player steel axe"` plays against a trunk |
| `--animation-review --animation-clip "wolf leap"` | Show one wolf clip close up; the leap, hit, feed, snap and brace play against a player |
| `--showcase --sawing-station crew` | Follow two workers as they deliver a Log and use the joint saw. Use `manual` for an empty station and a grounded Log, or `place` to place the plan yourself. Add `--panel` to open the station page after it is built. |
| `--showcase --heavy-carry` | Show two workers carrying a Log. Add `--steel-beam`, `--carry-as-player`, or `--carry-grounded` to change the load, take one end, or start with the load on the ground |
| `--animation-review --animation-clip "worker bucket roof"` | Follow a worker carrying a bucket up the ladder to pour and back down, with `"worker bottle roof"` for a bottle and `"player barrel"` or `"worker barrel"` for carrying a barrel |
| `--animation-pitch 4` | Tilt the review camera down by this many degrees, low for a side view; the game's 30 otherwise |
| `--animation-turn -90` | Turn the close-up rig from where it moves, here to face the camera |
| `--animation-target 1.3` | Stand what the close-up's blow works, a tree, rock, anvil, stump or wolf, this many metres from the actor |
| `--render-intro /absolute/directory` | Play the intro film in place of a game and save its frames there, 30 a second, with the cue sheet of its sounds |
| `--render-intro /absolute/directory --intro-stills 1.5,9.2` | Save only the film's frames at those seconds |
| `--render-intro /absolute/directory --intro-dance` | Save only the solo dance of the catgirl on the hero's screen, as tall as the picture |
| `--performance-run /absolute/directory` | Record a benchmark: sprinting from the sea past a staffed camp and the lake to the valley's top corner, by day and again at night with a lit torch; summarise it with `python3 tools/performance_report.py /absolute/directory` |
| `--drive /absolute/directory` | Play the window from command files written to that directory, as keys and mouse, and save screenshots there; it keeps `playtest-` saves and settings of its own (`playtest` skill) |

Other showcase flags are parsed in `src/showcase/Showcase.cs`.
These options are developer review tools; they do not represent a normal fresh-start playthrough.

```sh
mkdir -p tmp
export TMPDIR="$PWD/tmp"
./build.py play -- --showcase --screenshot "$TMPDIR/chop-chop-meow.png"
./build.py record build/recordings/review.avi -- --animation-review --frames 120  # a movie at 60 frames a second
./tools/environment_review.py             # landscape views, saved in build/environment-review/
./tools/environment_review.py --shoreline # coast, lake edge and mine views
./tools/animation_review.py "player run"   # four views of a clip in build/animation-review/
./tools/animation_review.py "player run" --views game side top --frames 240  # include overhead and record longer
./tools/intro_film.py                     # the intro film's frames and sound cue sheet, in build/intro/frames/
./tools/intro_film.py --stills 1.5,9.2    # single frames of the film, in build/intro/stills/
./tools/intro_film.py --dance             # only the catgirl's solo dance, in build/intro/dance/
```

### Intro film

The game opens with a 67-second film, `assets/intro.ogv`, played over the start menu.
Esc skips it.
Bored at his office desk, the hero watches catgirls dance on his screen until the boss yells at him.
A ring builds under the boss's last words and takes over as the hero looks into the camera.
He smashes the monitor, then hits the boss across the face with the bat.
The swing slows before the camera cuts close.
The room, the swing, the boss's scream and the impact stretch and drop in pitch under a deep, drawn-out slow-motion sound.
The boss's cheek folds around the barrel and teeth tumble from his mouth.
The hero drops the bat and runs down the aisle as the boss folds onto the carpet, then turns right along the wall.
That night he rushes to pack, looking at the door.
In the alley he sees red and blue light spill around the corner onto the wet pavement and turns right into a side passage.
He takes the train out to the forest and picks berries along a leaf-strewn trail.
He eats them as he walks down to the shore, then touches the sea.
On his first night by the fire, the silhouettes and eyes of approaching wolves appear beyond the firelight.
The film keeps the game's painted look with a soft, lightly blocky 1990s pre-rendered finish.

The game draws the film itself, so a change to a model or a shot means making the movie again:

1. `./tools/intro_film.py` draws the frames, 30 a second, and writes the cue sheet of the film's sounds beside them.
   The paint filter is 21 pixels wide on those frames so the strokes still read when the movie tool shrinks them.
2. A movie tool turns the frames and cue sheet into `assets/intro.ogv`.
   It keeps every second frame for 15 frames a second, shrinks the picture to 480×270, and adds light JPEG blocks.
   It mixes sounds from `assets/sounds` and `assets` and writes Ogg Theora, which the game scales to the window.
   The movie tool is not part of this project; the `intro-film` skill (`.agents/skills/intro-film`) has the commands.

`./build.py setup` downloads and installs the pinned Terrain3D Linux x86_64 runtime when needed.
`./tools/ground_textures.py` and `./tools/surface_textures.py` repack the committed ground and model surface textures
from their pinned CC0 sources, `./tools/polyhaven_textures.py` downloads the shore and ground photoscans drawn as they
are, `./tools/water_textures.py` downloads the water's textures, `./tools/grain_textures.py` draws the grains of the gravel
and black powder heaps, `./tools/food_models.py` bakes the committed
food models from theirs, and `./tools/nettle_models.py` the nettle and the nettle rope.
Sources and licenses of the environment assets are in [assets/README.md](assets/README.md).

## Start menu and options

The game opens with the intro film, which Esc skips, and then on a start menu with Continue (the most recent save), New
game, Load game, Join game, Options, Controls and Quit.
Choose Controls from the start or pause menu to see the mouse and keyboard shortcuts.

The pause menu also has New game and Quit; both ask first, since anything done since the last save is lost.
New games open directly in the clearing.

Options holds a render resolution picker, a frame rate limit (off, 60 or 90 fps), an anti-aliasing picker, a paint
filter switch (on by default), a fullscreen switch (off by default), a frame rate counter switch (on by default, shown
under the clock) and a music volume slider.
Anti-aliasing is off, FSR Upscale, FSR Native (the default) or TAA; each FSR choice names the size it draws the world at.
FSR Upscale renders the world at two thirds of the render size and upscales it with AMD FSR 2, which smooths edges too
and costs less than full size; FSR Native smooths with FSR 2 at full size.
The interface always draws at full size.
The paint filter turns the drawn world into patches of paint, each pixel taking its colour from an area 9 render pixels
across, while name tags and the interface stay sharp.
The game renders at the picked size, 16:9 or 16:10 from 1280 × 720 to 3840 × 2400; the window opens at that size, or as
large as the screen allows, and resizing it only stretches the image, with bars when the shapes differ.
Fullscreen covers the whole screen with no window frame, still rendering at the picked size.
The display choices are stored in `settings.cfg` and applied at launch.
The interface is drawn at 0.8 of the size it is laid out for (`Game.InterfaceScale`).
It keeps that share of the screen at every resolution, with its text drawn at the size it shows.

Wind sways grass, bushes and tree foliage, drifting between calm spells and gusty ones, and grass parts around the players and workers in sight.
Footpaths wear in where the player and workers walk, not where they stand, and grow back within two game days; they are not saved, so a new or loaded game starts on unworn ground.
Fires and stoves leave soot stains on the ground, light bounces off what is on screen (SSIL), things shade the ground and each other where they
meet (SSAO), and world sounds pan with their place on screen.
The sky lights roofs and walls from above, with grass-coloured bounce from below.
In the first-person preview, the visible sky changes colour with the time of day and shows the sun or moon.
The picture is tonemapped with AgX, which keeps colours as light brightens.
A burning campfire lights the circle that deters smaller wolf packs. Other fixtures give light with no such safety.
The ground has grain and bump from grass and rock photoscans under its own colours: meadow over the valley with soft
lusher and drier patches, sparse broad patches of moss over gravelly earth, and stone on the mountain slopes.
The woods along the mountains have a photoscan of forest floor with twigs and dead leaves, and where the ground is
worn, a photoscan of muddy soil with leaves shows through, both in their own colours.
Shrubs cast real shadows; grass and small objects darken the ground under them through a shade map baked while loading.

## Controls

| Input | Action |
| --- | --- |
| WASD or arrow keys | Move in screen directions. A run has weight: it takes a moment to get up to pace and to stop, a key for another way swings the run round to it without slowing, and reversing brakes, turns and runs back |
| W / S in a boat | Row forward / backward |
| A / D in a boat | Turn with the oars, including while stationary |
| Shift while moving | Sprint 1.6× as fast; food and drink drain 1.7× as fast; not under 15% food or drink |
| Walk or sprint on a gravel path | Move 1.2× as fast |
| Right mouse button on a loose resource or a piece of paper | Walk over and pick it up |
| Hold right mouse button on a resource | Approach and gather while held |
| Hold right mouse button on a placed crate or barrel | Walk over and pick it up with its contents |
| Right mouse button on open ground | Eat, drink, light a torch, or swing toward the pointer using the hotbar selection |
| Hold right mouse button on open ground with a bucket of water or jam selected | Walk over and pour it out, a liter every half second, until you let go or it is empty |
| Hold right mouse button on a farm plot or planted sapling with a bucket of water selected | Walk over and pour the water into it, a liter every half second, until you let go, it is full or the bucket is empty |
| Hold right mouse button on open ground with a shovel selected | Walk over and dig a planting hole or gather sand |
| Left mouse button | Select a resource, building, crate or worker, or place a selected building. Put a held stack into the storage clicked, or let go of it anywhere else. On a piece of paper, walk over and pick it up |
| B | Open building plans, and the remove selector that takes buildings down |
| Tab | Open or close the backpack. With a page open, show or hide it under that page |
| C / V during placement | Turn mountain stairs 15°, or turn another building, a crate, a barrel or a pipe 90° |
| C outside placement | Open crafting |
| LMB / RMB while placing steel pipes | Lay a pipe / take up the pipe under the pointer |
| R / T while placing steel pipes | Turn 90° / cycle the pipe type |
| H | Open the crew overview |
| 1–9 or click a hotbar slot | Select and outline the slot, build from a plan, or place a container |
| Pick up a plan or backpack item and click a hotbar slot | Assign it to that slot |
| Layer button below the status bar | Switch between the surface and underground. Underground, click a pipe to see its contents and flow rate |
| Space with a reinforced furnace or water pump selected | Walk into position if needed and pump once |
| Hold Craft or Space with the Industrial coke furnace selected | Pour molten steel and release in the green zone |
| Space otherwise | Swing an axe or fist along the held movement keys, the way your character faces with none held, or where you look in first person |
| Shotgun selected | You face the pointer, which becomes a red dot, with the barrels on the spot under it, and walk any way with the movement keys. Right mouse button anywhere in the world shoots at that spot, R reloads, Space hits with the butt toward the pointer, and sprinting lowers the gun |
| Fishing rod selected | Right mouse button casts the loaded lure or reels in. R restrings a rod with a snapped line. |
| F5 / F9 | Quick save / load to the current slot; until a slot is chosen they open the save or load screen |
| Escape | Cancel placement, assignment or the walk to a cabin, close a day open in the Diary, close a panel, or open the pause menu with the Goal Log, save, load, options, Controls, new game and quit |
| `[` / `]` | Glide the overhead camera through a 90° turn in either direction |
| Mouse wheel | Zoom in the overhead view |
| LMB on an item slot | Pick up the entire stack or put down the held stack |
| Alt-click an item slot or recipe card | Open the Recipe map at that item without moving, using or crafting it |
| RMB on an item slot | Pick up half its stack; with a stack held, put down one |
| Double LMB on an item | Use it: eat, drink, light or stow a torch, open a crate as storage, or select a tool (in hand with no slot selected when it is not on the hotbar). In open storage or a station, eat or drink it where it lies |
| Double LMB on a cabin | Open its page and walk around obstacles to its door and inside |
| Shift-click | Move the entire stack to the other open storage, or queue 5 batches on the Craft button |
| Ctrl-click | Move all items of that type to the other open storage, or queue 10 batches on the Craft button. Ctrl from the backpack, and Store all, leave stacks bound to the hotbar |
| RMB or double LMB on a hotbar slot | Do the action shown for that item, such as equip a tool, eat food or open a crate |
| Drag an empty spot on a panel | Move the side panel or the backpack drawer |

Mines face their cliff and open their panel as soon as you place them. Mountain stairs also open their panel when marked.
Other plans and crates stay active until you press Esc or run out of materials or crates.
Steel pipe placement stays active for removal when you run out of pipes.
The hotbar starts with an axe, pickaxe, chest, campfire, furnace, anvil, crafting bench, berries and water.

### First-person preview

Open **Options** from the start or pause menu and switch on **First-person preview**. Each launch starts overhead.
Move with WASD or the arrow keys relative to where you look. Move the mouse to look around.
Left and right click act on nearby things under the centre dot.
Space swings where you look, or walks into position and pumps once if a reinforced furnace or water pump is selected. With an Industrial coke furnace selected, hold Craft or Space to pour and release in green.
Opening a panel or menu frees the pointer so you can click its controls. Close it to look around again.
On a worker's page, **Gather…** opens the resource list with the pointer free. Its **Pick manually** closes the page so you can aim at a resource with the centre dot.
The valley is visible out to the horizon. Look down to see your body, and swing to see your arms and weapon move.
In the caves you look from the player’s eyes as they stand, bend and crawl. A carried light shows the rock overhead.
Cabins, being downed and underground pipe work use the overhead view.

## Interface

Point at a building, resource or worker to see its name.
At the lake's edge the label reads “Collect water”.
In winter, point at a spot on the lake to see “Break ice” on a place you can work, or “Collect water” over an open ice hole.
With a Fishing rod equipped, the opening reads “Ice hole”.
Click a target to open its panel.

### Status bar

Health, hunger and thirst are three upright vials in the top-left corner with a heart, a stomach and a droplet under them.
Each empties as its level falls and turns red at 25% or less.
Bonus health continues the health bar in a brighter color. Only the part past 100% wraps to the bottom for a second lap.
Hunger over 100% also wraps to a brighter second lap.
The temperature vial fills from blue at the cold end through muted lavender-gray at half full to red at the hot end.
A filled triangle points up while you warm and down while you cool. Hover the vial for the current status.
Active food effects appear as colored round badges to the right of the Layer switch, below the status bar.
Hover an effect to see what it does and how long it has left.

Beside them the bank shows the coins in the trading post's wage slot, which has no limit, and the wages due each day, in red when they exceed the bank.
Under the wages it shows the coins sales brought in since dawn, green once they are above a day's wages and red until then.
Beside a trading post, put coins on it to pay in, or click it to pick up all its coins and put them in your backpack.

The day dial in the top-right corner shows the sun crossing its arc from sunrise to sunset, then the moon in its current phase until dawn.
The current season's name is centered below the settlement's day and time.
A hit flashes red along the screen edges, and they pulse faintly while food or drink is under 15%.
Your stomach growls as food falls under 20%, and again at 15%, 10% and 5%.

Messages stack at the top middle of the screen, up to four at a time, and each fades out after 7 seconds.
They stay put when a side panel opens, which may cover their right end.
A message repeated while it still shows restarts its time instead of stacking again, and a full stack drops the one closest to fading.
Actions whose result shows by itself, such as gathering, crafting, building or filling a bottle, post no message; warnings, refusals and news do.
With a side panel open they keep to the space left of it.

### Bottom bar and hotbar

Rounded-square badges for Build, Backpack, Crafting, Recipe map and Crew sit next to the hotbar.
Once you find part of the diary, the Diary badge is stamped into the row after Crew ([Diary](#diary)).
Your first attempt to build in the Badlands stamps the **Land ownership** badge into the row.

Put a held stack or a plan from the building plans on a hotbar slot to assign it.
A stack put on a slot binds that exact backpack stack to it, which then has the selected hotbar slot's rim in the backpack.
The stack goes back where it was; one held from storage, such as a chest, moves into the backpack first, into an empty slot or onto a stack of its item with room for all of it.
Slots reference backpack stacks or building plans; they are not extra storage.
A bound slot uses only its own stack: it eats, drinks, places crates and swings from it, and shows its count.

- A bound slot empties once its stack moves out of the backpack, such as into a chest or a crate.
- A stack used up, such as its last berry eaten, its last crate placed or its wood spent on crafting, passes its slot to another stack of its item at once; with none left, the slot waits greyed for the next one to come in.
- A bottle stays bound through every liter drunk, empty too, and a lit torch stays in its stack until it burns out.
- A bound stack moved onto another stack of its item takes its hotbar slot along; the other stack's slot, if it had one, empties. Sort merges the same way.
- A stack has one hotbar slot: put on a second slot, it moves there and the first empties.
- A slot that names an item instead of a stack, as a new game's defaults and older saves do, waits greyed and binds the first stack of that item to come into the backpack.

Building slots enter placement, and tools select a working reference.
A double click on a slot uses its stack, as in the backpack.
With a building's page or an opened crate showing, Shift-click on a hotbar slot moves its own stack there, and Ctrl-click all of its item, the bound stack too.
In the backpack drawer, Shift-click moves the stack clicked, bound or not, and Ctrl-click all of its item but the stacks bound to the hotbar; Store all leaves them too.
Crafting and building costs take from bound stacks like any other.
Hotbar assignments and a tool in hand persist in saves.

Building plans are an icon grid; hovering a plan shows its description and what it still needs.

### Inventories

Inventories are grids of slots.
Item slots, item previews, recipe cards, Buy buttons, and building plans share one tooltip layout. The name gets a larger title, with any status below it in gold. Quoted descriptions are italic, and shortcuts each get their own line.
Recipes and building plans show each material with its icon and quantity, and flag shortages for materials you need to carry. Tools and Buy delivery details have their own rows.
Mouse shortcuts use a mouse icon with the correct button highlighted, beside any modifier and the action. Backpack tooltips omit the standard pickup hints.
A shotgun shows its loaded shells on a separate line, such as 0/2 shells.
Most items stack to 64.
Coins stack to 1000.
Packed crates, tools and refillable bottles take a slot each.
Empty steel buckets and barrels can stack, and each filled one takes its own slot.
Empty barrels stack in your backpack alongside up to one barrel containing water.
A worker carries one barrel or one packed crate at a time, with only their tool slot free beside it.
Their page then says "Carrying a barrel" or "Carrying a packed crate" above their hands, instead of how many items they carry.

| Inventory | Capacity |
| --- | --- |
| Backpack | 24 slots |
| Chest | 5 slots |
| Worker | 12 items, like a crate: one stack of 12 or up to 12 different items; or one barrel or packed crate alone |
| Tool station | 4 slots for tools, buckets or bottles |

- You can move items in and out of storage and stations up to 15 metres away (`World.ItemReach`).
- Inventory slots retain their positions. Pick up a stack and put it down to move, merge, split or swap stacks; Sort packs loose stacks and groups them by item type.
- LMB picks up a slot's stack onto the cursor, a held stack, and RMB picks up half of it. With a stack held, LMB puts it down on a slot and RMB puts down one.
- A held stack shows its count beside the cursor. It stays in its slot until it is put down, and nobody else can take it meanwhile: another player who tries is told it is held, workers and haulers leave it, and a station holding one starts no batch.
- A stack put down that does not all fit fills the slot, and the rest stays held until you put it down elsewhere.
- A slot that does not take the held stack, such as an input slot for another item or an output slot, shakes, and the stack stays held.
- Esc, a click on open ground or on the interface anywhere but an item slot, closing the side panel or walking out of reach of the building it came from lets go of the held stack, which is then back in its slot.
- Click over open ground to place a held crate, barrel or building plan.
  Moving back over the interface returns it to the cursor.
- A press on one slot let go of anywhere else, such as over another slot, does nothing.
- Drag an empty spot on the side panel or the backpack drawer to move it. Both go back to their usual spots for each new page or building.
- The backpack shows under any page while you have it open. Opening a page, such as a building, a worker or the
  crafting menu, leaves it open or closed, as it was.
  Storage opens it: chests, placed crates, barrels, piles, the tool station, the recovery box, and a crate or barrel
  opened from the backpack.
  With a page open, Tab shows or hides the backpack under it, and the page stays.
  A storage's item list hides the backpack to make room. Tab shows it again, and the list gets shorter.
- A building's tool slots, roof barrel and Plumbing slot sit in the Tools window left of its page.
  It opens rolled up below the page's title, as a roll with an arrow and "Tools" written up its side.
  A click on the roll unrolls the window until it lies flat, keeping the arrow and the word on its left edge, and
  another click rolls it back up.
  Each building opens it rolled up.
- Double-click to eat, drink one liter, light or stow a torch, open a crate or barrel, or select a tool in its hotbar slot or directly in hand.
  A bottle or a bucket holding something gives one liter; an empty bucket is selected as a tool.
  A backpack slot waits 200 ms for a second click before picking up a stack. Food, bottles, buckets and torches allow 400 ms in both the backpack and the hotbar.
- Double-click food or drink in open storage or a station to eat or drink it where it lies: one item, or one liter of a liquid lying loose, such as a cooking table's jam, or held in a bottle, bucket or barrel there.
  Such a slot waits 400 ms for a second click before picking up its stack; other storage slots pick up at once.
  A farm plot's, sapling's or tunnel's water is not for drinking.
- Raw food such as raw meat or wheat says it needs cooking first. What each food restores is set per item in `src/world/model/GameTables.cs`.
- A held stack put on storage clicked in the world, such as a chest, goes into it. An item only selected on the hotbar never does.
- Chests, placed crates, the tool station and compost have a funnel button beside close that opens their input and output filters in one window.
  A pile's funnel opens one row naming its one resource.

### Station panels

Every station and the crafting menu share one layout, with recipe cards grouped under Materials, Tools, Containers and Food.
A click on a heading closes its group and another opens it. The list scrolls once it outgrows the page.
A card shows the product and its name. The picture fades while your backpack is short of what a batch takes or the tool is nowhere to hand.
A row of cards grows when a name wraps, keeping the text and icons inside the card.

Hovering over a card shows the recipe name, the item's description, how long a batch takes and what its product is used for.
It shows the requirements on separate lines and says where the tool is.
A click selects the recipe, outlines its card, updates the slots below the list and opens larger recipe details to the left.
The details include the Recipe map shortcut.
They close with their X, with Esc or with a click anywhere else. A click on another card opens that one's details instead.
If a station is working a batch or still has something in an input or output slot, choosing a different recipe opens its details and shakes those slots. The current recipe stays in place.
A station keeps fuel the selected recipe can burn. Choosing an incompatible recipe returns the spare fuel to your backpack.
If the current piece is still burning, the fuel slot shakes. Choose the recipe again once the fire goes out.

| Tool line | Means |
| --- | --- |
| available (green) | Slotted at the station, or carried when crafting by hand |
| in your backpack (yellow) | The station's slot is empty and you carry the tool: you can work the recipe, a worker cannot |
| not available (red) | Neither slotted nor carried; a tool made by hand with no tool, such as the stone chisel, says what it takes |

A station's tool slots sit in the Tools window left of its page, "Available tools", each with the tool it holds.

The muted green **Craft** button shows a hammer and `>>` above the batch time, with the selected recipe’s waiting batch count on its corner.
Hover it for the controls.

| Input on Craft | At a station | In the crafting menu |
| --- | --- | --- |
| Click | Queue one batch and load its inputs and fuel from the backpack. At a station someone has to work, also walk to its work spot | Queue one batch and take its materials from the backpack |
| Shift-click or Ctrl-click | Queue and load 5 or 10 batches | Queue 5 or 10 batches |
| Right-click, with Shift or Ctrl | Take 1, 5 or 10 waiting batches off | Take 1, 5 or 10 waiting batches off and get their materials back |

The work spot of glass jars is the glass blower's place in front of the reinforced furnace.
At an anvil, a bench, or a cooking table making a recipe that needs work, it is half a metre inside the working reach, on the side you come from, or the nearest open ground round the station.
The player walks there even when already within reach. Stations that work by themselves leave the player where they are.

While such a station's page is open and a batch is in progress or waiting, you walk to its work spot at a worker's pace
after half a second without input, if you are close enough to use its slots and the work spot is free.
If a worker or another player takes the work spot while you are walking to it, you stop.
A movement key, the right mouse button, an item on the cursor or a build or remove mode stops the walk, and it goes on
half a second after you let go.
At the glass furnace you stay at the bellows once Space or Pump has walked you there.

The crafting menu also shows one queue slot per waiting recipe beneath the progress bar, in the order first queued.
A right-click on a queue slot takes batches off the same way as on the Craft button.
A batch leaves the waiting count when it starts.
At a station, click the X above the progress bar to cancel just the current batch.
Ingredients and fuel it already spent are lost.
The station keeps what its workers produce, any waiting batches and everything still in its slots.
Once a batch is made and only waits for room in the output slot, the X goes away and the batch is kept.
A batch already being made by hand cannot be cancelled.

A station is on one recipe at a time. Turning to another drops any waiting batches of the old recipe.
The crafting menu can queue several recipes at once. Its progress bar shows the selected recipe's progress while that recipe is being made.
Fuel a batch has already burned is gone. Queueing a recipe loads its fuel again from your backpack.
When your backpack holds less than one batch, queueing loads what it has, its slots shake, and a message names everything still missing, such as "Missing fuel (wood, coal or charcoal)." or "Missing 2L of water."

What workers produce is set in the station's Worker assignment window, under **Currently producing**: Nothing, or any recipe of the station, grouped as on its page.
A new station produces Nothing.
The card of the recipe it produces wears a hard hat. Selecting another recipe or queueing batches leaves the assignment in place.
Changing **Currently producing** keeps the batch in progress and the batches you queued.
The station returns to the workers' recipe when their next batch begins. Haulers can carry away leftovers before that, or you can take them out by hand.
At a bench, anvil or cooking table that needs someone to work it, only a worker can start an unqueued batch of it.
Pick Nothing for a station to stop after your batches.
It starts no batch while its slots hold something another recipe left there, such as a hauler's late delivery: haulers carry that to storage, or you take it out.
A station page opens with the group of the recipe the station is on open.
A station that produces Nothing and has nothing queued makes nothing, and stays on the recipe it was on.

At a station that needs someone to work it, a player standing still within 1 m of its edge can start a queued batch or
finish a batch in progress, no matter who started it.
A worker can also work either batch.
A packing station is worked by either, whatever it packs.
A reinforced furnace pumps at once within reach.
For glass, the pump position is behind the furnace.
Press Space with the furnace selected, or click Pump, to walk to the bellows and press once if out of reach.

Stations show one slot per recipe input, the batch time above a progress bar and the output slot, with what one batch takes or makes under each slot.
The output slot takes back what the recipe makes from your backpack, up to a stack.
By hand a station takes only what its recipe uses, the fuel it burns in its fuel slot, and what it makes; anything else is refused, such as "Stone is not used by what this station makes."
A flame marks the fuel slot below the progress bar. Beside it, a smaller bar counts down the burning unit with the remaining time above it.
The slot shows how much fuel is waiting. The small icons show which fuels the recipe accepts.
At the Stone furnace, Reinforced furnace, Cooking table and Canning station, fuel lights as soon as you stock it.
Wood burns for 5 seconds, Charcoal for 10 and Coal for 15. The fire keeps burning while idle and between batches, even without pumping.
Haulers bring fuel only once the station has the ingredients for a batch.
If the fire goes out, the batch keeps its materials and progress until you add fuel.
Craft loads enough whole pieces for each batch from a cold start. For example, a 12-second stew loads three Wood, two Charcoal or one Coal, even if the fire is already lit.
Fuel the recipe cannot burn shows in brick; workers carry it back to storage and bring a fuel it burns.
Side outputs and leftovers sit in a second row under the output.
Each slot holds a single stack of 64.

- Put a held backpack stack on its input slot to load it, RMB to load one, or Shift-click the backpack stack to load it and Ctrl-click to load all of that item.
- LMB on a slot picks up its stack, RMB half; Shift-click or Ctrl-click moves it back to the backpack.
- A farm plot, campfire, mine and packing station have input and output slots that work the same way. Compost, chests and the tool station are storage, whose slots take what the building holds.

### Worker assignment

The round hard hat button in a building's page header, left of its close button, opens the Worker assignment window over the page.
It closes with its own close button, with the hard hat button again or with the page, and you can drag it by an empty spot.
Any place with repair work has a hard hat button. Use **Repair** there to assign a worker. They fetch a hammer, and Motivated workers repair 25% faster.
At a risky station the **Safety warning** appears at the top, before you choose a job.
It says what can go wrong and what a Skilled operator prevents.
The risky station's production job is called **Work**.
At a station and at an open Pier, **Currently producing** picks what workers make there.
Under these controls is a job button for each kind of work there, with how many workers do it:

| Place | Jobs |
| --- | --- |
| Crafting bench, Anvil, Steam press, cooking table, packing station | Produce, Haul |
| Stone furnace, canning station, Grain mill | Haul |
| Beehive coke oven, Industrial coke furnace | Work, Haul |
| Reinforced furnace | Bellows, Glass blower, Haul |
| Water pump | Pump |
| Mine | Build (before opening), Haul, Mine |
| Sulfur quarry | Mine, Haul |
| Pier | Build (before opening), Build boats (once open), Haul |
| Boat | Net fishing |
| Farm plot | Farm, Haul |
| Trading post | Manage deliveries |
| Chest, placed crate | Haul |
| Campfire | Tend fire |
| Tool station | Stock |
| Compost pile | Tend |
| Resource | Gather |

A worker on Tend fire keeps a campfire fed with wood from storage.
A campfire with no wood left burns anyway while a worker sits at it, at lunch or with nothing to do, and goes out once nobody sits there; a campfire with wood burns it as usual.

Clicking a job lists the crew with a tick box each. The station uses the same availability order as **Your crew**.

1. Workers with no assigned jobs.
2. On-shift workers who cannot do any of their assigned jobs right now.
3. Everyone else, with the fewest assigned jobs first.

Ties stay in crew order, and a haul group counts as one job.
Lunch, ferry travel and medical leave put workers with jobs in the third group.
A worker waiting for a player to let go of their whole load is blocked. If any of the load is free, they can still deliver it.
The order updates as work becomes available or blocked, and waits for a click in progress to finish.
Type part of a name in **Search workers** to narrow the list. Clear the field to see everyone again.
Scroll a long list to reach more workers. The window fits on screen and its job buttons stay in view.
A circled number beside a worker counts their jobs at other places, and hovering it lists them.
A worker can hold several jobs, at one place or several, and a new job goes to the end of their list.
The list is in order: they do the first job that can be done, and after each round of it they read the list from the top again.
A round is a delivery, a crafted batch, a crate packed full, a furnace batch at the bellows, a piece mined, a harvest or a round trip in a fishing boat.
With no job that can be done, a worker sits at the nearest campfire they can reach, as at lunch: six to a fire, the rest on the ground nearby in groups of up to three.
Each time an idle worker takes a seat at the fire, they have a 25% chance of bringing a guitar, harmonica or drum.
The choice is even among instruments not already there. If the fire already has all three, the worker sits without one.
With fewer than all three instruments, each musician plays a short sound, then waits two to three seconds after it has finished before the next.
These sounds play a little above the music volume, and guitar strums a good deal louder.
When all three instruments are at the same fire, one worker on each instrument plays a song and the other idle workers seated there nod to the beat.
The group plays one song, then each musician goes back to playing short sounds now and then, with no second song until the trio breaks up.
Workers sitting for lunch do not play or nod.
A worker who could not reach a fire's seats tries again once a building goes up or comes down.
With no campfire they wait at the nearest trading post, or in the clearing without one.
Their status says what their first job lacks.
A worker on Bellows pumps while the furnace works or holds a batch to make.
Only one worker pumps at a time.
A worker on Glass blower can work the pipe at the front.

The crew button opens an overview with each worker's daily pay and the total above.

### Taking buildings down

The building plans (B) end with a red trash can. Click it for the remove selector.
A plan held on the cursor is let go of by that click.
With it, the building under the mouse turns red when it is within reach, 15 metres, and a click takes it down at once,
without asking.
A gravel path tile turns red and comes up the same way, when the mouse is on gravel with no building over it.
Right-click switches between the surface and underground.
Press Esc to put the selector away.
The materials in a building's current build recipe and everything inside it go to your backpack.
Anything that does not fit waits in a recovery box where the building stood.
A mine also gives back the timber, iron and stone delivered to it.
A cabin someone is in, or a trading post with a cart out, stays up until they come out or the cart is back.

## Survival

### Player temperature

In summer, direct sun warms you and shade lets you cool toward comfort. Shadows from trees, buildings and mountain slopes move with the sun, so the exposure can change while you stand still.
Three uninterrupted in-game hours of peak summer sun knock you unconscious. Weaker summer sun takes longer, and stepping into shade breaks the exposure.
The top of the screen shows “Collapsed from heat” while you are unconscious from heat.
On foot, your knees give way and you fall onto your side, still breathing.
Shots at standing chest height pass over you.
About one more in-game hour in direct sun kills you. Shade stops that time from running, including when a moving shadow reaches you.
The shadow cast by a Tent can cool you in summer.
You wake when your temperature returns to the middle of the gauge. A cabin or nightfall can also give you a chance to cool.

A nearby player with both hands free can select the collapsed player to carry them. Walk toward shade or a burning campfire, and press Esc to set them down.
At the door of an unlocked cabin with room, select the cabin to bring the player inside.
The person being carried keeps their belongings and can feel the change in exposure on the way.
If the carry is interrupted or the host loads a save made during it, the player is on the ground at the last recorded position.

Winter exposure moves the gauge toward the cold end. A burning campfire in reach or the inside of a cabin warms you toward comfort.

### Food, water and time

A full stomach lasts one in-game day and a full water gauge lasts one day; a day lasts 14 minutes.
New settlements start in spring. Each season lasts 30 in-game days, changing at dawn to summer, autumn, winter and then spring again.
Raw meat cannot be eaten.
Your refillable bottle holds three liters, each restoring one third of the water gauge.
Put a steel barrel into the Roof barrel slot in the Tools window to the left of the cabin page to mount it on the roof.
Drop a bottle or bucket of water on the mounted barrel, or Shift-click or Ctrl-click one with the cabin page open, to pour it in; what does not fit stays in the vessel, and a full barrel says so.
Pick up the mounted barrel and put it down on a bottle or bucket to fill that vessel from it; the barrel stays mounted.
At bedtime, the barrel serves everyone's thirst first and fills bottles second, both in the order they entered.
When players wake, any water left in the barrel goes to their thirst in the same order.
Taking down a cabin returns its barrel with its water.
A steel bucket of water or jam is drunk or eaten from the same way, a liter at a time.
Keep the empty bottle after drinking and refill it at the lake; without a bottle, drink directly from a fresh water source for one liter, taking the same gathering time.
The lake freezes from the bank to the center over the first winter day.
The fresh ice is translucent. It thickens and turns frosty over the next day, starting at the bank.
You and your workers can walk on ice. The shallows are safe.
Over deeper water, thin ice cracks under your feet. Move onto thicker or less cracked ice within three seconds.
The cracks stay behind until the ice thickens, so going back can make it break sooner.
If you fall through, the rim breaks each time you try to climb out. After four seconds you drown.
Your backpack goes into a recovery box one metre past the nearest safe footing on ice or on the bank.

Hold the gather button over the ice with a pickaxe in your backpack to break an ice hole. Release and hold again over open water to fill a vessel or drink.
An open ice hole blocks walking. At dawn it closes from the rim inward over 35 seconds, then thickens like the rest of the lake.
When the lake thaws, anyone standing over deep water goes back to the bank, along with recovery boxes, bodies and spent casings.
Water collectors and water haulers use open ice holes in winter. A hauler can also fill from a placed barrel.
Filling a bottle takes the same time as one gather action.
Empty or filled replacements can be bought individually.
Craft an empty bottle at a bench from one steel sheet and one wood part with a steel hammer.
A recipe that uses water, such as meat stew or dough, takes liters of it poured out.
Drag a bottle to the station's water input or Shift-click or Ctrl-click it to pour while the bottle stays in your backpack.
Ctrl-click also pours from vessels bound to the hotbar.
So water can come in batches, part-drunk bottles too; loading a batch pours from the least full bottles first.
The input slot shows a water droplet and counts liters.
Shift or Ctrl on it takes the water back into bottles in your backpack with room, the fullest first, and so does picking it up and putting it in the backpack; with no room, the slot shakes and says so.
Workers do the same: they bring bottles, pour them and carry them back to storage.
Water left in a station whose recipe no longer uses it is taken out by a hauler, who fetches bottles with room from storage, fills them there and stores them.
Queueing a recipe that uses water with the Craft button pours it from your bottles the same way.
Take any water in the input slot back into your bottles before selecting a different recipe.
Taking down a station fills the bottles you carry with its water, and the rest is spilled.
These rules cover any refillable vessel the game adds (`GameData.Vessels`).

Food and drink restore hunger and thirst. Sleep normally restores health, and some cooked foods also help you recover.
Sleep at any hour in a cabin or on a straw bed. Enter the cabin first to see its Sleep button.
You start healing while you sleep, even if other players stay awake, as long as hunger and thirst both stay above 45%.
A full night can restore about a third of your health. You wake at dawn, if hunger or thirst runs out, or when you choose **Wake up** in a cabin or **Wake** on a straw bed.
Both pages forecast health, hunger and thirst under “Stats after sleep”.
Each appears as a capsule over its icon, as in the corner.
A note beneath the cabin forecast says “Roof barrel is empty” when a mounted roof barrel has no water.
When it has water, the note says “Water is refilled from the roof barrel.”
The forecast uses the water available in the barrel.

### Death and recovery

Death drops your backpack, coins included, in a recovery box marked by a bobbing gold gem.
If you collapse aboard a boat, the box waits on land where you boarded.
Until you respawn, anything you try in the world says "You are busy."; you can still skip to morning and pick a hotbar slot.
You respawn after 30 seconds inside the cabin nearest to where you fell that has a place left, locked or not, or in the clearing without one.
Emptied boxes disappear, and workers never use them as storage.
During the respawn countdown, if no cabin exists, “Skip to morning?” lets you advance the world to dawn.
In multiplayer, every player must be downed before skipping.

### Fog of war

Fog of war covers the map in the overhead view.
Ground you have never seen is black.
You see live only within a circle around you (`SightRadius` in `src/world/model/GameData.cs`, 20 metres), which fills the screen at full zoom-out.
This circle is your line of sight: it ends where the grey fog starts.

Ground you have seen before is greyed out and shows things as you last saw them: a tree felled out of sight still stands there until you look again.
What changed while you were away shows as it now is when you come back, without playing the change: such a tree is already a stump, and a chest that was filled keeps its lid shut.
Remembered fires and furnaces show unlit, wolves, workers and carts are not shown, and work out of sight neither shakes what it is done on nor throws chips.
Explored ground and remembered things are kept in saves.

### The valley

The world is a fixed 216×216-tile valley.
It opens onto the sea at the bottom of the screen, which cannot be drunk. Boats from a Pier can head out to sea.
Impassable mountain ranges close in from the left and right toward the valley's inland end, and a lake lies in the middle.
Look for groups of dark fish shadows circling just under the lake and sea surfaces. The sea has schools close to the beach and farther out toward the sand island.
Wade close to a school and the fish turn away from you and swim to a new spot. They regroup there and stay until a player wades close again.
You can wade 2 metres into the lake's shallows, and so can workers and wolves.
Water slows whoever walks through it, you, workers and wolves alike, more the deeper it is: not at all at the water's
edge and down to half speed knee-deep, walking or sprinting.
The lake's shallows are ankle-deep and slow you a little. A Badlands river and the beach under a high tide are knee-deep.
In deeper water you wade at a walk, rocking from side to side with your arms out.
Things can fall into the shallows and sink to the lake bed, except a page, which floats.
A building's middle stays 0.8 m back from the shore, so a large one, such as a cabin, may still reach a little over
the shallows.
Apart from that only a pump's intake goes in the water: a pump's handle, a cabin's ladder and the spots a furnace or
packing table is worked from need dry ground.

The plains have occasional rocks, bushes and berry bushes, and the trees thicken into woods toward the mountains, so finding more means going out to look.
Click a resource to see what it yields in read-only item slots with a count for each item.
The lake shows a water droplet in an unnumbered slot.
A berry bush holds 24 berries and normally fills up a day after the first one is picked from it, whether or not it was picked clean.
It shows fewer berries as they are picked, in five stages: full, three quarters, half, a quarter and bare once picked clean, each stage 6 berries apart.
You and your workers can pick any berries left on the bushes in winter. A bush due to refill during winter grows new berries at the start of spring.
A felled tree leaves a stump. Trees grow again from planted acorns. A couple of hundred plain bushes grow about the plains.
Hold right mouse on a stump or a plain bush with a shovel in your backpack to dig it up: a stump gives 3 wood and a bush 36 leaves, three times what lies under an oak.
It comes out whole after a few seconds of digging and is gone for good, so the backpack needs room for all of it.
Iron and coal deposits sit at the foot of rock faces at the base of both ranges and need a pickaxe.
Loose coal is scattered below the nearer coal face and is picked up whole with one right-click, with no tool.
Loose stones and sticks lie about the plains: each picks up the same way as 1 stone or 1 wood, and is gone once picked.
A pickaxe hit on a surface rock or ore deposit knocks off a loose piece about one time in twenty. It lands within 2 tiles and is ready to pick up.
The piece comes out of the ore deposit's own supply.
A pale grey cliff further inland holds tin. Mine it with a pickaxe.

### Rod fishing

Order a Fishing rod from Town at the Trading post and take it from the mailbox when the cart returns.
Dig or gather leaves to find an occasional worm. A live firebug caught with the bug net also works as a lure.
Use right mouse on the Fishing rod in the backpack or hotbar to open its Lure slot. It takes one stack of worms or one stack of live firebugs.
Shift-click a lure in the backpack to load its stack. To switch lures, take the current stack out by clicking the Lure slot.
Equip the Fishing rod and use right mouse on water to cast with the loaded lure. The player flicks the rod forward and the bobber arcs out to the water.
You can cast from a lake bank, the sea shore, a finished Pier, or either seat of a rowboat.
In winter, look for moving fish shadows under the ice, then break an ice hole over the school with a pickaxe.
Equip the rod and cast through the opening. A cast aimed at solid ice keeps the lure in the rod.
A cast through an ice hole ends at dawn when the rim starts to freeze.

Aim for the circling fish shadows. Each cast that lands in water uses one lure. Water outside a school gives no bite.
When the bobber dips and **Reel in** appears, use right mouse before the bar runs out to catch a Raw fish.
On a successful reel, the player winds the handle, lifts the fish out of the water, and brings it to hand.
The lake and sea give the same Raw fish.
A larger fish sometimes takes the lure. After you reel it in, it pulls hard and snaps the starter line.
Make Nettle fish line at a crafting bench, five from one Nettle rope. With the rod equipped and the line in your backpack, press **R** to restring it using one length.

### Sea net fishing

Make a Nettle fish net from 20 Nettle fish line at the crafting bench. You can hang it in a tool rack and take it back out for a trip.
Board a rowboat, equip the net, and use right mouse on a nearby sea fish school to throw it. The orange float marks where the net lands.
It takes one game hour to fill with four Raw fish, and the float turns green when it is full.
Row back at any time and use right mouse on the float to haul the net into your backpack. Lift it early and you get fewer fish.
Leave room for both. Use the schools between the mainland and the sand island, inside the rowboat's safe range.

Select a rowboat at a Pier, open its Worker assignment window and assign **Net fishing**.
Leave a Nettle fish net in a tool rack and have storage that accepts Raw fish.
The worker walks to the rack, boards the boat and rows to a sea fish school. They cast the net from the bench and return to the Pier while the float is orange.
Once it turns green, they row back, haul the net over the side, and bring four Raw fish ashore to unload in storage.
A worker can lift an available net someone set by hand, and a player can lift a worker's net at any stage of filling.
If you switch the worker to another boat, they can lift the same net from the new boat once it fills.
To dismiss a worker on a trip, remove Net fishing and wait for them to step ashore.
The boat is occupied while the worker is aboard. If the job is taken away mid-trip, the worker rows ashore with anything they already caught.

### Nettles and firebugs

Three nettles come up each night where nobody is looking, until ten stand in the valley.
A nettle stands about waist high: a clump of light green stems with strings of pale yellow flowers hanging under its leaves.
Hold right mouse on one to pick it: it takes 3 seconds, gives 1 nettle and stings for 1% of health a second, which can kill.
The player groans in pain for as long as it stings, and other players hear the groan from where the picker stands.
A picked nettle is gone for good, a backpack with no room for it leaves it standing, and nothing is built or laid where one stands.
Nettle rope is made at the crafting bench, 1 rope from 1 nettle, and a bug net from 5 rope, 1 wood and 1 wood part ([Crafting bench](#crafting-bench)).
Whoever makes rope strikes two mallet blows, then twists the fibres by hand, in turn.

Firebugs come out in clusters of one to three, eight clusters as night falls and one more after each hour of the night, at least 25 m from every building and where nobody is looking.
A quarter of the clusters have three firebugs, and the rest two or one at even odds, all within 1 m of the first one.
A cluster that comes out by water or near a building can be smaller, and one at the edge of sight can show its others coming out.
All of them are gone at dawn.
A firebug hovers about its place with a steady glow that grows half as bright again for about a second every 10 seconds.
When you come within 4 m it darts off 6.55 m, faster than a walk and slower than a sprint, then rests for 1.6 seconds where it stops, whoever comes near.
With the bug net selected, a right click on open ground swings it toward the pointer, down on a slant from behind the right shoulder across the front to the ground at the left, and a right click on a firebug swings it at the firebug.
The hoop crosses the front 1.0 to 1.4 m from you, within 55° either side of the pointer, and lands 0.4 seconds after the click: it catches each firebug it passes over then, one firebug each into the backpack while it has room.
A firebug nearer or further than the hoop is missed, and a swing sends every firebug it misses within 5 m darting, resting or not.
Caught firebugs live for three in-game days, then disappear one by one.
Hover over a stack to see its average time left.

Nettles, nettle rope, bug nets and firebugs are not bought or sold.
Caught firebugs give a [lantern](#lantern) its light.
Nettles, bug nets and firebugs also have descriptions in their Recipe map details.

### Sand and tides

Select a shovel and point at the sea beach to highlight a one-meter square.
Hold right mouse to dig the square. It gives 10 sand and leaves a shallow, rounded cut with dark soil at the bottom.
Cuts that share an edge join into one excavation.
The sea reaches high tide at each full moon, once every eight in-game days, and replaces the sand as it covers each square.
Hover over the moon on the clock to see how many in-game days remain until the next high or low tide.
You can dig the square again once it is clear of water.
You can walk out to the low-tide edge of the beach even when the tide is in.
Trees whose bases the sea can reach at high tide are mangroves, with exposed roots that arch into the shore.

### Replanting trees

An axe hit has the same one-in-twenty chance to drop an acorn as a pickaxe hit has to drop a chip.
Use right mouse to pick up the acorn.
Double-click a shovel in your backpack, or select it on the hotbar, to see an outline over open ground.
Esc leaves the outline active while the shovel is selected on the hotbar.
Hold right mouse over open ground away from beach sand to walk there and dig a hole when you get close enough.
Releasing right mouse before the dig finishes cancels it.
Open the hole and place one acorn in its empty slot to plant it. A small nub marks the planted acorn.
An unused hole disappears at dawn.
Click the nub to see its status and a read-only item slot with the wood count.
A tree shows **Planted** until you pour a total of 5 L from bottles or buckets into its water slot, or hold right-click on it with a bucket of water selected, then **Growing**.
After watering, the tree grows daily. It holds 4 wood after one day, 21 after five, and 42 when it becomes an **Adult tree**
after ten. You can chop it from the first day it produces wood.
All standing trees keep growing. After adulthood, size and wood grow logarithmically, adding less as each tree ages.
A tree that has never been chopped holds 71 wood at age 20 days and 100 at age 40 days.
Starting trees are already 10 days old.
A growing trunk destroys any building it reaches.
Players in a crushed cabin move outside, and stored items go into a recovery box where the building stood.

When a replanted tree becomes an adult it makes a spot of leaves near its trunk.
The leaf spot grows wider as the tree grows and keeps that size after the tree is felled.
Gathering leaves from any such spot also picks up the acorns there.
A leaf spot holds one or two acorns and replaces one every ten in-game days until full.

## Progression

In a new settlement, secure water, shelter and fire first. Fell a tree with the starting axe, cut its fallen trunk into Logs and split a grounded Log into Wood. Build a Crafting bench from split Wood. Knap a Stone chisel to carve Wood parts for a Wooden mallet, then use the mallet at the bench to make Wood crates. Fill the crates with berries and sell them at the Trading post. Buy a handheld saw for Wood planks or a steel pickaxe to start mining.

### Buildings

The placement preview stays visible over the shoreline, water and existing buildings.
A building, yard or crate goes up over stumps and plain bushes and clears them away, giving nothing for them.
A cabin needs dry, open ground at its door and at the foot of its ladder.
Those spots stay clear of other buildings.
The Tent has a 4 × 4 m timber-and-leaf roof supported by four corner posts.
Put one over small stations already on the ground, or build the stations under it. Leave the posts and station work spots clear.
The whole roof needs dry ground, including on the crater floor. Leave standing tree trunks and mountain stairs clear.
The overhead camera lifts the roof while you stand under it so you can see and select the stations.

| Building | Cost |
| --- | --- |
| Storage chest | 8 wood |
| Campfire | 6 wood, 4 stone |
| Cabin | 20 wood, 8 stone |
| Tent | 8 wood, 12 leaves |
| Pile | 12 planks |
| Farm plot | 8 wood |
| Gravel path, one tile | 4 gravel |
| Trading post | 10 wood, 4 stone |
| Crafting bench | 10 Wood |
| Tool station | 8 planks, 4 stone |
| Packing station | 8 planks, 4 wood |
| Stone furnace | 16 stone, 6 wood |
| Beehive coke oven | 24 stone bricks, 4 iron bars |
| Industrial coke furnace | 36 stone bricks, 8 steel bars, 4 steel sheets |
| Anvil | 4 iron bars, 6 stone |
| Steam press | 10 Stone bricks, 4 Steel bars, 4 Steel sheets |
| Reinforced furnace | 20 stone, 5 iron bars, 8 wood |
| Cooking table | 2 steel bars, 6 stone, 8 planks |
| Canning station | 2 steel bars, 8 planks |
| Weapon station | 10 planks, 2 steel sheets, 4 steel parts |
| Mine | free to mark; the frame takes 50 wood, 10 iron bars and 50 stone |

### Goal Log

Press Esc to open the Goal Log.
Click a goal name for its details, or expand **Completed** to revisit finished goals.
A goal's details show an icon for each building and item it names, buildings first.
Hover over an icon to see its name.
Click it to open the recipe map with that building or item highlighted.
Close the map to return to the goal.

You can start on the campfire, cabin, crafting bench, stone furnace, hiring and profit goals right away.
The bench reveals **Road to riches**, the stone furnace reveals **Hotter than fire**, and spotting a mineable deposit
reveals **Steel tools**.
Getting a steel bar reveals **Too soft**.
Completing it reveals **Infinite power**.
Reaching the Badlands reveals **Build a tunnel** for the settlement. Open the goal and click **GPS · Show tunnel site**
to point to the exact marking spot in the valley. Finishing the stone lining completes the goal.

The first autumn dawn reveals **Insulate pipes**. The Goal Log counts insulated sections across the settlement.
The goal is complete while at least one section is laid and every section is insulated.

The same dawn reveals **Winter is coming**. Each player sees how many of the 30 days their own canned food covers at the normal hunger rate.
Cans in your backpack count, including those in crates you carry.
The goal moves to **Completed** once you have enough and returns to the active list if your supply drops below 30 days.

Your first diary page reveals **A success story**, which is yours alone: it counts the pages you have found, and the
diary in its details opens your Diary as its badge does.
It is complete once you have all 12 days of the diary.

**Infinite power** requires an open mine for each ore found in the cliffs.
**NEET** requires at least 1,300 coins in profit a day for seven days in a row.
Profit is the sale coins that came back that day minus wages charged at the next dawn.
The mines and profit target together show the ending screen with Restart and Keep playing.

A goal that appears during play pops up under the messages at the top of the screen with a chime: a trophy badge pops
in and a bar opens out of it with **New goal** and the goal's name.
A completed goal pops up the same way with **Goal completed** and a different chime.
A goal that appears already done pops up only as completed.
Each popup stays about five seconds, and goals that change together pop up one after another.
**A success story** pops up once the diary page you found is closed.
Click a popup to open the Goal Log on that goal over whatever is open: a held stack goes back and placing a building or
any other pick is cancelled first.
The goals a new, loaded or joined game starts with do not pop up.

### Diary

Someone lived in the valley before you and kept a diary, and its pages are scattered about.
Each player finds the pages for themselves, and a page lying in the world shows only to the player it is for.

| Where | What turns up |
| --- | --- |
| The lake | A piece of paper drifts in the shallows, there for every player who has not taken it yet: day 2 |
| The open ground by the cave's mouth | A crumpled piece of paper beside a pile of shit, which asks before you take it: day 5 |
| Digging beach sand | One dig in twenty turns up a page at once, until you have it: day 6 |
| Gathering leaves under an oak | One gather in twenty, the same way: day 10 |
| Picking berries | One pick in twenty, the same way: day 40 |
| Chopping a tree | One chop in twenty knocks a page off it, which flutters down beside the trunk: days 36 and 37 |
| The end of a side passage in the caves | The diary itself, beside a curled-up skeleton: days 1, 12, 42 and 45 |
| The old campfire in the caves | A half burned piece of paper in the ashes: day 35 |

Right- or left-click a piece of paper lying in the world to walk over and pick it up.
A page that fell for you waits where it landed, even while you are out of the game.
Anything built over it clears it away, and a later chop can knock it off a tree again.
A find comes up in a pop-up that says where you found it. Most offer Take alone.
The crumpled page offers Yes to take it or No to leave it there for later.
Until you answer you are busy: you cannot walk, gather or act.
Taking a find turns a page and opens the day it holds large, the first one when it holds several.
After your first find, closing that day stamps the diary's badge into the bottom bar, to show where the Diary is kept.

The Diary shows a cell for each of the diary's 12 days, in order, four to a row.
Each cell is a scrap of paper torn along one edge, with a loose page lying straight on it.
A day you have found is bright, with its place in the diary, 1 to 12, written in black over the page.
A day you have not found is greyed out, with a faint question mark.
A day you have not read yet has a brick rim, and the badge shows a red dot while one waits.
Click a cell to open the day large, handwritten on a white sheet shaped like the pages you find.
The close button, Esc or a click beside the sheet closes it.
The last day was written in the dark: its writing falls apart into scribbles.
Opening or closing a day turns a page.

## Crafting

### Crafting menu

The crafting menu (C) crafts at base speed, about 10 seconds a recipe, and queues up to 99 of each recipe.
Queueing takes the materials from the backpack at once.
Crafting goes on only while you stand still, squatting over the work, or standing and grinding for a recipe made with
the mortar: walking stands you up and pauses it until you stop.
Recipes are grouped by what they make; one that needs a tool you do not carry names it on its card.

A stone chisel takes 2 stone and no tool.
With a chisel you carve Wood parts (1 Wood → 2), a Wooden mallet (1 Wood part) and torches (3 Wood).

### Recipe map

The recipe map icon next to Crafting on the bottom bar opens the map over the whole screen.
Esc or its close button closes it.
Alt-click an item slot, recipe card or item in a storage filter to open the map without acting on the item.
The map scrolls to the item, highlights it and opens its details. Closing the map returns to the panel you came from.
Opening it from the bottom bar or by Alt-clicking lets the game run underneath.
Opening it from a goal keeps the pause menu open underneath.
Movement controls are disabled while the map is open.
An item discovered while the map is open reveals its name and icon without reopening the map.

- The map groups items by category. Coal and the iron, steel and tin chains are in **Metals**. The wheat chain is in
  **Food**. Cotton seeds, Cotton, Cloth, Pipe insulation and the Insulated pipe plan are under **Farm**. Follow the arrows from a material to what it makes. A building branches from the material it costs most.
  Discovered cards can show where an item is made or found. Marking a mine site reveals its plan.
- Items the settlement has made, gathered, bought or started with have a filled icon slot, as do their materials.
  Anything you can see elsewhere in the game shows too: every building in the build menu, everything made by hand,
  what a built station makes, what you hold, what a goal in the Goal Log names, and the resources you have seen.
  Everything needed to make those shows with them: build costs, ingredients, fuels and tools, all the way down.
  Until someone makes or builds one, its picture is greyed and its details say **Not made yet** or **Not built yet**.
  Undiscovered items and buildings show as question marks. You can select them on the main map, and the details panel
  shows the same dashed question-mark badge. Their details and Item trees stay hidden until discovery.
- Small icons at the foot of a discovered card show a required tool (gold rim) or an additional resource (blue rim).
  Click one to find that item on the map and light it up briefly.
- Click anywhere on a card to highlight it and the arrows connected to it. The details panel on the right shows how it
  is made, what it requires and what it is used for. The button opens the nearest station that makes it or the crafting
  menu for a recipe made by hand.
- Alt-click a discovered card to open its Item tree in the same window. Direct recipe products appear under **Fuel**,
  **Ingredient** or **Tool**, and can appear under more than one use. **Buildings** shows what primarily costs this
  material. **Actions** shows what the item is for. A shovel separates **Dig up things.** for stumps, bushes,
  nettles and beach sand from **Dig holes** on open ground. The pickaxe lists **Mine ores** for extracting resources.
  The pickaxe lists **Excavating a mine** and hammers list **Building a mine**.
  All bottle fills share a single **Bottle** card. Bottle and Steel bucket both show **Transport liquids**.
  Water shows **Drink**, **Water farm plots** and **Water saplings**. Berry jam shows **Food**.
  Routine container handling is not listed.
  When a tree has one result, it connects the item and result on a straight line.
  Tools that can strike wolves show **Weapon**, including Torch and Steel bucket. Torch also shows **Source of light**.
  Mortar and pestle is a recipe tool only.
  Items Town buys say **Can be sold for profit.**
  A station's tree shows what it makes. Empty branches are hidden. Click a card to highlight it on the main map, or
  Alt-click a discovered card to open its tree. The upper-left **Recipe map** button returns to the view you left.

### Crafting bench

The rough-hewn Crafting bench costs 10 Wood. It works twice as fast as hand crafting and needs you or an assigned worker.
It has a chisel slot, a hammer slot and a mortar slot, and a slotted tool's speed multiplies its rate.
You can also work the bench with a tool from your backpack, and the faster of that and the slotted one counts; a worker needs the tool slotted.

Use a chisel to carve Wood parts, a Wooden mallet, torches or a mortar. Use a hammer for these recipes:

| Recipe | Takes |
| --- | --- |
| Wood crate | 6 Wood |
| Steel axe, pickaxe, shovel, hammer | see Steel tools below |
| Steel chisel | 1 steel part + 1 wood part |
| Rake | 1 steel part + 2 wood parts |
| Bug net | 5 nettle rope + 1 wood + 1 wood part |

Some recipes need a better tool:

- Tin cans (1 tin sheet → 2) need a steel hammer.
- The Gravel recipe (1 stone → 10 gravel) needs a steel hammer and is made only at the bench.
- The Stone bricks recipe (1 stone → 2 stone bricks and 1 gravel) needs a steel chisel and is made only at the bench.
  The stone starts rough on the bench, loses its corners and takes the shape of a brick.
  The two goods have their own slots. A finished batch waits until both fit.
- A mortar and pestle (3 stone, by hand or at the bench) needs a steel chisel.
- A steel water bottle (1 steel sheet + 1 wood part) needs a steel hammer.
- An empty lantern (1 glass jar + 1 steel sheet + 1 wood part) needs a steel hammer.

Nettle rope (1 nettle → 1 rope) is the one recipe a better tool spoils: it is made only at the bench and only with a wooden mallet.
The mallet may be the one in the bench's hammer slot or one in your backpack, whichever hammer the other is.
You can select Nettle rope with a steel hammer fitted. Pressing **Craft** queues and loads nothing if you have no mallet, and says "Steel hammer will damage the fibers."
The recipe popup gives the same reason. The warning also appears if you choose Nettle rope under **Currently producing** with only a steel hammer.
Nettles can still be put into the bench's slots by hand, where they wait for a mallet.
A worker needs the mallet in the slot, so a bench with one hammer slot makes either rope or what a steel hammer makes.
One Nettle rope makes five Nettle fish line at the bench. Separating the line takes no tool.

At the same bench, weave 2 Cotton into 1 Cloth. Combine 1 Cloth, 2 Cotton and 1 Nettle rope to make 4 Pipe insulation.
Neither recipe needs a tool. One cotton harvest supplies the cloth and padding for four sections.

A better tool always does a plainer tool's work; the steel chisel works twice as fast as the stone one.
The stone chisel itself is only knapped by hand.

### Steel tools

The anvil turns one steel bar into one steel part or two steel sheets, and one tin bar into two tin sheets.
Anvils only work while someone stands at them hammering, with a steel hammer.
The anvil's hammer slot takes only a steel hammer.
You can also work the anvil with one from your backpack, while a worker needs it slotted.
The steel hammer's speed multiplies the anvil's rate, as a tool's does at the bench.
Making a steel hammer takes steel parts, so the first one is bought at a trading post.
A small steel tool such as a hammer takes 1 steel part and a big one such as an axe, pickaxe or shovel 2, plus 1 wood part for the handle.

### Weapon station

The weapon station costs 10 planks, 2 steel sheets and 4 steel parts.
Like the anvil it only works while someone stands at it, you or a worker with the Produce job, and it has a chisel slot and a hammer slot that take only steel ones.
You can also work it with a steel chisel or hammer from your backpack, while a worker needs the tool slotted.

| Recipe | Takes | Tool |
| --- | --- | --- |
| 10 shotgun shell casings | 1 steel pipe | steel chisel |
| 1 shotgun shell | 1 casing + 1 black powder + 1 steel part | none: the press |
| Makeshift shotgun | 2 steel pipes + 2 wood parts + 2 steel parts + 1 nettle rope | steel hammer |

A shell is pressed by holding the lever of the press down for 2 seconds: whoever works the station leans on the lever until the shell is done, lets it up and brings it down again for the next.
The press turns on its base to face whoever works it.
None of the three is bought or sold.

Choose **Service a weapon** above the recipe groups to show the Service input and output in place of crafting. Put any weapon into the Service input to start.
After four seconds of work at the station, by you or a worker with the Produce job, collect the same weapon from the Service output.
Servicing resets a shotgun's condition without changing the shells or casings inside. It uses no new ingredients. Choose a recipe card to return to crafting.

## Furnaces, steel and glass

### Beehive coke oven

The brick dome is 3.5 m across. Leave dry, open ground at the foot of the steps and in front of the bottom window.
Bring four Coal to the input slot and use **Load hatch**. The player walks to the steps if needed.
Climbing the six steps, tipping the pan and coming back down takes about six seconds. Walking away before the pour leaves the Coal at the steps.
Once the Coal is in the hatch, the oven makes three Coke on its own in 24 seconds.

Select the Coke output slot to walk to the bottom window, open the iron door and rake the Coke into your backpack.
The stroke takes about three seconds. Walking away before the door closes leaves the Coke in the oven.
Give a worker **Work** to load the hatch or **Haul** to bring Coal to the steps, rake out finished Coke and take it to storage.
If you leave the game before tipping the Coal, your progress waits for you at the hatch. Another player can choose **Start new load** to begin from the start.
The Worker assignment window warns that an ordinary worker can slip into the hatch and die.
Skilled workers eliminate that risk. Their tier shows on the hiring offer and on their worker page.

Reaching a mine’s 20 m timber limit reveals **Steel supports** and starts **Metalworking** with **Buy the book**.
The furnace badge in **Steel supports** shows which book unlocks it, then opens the furnace’s Recipe map entry once the plan is learned.
**Show in Schematics** opens the closest Trading post and scrolls its price sheet to the Metalworking book.
Order it from Town. **Read the book** appears when the cart returns with it in the mailbox.
Take the book and use its **Read** shortcut in the backpack. One read teaches the settlement both the Beehive coke oven and Industrial coke furnace plans and reveals **Build a Beehive coke oven**.
A schematic building’s name and build cost appear in the Recipe map after the settlement learns its plan.

### Industrial coke furnace

The Industrial coke furnace holds up to 18 Steel bars in one melting pot.
Choose a mold on the recipe board. The bucket above the recipe shows how full the pot is out of 18 bars.
The number below the Steel bars shows how many one casting takes.
Stock Steel bars in the input slot and Coke in the fuel row below the progress bar.
Use the **Refill furnace** icon above the Steel bars. The operator tips up to six whole ingots at a time straight into the open pot until it is full or the supplied bars run out.
Each ingot clinks as it lands in the pot. If you walk away once the bars start falling, that lift finishes and the remaining stock waits.
A cold pot takes 14 seconds to heat. At working temperature the ingots soften and sink into the rising steel over 2 seconds.

The dial marks the pot temperature in °C. The bar under Craft shows melting progress. The smaller bar beside the Coke counts down the current fire.
Each Coke burns for 60 seconds. The fire takes another Coke while there is steel in the pot or a defective casting to remelt.
Once empty, the furnace finishes the burning Coke and cools. Without fuel the pot cools over 14 seconds. Add Coke to heat the steel again.

The long Steel beam mold holds six bars. The Steam cylinder and Steam flywheel molds each hold two.
The mold on the bed changes with the recipe. Steel fills the cylinder’s wider ends or the rim, spokes and hub of the wheel.
Select the furnace and hold **Craft** or **Space** to walk to the tap and pour.
Release when the marker on the casting bar beside the dial reaches the green zone. Releasing before steel flows cancels the pour.
Once the casting cools, the operator takes the mold lever and tips the casting onto the tray as part of the same job.
If the operator leaves before the casting slides out, choose **Resume tipping** or let a worker finish.
Take a finished Steam cylinder or Steam flywheel from the output slot. When you switch molds, earlier castings stay available in the smaller slots below.
Two ordinary carriers can lift the finished Steel beam. Leave both ends clear and move it off the tray before the next pour.

- Release early and a short casting remains. The unused steel stays in the pot.
- Hold too long with spare steel and the full mold overflows. The casting stays intact. The spill turns one extra bar into Steel waste and can burn the operator and bystanders. With just enough steel for the selected mold there is no surplus to spill.
- Choose **Remelt casting** after a short pour. The operator lifts each piece with both hands, carries it around the mold and sets it on the loading pan. The pan tips both pieces back into the pot. If interrupted, the next operator picks up where the last one stopped.

Assign **Work** to refill, pour and remelt, or **Haul** to stock the furnace and collect Steel waste.
Players and ordinary workers risk burns while refilling. Ordinary workers can also close the tap too early or too late.
A Skilled worker times the pour correctly and avoids these incidents.

### Other furnaces

- The stone furnace smelts 2 iron ore into an iron bar and 2 tin ore into a tin bar over coal or charcoal.
- It also burns 2 wood into 1 charcoal, sears meat and bakes bread (see Cooking) over wood, coal or charcoal.
- The reinforced furnace smelts 2 iron bars and 2 coal into 2 steel bars, burns only coal from its fuel slot, and needs heat from manual or worker-operated bellows. Steel forms from 1450 °C; below that it keeps burning coal without making steel.
- Walk around the reinforced furnace's bellows. When building, leave dry ground underneath them, room to work them behind the furnace, and room for the glass blower at the front.

### Glass jars

Choose Glass jar at the reinforced furnace and fit one Steel pipe in the Glass blowing pipe slot.
The pipe stays in the slot at the end of the batch.
Each attempt uses 5 Sand and needs a coal fire.

Work in pairs.
The glass blower stands in front, faces the furnace and aims the pipe at the glowing center of the chamber.
A player counts as the glass blower while standing still within 1 m of that spot, and steps onto it after half a second
without input.
Select the Glass jar card and use Craft to walk there.
The other person presses Space or clicks Pump to walk to the bellows and work them.
Either job can be done by a player or a hired worker.
If either player collapses, the batch waits for someone to take their place.
Leave clear ground at both ends.
Each player works at the closest available work spot.
A manual stroke adds 145 °C for either furnace recipe.

A jar takes 10 seconds between 1,300 and 1,600 °C.
If the furnace cools, progress waits.
Stop pumping above 1,600 °C.
If it stays that hot for more than half a second, the glass melts off the pipe and falls to the ground.
That attempt's sand is lost. The furnace starts a fresh batch once it is in range again and supplied.

## Cooking and canning

The Burnt steak recipe cooks 2 raw meat over the fire at the stone furnace to make 2 burnt steaks.
Each dough bakes into 4 bread at the stone furnace.

The cooking table (2 steel bars, 6 stone, 8 planks) is a steel grill over a stone firebox with a plank counter and a mortar slot.
With a mortar and pestle slotted and someone working it, or carried by you while you work it, it crushes 10 berries into 1 serving of crushed berries and grinds wheat into flour.
Whoever works it takes the mortar off the counter, holds the bowl in one hand and grinds with the pestle in the other.
You can do both by hand from the crafting menu with a carried mortar, standing and grinding the same way.

Dough is kneaded by hand at the table, with no fire, and only while you or an assigned worker work it there:

- 1 flour + 3 liters of water → 3 dough

Its other recipes cook on their own:

- 2 servings of crushed berries → 1 L of berry jam, over one wood, coal or charcoal
- 1 raw meat + 1 liter of water → meat stew, over one wood, coal or charcoal

Pour jam into a bottle, steel bucket or barrel. The same bottle shows pink gauge bars for jam and blue bars for water. Each can of jam takes 1 L and 1 tin can.
The canning station (2 steel bars, 8 planks) seals jam or meat stew over one wood, coal or charcoal.
A worker assigned to haul for the Canning station can take an empty steel bucket from a tool station or storage that gives it out, fill it with loose Berry jam from a Cooking table, and bring the jam straight to the Canning station.
The worker puts the empty bucket away where it can be taken out again for the next trip.
Town buys canned jam at a base price of 80 coins per can, but does not buy loose or bottled jam.
Raw meat sells as it is, in crates.

A berry restores 5% hunger and crushed berries restore 55%. A liter of bottled jam or a can of jam fills hunger to 100%.
Hunger stops at 100% unless meat stew fills it past that point.

Cooked food descriptions in item slots and the Recipe map show how much hunger they restore and list their **Effects**:

| Food | Effects |
| --- | --- |
| Bread | **Carb load** makes Shift sprinting 25% faster for 4 in-game hours. |
| Burnt steak | **Protein recovery** restores health at the normal sleep healing rate for 4 in-game hours, even while awake. While you sleep it adds to sleep healing, so you heal twice as fast. |
| Meat stew | **Well fed** fills hunger to 150% and lasts until it falls back to 100%. The hover countdown shows how long the extra hunger will last at your current pace. Stew also gives **Protein recovery**. |
| Berry jam | **Vitamins** heals up to 10 normal HP and fills 50 bonus HP for one in-game day. Damage spends bonus HP first. Healing fills normal HP first, then the bonus. Only health above 100 HP is lost when Vitamins wears off. Jam also gives **Carb load**. |

Canned food gives the same effects as the original food.
Another serving adds each timed effect’s full duration to its time remaining without making it stronger.
Food effects end when you die.

Both stations, like the stone furnace's food recipes, take wood, coal or charcoal in their fuel slot.

## Storage

### Wood crates

A wood crate holds 12 items in total, as one stack or as single items, and its slots grow and shrink with its contents.
Place one from the hotbar, or pick it up from the backpack and click open ground; click it to open it, and hold right mouse on it to pick it up with its contents packed inside.
Double-click a crate in the backpack or on the hotbar to open it as storage.
Right-click also opens it from the hotbar.
Even an empty crate works like a chest with the backpack, and you can put it down from there.
Picking up the open crate itself closes it, and it is then a held stack like any other.

Workers never open or place crates; they pack them at a packing station.
A placed crate takes part in worker automation like a chest: gatherers and haulers store in it and take from it by its filters, and it offers Haul.
Its filters never name a crate, and no worker puts a crate into it.
A crate of goods keeps its filters when picked up and put down again; an empty crate loses them.
Putting a crate inside a crate asks first; saying yes ends the game.

### Steel barrels and buckets

A crafting bench with a steel hammer makes a barrel from five steel sheets and two steel parts.
It makes a bucket from three steel sheets, a steel part and a wood part.
The barrel recipe takes 30 seconds of base work before the bench and hammer speed bonuses.
Barrels stack in the bench output.
A pile stores empty barrels together, or barrels of one liquid at any fill, such as "Steel barrel of water".
You can carry stacks of empty barrels alongside one barrel containing water or jam.
Workers carry a single barrel in both arms and keep their tool slot free.
Carrying a barrel prevents sprinting.
A player carrying liquid in the barrel braces it and walks.
Each liter makes the carry slower, down to half speed at 50 liters.

Double-click a barrel in the backpack or on the hotbar to open its liquid slot.
Right-click also opens it from the hotbar.
Select it on the hotbar to place it.
Hold right-click on a placed barrel to pick it up without losing its contents.
Pour from a bottle or bucket into its one slot, or take liquid back into vessels in your backpack.
Water and jam cannot share a vessel.
Filling from an empty stack fills one barrel in the opened cell and stores the remaining empties elsewhere in the backpack.
The pour needs room for the split before it uses any water.
Sorting the backpack or swapping the opened barrel's cell returns you to the backpack.
Shift-click or Ctrl-click a vessel to pour into an open barrel, including vessels bound to the hotbar.
Pick up a barrel holding water or jam and put it down on a bottle or bucket that takes its liquid, in the backpack or in open storage, to fill that vessel as far as it goes; the barrel stays in its slot, and on the cursor while it still holds some.
The tool station keeps its vessels empty, so a barrel fills none there.
A placed barrel's single filter names its liquid, like a pile's filter names its resource.
A barrel put down empty takes no water from workers until its filter names water; one put down with water in it names water at once.
A barrel holds 50 liters.
A steel bucket holds 10 liters and hangs by its handle on the tool rack.
Selected on the hotbar or in hand, a bucket of water or jam pours out while right-click is held on open ground: the player walks to the spot and tips it, a liter every half second, and the liquid is gone.
Held on a farm plot that is not ripe or a planted sapling, a bucket of water waters it the same way, from the plot's edge, until it takes no more; a ripe plot is harvested instead.
An empty bucket swings at the pointer on right-click.

A placed barrel offers Haul.
A cabin offers Haul while its roof barrel is mounted.
A worker fills the bucket or bottle in their tool slot at the lake or a nearer full placed barrel, then pours it
into the barrel they were assigned to stock, while its filter names water.
Workers can fetch a bucket or bottle from the tool rack.
They climb the outside ladder to fill a roof barrel and then climb down.

### Packing station

The packing station (8 planks, 4 wood) packs one good into crates.
Click the slot at the top to choose the good from everything a crate holds.
Its two inputs each have a limit of 64, one for the chosen good and one for empty crates.
Tools take individual spaces, with room for up to a crate's worth.
It packs one item every 1.5 seconds while you or an assigned worker work it.
The crate being packed shows on the right with how full it is; a full crate waits there until someone takes it.

- Produce: works the station.
- Haul: carries out the full crate, and anything it no longer packs, to storage; brings the good and empty crates, up to a stack of each ([hauling](#hauling)).

Workers deliver the good straight to the station while its input has room.

A crate of one good is a kind of item that filters can name: "Crate of bread" in a chest's filter, or in the trading post's.
A full crate goes to the nearest storage whose filter asks for that crate, otherwise to the nearest storage taking everything.
A pile of crates takes more crates of the same good.

### Piles

A pile (12 planks) is a 3×3 yard for one resource, holding 14 stacks that show as a heap of the resource itself, bigger the more it holds.
The heap rests on four wooden pallets in a square.
Its resource is set by its filter, which has one row and one item: what workers bring is also what they take.
A new pile takes nothing from workers until its filter names a resource.
Set the filter on an empty pile, or put a first resource in by hand and the filter is set to it.
From then on workers store and take only that, and anything else is refused, by hand too: "This is a wood pile."
The filter stays when the pile is emptied.
It can be taken off or changed only while the pile is empty, and a new resource goes on only once the old one is off.
A bottle, bucket or barrel of one liquid is one resource at any fill, so a "Bottle of water" pile holds full and part-full bottles; empty bottles go on a pile of their own.
Crates of one good are one resource per good, and crates of mixed goods are one resource, "Mixed crate".

The label above a pile in sight shows the same title as its panel, such as **Pile · stone**.
Piles are walkable and snap edge to edge to a pile beside them, so they line up in neat grids.

### Compost

Switching a pile to compost adds a raised border of two stacked planks on each side.
The compost switch in the header of an empty pile with no filter makes it take leaves, grass, Organic waste and any food, cooked, raw or half-made, and turn 4 units into 1 fertilizer every in-game hour.
It keeps its own filters. An empty bottle stays in the pile after its jam composts.
Check the input filter on an older compost pile and add Organic waste if needed for worker deliveries.

Workers bring leaves and grass to it first, and food only when no other storage takes it.
**Skip food delivery** stops food deliveries, while food put in by hand still composts.
A worker on its Tend job fetches what its filters take from storage and carries the fertilizer to storage.

### Filters

Storage input filters govern automated deposits; output filters govern worker withdrawals.
An empty row lets nothing through.
**Everything**, the cell marked A first in the item list, lets every item through and stands alone in its row: adding it takes the row's items off, and adding an item takes it off.
A new chest, placed crate or tool station takes nothing in and lets everything out: its input row is empty and its output row holds A.
A trading post with A asks for every kind of packed crate, and compost with A takes everything that composts.
Piles and barrels name one resource and have no A.
A row shows its items in the order they were added.
The item list that **+** opens shows items in groups, each simplest first: what is gathered, grown or bought, then materials, tools, containers and food, and last crates of goods.
Bottles, buckets and barrels come among containers twice: empty, which takes only empty ones, and holding each liquid, such as "Steel bucket of water", which takes them at any fill.
Filled bottles show the liquid in the bottle icon, while filled buckets and barrels show a small drop for the liquid beside the container.
Mixed crates show the crate icon.
No storage names a bare liquid such as water: placed barrels and stations take liquids.
A tool station holds buckets and bottles only empty: a worker done with one that still holds something stores it like a load.
**Clear** takes everything off both rows, so nothing goes in or out.
Manual inventory transfers ignore these automation filters, and so does a page's Store all button.

A load a worker carries goes to the nearest place that asks for it:

- a chest, pile, placed crate or trading post whose input filter names it, or a packing station packing it;
- a station whose recipe uses it, into the input slot or the fuel slot, up to a stack;
- a farm plot short of seed or fertilizer for a sowing, or a mine site short of a material.

Only when none of those has room does it go to the nearest storage taking everything (A).
With none of those either, the load goes back, wherever it came from, to the nearest building whose output filter lets it out, up to one stack of it.
Storage counts by the output filter set on it, so a new chest or placed crate, whose output row holds A, takes back anything it holds.
A building with output slots has an output filter of what it outputs: a station its recipe's product, a farm plot its harvest and Organic waste, and a packing station crates of its good.
With no such place, the load stays in hand: the worker says "Holding … · no accepting storage" and goes on with the jobs of their list that need no hands, such as Produce, Bellows and Farm, until something takes it.
Workers send a load elsewhere when a filter changes or a slot fills while they carry it.
A hauler sizes a load carried out again when picking it up, to what the place it goes to still has room for.
A chest or pile near a source fills first and buffers the goods; without one, a gatherer walks each load to the nearest station with room.

### Hauling

A worker on Haul carries one load at a time for their station, up to 12 items or one packed crate.
The next load is picked in this order:

1. an input or the fuel slot that holds less than one batch;
2. an output that is full, or anything another recipe left in the slots;
3. the input or fuel that covers the fewest batches;
4. the output that holds the most.

Inputs and fuel are filled to a stack.
A load of something the recipe uses both as an input and as fuel, such as coal for steel, is shared between the two slots as a batch uses them: of 12 coal, 8 go in as input and 4 as fuel.
A station keeps the goods it makes when no storage takes them, and goes on working until its output stack is full.
Workers fetching a station's inputs take them from storage or straight from another station's finished goods, such as steel parts from the anvil.

A chest or placed crate offers Haul too.
Its hauler first carries out what its output filter lets go, to the nearest place asking for it: never to storage taking everything.
Then they bring what its input filter names, from storage or from a station's finished goods; A names nothing to bring.
Two storages that both ask for an item never pass it to each other.
So a chest asking for crates of bread sends them on to a trading post asking for them, but not to another chest asking for them.
In a haul group, every carry for a chest or crate ranks with an input short of a batch, before full outputs and topping up.

### Felling trees

Felling a tree with an axe leaves its fallen trunk and stump. Hold the right mouse button on the fallen trunk to cut it into Logs. An adult tree normally gives two Logs, and smaller trees can give one.
The final cut needs enough clear, dry ground for both carriers at each Log. If the ground is blocked, the trunk keeps its cuts and its Wood until there is room.
One person can hold the same button on a grounded Log with an axe to split it into Wood on the spot. The chopped pieces go into the backpack and fuel campfires or go into the usual Wood recipes. A woodcutter fells trees, cuts their fallen trunks and splits the Logs, hauling the Wood as their hands fill.
The finishing axe strike breaks the Log into short pieces that scatter across the ground.
To make Wood planks, buy a handheld saw from the Trading post and take it from the delivery box. Put it on the hotbar and select it, then hold the right mouse button on a grounded Log. The player walks to a dry spot at either end and saws along the grain. If the tide floods both ends, wait for the water to recede or move the Log onto dry ground when it can be carried. Pick up the boards where the Log lay. A full Log from an adult tree gives 20 Wood planks. Smaller or partly split Logs give fewer.

### Sawing station preview

For a review with separate, disposable save slots, run `./build.py play -- --sawing-station-preview --file-prefix sawing-review-`.
The preview makes the plan available without a material cost.
With the preview off, the plan stays out of Building plans and the Recipe map. A saved hotbar binding is unavailable until the preview is enabled again.
With the preview on, the Wood planks entry in the Recipe map also links to the Sawing station.
Turn it to leave dry, level ground at both ends and space beside the feed rollers.

Select a whole Log and choose **Carry with a worker** or **Send two workers**, then select the Sawing station.
The carriers guide the Log onto the rollers and it settles into the frame.
On the station page, choose **Take an end of the joint saw**, or use the hard hat to assign a worker to **Saw**.
Two people must reach opposite ends before the joint saw moves.
While holding an end, the player pauses hand crafting and takes no part in nearby hammering.
Walk away or use **Leave the joint saw** to stop working with the other operator.
A replacement operator can finish the cut from where it stopped.
On the final stroke, the crew lifts the blade and the Wood planks slide off the frame. Pick them up opposite the rollers.

A full Log yields 20 Wood planks. The joint saw takes 1.8 seconds of active cutting and can work one Log at a time.
Saving keeps the Log and its cut on the frame. After loading, the crew take their places again.

### Heavy carrying

A whole Log or Steel beam takes the combined Strength of two ordinary people. Select the load and choose **Carry with a worker** or **Send two workers**, then select a spot on dry ground. The nearest available crew walk to its ends. Feel out tight turns or choose a wider route when the people or the load would hit something.

With a worker at the other end, movement keys take over. After half a second with the keys released, the worker leads toward the chosen spot again. Press Esc to set the load down early. The load's page also offers **Set down** to the player who ordered the carry.

Saving during a carry keeps the load where it is. On loading the save, it lies on the ground and the carriers are free.

### Tool station

The tool station (8 planks, 4 stone) is a rack with four slots for tools, buckets or bottles, including bottles holding jam. Workers use only water vessels for water jobs.
Workers need tools for some jobs:

- an axe to chop wood;
- a pickaxe to break boulders and mine ore and coal;
- a shovel to dig up stumps and bushes;
- a hammer to fit a mine;
- a bug net to catch firebugs.

Leaves, berries and loose pieces need no tool, though a rake gathers leaves three times as fast as bare hands; a worker takes a rake when a tool station has one.
A worker without the tool walks to the nearest tool station, takes the best tool of that kind and works at its speed.
They put it back when the job in hand has no use for it or when heading home at dusk, into a tool station whose input filter takes it.
A new tool station takes nothing in, so set its input to A or name the tools for workers to put theirs back.
If there is none, the worker goes to the nearest known spot of the same job that they can work, one that needs no tool or one whose tool is to be had, and to loose pieces only after those; with none of those either, they wait, a message says once what they need, and they carry on as soon as one is put in.
A gatherer whose spot runs out goes on to the next known spot of the same resource, and to loose pieces of it only once no other spot is left.

Woodcutters skip trees that have yet to become adults.
Stumps are part of gathering wood.
After splitting a tree’s Logs, a woodcutter digs up its stump if a tool station has a shovel. When looking for another spot, they choose the nearest known tree, fallen trunk, Log or stump they have the tool for.
With no shovel to be had they leave stumps and go on chopping.
A worker carries one tool at a time, so they swap the axe for the shovel at a tool station and back.
Digging up bushes is a job of its own: a worker given a bush goes on to the next known bush and never rakes leaves, and a worker raking leaves never digs up a bush.
A dug-up bush gives 36 leaves, which a worker carries off 12 at a time.

Nettles and firebugs can be given to a worker like any resource, each as a job of its own.
A nettle picker says what tool they wait for.
A firebug catcher takes a bug net and catches the firebug they reach, but workers leave at dusk, before firebugs come out, so a catcher finds none to catch yet.

A worker on the station's Stock job brings the tools its input filter takes from other storage to the rack.

Leaf spots lie beside the trunks of oaks and some mangroves.
Gather them by hand, or pull a rake through them with both hands to gather them three times as fast.
Fresh leaves fall at dawn under live oaks. Leaves already on the ground can still be gathered after felling.

## Steel piping and water pumps

Place a water pump in the freshwater lake’s shallows with its handle facing dry ground.
It costs 4 steel bars, 10 stone and 4 wood parts.
Select the pump and click **Pump** or press **Space**.
Your character walks around obstacles to the handle on the bank if needed, then pumps once.
Moving yourself or changing the selection cancels the walk.
Aim at the pump to select it, including its thin lever and piston.
Aim beside it to collect water when the shore is open. The pump draws water from below the ice all winter.
You can also assign a worker the **Pump** job.
The pressure gauge reads from 0 to 5 L/s.
Each short tick is half a liter per second, the gain from one stroke.
Ten consecutive strokes reach full pressure.
After the last stroke finishes, pressure falls to zero over 10 seconds from full.

To pump under steam, select the empty **Steam engine slot** to fit a Steam engine from your backpack. You can also pick up the engine and put it into the slot.
Load Coal to run the fitted engine. It sits beside the pump and draws water from the lake intake automatically.
The flywheel turns and pressure builds while the engine runs. When Coal runs out, pressure drains away as it does after a hand stroke. Add Coal to start the engine again.
Select the fitted engine in its slot to return it to the backpack. **Pump**, **Space** and the worker's **Pump** job still work by hand.
The same intake supplies the pipes under steam or by hand, with solid ice or an open hole above it. Insulate the pipe run to keep it working in winter.

At an anvil, use a steel hammer to form one steel bar into one stackable steel pipe in 10 base seconds.
Put the hammer in the anvil’s hammer slot for a worker to use.
In building plans, pick **Steel piping** to open the cutaway and dim the surface.
Thin blue outlines mark the pipes, trench edges and building inlets against the exposed earth.
Empty pipes show bare steel.
Water turns a pipe and inlet blue, and jam turns them red, even at zero pressure.
Left-click to lay a steel pipe.
Right-click to take one back up.
Press R for a quarter turn and T to cycle through straight, T-junction, cross and L-shaped elbow.
The pipe plan stays active after the last pipe so you can still take pipes up.
Press Esc to finish.
Pipes join across a shared tile side when both openings face each other.

Run the line through the tile outlined in blue under the pump and each building it serves.
A vertical pipe joins each building with plumbing to the line.
A pipe beneath a building with empty or incomplete plumbing rises partway, with a dotted guide across the remaining gap.
Put 10 steel pipes in a building's **Plumbing** slot, in the Tools window beside its page, to install its plumbing.
You can add them in batches.
Removing steel pipes from the slot disables the building's plumbing.
Taking down the building or picking up a barrel gives the installed steel pipes back.

| Building | What it takes from pipes |
| --- | --- |
| Placed steel barrel | Fills its 50 L tank |
| Cabin | Fills a mounted roof barrel through a pipe up the outside wall |
| Tunnel site | Receives 300 L of fresh water for the stone lining |
| Cooking table | A brass tap over a splash plate fills the water input for the next queued batch, or batch of what it produces |
| Farm plot | Four low sprinkler heads water the soil while the irrigation valve is open |
| Canning station | Berry jam for the next queued can of jam, or the next one it produces |

A cabin can connect to the line before a roof barrel is mounted.
An open farm valve lets the sprinklers spray whenever water arrives, including on fallow or ripe plots. Closing it leaves water available to the rest of the pipe network.
Water fills the line outward from each running pump, up to 1 L per tile.
A nonempty plumbed barrel supplies its liquid at 1 L/s plus 1 L/s for every 10 L it holds.
It fills empty pipes even with no building drawing liquid. Its own pipe line does not drain straight back into it.
When no lake pump is feeding them, connected barrels of the same liquid equalize as the fuller one feeds the emptier one.
Water and jam need separate lines. You cannot join lines that already contain different liquids.
Buildings that need water share the available flow evenly.
A closed tap can have a full pipe at its inlet.
When pressure falls to zero, water stays in the pipes for the next building that needs it.
Cutting a line leaves the water in each surviving section.
Click the round Layer button below the left side of the status bar to switch between the surface and underground.
The caves show on the underground layer behind the cliffs: green where you can stand, yellow where you bend and orange where you crawl.
Each wolf den's mouth has an orange dot, joined by a dashed line to the end of the crawl behind it.
A passage that crosses over another without joining it is drawn across it.
Click a laid pipe underground to see what it holds and its available flow rate in L/s.
The remove tool still switches layers with right-click and takes up a pipe or a surface object with left-click.

Choose **Insulated pipe** in **Building plans** (B) to lay a wrapped section for 1 Steel pipe and 1 Pipe insulation.
Use the same plan on an existing section to spend just 1 Pipe insulation. Its shape, direction, contents and connections stay in place.
Connected insulated sections share one continuous wrap through bends and branches. Green rope ties mark the ends of the wrap.
Taking it up returns the Steel pipe. The insulation is used up.

In winter, water in an uninsulated steel pipe freezes and bursts that section.
It spills its water and stops flow through that tile until repaired. Empty pipes, insulated pipes and pipes holding jam stay intact.
Burst sections show in orange underground and carry a broken-pipe marker. Their markers also show above ground within sight. Insulated sections carrying water show in teal.
Select a burst section and open **Worker assignment** to give a worker **Repair** duty there.
The worker brings a hammer, digs to expose the pipe, crouches to repair it and fills the hole. For pipes under a cabin, they open the ground beside its outside plumbing.
The opening shows adjoining pipes where the run continues into the soil.
Once every burst in a run is repaired, the run can carry water again.
A bare section bursts again if it takes on water in winter.
You can insulate a burst section before the worker finishes. It still needs the repair, then it can refill safely.
A closed irrigation valve stops the sprinklers. Water can still fill and burst a bare pipe below that plot.

## Caves

A cave opens as a hole at the foot of the left cliff, near the valley's inland end.
Walk into its mouth to go in, and walk back out the same way.
The far exit opens onto the [Badlands](#badlands).

After its stone deposit is cleared, you can walk through that mouth in either direction.
The view goes dark for a moment as the valley gives way to the cave.
From the valley, the entrance looks darker than the cliff around it. During the day, you can still follow the light on the floor as you enter. It fades farther down the tunnel. Beyond the entrances, only a torch, a lantern or the cave's campfire lights the rock.

You walk where the ceiling is high, bend over where it is low and crawl where it is lower still.
Where you can stand you jog and sprint as you do outside.
Bent over or on hands and knees you are slow and cannot sprint.
The way in is low, then high enough to stand between its two forks, and its last stretch is a crawl.
It opens into a room where you can stand, with an old campfire in its middle.
Everything past that room and the first fork lies behind a crawl: the skeleton with the diary, both dead ends, the blocked exit, the outer loop and the long passages toward dens 3, 4 and 5.
The campfire room is reached only through that crawl, so a lantern is the light to carry there.
Only the way from the entrance to the start of den 2's own crawl needs no crawling.
Where one passage crosses another without joining it, it passes over or under.
You walk wherever the drawn floor is open, except through a gap narrower than your body, about 44 cm, on your feet or on hands and knees.
Against a wall you slide along it and round corners as you push on.
Wherever you have walked you can walk back, so you cannot get stuck.
No wall thinner than 2 m stands between two passages on one level: where they would come that close they run together, and a fork opens out until its corners are that thick.
On hands and knees you hold a lantern out in front, clear of the floor.
The overhead view cuts the walls low at a fork so you can see each way out.
In lantern or torchlight, a faint strip of worn rock shows where the passage branches or turns.
It fades into the floor on long, straight stretches.
A wall between you and the camera is left out of view down to a low rim along the floor's edge, which shows where it stands.
Where your passage runs under another, the one above is left out of view round you.
Bent over, you carry a lantern out in front of you at the height of your chest.

You keep the overhead camera angle and zoom you walked in with.
The bracket keys, movement keys and mouse wheel work the same underground as outside.
The Layer button shows the caves on the underground layer.

The options have "Cave minimap (debug)", for work on the caves, off at first.
While it is on and you are underground, a small map at the right of the screen shows the passages round you in the same three colours, a white dot with a line for where you are and the way you face, and whether you stand, bend or crawl.

A lit torch is safe while you stand or bend over.
In a crawl its flame is under your face: it burns 5% of your full health each second, with a hiss and a groan.
The first burn says "Torch burns you in tight spaces" and opens a goal whose lantern icon takes you to the lantern in the crafting tree.

Click what you find to walk over and take it:

- a diary beside a curled-up skeleton, at the end of a side passage;
- a half burned page in the ashes of the old campfire. A click on the campfire takes the page first. With the page taken it is a campfire like any other: click it to feed and light it;
- a steel pickaxe by loose bones in one dead end, and a torch by a skull in another.

Follow the passage past the skeleton to reach the stone deposit blocking the far exit. Select it to see how much of its 100 stone remains.
Mine it with a pickaxe. Rounded boulders and smaller stones tumble out of the pile. The final blow scatters them across the cave floor, leaving room to walk through. During the day, the first narrow beam shines through when 30 stone remain. As you mine, more beams reach different parts of the cavern. When the last rocks fall, you can see the bright opening to the steppe and daylight spreads across the cavern floor.
Everyone shares the deposit's progress, which is kept in the save. Workers cannot be assigned to it.

Where you can stand upright you can build what stands alone: a chest, a campfire, a straw bed, either furnace, an anvil, a crafting bench, a tool station, a cooking table, a canning or packing station, and you can put down crates, barrels and lanterns.
An explosive charge goes down on any cave floor, under a low roof too.
They work for you as they do outside, and you walk round them.
A cabin, a mine, a pile, a farm plot, pipes, a pump, a gravel path and a trading post need the valley and are refused with "That cannot go up underground."
Workers do not go underground: they neither fetch from nor bring to what stands there, and cannot be assigned to it.

Every wolf den is reached only by a crawl.
Each den holds its wolves by day: two of its pack lying at the back, and a guard that always stays at the den.
Six metres from a den you hear growls from it, and four metres from it its guard comes out after you, or after whoever crawls nearer.
A window at the left of the screen shows it, the same window that shows a cabin's door from inside when a wolf forces it.
Space strikes at it: a punch at its muzzle when you face the wolf, a kick back at its chest when you have your back to it. A blow lands only if your fist or boot reaches it.
A blow that lands stops its bite and hurts it, and the fourth sends it back to its den.
With a lit torch or a lantern in hand you punch with it: a blow with a lit torch sends the wolf home at once, and one with a lantern counts like any punch.
Below half health the wolf takes hold of you and drags you toward the den, biting once a second.
It takes you by the leg when your back is to it, and by the arm, head first, when you face it.
You can strike again after the first second.
With one bite left in you, or at the den, it pulls you all the way in and the wolves lying there get up and eat you with it.
If you get out of the crawl first, the wolf follows and fights you on your feet, where your weapons hit it and a torch swing sends it home.
Get out of the caves and it comes out after you, by day as by night, until it loses you and goes back to its den.
A wolf hunting you in the valley follows you into the caves as well.
Beaten, it falls as any wolf does and leaves a carcass to butcher for meat. Its den gets a new guard at dusk.
If you die underground, the recovery box stays where you fell, and one for what does not fit after taking a building down or stopping a craft there stays on the cave floor too.

Bats hang from the ceiling in the campfire room and in the high chamber at the end of the inland side passage.
Watch them fly out through the valley entrance at dusk and return before dawn.
The underground layer shows both bat roosts and how many bats belong to each one.
The colony depends on trees across the valley. Heavy logging shrinks it over successive nights, leaving a few bats in each roost.
As new trees grow, the colony grows again.

Pale saltpeter deposits sit in the walls of the passages where you can walk or bend, as veins of crusts climbing the rock.
Each holds from 10 to 200 saltpeter and is drawn larger the more it holds, shrinking as you mine it.
Mine one with a pickaxe. Workers do not go underground for it. A deposit vanishes when you mine its last piece.
At dawn, the bats leave new deposits on unused stretches of cave wall. The few bats left after heavy logging produce one small deposit per night where there is room. A larger colony produces more saltpeter.

## Badlands

The Badlands lie past the cave's far mouth: a rocky grassland wider than the valley, with layered cliffs and tablelands.
A broad river cuts across it, and two streams run down to the river from the outer ridges.
The river is too deep to wade anywhere, so the land beyond it is out of reach on foot. Steep rock stops you too.
Reeds stand in the shallows and birches gather in groves on the green ground by the water.
New settlements have small oak groves where the grassland meets the cliffs. Their leaf spots hold acorns.
Its trees, rocks and bushes are like the valley's: chop the trees for wood, mine the rocks for stone and dig up the
bushes with a shovel.
Some birches away from the water and some bushes have dry, straw-coloured leaves.
Deer and boars roam the grassland. Boars root through leaf spots for acorns, leaving the leaves.
Boars also raid nearby Badlands farm plots. They pick a spot among the crops and dig with their snouts for several seconds, scattering soil as they root up growing or ripe crops.
Torn plants remain in the churned soil until a Farm worker clears them.
The split hoofprints last through the following morning, even if the plot has been cleared.
When you get close, a boar turns, lowers its head, and charges straight ahead. Step aside to avoid its tusks.
A hit drives one leg back and makes you stumble. If it leaves you below half health, you fall and take a moment to get back up.
A solid shotgun hit makes it reel. It takes two or three solid hits to bring it down.
The land and water stay in view beyond the circle in which you see live things.
Its trees, rocks and bushes show once you have been near them, as the valley's do.

### Land ownership

The Valley starts as **Your land**. The Badlands is divided into three claims of roughly Valley size. Each starts as **State property**, priced at 5,000 coins.
The whole footprint of a surface building must be on your land. A refused build on State property starts **Private property** in the Goal Log and leaves your materials in your backpack.
You can still walk, gather by hand and set portable items down on State property.

The **Land ownership** badge opens the map centered on you. Drag to pan, scroll to zoom or use **Whole map** to fit both regions.
Point to explored ground to see its claim's owner and price. Select a claim to keep those details open as you move the pointer away.
Select an explored claim and choose **Buy claim** to buy it directly from the map.
The bank pays first and any remaining cost comes from the buyer's backpack.
Once bought, the claim shows **Your land** and everyone in the settlement can build there.
Unexplored ground hides claim boundaries and details. Explored ground, purchased claims and the badge stay available when you save and return.

### Geological survey

Switch the Land ownership map to **Geological survey** and select an explored part of a survey zone. Each zone covers a quarter of a claim, including claims that still belong to the state.
**Order survey** costs 100 coins from the settlement bank first, then from your backpack, and starts **Accommodate the geologist**.
The geologist arrives the next day. Open an unlocked cabin with a free place and choose **Offer cabin to the geologist**, or look for the tent near the starting camp. A lit campfire can keep wolves away. The tent's ground is available for building again when the geologist leaves it.
You can spot the geologist by the broad field hat, rust-red shirt and teal satchel with a rolled map and rock hammer.
During the day the geologist walks around the campsite, takes notes and ducks in and out between the tent flaps. From dusk the geologist stands at the entrance.
When he sees wolves, he puts his notebook away and runs unless campfire light protects him. He walks back to the tent when the danger passes.
Wolves can leap at him and bite him like a player. Below 50% health, a wolf can knock him down and pin him. Killing the wolf holding him down frees him.
The map marks the geologist's lodging with **G** during the visit. If the geologist survives the night, everyone in the settlement can select the zone again to read the report at dawn.
If the geologist dies, the survey fails and the settlement can order the zone again. When a surcharge applies, the map shows its amount and the dawn when it expires.
Numbered map markers show the mine entrances. The report gives the maximum recoverable amount of each ore inside each mine, based on its original reserves. A zone with no mine sites says so.

### Build a tunnel

Timed building jobs show the total working days for one builder above a bar that fills as the crew works.

Once someone reaches the Badlands, take the **Tunnel** plan to the valley site shown by the goal's GPS.
Left-click the entrance outline on the cliff or the site on the ground to mark the tunnel for free.
Click the entrance rock or the survey sign to open the Tunnel panel and assign workers.
Each hat shows one crew place. A filled hat names its worker when you hover over it.

1. **Dig a utility tunnel.** Up to two workers with pickaxes dig a straight passage to its own opening in the Badlands.
   A single worker needs three working days. To join the crew or dig on your own, carry a pickaxe and hold the right
   mouse button on the rock face. You can walk the excavated length as it grows. At breakthrough the passage
   is wide enough for two people to pass. Outside, the natural cave has its own mouth ten metres along the bluff.
2. **Lodge charges in marked spots along the tunnel and light the fuse.** The marked recesses along the wall are two metres apart. Select each one and put a charge
   from your backpack into the **Supply explosives.** slot, or assign **Haul** at the tunnel. Workers fetch charges
   from storage and plant one in each empty spot. Once they are all supplied, a long fuse extends outside
   the valley entrance. Light it and you can watch the ember travel into the tunnel, leaving charred cord behind it.
   The charges go off 90 milliseconds apart. Each blast fills its stretch with rubble.
3. **Clear the rubble.** A slope of fallen rock blocks the view and the passage from either end. Assign up to five workers to **Clear**.
   Shovelers dig from the valley end, toss stone into small piles behind them and step forward between strokes.
   Workers carry available loads to settlement storage and help shovel between trips. Each finished hour leaves
   its own piles until carriers empty them. A lone worker does both. The face takes three worker-days of shovelling and produces
   64 stone per hour of digging, and its last part-hour its share. You can follow the crew along the cleared floor. Near the Badlands, daylight appears over
   the last bank of rubble as workers remove its upper stones.
4. **Supply the lining materials.** Deliver 400 stone bricks, 100 sand and 300 L of fresh water. Pour water from
   vessels or pipe it in. To supply it from barrels, run the line beneath each barrel and the tunnel sign, then fit
   ten steel pipes in the **Plumbing** slot of each. Six full barrels supply all 300 L.
5. **Build the tunnel lining.** Up to five workers with steel hammers share three worker-days of masonry.
   They fit bricks along both walls, stepping to the next brick between swings. The brick vault and paved floor
   advance from the valley to the far portal. Both routes through the mountain remain open.
   Once the lining is complete, its workers are free for other jobs.

From inside a cave or tunnel, an open mouth shows the bright landscape outside. Daylight fades with distance from the entrance. A torch or lantern lights your way farther in.
Workers switch on their headlamps as they enter the tunnel and keep them lit until they step outside.
Outside, the excavated mouths open directly in the mountainside. The retaining walls are set into that rock as the crew builds them.
The overhead view opens the near wall and follows the far wall up to the crown. Each end arch frames the daylight.
Beyond the reach of daylight, torches and lamps, both your character and the rock disappear into darkness.

## Mountain stairs

Choose **Mountain stairs** in Building plans. Marking is free. Walk to a dry, clear spot at the foot of a valley rock face.
Turn the preview with **C** or **V** until it follows the slope uphill. The preview shows the finished steps and railing, and stays visible after you place the survey marker.
The site panel shows three stages. Hold the right mouse button on the survey marker with a pickaxe to trim the rock.
Deliver 16 stone to the panel’s supply slot, then hold the right mouse button on the marker with a hammer to fit the steps.
Use **Worker assignment** to give a worker **Build** or **Haul**. Builders get a pickaxe or hammer from the tool station as the work changes.
Haulers bring stone from output-enabled storage. One worker can take both jobs. The jobs end when the steps open.

Walk up and mark the next segment at the upper tread. Turn it by up to 45° to follow a bend in the slope.
The treads meet across the full width of the stairs. Workers can use the steps in either direction while carrying a barrel.
A survey marker can be removed before the rock is trimmed.

In the western foothills, Mountain stairs can reach the summit in three long climbs up the face overlooking the valley.
The rock stays intact until you trim each segment. The stairs double back twice before reaching an opening in the crater rim.
Gather Sulfur by hand from two yellow deposits where the inner walls meet the dry floor of the open-air crater.
Their Sulfur runs out as you gather it.

## Sulfur quarry

Choose **Sulfur quarry** in Building plans once you are on the crater floor. Leave room for the ramps and the pallet beside them.
Timber retaining walls line both sides of the ramps. Up to three miners work separate parts of the inner rock face, break Sulfur out of its exposed layers and carry the pieces up the ramps to the pallet.
The quarry continues producing after the two hand deposits run out.

Select the pile on the pallet or the quarry to take Sulfur, or assign a worker to **Haul** it to storage that accepts Sulfur.
When the pallet fills, a miner can take a load down the stairs to accepting storage. Once there's room on the pallet, the crew can keep working.
Black powder now requires Sulfur. Hand crafting already paid for under the earlier recipe keeps its place in the queue, and canceling a waiting batch returns what you paid.
A bench batch already underway can finish. Waiting bench orders need Sulfur in their input slots before they can start.

## Gravel paths

Crush rocks at a bench with a steel hammer for 10 gravel per stone, or cut stone bricks for 1 gravel alongside each pair.
A gravel path is a building of one tile, a metre square, for 4 gravel.
You and your workers move 1.2 times as fast on gravel, walking or sprinting, and your steps crunch.
A chasing wolf can still catch you.
Workers keep their usual routes, so lay paths along the lines they already walk.

Tiles join into paths three quarters of a metre wide with round ends:

- a tile alone is a round pad;
- tiles side by side join into one strip;
- two tiles corner to corner are joined by a slanted strip, whatever lies between them;
- so a turn is cut on the slant on its inside and round on its outside, and a staircase of tiles has straight slanted
  edges;
- four tiles in a square are gravel all over.

A tile goes on any dry open ground within 5 tiles of you, also under your feet and under buildings and yards already
there; a building or yard goes up over tiles and leaves them under it.
It does not go on a tile where a tree, boulder, ore deposit, berry bush, nettle or leaf spot stands, picked clean or not.
It clears a stump or plain bush away.
Gravel paths can cross the mainland beach and the sand island. Take up the tile before digging its sand.
The tide refills stripped sand beneath a path just as it does on open sand.
Nothing grows through gravel.
A click on a path does what a click on open ground does.
Take tiles up with the remove selector, which gives the 4 gravel back ([Taking buildings down](#taking-buildings-down)).

## Farming

A farm plot (8 wood) is 6×6 tiles and snaps edge to edge with piles and other plots.
Choose **Wheat** or **Cotton** on a fallow plot. New plots start on Wheat. To change crops, remove the old seeds and harvested crop from the plot first.
Each sowing takes one seed of the selected crop and 1 fertilizer. The plot keeps the selection for the next sowing.
After 3 days of watered growth, wheat turns yellow and cotton plants open white bolls.
Either crop uses 10 liters of water per day of growth and pauses when the plot runs dry.
Pour from a filled bucket or bottle into the water droplet slot, just like at the cooking table, or water the plot with a selected bucket. A hand watering fills the soil reserve up to 10 L.
Light rain waters exposed plots. Heavy rain and open sprinklers can push the same reserve past the healthy range of 5–10 L.
The bar under fertilizer shows how much water is left and marks the healthy range. Damp patches darken the soil. When the panel says **Soaked**, shallow puddles collect in low spots and spread as the reserve rises.
The crop still grows and uses water while soaked. A full in-game day of continuous soaking kills growing plants or spoils a ripe crop.
When the crop ripens, the water slot hides and the water bar stays visible.

On a plot fitted with sprinklers, turn the **Irrigation valve** in the Farm panel to close or open it.
The handle lies along the pipe while open and turns a quarter turn when closed.
A worker on Farm closes it at 10 L and opens it below 5 L when they reach the plot to do the job.

Hold right mouse on a ripe plot to harvest it by hand, no tool needed.
Assigned workers spread out across the plot to harvest or clear it. Everyone adds to one shared progress, so you can stop and come back.
A harvest takes one worker about 1 working day and leaves 4 Wheat or 4 Cotton, 2 seeds of the same crop and 1 Grass in the plot's output.
At the first dawn of winter, growing and ripe crops die and leave remains to clear.
Seeds and fertilizer can wait in a fallow plot until spring, when it sows again.

Seeds do not sow themselves: move them from the output into the input slot by hand, or let a hauler do it.
The farm panel stacks seeds, fertilizer and water on the left, with the harvest, seeds and grass in a row on the right.
While the crop grows, the panel shows how much growing time is left and says when it needs water.

- Dead, spoiled or uprooted crops stay on the plot until cleared, and the next sowing waits even if seeds and fertilizer are ready.
- While a plot is damaged, its panel shows the damage, cleanup progress, Organic waste and worker assignment. If cleanup needs room, any harvest left in the output is shown so it can be taken out. The growing controls return after cleanup.
- Clearing a plot leaves 4 Organic waste in its output, enough for one batch of compost. The worker waits if the output is full. Move the waste to a compost pile by hand or let a worker on Haul carry it there.
- A worker on Haul keeps the plot's input slots at one sowing, also while the crop grows: seed from the plot's own harvest first, then seed and fertilizer from storage.
  The rest of the harvest goes to storage; spare seed that no storage takes stacks up in the plot's seed slot.
  When a growing plot runs dry, the hauler takes a steel bucket from a tool station, fills it at the lake or a full
  barrel, and walks around the plot, pouring at four spots.

Town sells Wheat seeds, Cotton seeds and Fertilizer through the trading post.

## Trading post

The trading post has two tabs for Market and Workers, with the price sheet always visible beside them.
The tabs and Filters share a slate-blue background, active controls have a gold rim, and the red X closes the window.

### Market

The market works like a station with six unlabeled input boxes and six output boxes.
It only takes packed crates.
Town pays for:

- raw meat, burnt steak, berries, bread, meat stew, canned jam, canned meat stew;
- steel axes, pickaxes, shovels and hammers.

Anything else in a crate goes as a donation: the cart takes it and pays nothing for it.
The returning cart says what was donated.
A crate whose firebugs have all died stays in the market as an empty crate, and the next cart takes it as a donation too.
A sale pays for the goods and the crate.
Load crates and press Sell goods. A courier pulls them on a cart to the ferry, rides to Town and comes back the same
way with the coins.
Bought goods also arrive in the output boxes when their cart is home.
A trade takes as long as the walk and the crossing take: about a minute from a trading post by the sea, and longer
the further the post stands from it. See [the ferry](#the-ferry-to-town).

The Filters button opens the list of crates workers bring here without hiding the price sheet.
With no crates named, workers bring nothing.
Tick Send when full and the cart leaves on its own once all six boxes hold a crate.

The road strip in the market shows each cart on its way and about how many seconds are left until the next is home.
A cart rolls round buildings and takes a Pier's stairs. One with no way through waits, and the game says so.

### Coins and wage slot

Coins are a backpack item that stacks to 1000.
Town orders are paid from carried coins. Hiring and land claims are paid from the bank first, then carried coins.

Sale proceeds land in the **Bank** at the top left of the screen. Stand beside a Trading post and Shift-click the Bank's coin slot to take the sale proceeds into your backpack and use them for purchases.
Daily wages are paid from the wage slot first and then from your backpack.
The slot only holds coins, and you can move coins in or out by hand.

### Price sheet

The price sheet stays open to the left of the trading post. Open or close Tools, Goods and Schematics separately.
Buy buttons show what Town sells. A schematic appears when its goal opens in the Goal Log and arrives in the mailbox on the usual Town cart.

| Goods | Sold by |
| --- | --- |
| Single steel tools | One |
| Handheld saw | One |
| Canned meat stew | Crate of 12 |
| Filled bottle, empty bottle | One bottle |
| Wheat seeds, cotton seeds, fertilizer | Crate of 4 |

The sheet only shows sale prices as last heard from Town and says how many days old they are.
It updates when a cart returns, or when a worker on Manage deliveries is sent to fetch fresh prices (a one-time errand to Town and back on the ferry).
That worker also carries what the cart brings back, other than coins, to storage.

### Prices

A sale pays every unit at the price before it, then lowers the price by what it sold; a day restores one day's worth.
Town pays the full price for three crates of berries and two of each meat a day before food prices slowly slip.
Every steel tool sold lowers its price sharply, and about a crate of each a day keeps them steady ([docs/ECONOMY.md](docs/ECONOMY.md)).

Buying costs a fixed 1.25× the base price, so a buy-and-resell loop never profits.

## Workers

Open the Workers tab at the trading post and choose a tier under **Hire a worker**.
**Base** workers walk and work at the standard pace. **Motivated** workers walk and work 25% faster. **Skilled** workers have the Base pace and can do jobs that require specialist knowledge.
Every tier can do the settlement's current jobs.
The worker keeps their tier from the moment you hire them, and their page shows it beside their wage.
Each tier has one hire button that shows its daily wage and downpayment.
Base costs 60 coins up front and 18 per day, Motivated costs 120 up front and 25 per day, and Skilled costs 250 up front and 50 per day.
Workers are individual entities with assignments, wages, cargo and visible work status.
There are at most forty workers.

A Base or Skilled worker gathers as fast as the player does with the same tool. A Motivated worker gathers 25% faster.
Each gathers 4 pieces a time until their hands hold 12, then carries the load off.
A worker gathering a resource moves on to the nearest known spot of the same job once theirs is spent.
They only go to spots a player has seen, even if fog hides them now.
With no other spot known they say so and go on to their other jobs, or wait by a campfire.

### Worker page

Clicking a worker in the world opens their page.
Clicking a card in **Your crew** opens that worker's page to the left of the crew overview.
Choose another card to switch workers while staying at the same place in the list.
Use the worker page's close button or Esc to return to the crew overview.

**Gather…** starts a work order and opens the list of resources beside the page, which stays open.
Choose a resource there, or **Pick manually** to close the page and click a resource in the world. Esc closes the list.
A picked berry bush still gives a berry-gathering order. The worker looks for the next known bush with berries.
Choosing from the list sends the worker to a known spot, even if it is out of view.
If there is no suitable spot yet, they keep the job and try again when one becomes known or available.

- **Hands and tool.** The page shows what they carry, 12 items in all, and the tool they hold in a slot of its own.
  The window keeps the same size as carrying slots appear and disappear.
  While you stand within reach, these slots work like a building's: left click picks a stack up, right click half, Shift or Ctrl sends it to the backpack.
  A stack put on their hands is theirs to carry to where it goes.
  The tool slot takes a tool, bucket or bottle.
  A worker returns what their jobs have no use for to a tool station.
- **Jobs.** Each job is a row with its number in the order, its place, what the place is set to make, mine, pack or grow, and a button to take the job away.
  Drag a row by its grip to move it up or down the order.
  The empty list reads "No jobs assigned".
- **Haul groups.** The worker must have a Haul job to see haul groups and the "New haul group" button.
  The button adds an empty group at the end of the list.
  Drag haul jobs into it, or out again, by their grip.
  A group takes one place in the order, and its next load is picked by the [hauling](#hauling) rules across all its places.
  Its close button takes the group apart and leaves its hauls as jobs of their own.

The crew overview shows each worker's jobs as numbered chips in that order, with a haul group as one chip holding its places.

### Medical duty

Turn on **Medical duty** on a worker's page. The assignment also appears in **Your crew**.
An available worker with free hands goes to a player who collapses from heat or cold. They carry the player to reachable nearby shade, a burning campfire or an unlocked cabin with room in cold weather.
They return to their regular jobs after setting the player down. Medical duty follows the worker's ordinary shift and paid [medical leave](#medical-leave).

### Daily routine

- Workers break for an hour of lunch at noon.
  They take the closest open campfire seats they can reach, up to six workers per fire, and the fire burns while they sit at it, with no wood if it has none.
  Workers without a fire seat sit on the ground facing each other in groups of up to three.
  When the crew changes, a worker keeps their ground seat unless they take an open seat by a fire.
- As dusk falls they put their tools back, walk to the ferry and ride to Town. At dawn the ferry brings them back, and
  they walk from it to their jobs.
- Assignments and anything they carry stay as they were.
- A worker with no way to the ferry stays where they are for the night, shown as "Cut off from the ferry", and goes
  back to work at dawn.
- A new hire starts in Town and comes on the next ferry: at once by day, at dawn otherwise.
- What a dismissed worker carried is left in a recovery box where they stand, or by the nearest trading post when they
  are in Town, on the ferry or wading to it.
- While they are away a forge cools and an anvil stops.

### Medical leave

At the end of their shift, a worker gets one full day of medical leave for each 10 percentage points of missing health, whatever the cause.
A worker at 70% health takes three full days off. Minor injuries under 10 percentage points heal overnight.
They recover in Town, receive their full daily wage, and take the morning ferry back at full health to pick up their jobs in the same order.
Their card in **Your crew** and their worker page show **Medical leave** and the expected return day.
If they reach Town after dawn, the full days of recovery start the next morning and the expected return moves back.
When a workplace incident happens, a message names the station, the cause and the workers hurt or killed.
Nearby, you can see the incident and hear it from the station. A surviving worker's injuries count toward medical leave as usual.

An unpaid worker strikes, standing with a "No pay - no work" sign, and owed wages stop growing until the strike is settled.

## Mines

Mark a mine for free from the building plans. The plan snaps to a cliff between its two deposits, with one mine per cliff.
Walk through the entrance as soon as it is marked. The overhead view switches to the underground cutaway as you cross the entrance. The valley comes back into view as you step outside.
Mine iron from the surface deposits to get the bars for the frame and the first steelmaking equipment.

Deliver 50 wood, 10 iron bars and 50 stone from the backpack or assign workers to haul them.
Hold the right mouse button on the supplied mine with a hammer or assign a builder to fit the frame. One builder takes about a working day.
Workers fetch their hammer or pickaxe from a tool station.

Once the frame is fitted, hold the right mouse button on the rock face with a pickaxe or assign up to three workers to Mine.
Each piece of stone opens another quarter metre of passage until it reaches 30 metres from the entrance.
As the face advances, it exposes individual ore deposits along the sides of the passage.
The two inland iron and coal mines share both ores deep in the rock as you open new layers. Already exposed deposits keep their ore.
Work each exposed deposit with a pickaxe to take ore into your backpack, or assign a worker to gather it and carry it to accepting storage.
Once the passage is fully excavated and those deposits are spent, the mine is exhausted.
You can follow the face as it moves. The mine panel shows the length of the passage, its stone output, and a lit hard hat for each miner at the face.
Hover a lit hat for the worker’s name.

Build and Haul use separate job slots. Fitting the frame removes the Build job and keeps other assignments.
When the stone output fills, or the miners reach the end, they carry loads out through the entrance to the nearest place that accepts stone.
The mine reports when they have nowhere to put it. You can take stone from the mine panel.
An excavated passage stays part of the cliff.

Put Wood in **Supply** in the mine panel, or assign a worker to Haul Wood there from storage.
A miner carries one Wood from Supply and sets the timber upright before digging resumes. The starter passage can be worked up to the first support at 5 m with an empty Supply.
To fit a support yourself, choose **Timber support** in **Building plans** while inside an open mine. Aim near an exposed support point to see the frame snap across the passage. Confirm it and your character walks up to the post and pushes it upright. Fitting spends one Wood from your backpack when the frame seats. Walking away before then cancels the fitting.
At 20 m the **Steel supports** goal opens with the steel support plan and the **Metalworking book**.
Cast a Steel beam at the Industrial coke furnace. From the beam, start a carry and choose the mine to put it down in Supply.
The mine keeps its Supply approach clear of new buildings. If a building already stands in the way, carriers can use another reachable spot in Supply.
A miner and a second available worker carry the beam into the passage and lift it across the roof.
They push the steel posts upright and hammer the pins into place.
You can also choose **Steel support** in **Building plans** and aim near the support point. Confirm the plan to meet a worker at the beam, carry it in together and fit it. Press Esc to set the beam down.
One beam fits one steel support. Safe work needs steel at 20 and 25 m. The first fitting completes the **Steel supports** goal.
The **Ignore safety** control in the mine panel has three settings.

- **Work safely** is the default. The crew stops when a timber support is missing at 5, 10 or 15 m. From 20 m it waits for steel supports.
- **Dig past the timber limit** keeps fitting timber supports beyond 20 m. Each new section there carries a 5% collapse risk.
- **Dig without supports** skips fitting supports. Each new section beyond the supported stretch carries a 30% collapse risk.

Any worker who spends time inside while either unsafe setting is active earns double their full wage at the next dawn, even if the crew returns to **Work safely** before then.

A cave-in blocks the new section and brings down the closest support.
The rubble reaches halfway from that support to the next standing support or the entrance.
If there are no supports, it reaches halfway back to the entrance from the start of the new section.
For example, a fall at 15 m with supports at 10 m and 5 m brings down the 10 m support and leaves 7.5 m open. The 5 m support stays up.

You hear loose stones clatter. The workers raise their arms as the roof gives way. Rocks knock them down and the rubble buries them.
The roof falls in sections toward the entrance. The broken rock stays where it lands until the crew clears it.
**Every worker caught under the rubble dies**, even someone passing through. Clear the rubble to reach their recovery boxes.
Players in the collapse move to the open side of the rubble.
The mine immediately returns to **Work safely**. The board beside the entrance and the mine panel count the days since the last incident.

Miners switch to shovels to clear the rubble. You can also shovel the rubble by holding the right mouse button on it. The crew stops for replacement supports and waits if Supply is empty. A lost steel support needs another Steel beam for safe work. As the passage reopens, any covered ore deposits have the same ore left as before the fall. Turning **Ignore safety** back on can cause another cave-in as a new section is cleared.

## Crossing raised and recessed surfaces

Walk toward a ledge with room on the other side. A small rise takes one ordinary step, while a bigger one takes a visible
push from the lower foot. Higher ledges take a hand and a boot, then both hands with a leg swung over the side,
and finally a pull and press up with both arms. Items are stowed for two-handed moves and come back out afterward.
On a hand step, the player keeps a carried vessel upright and frees the other hand to brace.

On the way down you step, hop, jump into a deeper landing, or brace with a hand on the ground for the biggest drop.
For that drop, the player stows held items, lands low with a hand and a boot taking the weight, then brings the items back out.
Let go of the movement keys to rise to standing, or keep moving to push straight into a walk.
Once you start crossing, you finish the move even if you let go of the movement keys.
With a barrel in your arms, you can still step and push up or step, hop and jump down, but you stop at any ledge that
needs a hand, and the game says "Can't climb with your hands full." Workers carrying a barrel walk round by a lower way.

Wolves jump up anything you can climb and leap down anything you can drop. At a tall wall a wolf takes a running jump.
If it starts close to the wall, it backs up for a run-up where the ground is clear. Its chest stays clear of the wall as its forepaws run up the face,
one reaching high while the other pushes down. Its hind paws plant lower, then push it over the lip. In flight the hind paws tuck under the belly
as the forepaws reach for the landing.
A wolf goes round a taller ledge. If you stand on top of one it cannot get up, it tries once, falls back and
leaves you alone for a while.

## The ferry to Town

Everyone who goes to Town or comes from it takes the ferry: workers at dusk and dawn, a new hire, the worker sent for
fresh prices, and every trade cart.

- **Without a Pier** one ferry serves the valley. It cannot dock, so it stops 4 metres short of the shore, at the
  stretch nearest your oldest trading post, or nearest the starting clearing while you have none.
  It lowers its ramp, and workers hop off into the water one by one and wade ashore. A cart rolls down the ramp and
  through the water.
- **A finished Pier** has a ferry of its own, which lands at the end of the Pier's finger. It comes in faster, and a
  crew files off across the ramp two abreast without getting wet. A crew boards there the same way.
- **More Piers** mean more ferries, which run at the same time. Everyone takes the ferry that gets them there soonest,
  counting the walk to it and the wait for it.

A ferry waits out of view until someone needs it. It sails in when someone sets off for it and waits at its landing
until everyone on their way to it is aboard. A ferry bringing someone back from Town is out of view for a few seconds.
The first few workers aboard stand on deck and the rest sit in the cabin. A ferry carries two carts at a time, and a
third waits for its next trip.
At dawn the ferries sail into view with the crew aboard.

You cannot board a ferry or wade out to it. A rowing boat cannot row through one, and you cannot get out of a boat
where a ferry lands. A ferry waits for a boat in its way.
A Pier cannot be taken down while its ferry is in view or someone is on a trip by it.

## Workshop

The Workshop plan is available from the start. Build it with 32 Wood and 24 Stone on dry, level ground.
Turn the plan to aim the wide opening at clear ground. The marked space beyond the opening gives a finished assembly room to move all the way out.

Walk into the bay through the front or the open side. Select the Workshop to move parts between the backpack and its five-slot receiving shelf.
The assembly bay uses the same layout as the Pier dry dock. The recipe card lists the materials for one build. The slots below show the supplies, total working time and finished product.
One progress bar covers every stage, including moving the assembly outside. The line underneath shows the current stage or a blocked exit.
A hauler assigned to a Workshop brings the components the current assembly step still needs.
Every project needs a builder in the bay. You can see the player or worker take parts from the shelf, fit them to the frame and push the finished assembly outside.
If the builder stops or collapses, the project waits in place with its progress and fitted materials. An eligible builder can resume it.

### Steam engine

Once the settlement has read the **Steam technology book**, the Workshop shows the Steam engine recipe.
The manual Anvil makes two Steel parts and two Steel sheets for it. Select the Steam cylinder and Steam flywheel molds at the Industrial coke furnace. Each needs two Steel bars. Pour and tip each mold to collect its casting.
Put the four kinds of parts on the Workshop receiving shelf. Start the order from the recipe card or **Build Steam engine**. The player or a Skilled worker fits the parts and pushes the engine outside for pickup.
Pausing preserves the current stage and its spent materials. Base and Motivated workers can haul its materials.
A compatible machine fits the engine in a slot and uses Coal and water while it runs.
On the Grain mill, Steam press and Water pump, the piston and flywheel turn together and each exhaust stroke sends a chuff and a puff of smoke up the chimney.

### Steam press

After the first Steam engine is finished, the Steam press appears under Plans. Build it with clear ground at the two front handles.
Open its recipe panel, choose **Fit engine**, and load Coal and fresh water into their supply slots. You can pour from a filled bottle or bucket in your backpack.
Queue a batch as at the Anvil. **Operate** walks you back to the handles when a batch is waiting. A worker assigned to **Produce** can also run it. **Haul** brings the ingredients and engine supplies and takes away finished goods.
The press makes Steel parts, Steel sheets, Tin sheets and Steel pipe with its built-in die. A player or a base worker finishes each in half the manual Anvil time with a Steel hammer.
Progress and any fuel already charged are held while the operator leaves or a supply runs out. **Remove engine** returns the Steam engine to the backpack.

### Grain mill

The Grain mill plan appears once the settlement has read the **Steam technology book**. Build it with 12 Stone bricks, 8 Wood planks and 4 Steel parts.
Select the mill and put a Steam engine in the engine slot in the **Tools** window. Fill the wheat and Coal slots and pour water from a filled vessel into the water slot.
With both supplies available, the mill takes 16 wheat from the hopper and grinds it into 16 Flour in 32 seconds of powered work. The flywheel turns, the piston drives its crank, and the engine chuffs and sends smoke up the chimney.
You can leave after loading. If the mill runs out of Coal or water, top up the empty supply to continue from the same point.
Take the finished Flour from the output slot. A hauler can bring wheat and take Flour away. Fill the Coal and water slots yourself.

## Pier

Mark a Pier for free from the building plans at an open stretch of sea shore.
The Pier faces out to sea. Leave enough room beside another Pier for boats to turn around the decks and reach their docks.
Marking the site reserves room for the deck and steps. You can still collect sand beside and under the steps.
The marked site immediately accepts 100 wood planks and 100 stone bricks. Deliver them from your backpack or assign a worker to **Haul**.
Once both are delivered, hold right mouse on the site with a hammer in your backpack or assign a worker to **Build**. A lone builder needs one workday.

The finished Pier has a workbench in its shed, a dry dock and three berths along one side of its long finger.
The [ferry to Town](#the-ferry-to-town) lands at the finger's end.
At the high edge, plant a hand and a boot on the planks to climb up from the beach, or hop down to the sand.
You can also take the stairs.
Supply the dry dock with 30 wood planks, 10 wood parts and 5 steel parts for one boat with oars.
To make one boat yourself, deliver the materials and choose **Build boat** or double-click the boat recipe to walk to the shed.
The dry dock shows the material slots beside a progress bar for the whole boat.
Pick Boat under **Currently producing** in the Pier's Worker assignment window to put the hard hat on the boat recipe. Assigned haulers bring materials from storage.
Assign a worker to **Build boats** to make a boat whenever a berth is free.
Pick Nothing to take the hat off. A hull already started can be finished, and workers stop bringing supplies for the next one.
Only one player or worker can work on a hull at a time.
They fit the ribs to the keel, hammer on the planks and give the stern a final push. The boat floats off the slip and glides around the Pier into its reserved dock.
It waits while a ferry lies at the end of the Pier.
The roof stays on, and your view stays where you entered the shed while you build. After the push, you walk out onto the open deck beside the shed as the boat glides away.
You cannot walk while you work in the shed. Choose **Exit building** to step out and leave the hull where you got to.
A different builder can take over without spending the materials again.
If all three berths are full, move a boat out before starting another hull.

### Boats and the sand island

Click a filled boat icon under **Docks**, or click a hull and choose **Board boat**. You walk to the boat, step over its side and settle onto the seat before rowing.
Outline icons show empty docks. Hover over one to see whether it is free, reserved for a hull under construction, or waiting for a boat already on its way.
The first player takes the oars, and a second can ride on the other seat.
Hold W to row ahead or S to back up. A and D turn the bow, even while the boat is stationary.
Let go to coast to a stop. The hull and both seats rise and tip with the sea waves, and so do you.
Choose **Get off** alongside a dock or within stepping distance of a shore. A passenger can step ashore while the rower keeps moving.
When the rower steps off alongside a free berth, the boat stays where they tied it up. A passenger still aboard takes the oars.

A small sand island lies out past the middle of the mainland beach. Row out until it appears, land on the sand
and board the same boat for the return. A shovel gathers 10 sand from each dry square, as on the mainland.
The tide refills squares it covers on the island's low shelf. Squares above the high-tide line stay stripped.

### Rough water and boat recovery

You can row beyond the island. Farther offshore, long swells and shorter crossing waves rock the boat from side to side.
Turn back when the rough-water warning appears.
Spend a few seconds in the roughest water and the rowboat overturns, drowning everyone aboard.
Your belongings go into recovery boxes where you boarded.

An overturned rowboat drifts back to the edge of safe water. Take two people in a second boat, row alongside the
overturned hull and come to a stop. The passenger selects the hull and chooses **Recover boat** to right it and step
aboard. Each person can then row a boat home.

## Valley deer

Even with wolves in the valley, one or two deer visit from the mountains to feed.
Deer use narrow ledges and rock steps on mountain faces you cannot walk on. With fewer wolves, more deer come down and stay longer.
A deer reaches into a bush, pulls back to chew, and leaves a trail of split hoofprints beside it.
The hoofprints last through the following morning.
Select a deer in the world to see its **Aggression** and the reason for it. A lone deer usually bounds away and can outrun you on open ground.
With another deer nearby, it can stand its ground. Watch for the forelegs coming up before a kick. A stag warns you by lowering its antlers toward you and stamping one forehoof before it charges straight ahead.
If a charge hits you at 50 health or below, the stag impales you, lifts you and shakes you off its antlers. Once your body settles on the ground, a recovery box with your belongings appears beside it.
A weapon can wound or bring down a valley deer. Inspect a downed deer to see whether it has meat left and whether wolves are guarding it.
Use the right mouse button on a downed, unguarded deer from within reach to recover its remaining raw meat.

## Wolves and night

The five wolf dens at the foot of the mountains normally start letting wolves out at 23:00.
The dens space out the pack wolves available to patrol, up to the last minute before they start heading home at 05:00.
At dawn, the valley's wolves are counted as fed if any of them ate deer meat, including from a deer you killed.
A fed night puts the next opening back at 23:00. Each night without a deer meal brings it forward by another fifteen minutes, and after enough misses the wolves can come out in daylight.
The same wolves live in the dens night after night: a wolf you kill is missing until its den raises a new one, one a night, up to two in each den's pack.
They patrol the valley at a walk, each its own way, turning wherever the ground ahead is blocked; wolves walk only where you can.
Wolves are the same every night: one stands two blows of a steel axe and falls to the third or the fourth, and its fourth bite brings a healthy player down to half health.

A wolf that smells you within 30 metres while you are out in the open, but too far off to see you, turns to you where it stands, up to 1.3 seconds for a wolf walking away from you, then howls, and every patrolling wolf within 80 metres runs to the howl, ready to smell you on the way.
After its howl it closes in, and once it is near enough to see you outside firelight it breaks into a sprint.
A wolf that finds you already within sight goes for you without a howl.
A galloping wolf can catch you even if you sprint straight away.
A wolf that reaches you stops at biting distance, about a metre off, and waits there without biting while another wolf tugs you and it has no arm of yours to take.

### Rats, burrows, and owls

New rat burrows appear around the valley at nightfall.
Rats come out to search nearby and eat loose food from open piles, compost, and station input and output slots.
They can eat a ripe crop where it grows, leaving that plot fallow for the next sowing.
Storage chests, wood crates, steel barrels, and sealed cans keep their food safe.

At night, owls sweep down from mature woodland to catch rats above ground.
A clearing has fewer trees for owls to hunt from, so more rats can survive there if they find exposed food.

A returning rat goes into its burrow head first and draws its tail in last.
A rat that eats and survives the night stays and can start one burrow nearby by dawn.
The young rat comes out the following night.
If a rat cannot find food overnight, it leaves its burrow empty.
Once empty, a burrow shrinks as the soil fills it in over two days.

### Fighting

A swing keeps the direction you gave it at the start.
Right-click open ground with a weapon selected to aim at the pointer, or right-click a wolf or valley deer to aim at the animal.
A shovel still digs and a bug net still catches firebugs with right-click.
Press Space to attack with either tool, or with any other selected weapon.
Overhead, Space aims along the held movement keys or, with none held, the way your character faces.
In first person it aims where you look. Both views show the same animation from different angles.
With no weapon selected, Space swings the best axe in the backpack, or a bare fist if you have no axe.
Under a low cave ceiling you stay bent over as you swing.
A tool can hit a den wolf when its working end crosses the wolf on this lower arc.
A swing roots you where you stand until its blow has landed and you have recovered, 0.6 seconds for an axe, whether Space or a right click began it (a torch's wave and a bug net's sweep for firebugs do not: swung on the move, your legs keep running the way you go, backwards if you swing behind you, and your trunk turns to the swing), so a badly timed swing gets you bitten.
Starting a doorway action interrupts a swing before it lands.
The axe rises once and comes down into the overhead chop.
A steel axe's overhead chop lands on a wolf wherever its blade meets one as it comes down, from 0.24 to 0.45 seconds into the swing, and on a person 0.4 seconds in.
The sideways sweep hits each body in its path as the blade passes it, from left to right.
Axe swings take turns:

- the overhead chop comes down straight ahead, its blade landing about 1.2 metres out;
- the sideways sweep goes from behind your left shoulder all the way round the front to your right at chest height, out to 1.3 metres.
  It passes over the back of a wolf on the ground, clips its shoulders, neck or head where the blade crosses them or comes within 12 cm of them, and lands on every wolf in its way that is in the air, leaping for your throat, or reared up on someone's arm.

A blow counts on a wolf where you see it land: the axe, head and handle, and a weapon's working end are followed through the swing against the wolf's body as it is drawn, from its tail to its nose.
A chop or a weapon's stroke that comes within a hand's width of the wolf lands too.

A steel axe takes 44 to 64 of a wolf's 160 health a blow, a torch 16 to 24 and a punch 8 to 12.
A person has 100 health, so a steel axe kills them on its second blow.
Each other weapon hits with its working end, such as a pickaxe's point or a hammer's face. The rake and Steel bucket
swing overhead and come straight down. The bucket takes longer to wind up and follow through, and clangs only on a hit.
When selected, chisels and hammers stay upright while standing or moving and tip forward to strike.
A miss and a late swing do not hurt the wolf.
Your character can start to wind up on the press, before the server confirms the swing.
Only a confirmed swing can hit.
Friendly fire is always on. Any damaging swing can hit a worker or another player in its path, even if you aimed at
something else. A worker boarding a ferry, aboard it or coming off it cannot be hit. Blood sprays from a hit as it lands, and the one struck recoils. A missed swing keeps its motion and
whoosh but shows no blood or reaction.
A player killed in a fight respawns as usual. A worker starts at 100 health, dies permanently at zero and is healed fully at dawn.
Players and workers killed in combat leave a body for one in-game day, separate from the recovery box holding their
belongings.
A torch and a fist reach only a wolf at biting distance: the flame 1 metre, swung low with you bent over, and the fist 0.7 metres and a little to your right.
A wolf winces, hops sideways and skids if it survives a weapon blow on its first hit. With room, it runs wide and takes a
second hop behind you, lands on its forepaws and slides its hindquarters round to face you. Only then can it bite again.
In tight ground it recoils and growls. A struck wolf runs whenever it moves in the open, and later hits still make it reel.

A wolf at biting distance snarls and picks where it will bite: where you will be if you keep going the way you are, at the jog or sprint you are in.
For its last stride of 0.5 seconds it runs low with its head down, ears flat and jaws wide open, then it leaps there.
Once it has snarled it does not follow you any more: it leaps along one straight line and faces along it.
Wolves leave room for packmates to land and run aside if they are too close to leap and blocked from backing up.
Its jaws close as it lands.
A bite that connects knocks you a short step and takes your feet for 0.3 seconds, and the wolf skids to a stop before it turns to come again.
Any blow that does not bring you down does the same, a den wolf's bite or a friend's swing alike.
Both bodies hold still for a moment as a bite or a blow lands.
Standing still, a straight jog and a straight sprint are all bitten.
Running at the wolf brings you into its jaws sooner, with next to no warning.
To get clear, get off its line after the snarl: turn, set off from standing, or break from a jog into a sprint, since it aimed for the pace you were in.
Its jaws are open from the snarl on and close on anyone in their way, so stopping or slowing in front of a wolf that chases you does not save you.
A turn takes a moment to swing round, so it gets clear when made up to about half a second after the snarl.
A blow that lands before the jaws close interrupts the bite.
A wolf that misses is carried on past you in one more bound, then stands staggering and shaking its head for a little over half a second, giving you time to counter.
A wolf you have hit then runs in an arc away from you and back in for another bite.
In a cabin's doorway the same snap is how a wolf takes hold of you: only a bite that lands starts a tug.

An hour before dawn every wolf gives up and heads back to its own den, and lies there through the day.

### Fire

With fewer than five wolves nearby, wary hunters stop closing in when you reach a burning campfire and circle outside its light.
They go round the firelight to reach someone standing on the other side.
Like a torch swing, the fire stops a bite a wolf is still gathering for, but one already in the air finishes its leap.
Once five or more wolves are near the fire, they attack through its light just as they do against a torch.
A wolf that you hit or that has already turned on you ignores both kinds of light and keeps attacking, even on its own.
One log burns about 4 in-game hours.
A campfire with no wood left burns anyway while workers sit at it.
Heavy rain puts out an exposed campfire after 15 continuous in-game minutes.
It stays out until the heavy rain lets up, then stored wood or seated workers can relight it.
Campfires under a Tent or inside a cave stay dry.
Cabin windows glow but do not deter wolves; a campfire whose light reaches a cabin's door keeps them off the door.

### Torch

A torch burns just as long as a log, once.
With a torch selected, the first right-click on open ground strikes flint and steel for 2 seconds to light it.
Each strike throws sparks from the torch head, even while walking bent over in a cave.
Sprinting stops the strikes and leaves the torch unlit. Slow down and try again to light it.
The lit torch shows in the left hand but stays in the backpack, and burning out uses it up; moving it out of the backpack, such as into a chest, puts it out, and it goes as a fresh torch.
After that each right-click on open ground swings it, which briefly widens its light by a fifth.

Double-click a lit torch in the backpack or on the hotbar to put it out and stow it. It keeps its remaining burn time.

Swinging four times within 2 seconds, as fast as swings go, puts it out with a message.
Relighting takes the same 2 seconds and keeps the burn time it had left.

While it burns, a lone wolf that you have yet to hit still creeps in slowly. A swing toward it scares it into follow mode and stops a bite it was running in for.
Every wave sends the wolves it reaches walking back out to their circle, however near they were, a second wave as much as a first.
Take any step toward one that is still backing off and it stops backing off: alone it runs, and among others it stands its ground, both as below.
Wolves in follow mode keep circling you at a walk at the edge of the light, about 4.5 metres off, each the way round it took at random; those going the same way spread evenly, and each wanders a little in and out and ahead and back, and turns its head to you now and then.
Walk away and they come after you at that walk.
Walk at one and it stops and stands braced where it is. Come within 2 metres and:

- a wolf with no other follower in your line of sight runs until it is out of your line of sight, or for 8 seconds, goes back to patrolling and leaves you alone until it has been out of smell range of you;
- with more than one following in your line of sight, the wolf you walked at stands its ground: it growls again and again from 3 metres, and at 2 metres every wolf in your line of sight turns on you.
  They then attack as if you had no torch, and no wave of the torch scares them again.

Once five are around you they attack together and swings no longer scare them.
A torch that lands on a wolf burns it and sends it running for a moment.

### Explosive charge

Black powder uses one Sulfur per batch. A tin can, a nettle rope and five black powder make an explosive charge.
Both are made by hand or at a crafting bench.
Black powder is ground with a mortar and pestle, from your backpack or slotted at the bench.
The charge is put together by hand and takes no tool, at the bench too.
On the recipe map both stay hidden until a player has seen a saltpeter deposit in the caves or holds one of them.

Select a charge on the hotbar and click open ground to put it down, in the valley, the Badlands or underground.
Click a charge on the ground to open it. "Pick up" takes it back while its fuse is not burning.
"Light the fuse" lights it at once with a burning torch in your hand, from as far as you can reach the charge.
Without one you squat right by the charge and strike flint and steel at its fuse for two seconds, as when lighting a
torch, and the fuse catches if you are still beside it then.
On the surface a click on "Light the fuse" from further off first walks you up to the charge. Underground you have to
walk up yourself: "Walk closer to light the fuse."
The charge's panel draws the fuse from its free end to the charge, with a spark that eats along it and chars it as it burns.
The charge goes off 10 seconds after its fuse is lit. Nothing stops a burning fuse, and a lit charge cannot be picked up.

The blast reaches 5 metres in a straight line, through rock too. One on the surface reaches nothing underground, and one
underground reaches nothing on the surface:

- A player in reach is torn apart. Everything they carried is gone, with no recovery box, and they come back as after any death.
- A worker in reach is gone for good with what they carried. A wolf in reach leaves no carcass.
- Body parts and blood fly out, land and lie for a while.
- Buildings, crates, barrels, lanterns, recovery boxes, boats, the Pier, gravel paths and steel pipes in reach are destroyed with everything they hold. Nothing comes back.
  Anyone inside a cabin, aboard a boat or on a Pier that is destroyed dies with it.
- A grown tree is felled and leaves its stump. Young trees, bushes, nettles and loose pieces are cleared. Stumps and holes stay.
- A rock, an ore deposit, a saltpeter deposit or the stone across the cave's far exit is broken: nothing is left to mine, and half of what it held lies about in up to six loose heaps to pick up.
  Rubble rolls a little way from it and fades.
- A wolf den is brought down by a blast within reach of its mouth above ground, or of the end of its crawl below.
  Its rock is gone and a scorched hollow is left in the foot of the mountain where it stood.
  Its crawl falls in: a rock fall closes it a metre and a half from the passage it leaves, and nobody can go in past that.
  Whoever is in the crawl and out of the blast's reach is put out at the rock fall.
  The wolves inside are buried with it, and no wolf comes out of the den again, at dusk or at a player in the caves.
  A charge can be put down right by a den's mouth, where nothing else may stand.
- Another charge in reach goes off a moment later.
- The diary, its pages and what the dead left in the caves are not harmed.

An explosion is heard as far as a wolf's howl.

### Shotgun

The makeshift shotgun has two barrels.
Put it on the hotbar and select it, or double-click it in the backpack, to hold it ready:

- The pointer becomes a red dot over the world, and you face it with the gun at your shoulder, whichever way you walk. You step sideways and backwards at your usual pace.
- The barrels point at the spot under the dot, whether it is a wolf, a boar, a worker, another player or the ground. They tilt down onto a spot near your feet. In first person the dot is the middle of the screen, and the barrels follow your look up and down.
- A right click anywhere in the world shoots at that spot, whatever is under it, so nothing is gathered or picked up while the shotgun is selected. Select another slot to do that.
- R reloads. After the second shot the reload starts by itself when the backpack holds shells. You break the barrels open over your hip, the spent casings fly out one after the other and land by your feet, a shell goes into each empty barrel and the barrels snap shut: half a second to open, 0.6 seconds a shell and 0.45 to close. You can walk while you reload. A sprint, a blow with the butt or another slot stops it, and shells not yet in the barrels stay in the backpack.
- Space drives the butt forward and down toward the pointer: a weak blow, 26 to 34 against a steel axe's 44 to 64, that spends no shell.
- Sprinting lowers the gun across your body: you face the way you run and cannot shoot or reload until you let go of Shift.
- With a lit torch in your left hand you hold the gun in the right alone, its stock under your arm, and shoot the same. To reload, the opened gun is clamped under the torch arm while the right hand changes the shells.
- With no shells in the backpack an empty shotgun only clicks at a right click and stays shut after its last shot. R still breaks it open, the spent casings fly out, and it shuts empty.

The slot badge counts the loaded shells, and the tooltip shows them on a line of their own.
Hover over the shotgun in the backpack or on the hotbar to see if it is **Damaged**.
A shotgun keeps its condition, shells and spent casings wherever it goes: in a chest, a recovery box or another player's backpack.
A shotgun becomes **Damaged** after ten shots. Each later attempt with a loaded shell has a 5% chance to misfire instead of shooting.
The blast takes half the maximum health of every player, worker and wolf within 1 metre, including the shooter. If it kills the shooter, the body loses both hands, but the rest of the backpack goes into the recovery box as usual.
The shotgun breaks into the parts it was made from, which fall beside the shooter and can be picked up. Shells and casings inside the broken gun do not drop.
Spent casings lie on the ground where they landed, in one heap when you reload on one spot, until someone picks them up with a right click, as loose stones are.
They are shotgun shell casings again, ready for the press.
Workers leave them alone.

A shell throws nine pellets from the height of the muzzles, 1.3 metres over where you stand, in a narrow cone round the line to the spot under the dot: about a metre across and a metre high 20 metres out, at the edge of your sight, with most pellets near its middle.
Each pellet takes 27 health, a wolf has 160, and a pellet stops in the first thing it meets:

- A wolf, a boar, a worker or another player on your level. Friendly fire is on, as for every swing. A wolf on its feet is 0.85 metres high and a person 1.75, so a pellet that passes higher flies over them.
- A grown tree's trunk, a cliff, a den's or a mine's rock, a cabin, and anything about a metre high that the pellet does not clear: a boulder, an ore deposit, a furnace, an anvil, a bench, a cooking table, a canning, packing, tool or weapon station, a placed barrel or a water pump. Chests, crates, campfires, piles, plots and everything else lower than a wolf's back stop nothing.
- The ground or the water where it comes down. A shot at a wolf's body comes down a few steps behind it, and a shot at the ground by your feet ends there, so it reaches nothing further along.
- Nothing at all after 20 metres, the edge of your sight.

So put the dot on what you want to hit.
One shot kills a wolf from under 5 metres, where every pellet lands, and from the edge of your sight it takes one or two, depending on how much of the wolf faces you.
There is no other fall-off with distance.
A wolf that survives is knocked back and reels as from any blow.
Underground the pellets stop at the cave's walls and at what is built on your own floor, and reach a wolf on your own floor.
You cannot shoot from a crawl, a boat, a cabin or a doorway.

A kill from under 5 metres tears the body: seven times in ten an arm or a leg comes off, any of the four as likely, flies a step or two and lies by the body in its own blood; otherwise the shot leaves a hole through the chest or in the head.
This goes for wolves, workers and players alike, and the body shows it for as long as it lies there.
A torn wolf still gives all its meat.

A shot is heard as far as a wolf's howl.
Each window shows a shot's flash, smoke, pellet streaks and the dust or splinters where they stop.

### Lantern

Finally a sustainable source of light.
The crafting bench makes an empty lantern.
On the Recipe map, Lantern leads to Firebug lantern, with a Firebug icon you can follow to see how to catch one.
Right-click a lantern in the backpack, on the hotbar or on the ground to open it for a refill.
Put firebugs onto the **Firebugs** slot to add as many as fit, or right-click the slot while holding a stack to add one.
It takes up to ten, shortest lives first.
Putting a firebug in a lantern does not reset its life.
The jar glows from inside.
Its light dims as firebugs die, and you can add more at any time as long as there is room.
A full lantern is 20% brighter than a torch, with a green hue.
Lanterns do not scare wolves.
A green badge at the upper right of a lantern's icon shows how many live firebugs are inside.
Where a station shows several lanterns in one slot, the green number is for the lantern you can take next.

Double-click a lantern to hold it and put out any lit torch.
Double-click it again to stow it.
You can still select tools. The lantern stays lit in your left hand as you swing a pickaxe or use another tool. It hangs from your belt when you gather by hand, twist rope or carry a barrel or bottle.
Hotbar lanterns light the way even when they are not selected.
Slots 1–6 hang from your belt, slot 7 from your backpack, and slots 8 and 9 from your shoulders.
Held and worn lanterns are the same size and swing more as you run.
A lantern tucked away in the backpack or storage does not light the way, but its firebugs still age.
Open a carried lantern and choose **Put it down** to place it, or open a placed one and choose **Pick up**.

### Straw bed

“Not the best sleep score.”

Lay a straw bed on dry, open ground from Building plans for 20 leaves.
A bed holds one sleeper and doesn't shelter them from wolves.
Press W, A, S or D, or click Wake, to get up. You finish standing before you can walk away.
If you already have a burning torch, it stands beside the bed while you sleep.
It falls apart after three full in-game days, whether or not anyone slept in it.
Taking it down less than one in-game hour after building returns 20 leaves. After that it returns nothing.

### Cabins

A click on a cabin opens its page.
Double-click the cabin, or press Enter on its page, and you walk around buildings and other obstacles to its door.
Enter is highlighted while the game finds a path and while you walk.
Click it again or press Escape to cancel and move freely.
If there is no clear path, the walk stops.
At the door you step in and it shuts behind you.
Stepping in takes about 1.3 seconds at a walk, hurrying up the second tread, or 0.7 seconds and a slammed door if you sprinted there with Shift held.
For the first half of it you are still out in the open: a wolf that bites or leaps at you takes you by the waist and tugs you a metre back out in three tugs over 1.5 seconds, less where water or a building is in the way, you bent over, reaching for the door and screaming.
It then lets go and leaves you standing there, free to move: double-click the cabin to go for its door again.
At half health or less, its third tug takes you straight over onto your back about 1.2 seconds in.
Hit the wolf while it tugs someone and it lets go of them.
No other wolf takes you down while one tugs you.
While it tugs, one more wolf can take each of your sides, the side it comes from: it rears up, sets its forepaws on you and takes your forearm in its jaws and holds on until the tug ends, biting once: as it takes hold, or a second after its last bite if that was more recent.
While a wolf tugs a player out through a cabin's door, the other wolves wait where they stand until the player's whole body is out past the door frame, and only then come in and take their sides.

To leave, press **Exit the cabin.** in the cabin panel.
Stepping out takes about 1.5 seconds, and wolves can reach you for its second half, once you are out of the doorway.
At a cabin from an older save whose door spot is under water or a building, you step out onto open ground beside it.
Anyone knocking on the door steps aside to their right to let you out, and you keep to the left of the step; you step out beside anyone just standing at the door.
Once you are through the doorway, they squeeze past you in, in the order they came: both of you turn sideways, chest to chest, arms at your sides, and the one going in puts their right palm on the door frame.

A cabin holds two players.
While you are at its door, knocking, following or stepping in, anything you try in the world says "You are busy."; you can still pick a hotbar slot.
Someone who walks up behind a player stepping in follows them in once that player is inside.
At the door of a cabin that is full, or locked with someone inside, you wait for the door to swing shut, step up to it, knock on it three times and stand free.

#### The door's key

Once you are inside, the cabin's page shows the door's round lock with its key in it under the **Exit the cabin.** button.
Click the key to lock the door: it turns a quarter turn to the right with the sound of the lock and lies across the lock while the door is locked, and a click turns it back upright.
Either player inside can turn it.
A locked door keeps out other players, who knock, and wolves.
**Exit the cabin.** unlocks the door first and leaves it unlocked.

#### Wolves at the door

A wolf that was hunting you when you got inside comes to the cabin's door, and so does any wolf that passes within smell of a cabin with someone inside; neither howls.
A campfire lighting the door keeps them off it.
The wolf scratches at the door for 3.6 seconds, which you hear from inside.

- From a locked door it goes away, and so does a wolf with no way to a door; it leaves every cabin it gave up on alone until it has been out of smell of that one and comes back.
- You can still turn the key while it scratches.
- At an unlocked door it turns to the door's free edge, hooks its snout behind it and levers the door out in three pries over 1.5 seconds, the door rattling at each; the key no longer turns.
  It squeezes in between the door and its frame over 2.5 seconds, stands in the doorway growling at you with its fangs bared for 2 seconds and launches itself at you.
- It bites and takes you out by the waist, as a wolf tugging you out of the doorway does: at more than half health it lets go and leaves you standing outside.
- With two players inside it takes the one who came in last.
- Other wolves that come to the same door wait a few metres behind it and go for you once you are out, one catching each forearm and drawing it out to the side while the first wolf tugs.
- While a wolf is at the door, **Exit the cabin.** does nothing.
- A wolf at the door turns to a player out in the open within its sight until its snout is in the door, and a hit knocks it off the door.

From the moment the wolf pries until it has you, a window in the left third of the screen, three tenths of its width and 72% of its height, shows the door from inside the cabin, in the dark and as an old tape would: the door creeping open, the wolf's eyes, and its launch at you.
A player left inside goes on seeing the other one dragged out for a moment before the window closes.

### Wolf kills

Patrolling wolves also chase valley deer. A deer can escape onto slopes a wolf cannot climb.
Wolves eat deer they kill and deer the player brings down. They stop eating and attack a player who comes close to their carcass, then return to it once the player retreats.
Wolves leave progressively less meat for the player to recover as they feed. When they finish, the wolves that were feeding go home and the carcass has no meat left.
An empty deer carcass clears at dawn, freeing its mountain route for another visitor.
A carcass that still has meat stays where it fell and keeps its route occupied until wolves or a player remove the rest.

At half health or less, away from fire and shelter, a nearby wolf takes a running leap at your throat.
A sharp turn across the leap during a Shift sprint can dodge it too.
If it catches you, the wolf pins you, the pack rushes in to feed and you die within seconds.
Each wolf feeds at a spot of its own, at your side, head or feet, clear of the others; one that finds no room left goes back to patrolling.
Wolves that kill you by a pin or a bite eat your food, but leave canned food and empty jam bottles in the recovery box.
Wolves eat any body they smell, a player's or a worker's, each going to the one nearest it with room left round it.
A body feeds them for one in-game hour of eating in all and stays where it lies after that.
The wolves that ate it are then fed and go back to their den for the night.
While they eat, wolves notice only a player they can see, and leave the body to hunt them.
So if a friend kills you while you are pinned, the pack turns on them, and your food stays in the recovery box.

A slain wolf falls over and leaves a carcass that lasts until it is butchered: hold right mouse on it for 4 raw meat.

## Multiplayer

### Hosting and joining

Every game, alone or together, runs on a small server the game starts in the background on this computer.
Only this computer can join it until **Host** in the pause menu opens it to others on UDP port 24565, or the next free port if another game on this computer holds that one.
The pause menu then shows the port and the number of guests.
The world stands still while every player has a menu open, which alone means whenever you have one open.

**Join game** on the start menu, or **Join** in the pause menu, opens a popup with the port already filled in and the address of the last game joined. Join is unavailable while hosting, since it would drop the guests. Up to three guests can join.
Leaving your own game, by quitting, loading or joining another, ends it for everyone in it.
If joining another game fails or you cancel it, you go back to your own game, which waits on its server for 30 seconds. It is autosaved just before you try.
A second window on the same computer cannot join a game the first is playing in.

To find out why a join fails, look at the terminal the game runs in on both computers, or the `logs` folder beside the [saves](#saves).
They show each step of joining: the guest reaching the address, the server hearing it, and why it refuses or welcomes it.
No line saying the guest reached the address means nothing answered on that address and UDP port.

### Players in the save

The world's save keeps every player who has played in it (position, health, needs, temperature collapse and exposure, backpack, hotbar and crafting queue), under a key each computer makes for itself the first time it plays.
Only the player who started the game saves and loads it, and the autosave runs every 5 minutes on the server.
A guest that comes back to the same world, even after the host loaded a save, finds its player as the save had it.

A new game's first player starts at the clearing with a steel axe, an empty bottle, 10 berries and 6 wood; a player who joins a world that has never seen them starts with the axe and the bottle.
A save follows its owner: whoever starts it on another computer plays the player who saved it.
Leaving returns a guest to the start menu.
A guest that loses the connection tries to get back in on its own for up to 120 seconds, with a countdown on screen.
**Stop · Esc** ends the tries, and when the time runs out the guest returns to the start menu.

### Shared world

Everyone shares the world, the market and the workers.
Time runs faster toward dawn when everyone in the game is asleep, in cabins, on straw beds, or both.
The clock waits for the last straw-bed sleeper to finish lying down before speeding up.
Workers, production, trade, needs and wolves all keep running in ordinary simulation steps.
Outside a locked cabin, a wolf within your usual sight radius triggers “You hear something” and returns time to normal speed, even in darkness.
You keep sleeping and healing. Time speeds up again when no sleeper hears a wolf.
A locked cabin prevents both the warning and the slowdown. Its sleepers still wake at dawn.
A wolf that starts scratching at an unlocked cabin door wakes the people sleeping there.
Wolves can also bite and wake an outdoor sleeper. If anyone wakes before dawn, time goes back to normal speed.
Night wolves hunt each player separately.

Thirty times a second the server sends each player only what changed since the last update that player confirmed, usually a few hundred bytes, so it plays over the internet as well as at home.

### Multiplayer limitations

- Actions on items and buildings wait one round trip to the server (walking does not); on your own computer that is a frame or two.
- The host's port must be reachable, as there is no address discovery or NAT traversal.
- Hiring is paid by whoever hires, while daily wages come from the trading post wage slot and then the backpack of the player who started the game.
- The server trusts what a player's position reports and computer key say, so play with people you trust.

## Saves

There are three save slots and a separate autosave the server writes every 5 minutes.
A save is written beside the one it replaces and takes its place only once it is whole, so a save that fails leaves the earlier one.
A save from another version of the game is refused, never converted.
To bring a save from versions 45 through 58, 67, 74 or 75 forward, back it up and set the copy's top-level `Version` to `76`. Existing plots keep their wheat, supplies and progress.
If `Obtained` lists `steam_engine` and `Milestones` does not, add `steam_engine` to `Milestones` to carry over the first completed engine.
Keep the oven and mine fields in the copy, and test the copy before replacing the slot.
Keep exposed mine deposits and their remaining ore as saved.
On the first two days of winter, check where everyone stands before resuming play. Ice over deep water may still be forming or too thin to stand on.
In a save from before version 58, the lake starts with all ice holes closed. Keep any ice holes saved by version 58.
Existing pipes start intact and uninsulated. Winter can burst a wet bare pipe on the first tick after loading.
Wood planks are no longer a recipe, so clear them from crafting queues and set benches that made them to another recipe.
For an older showcase save with a published report, replace `"Published": true` with `"Status": 1` in that survey order on the copy.
The earlier conversion from version 43 to 45 changes the top-level version. Existing downed deer in that save start with their full meat supply.
F5 and F9 quick save and load to the current slot.

The launcher keeps its Godot user-data directory under `.tools/xdg-data`.
Launcher-managed saves are in `.tools/xdg-data/godot/app_userdata/Chop Chop Meow/`:

| File | Contents |
| --- | --- |
| `settlement.json` | Slot 1 |
| `settlement-2.json` | Slot 2 |
| `settlement-3.json` | Slot 3 |
| `autosave.json` | Autosave |

A git worktree whose `.tools` links to another checkout's keeps its own user data under `build/xdg-data` instead.
Each `./build.py play` there starts from a fresh copy of that checkout's saves and settings ([docs/RELEASE.md](docs/RELEASE.md)).
A manually exported or otherwise normally launched Godot build uses Godot's standard per-user application-data location instead.
A save that is incomplete, names items the game does not know or holds needs out of range is refused too; the game says why when loading fails.

## Look and sound

### Environment

Spring brings fresh leaves and valley wildflowers. Summer deepens the greens, and autumn turns oaks copper and birches gold.
In winter, snow settles on the valley floor, oaks and birches are bare, and spruces keep their needles.

The environment uses a shared human scale, Terrain3D mountain ranges, a rippled sand beach along the sea, and an irregular lake with a mossy, stony shore, reeds, lily pads and clustered shore stones.
Meadow grass and wildflowers grow in patches, ferns add woodland ground cover, and plain bushes stand among them.
Building footprints and mine approaches keep the ground cover clear, with worn soil around active work areas.
Oaks, spruces and birches grow inland, and mangroves grow where the sea reaches at high tide.

Workers wear blue bib overalls, cream shirts and yellow hard hats; the player wears a teal T-shirt, jeans and a daypack.
The sun crosses the sky from dawn to nightfall, so shadows swing round through the day and stretch out at either end, and its light warms near sunrise and sunset.
Daylight shadows meet the ground at boots, tree trunks and the feet of buildings.
The moon takes the same path at night and waxes and wanes over a cycle of `MoonCycleDays` (8): a full moon casts a faint blue light, while a new moon leaves only firelight, torches, lanterns and cabin windows to see by.
Night is lit by the moon, ambient light and real fire light from campfires, furnaces and cabin windows.
Light rain falls in sparse streaks. Heavy rain is denser.
Trees in front of the player, a worker or a structure turn see-through.

### Animation

Player and worker actions use a jointed 3D rig with keyframed poses for idling, walking, jogging, sprinting, hand gathering, raking leaves, axe and pick strokes, digging with a shovel in both hands, hammering, packing crates, grinding with a mortar and pestle, bellows pumping, glassblowing, crate carrying, sitting at lunch (cross-legged on the ground or on a rock), knocking on a cabin door, being tugged back out of one and an unarmed punch.
Player tool actions follow the carried tool, while worker actions follow explicit transient work state rather than display text.
A tree is felled with strokes from the side into its trunk, while an axe swung in the air comes down from overhead.

The world reacts too:

- trees shake and topple over the stumps they leave, a tall one slower than a short one;
- a stump or a bush leans further out of the ground as it is dug at, then is thrown up out of a spray of soil and is gone;
- a berry bush thins out all around as its berries are picked;
- deposits shrink and throw chips, and crumble into chips and dust when their last piece is mined;
- a fire that runs out of work or fuel dies down over half a second;
- the bellows board travels with each press, and the heat gauge tracks the forge;
- a bar under the reinforced furnace and its panel dial mark the heat needed for the selected recipe;
- glass swells on the pipe and comes off as a clear jar when it succeeds, or sags, drops and splashes on the ground when it overheats;
- furnaces smoke (the reinforced furnace darker and thicker), and anvils spark;
- storage lids open on transfers, and the cabin door opens for someone stepping in or out and shuts behind them, or as far as a wolf forcing it has pushed it;
- the market mailbox flag rises while a cart is out;
- wolves trot, leap, feed and fall dead, bare their fangs when they growl or attack, scratch at a cabin's door, lever it open and squeeze in, and rear up onto the arm of a player another wolf tugs; a pinned player struggles on their back;
- couriers pull the trade cart.

Animations pause with gameplay.

### Sound and music

Sound effects follow the same actions:

- footsteps change on grass, rock, the lake shore and gravel paths;
- axes, pickaxes, benches and swings have impacts, and hammer blows land on the mine's frame;
- hammer blows at the anvil and weapon station land with a short steel clack;
- a bench crushing rocks rings like a pickaxe on stone in place of its knock;
- a felled tree cracks as it breaks, a tall one tearing at length, and crashes as it reaches the ground;
- a rake rustles the leaves as its teeth pull them along the ground.
- a shovel crunches into the soil and throws it aside, and a stump or bush comes out with a heave of earth;
- picking plants by hand and packing crates rustle, butchering tears, and a mortar grinds;
- bellows puff;
- fires catch with a whoomp, including a lit torch and a furnace lighting a new batch, and a torch fizzles out;
- a building knocks into place, and one taken down clatters apart;
- buying jingles coins, and hiring signs the worker on;
- your stomach growls when food runs low;
- wolves howl when they smell you, growl as they break into a sprint, growl again as they close in, bite, and thud when struck;
- a key turns in a cabin's lock, a wolf's claws scratch at its door, and the door rattles at each pry;
- you scream as a wolf tugs you out of a cabin's doorway, and when a wolf takes you down.

Repeated sounds rotate between variants.
A sound is loudest at your character and fades with distance, to silence 16 metres away, whatever the zoom.
A wolf's growl as it breaks into its sprint carries 30 metres, and a howl 80.

Day and night each have their own music playlist.
The music crossfades when the time changes, and each playlist picks up where it left off and wraps after its last track.
The cave cycles two tracks and crossfades into Quiet Perseverance as you approach the blocked far-side exit.
Turning back fades the cave playlist in again where it left off.
The soundtrack gives way to a campfire song as you approach and comes back as you leave or the song ends.
The campfire musicians and listeners stay in time with the recording even in a long-running settlement.
When play pauses, so does the campfire song, and the soundtrack returns until play resumes.
The soundtrack also plays in place of the campfire recordings while sleep speeds up time.
The music volume setting also controls campfire songs and solo sounds.

## Limitations

- Worker automation is limited to the jobs in the [job table](#worker-assignment); workers do not hunt, cook by hand, place buildings or trade.
- Workers use simple grid detours around water and buildings; this is not a full navigation system.
- There is no pollution, vampire threat, or technology beyond steel in this POC.

## Licensing

The code is licensed under the GNU GPL v3; see [LICENSE](LICENSE).

Sound credits:

- Kenney ([www.kenney.nl](https://www.kenney.nl))
- Little Robot Sound Factory ([www.littlerobotsoundfactory.com](https://www.littlerobotsoundfactory.com))
- jimmybombimmy for [Pushing Leaves](https://freesound.org/people/jimmybombimmy/sounds/368022/)
- locontrario23 for [Very angry dog](https://freesound.org/people/locontrario23/sounds/395921/)
- xpoki for [six_as_growl_female.wav](https://freesound.org/people/xpoki/sounds/432751/)
  ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)), the wolf's snarl before a bite
- kokoreli777, thellywellyn, melbeebelbee, soundreality and freesound_community on
  [Pixabay](https://pixabay.com/sound-effects/), for the grass and gravel footsteps, the digging, the stomach growl,
  the shotgun and the intro film's train and office recordings
  ([assets/README.md](assets/README.md#intro-film))

Music credits:

- Alexandr Zhelanov ([soundcloud.com/alexandr-zhelanov](https://soundcloud.com/alexandr-zhelanov))
- Augmentality (Brandon Morris)
- [Jazz - Jazz Music](https://pixabay.com/music/traditional-jazz-jazz-jazz-music-630211/) by Andrii Hroza (andriih)
- [Jazz Bar](https://pixabay.com/music/traditional-jazz-jazz-bar-592657/) by Aurec
- [Lofi Soul](https://pixabay.com/music/lofi-lofi-soul-588903/) by ZephiraMusic
- [Groove Soul](https://pixabay.com/music/funk-groove-soul-317798/) by The_Mountain
- [Soft Jazz](https://pixabay.com/music/smooth-jazz-soft-jazz-621606/) by AtlasAudio
- Universfield, TrenoX8 and fhcomposer for the [cave soundtrack](assets/README.md#music)
