# Design and architecture

The prototype is an isometric woodland survival and production game.
It is rendered in 3D with low-poly models: natural woodland, modern DIY buildings and no fantasy styling.
Item and building icons are rendered from the same models.

## Confirmed design decisions

These came from the user; change them only after asking.

- **Platform and launch:** Linux first, one-command launch from a fresh checkout through the Python launcher.
- **Look:** smooth isometric 3D, natural and lighthearted, with some of Terraria's approachable feel; no fantasy or industrial styling. Buildings are modern DIY, there are several tree species, and workers wear blue overalls over a cream shirt.
- **Animation:** every core interaction has an animation, with a dedicated one for every tool.
- **Progression:** the player starts with a steel axe, an empty bottle, 10 berries and 6 wood, and no pickaxe; no loose iron lies about and there are no iron tools. The first pickaxe is bought at a trading post with crates of berries.
- **Shovel:** a steel shovel is made, bought and sold like the pickaxe. It digs up the stump a felled tree leaves for 3 wood and a plain bush for 36 leaves, three oak patches' worth; both are gone for good. Stumps are part of a worker's wood gathering while a shovel is to be had, and bushes are a job of their own.
- **Nettles:** three come up each night at random where no player sees, until ten stand; one is never replanted and
  is gone when picked. A plant is 1 nettle, picked in 3 seconds. Picking stings 1% of health a second and can kill.
  A carried shovel picks one in the same 3 seconds with no sting; the game and the README never say so.
  A nettle blocks building and gravel paths until it is picked.
- **Nettle rope:** 1 nettle makes 1 rope at the bench, with a wooden mallet only. The player can select Nettle rope with a steel hammer fitted.
  Crafting it with a steel hammer and no mallet, slotted or carried, queues and loads nothing and says "Steel hammer will damage the fibers."
  Nettles put into its slots by hand still load and wait for a mallet.
  The bench keeps its one hammer slot. Making it takes turns between mallet blows and twisting by hand.
- **Bug net:** 5 nettle rope, 1 wood and 1 wood part at the bench with any hammer. It is swung toward the pointer
  like any tool, with a right click on open ground or on a firebug.
- **Firebugs:** eight clusters come out at nightfall and one more each night hour, away from buildings, and are gone at
  dawn.
  A quarter of the clusters have three firebugs, and the rest two or one at even odds, all within 1 m of the first.
  One drifts and glows, darts off from a player who comes near, faster than a walk and slower than a sprint, then
  rests; a swing lands after a moment, catches what is in its sweep, and a miss sends the bug darting.
  A caught firebug lives for three in-game days. It lights a lantern while inside it and disappears when it dies.
- **Lantern:** a glass jar, a steel sheet and a wood part at a crafting bench with a steel hammer make an empty lantern.
  It takes up to ten firebugs. The brightness follows how many are alive, up to a fifth brighter than a torch.
  It illuminates the ground when placed, in hand or bound to the hotbar, and does not deter wolves.
- **Nettle and firebug jobs:** a worker picks nettles with a shovel and catches firebugs with a bug net, each from a
  tool station. Workers still go home at dusk, so the firebug job waits for night work, a later change.
  None of nettle, nettle rope, bug net and firebug is bought or sold, and none has a sound of its own yet, apart from
  the player's groan: a player picking a nettle with no shovel groans for as long as it stings (`sting_groan`,
  `PlayerState.Stung`).
- **Shotgun:** a weapon station (the player's name for it) makes 10 shotgun shell casings from 1 steel pipe with a
  steel chisel, 1 shotgun shell from 1 casing, 1 black powder and 1 steel part by a lever held down for about 2 seconds,
  and a makeshift shotgun from 2 steel pipes, 2 wood parts, 2 steel parts and 1 nettle rope with a steel hammer.
  Selected, the shotgun turns the pointer into a red dot and the player faces it always, walking any way.
  Every gun shoots where its aim dot is, and its barrel is drawn along that line, in the overhead view and in first
  person.
  A right click always shoots, whatever is under the pointer; Space is a melee hit with the shotgun itself.
  With a lit torch in the left hand the right holds and fires the gun alone, and the opened gun is clamped under the
  torch arm to reload.
  Two shots, then a reload: by itself when empty, and with R. The player may walk while reloading; a sprint, a Space
  hit or another slot stops it. A sprint lowers the gun: no aiming and no shot.
  With no shells in the backpack R still opens the gun and throws the spent casings out.
  The spread is modest, about 1 m wide at full distance, with no other loss over distance: one shot kills a
  wolf under 5 m and one or two at full distance. Full distance is the edge of sight, 20 m, which the screen shows
  whole at its widest zoom.
  Pellets fly no further than the edge of sight, stop at the first tree, boulder, building or cliff, and hurt workers
  and other players as swings do.
  The gun breaks open, its spent casings fly out onto the ground and can be picked up, with another slot selected, to
  be made into shells again.
  Every kill from under 5 m takes a random limb off or, sometimes, leaves a gaping hole in the torso or the head, on
  people and wolves alike.
- **Tooltips:** item slots, item previews, recipe cards, Buy buttons, and building plans share `TooltipTemplate`. A larger title names the item, with any status below it in gold. Its quoted description appears
  in italics above the optional detail body and the shortcuts, one per line. Recipe ingredients and building materials share icon and quantity rows. Recipe tools and Buy delivery details have their own sections. A shotgun shows its loaded shells on a line of their own, under Damaged if
  present. Mouse shortcuts show the relevant button on the shared mouse icon, with modifiers and the action as text.
  Backpack tooltips omit the standard pickup hints. A stack's count stays on the slot badge. Item descriptions also show in the Recipe map details.
- **Mining:** coal, iron and tin deposits need a carried pickaxe; loose pieces need no tool. A pickaxe hit on rock or ore chips a loose piece off one time in twenty, so loose iron exists only from mining.
- **Beehive coke oven:** a player or worker tips in Coal through the top hatch. The batch finishes alone. Skilled operators eliminate the worker’s risk of a fatal fall.
- **Industrial coke furnace:** the Metalworking book teaches the plan. Coke melts Steel bars for large parts. The player or a worker tips in the charge and pours into the mold. Skilled workers eliminate refill burns, defective castings and spills. A spill can burn anyone close to the mold and leaves Steel waste.
- **Fuel:** iron and tin smelt over coal or charcoal; wood only cooks food and makes charcoal. Charcoal cannot substitute for coal in steel.
- **Steel:** needs iron, coal, a reinforced furnace and active bellows heat. Two assigned workers divide bellows and hauling.
- **Glass jars:** need 5 sand, coal fuel, one steel pipe fitted to the reinforced furnace, and two operators.
  Keep the furnace at 1,300–1,600 °C for 10 seconds.
  Cold pauses the batch.
  More than half a second continuously above range melts the batch off the pipe.
- **Plumbing:** Pumps draw from the freshwater shallows. Placed barrels can also supply water or jam by pressure.
  Each pipe holds one liter. A connected line cannot hold different liquids.
- **Building orientation:** Plans turn in quarter turns during placement. A mine faces the cliff it fits.
- **Worker tools:** workers take the tools their jobs need (axe for trees, pickaxe for deposits and mines, shovel for stumps and bushes, hammer for fitting a mine) from a tool station and put them back when reassigned or going home; a rake for leaves and a pickaxe for rock only speed them up. Without a needed tool they go to another spot of the job that they can work, loose pieces last, or wait and say so once.
- **Transfers:** automated transfers respect input and output allowlists of storage, where empty lets nothing through and `Inventory.Everything` lets all, and prefer storage whose input filter names the item. A pile's filter names one resource, set by the player or by the first resource put in. Manual transfers bypass automation filters.
- **Gravel paths:** a steel hammer at the bench crushes 1 stone into 10 gravel in 10 base seconds, and a path tile, one
  metre square, costs 4 gravel. Players, walking or sprinting, and workers move 1.2 times as fast where gravel is drawn,
  and workers keep their routes.
  Tiles join with round ends, strips between neighbours and a slanted strip between any two tiles corner to corner, so
  every corner is cut on the slant; a square of four is filled.
  A tile goes under buildings and buildings over tiles, but not on a tree, boulder, deposit, berry bush, nettle, leaf spot or
  wolf carcass.
  A tile cannot be clicked in normal play.
- **Taking down:** the red trash can in the building plans gives the remove selector: a building or path tile in reach
  turns red under the mouse and one click takes it down, with no question. Right-click switches layers and Esc exits.
  Building pages have no take-down button.
- **Carried items:** never deleted when a worker is reassigned, fired, blocked or rerouted.
- **Survival:** food, water, day and night, wolves that fear light, sleeping in cabins or straw beds, wages, saves and recovery after death.
- **Seasons:** settlements start in spring, and each season lasts 30 days. The valley's ground and tree canopies show the seasons, and the clock names the current season.
- **Wolves:** the same every night, never stronger or faster with the days; three or four bites bring a healthy player to half health. After the five let out at dusk, one den picked at random among those with a wolf inside lets one more out every hour; the same wolves live in the dens from night to night.
- **Valley deer:** one or two visit while wolves are plentiful, crossing slopes a player cannot walk on. More stay to feed when wolf numbers fall. Deer browse nearby berry bushes and leave hoofprints through the following morning. They flee approaching players or defend themselves with another deer nearby.
- **Canning:** meat stew and jam are canned; raw meat is not, and sells in crates as it is.
- **Saves:** a save from another version is refused, and no code converts old saves; the user's own save is fixed by hand when asked.
- **Market:** reached at a trading post; selling lowers a price, which recovers over time; deeper goods are worth more; orders settle when their cart is home from Town by the ferry.
- **Workers:** hired individually, paid daily, assigned, reassigned and dismissed; they carry station inputs and outputs, preferring matching filtered storage.
- **Hiring tiers:** every worker is Base, Motivated or Skilled from hiring onward. The trading post shows one offer per tier, each with its own downpayment and daily wage. Motivated workers walk and work faster than Base workers. Skilled workers keep Base pace and can do jobs that require specialist knowledge, as can the player. All current jobs are open to every tier.
- **Pacing:** 10–15 minutes to the first goal is a target, not a measured playthrough.
- **Out of scope:** pollution, vampires, terraforming and technology beyond steel.

## Architecture

The project targets Godot 4.7.2 .NET with C#.
`scenes/Main.tscn` is the project entry point and references `src/Game.cs`.

### Season calendar

The season and its day come from the same world clock that a save keeps and the server sends to every player.
`World.SeasonChanged` runs on the simulation's first tick in a new season, after the clock advances and before dawn and outdoor work.
When a world is started, loaded or received from the server, its current season is available from `World.Season`.
The window reads that season for the clock and landscape.
The winter lake freezes from the shore to the center during the first day. Each point takes another day to gain its full thickness.
Saves and network updates carry the open holes, the day each rim started to refreeze, cracks underfoot and a fall in progress.
At winter dawn `Farms.ApplySeason` kills growing and ripe crops through `Farms.Damage` before anyone can harvest them.
The same rule applies when an authoritative world loads a winter save.
`World.BerriesCanRegrow` prevents replenishment in winter. Berries already on the bush can still be picked.

### Player temperature

The server updates each player's temperature from their own position, exposure and elapsed in-game time.
The window draws the gauge from that player's update. The reading has its own network entry, so movement does not resend it. A save keeps the players' readings with their other needs.
The relative scale runs from −1 to 1 with 0 at comfort. `World.Temperature` gives the acting player's reading and `PlayerState.TemperatureReading` gives an individual player's reading.
`PlayerTemperature` includes the level, sun exposure, temperature exposure, trend and cause of temperature collapse.
`TemperatureCollapse` counts continuous summer sunlight at the temperature gauge's rate, fastest during the three hours centred on solar noon. Shade resets the count before collapse.
Three hours at the peak rate knock the player unconscious. One further hour of direct sun after collapse kills them through the ordinary death and recovery flow.
On foot, the player's knees buckle and one hand reaches the ground as the hip lands.
The shoulder follows and the player lies on one side, eyes closed, with a slight rise and fall of the chest.
An unconscious player already present on load or join appears lying down.
On foot, sun exposure, blows and shots use the height of a prone player.
A player who collapses aboard a boat stays seated.
The heat-collapse status appears with the messages at the top of the screen. An overheating death posts “You died from overheating.”
The post-collapse exposure clock pauses in shade, shelter or night. Body temperature moves toward the middle of the gauge in safety, where the player wakes.
Winter outdoor exposure cools the player. Cold collapse uses the same recovery, with a burning campfire or cabin as the source of warmth. The cold onset and lethal durations are only set in test fixtures.
The save keeps the exposure times and collapse cause. The separate temperature update sends the collapse cause to the window. Movement, world actions and prediction stop while the player is unconscious.
`TemperatureCollapse.TryMove` lets a rescue move the same unconscious player onto walkable ground or into a cabin with room. Exposure is sampled again at the new position on the next tick.
`TemperatureRescue` reserves a single carrier for a living, unconscious player. A worker with Medical duty walks to the player and looks for reachable shade or suitable warmth. Another player steers their own carry and can set the player down outdoors or through a cabin door.
For cold rescue, the worker looks for open places within reach of lit campfires as well as cabin doors.
The simulation moves the player and the carrier together and accounts for the height the body is carried at when it samples shade.
Both carriers bend to lift the player and walk with one arm under the backpack and the other under the knees.
The player's eyes stay closed, their free arm and boots sway with the walk, and the carrier lowers them onto their side when setting them down outside.
The player update holds the carrier while a carry is in progress. Loading a save puts the unconscious player down at the saved position and retains the worker's Medical duty assignment.
The temperature gauge shares the needs' vial outline. Its fill is blue near the cold end, muted lavender-gray at comfort and red near the hot end.
The filled triangle shows the direction of change, and the compact tooltip updates while open.

`SkyLight` gives the sun's direction to both the window and the server.
`SunShade` casts toward the sun from the player's torso. The ray tests metre-spaced ground triangles and the shadow-casting parts of standing trees and buildings, including seasonal leaf cover.
The solver reads the same model meshes as the window. Wind, soft shadow edges, temporary model animations and the camera's cutaway are presentation effects.

### Interface parts

`Game` is a thin runner: it creates the interface's nodes once while loading, holds them and routes input and the frame to them.
Each feature is a node with a small public surface, given what it needs in its constructor.
`UiKit` carries the world, sounds and how a player action runs.
`Game` implements `IGameFlow`, what the menus call to start, load, leave or quit a game.
The interface reads the world through `World`'s read members and changes it through `World`'s actions, which go to the server; `world.S` is for what needs the real `Inventory`, such as an end of a move between grids.
`UiKit.Paused` follows which overlays are open: each one registers with `HoldWhile`, so none saves or restores another's pause.
`World.Replaced` fires whenever the whole state is replaced (a new game, a load, a player taking the server's world); each part resets itself on it, and what differs, such as which page opens next, stays where that path starts.
The side panel builds a new `PagePanel` node when a page opens; the page holds its own `LiveUpdates`, which run on each refresh, and its own state.
A page whose subject has gone (`PagePanel.Current`), such as an emptied recovery box or a building another player took down, closes on the next refresh.
A page that names another (`PagePanel.GivesWayTo`) opens that one instead: an emptied or placed carried crate's page gives way to the backpack's.
A tab or other choice on a page calls `Redraw`, which builds its body again and keeps that state; `PageMemory` keeps only what outlasts the page.
A `ThingPage` is a page about one thing in the world, with its filters and a hard hat header button that fills `SidePanel.Workers`, the Worker assignment window, with its job buttons; a page calls `RedrawOnChange` beside what its layout reads, such as a mine's stage, so it draws itself again when that changes.
The side panel and the backpack drawer are `MovableWindow`s: a drag on an empty spot moves one within the screen, `Redraw` keeps it there, and opening a different page or building puts both back.
The Worker assignment window is one too. It opens over the panel's left edge, keeps its place while its page draws again, and closes with the page.
`WorkerWindow.Fit` keeps the window on screen by limiting the active worker list to the space its header and job buttons leave.
`WorkerListOrder` gives **Your crew** and each station assignment list the same order.
Workers with no jobs come first, followed by workers on shift who cannot do any of their jobs, then everyone else in order of fewest jobs.
Ties stay in crew order, and haul groups count as one entry in `Worker.Jobs`.
Availability changes move the existing rows after the left button is released, leaving the selected worker or the open job and its search in place.
Search workers filters the open list by a part of the worker's name, ignoring case, with the same order and assignment boxes.
The board beside the panel moves with it, and the panel shifts right when the board would open past the screen's left edge.
Wells and boxes on the panel pass a press on their own surface on, so they move it too.
UI checks stay in `partial class Game` and reach the parts through their public members.

### Source files

Simulation and data:

| File | Owns |
| --- | --- |
| `src/world/World.cs` | The `World` simulation and `SaveState` |
| `src/world/seasons/SeasonCalendar.cs` | The season and day within it, derived from the settlement day |
| `src/world/seasons/SkyLight.cs` | The movement of the sun and moon, shared by the window and shade checks |
| `src/actors/player/temperature/model/PlayerTemperature.cs`, `src/actors/player/temperature/model/SunShade.cs` | Per-player temperature, sun exposure and the direction temperature is moving |
| `src/actors/player/temperature/model/TemperatureCollapse.cs` | Exposure clocks, temperature collapse, recovery and the position hook for rescue |
| `src/actors/player/temperature/display/TemperatureGauge.cs` | The HUD vial for body temperature, its trend triangle and tooltip |
| `src/actors/player/temperature/display/TemperatureCollapseView.cs` | The fall and resting pose of a player unconscious from heat or cold |
| `src/world/model/ThingKind.cs` | `ThingKind`, what a world object is, and its ids in saves, data and hotbar slots |
| `src/ThingList.cs` | `ThingList`, the world's things, also kept by kind and by id |
| `src/Inventory.cs` | Inventories and their filter-aware transfers, the units of a stack that carry properties of their own, such as each firebug's time, and objects found by their key, and the read-only views `World`'s read members hand out: `ItemTotals`, `ListView` and `InventoryView`, and `FilterList`, a filter's entries in the order named |
| `src/world/model/GameData.cs` | Time, pace and need values, the shapes of the game tables, and the check that they fit together |
| `src/world/model/GameTables.cs` | Items, buildings, recipes, hiring deals, the market, the mine, the farm and the goals |
| `src/world/environments/weather/Weather.cs`, `src/world/environments/weather/model/Precipitation.cs` | Daily rain, ground exposure and the time exposed campfires stay lit in heavy rain |
| `src/world/environments/weather/display/RainView.cs` | Visible rain streaks above ground and outside tent roofs |
| `src/buildings/tent/Tent.cs`, `src/buildings/tent/display/TentProp.cs` | The 4 × 4 m roof, walkable area between the posts, model and roof cutaway |
| `src/buildings/tent/TentReview.cs` | The Tent's rain comparison and the isolated Repair duty fixture |
| `src/jobs/repair/Repairs.cs`, `src/jobs/repair/model/RepairWork.cs` | Repair duty, and the work left on a damaged target |
| `src/buildings/Construction.cs` | Putting buildings and yards up and taking buildings down: where a plan snaps to, why it or a crate cannot go somewhere, what it costs and what comes back |
| `src/land_claims/LandClaims.cs`, `src/land_claims/model/LandClaim.cs` | Surface claim bounds, prices, settlement ownership and the building footprint check |
| `src/buildings/model/Removal.cs` | A removal target: a building, gravel path tile or steel pipe tile |
| `src/paths/GravelPaths.cs` | Gravel path tiles: where one may go, laying and taking one up, and how much faster walkers are on gravel |
| `src/paths/WalkSearch.cs` | Finds routes around water and building footprints, over the valley and the Badlands |
| `src/glass/GlassBlowing.cs` | Glass batches, worker readiness, temperature, and melting |
| `src/pipes/SteelPipes.cs` | Steel pipe tiles beneath the surface, their shapes, rotations and shared connections |
| `src/pipes/model/PipeShape.cs`, `src/pipes/model/PipeTile.cs` | Pipe shape, rotation and insulation |
| `src/pipes/Plumbing.cs` | Connected pipes, standing water and how buildings share and store the supply |
| `src/pipes/WaterPumps.cs` | Player and worker pump strokes, pressure loss and flow per simulation tick |
| `src/pipes/display/PipeLayerView.cs`, `src/pipes/display/PipeGround.cs` | Underground view and placement preview |
| `src/pipes/display/PipePanel.cs` | A laid pipe's condition, standing liquid, available flow and Repair duty |
| `src/pipes/display/PipeExcavations.cs` | The surface opening, exposed pipe and backfill during Repair duty |
| `src/pipes/display/WinterPipeReview.cs` | A lake pump and two runs for reviewing frost damage and Repair duty in the exported game |
| `src/pipes/display/WaterPumpPanel.cs`, `src/pipes/display/PressureGauge.cs` | Pump control, job assignment and dial |
| `src/pipes/display/WaterPumpProp.cs` | The pump handle's movement in the world |
| `src/pipes/display/SteelPipeShape.cs`, `src/pipes/display/WaterPumpShape.cs` | Steel pipes, hand pump and lever |
| `src/pipes/display/InstalledPlumbingShape.cs` | Plumbing on buildings and placed barrels |
| `src/pipes/display/FarmSpray.cs` | Water from working sprinklers |
| `src/paths/GravelOutline.cs` | The outline gravel is drawn with and walked by, from the tiles laid |
| `src/actors/wildlife/rats/RatBurrows.cs` | Nightly burrow placement, rat movement, feeding, reproduction, and empty burrows |
| `src/actors/wildlife/rats/model/RatBurrow.cs`, `src/actors/wildlife/rats/model/Rat.cs` | Saved and shared burrow and resident, including the rat's place and activity |
| `src/actors/wildlife/rats/display/RatBurrowView.cs`, `src/actors/wildlife/rats/display/RatBurrowModel.cs`, `src/actors/wildlife/rats/display/RatModel.cs` | Burrow entrance, the rat's gait and feeding, and the view that draws them |
| `src/actors/wildlife/rats/display/RatBurrowEntry.cs` | The rat's last steps and descent through the entrance |
| `src/actors/wildlife/rats/display/RatBurrowReview.cs` | Exported-game review scene with an open food pile or a woodland without exposed food |
| `src/actors/wildlife/owls/Owls.cs`, `src/actors/wildlife/owls/model/Owl.cs` | Woodland hunting and the owl flights the server saves and shares |
| `src/actors/wildlife/owls/display/OwlView.cs`, `src/actors/wildlife/owls/display/OwlModel.cs` | How the owl flies, reaches with its feet and climbs away |
| `src/actors/wildlife/owls/display/OwlReview.cs` | Exported-game comparison of rat and food counts in a forest and a clearing with the same starting food |
| `src/farms/Farms.cs` | Sowing, soil water, irrigation valves, growth, harvest and cleanup on farm plots |
| `src/farms/model/FarmCrop.cs` | The crop selected for a plot |
| `src/farms/model/FarmStage.cs` | Whether a plot is fallow, growing, ripe or damaged |
| `src/world/environments/terrain/plants/berries/BerryPlanting.cs` | Berry planting, first fruit and mature harvests |
| `src/mines/Mines.cs` | Mines: where one is marked and stands at its cliff, supplying and fitting the frame, advancing the face and hauling stone |
| `src/resources/wood/sawing_station/SawingStation.cs`, `src/resources/wood/sawing_station/model/SawingState.cs` | Log delivery, two operators on a joint saw, cut progress and loose Wood planks |
| `src/boats/Boats.cs`, `src/boats/BoatLaunch.cs`, `src/boats/model/BoatState.cs`, `src/boats/model/BoatStep.cs` | Shared boat seats, rowing, steering, berth clearance, landing, overturning, drift and recovery |
| `src/boats/BoatRoute.cs` | Searches for safe courses a worker can row, turn and back along |
| `src/boats/DeckClearance.cs`, `src/boats/model/BoatHullPlan.cs` | Shared model hull outline, its floating pose and floor, and the clearance checks for rowing and turning against Pier decks |
| `src/boats/display/BoatPanel.cs`, `src/boats/display/BoatProp.cs`, `src/boats/display/BoatModel.cs`, `src/boats/display/BoatShape.cs` | Boarding and landing controls, hull construction, oar strokes and both seated riders |
| `src/boats/SandIsland.cs`, `src/boats/display/SandIslandView.cs` | Where the sand island rises through the water, where players can walk and how its sand is shaded |
| `src/ferry/Ferries.cs` | The ferries to Town: one for each finished Pier or one off the open shore, their rounds, who boards and gets off when, and the choice of the soonest ferry |
| `src/ferry/model/FerryState.cs`, `src/ferry/model/FerryLeg.cs`, `src/ferry/model/FerryLanding.cs`, `src/ferry/model/FerryLane.cs` | A ferry's saved state, what it is doing, where it lands and the way it sails in and out |
| `src/ferry/model/FerryPlan.cs`, `src/ferry/model/FerryWay.cs`, `src/ferry/model/ITraveller.cs`, `src/ferry/model/Passage.cs` | The ferry's deck plan, the way between a landing and a place aboard, and a traveller's stage of a trip to Town |
| `src/ferry/display/FerryModel.cs`, `src/ferry/display/FerryView.cs` | The ferry's model with its ramp, and where its riders stand on it as drawn |
| `src/trade/Carts.cs`, `src/trade/model/PriceErrand.cs` | The trade carts' trips between a trading post and Town, and a worker's errand there for prices |
| `src/world/environments/water/model/Wading.cs` | How much water of a given depth slows whoever walks through it |
| `src/fishing/FishSchools.cs` | The lake and sea schools, how they swim away and regroup, and the shared water and casting queries |
| `src/piers/Piers.cs`, `src/piers/PierHaul.cs` | Shore placement, Pier construction, material deliveries, and the shared dry dock's shed work and berth reservation |
| `src/piers/model/PierSite.cs`, `src/piers/model/BoatRibs.cs`, `src/piers/model/PierStage.cs`, `src/piers/model/BoatStage.cs` | Pier geometry, building stages and the stages of an unfinished hull |
| `src/piers/display/PierProp.cs`, `src/piers/display/PierWorkView.cs` | The timber and masonry Pier, its dry dock and the builder fitting and launching a hull |
| `src/piers/display/PierPanel.cs` | Pier supply slots, dry-dock progress, jobs, shed controls, and dock icons |
| `src/buildings/workshop/Workshops.cs`, `src/buildings/workshop/WorkshopHaul.cs` | Workshop stage work, shelf deliveries and checkout |
| `src/buildings/workshop/model/WorkshopSite.cs` | Workshop footprint, standing positions and checkout route |
| `src/buildings/workshop/model/WorkshopRoute.cs`, `src/buildings/workshop/display/WorkshopWorkView.cs` | Builder's path, grips, hammer blows and push through the exit |
| `src/buildings/workshop/display/WorkshopShape.cs`, `src/buildings/workshop/display/WorkshopProp.cs`, `src/buildings/workshop/display/WorkshopPanel.cs` | Workshop model, receiving shelf and stage progress |
| `src/items/steam_engine/` | Steam engine assembly, part models and Coal and water supply to installed engines |
| `src/buildings/workshop/display/WorkshopReview.cs`, `src/buildings/workshop/display/MineCartShape.cs` | Workshop showcase and its mine cart chassis and hopper |
| `src/mines/model/Cliff.cs`, `src/mines/model/MineStage.cs` | `Cliff`, the valley's ore cliffs and the mine spot at each, and `MineStage`, how far its frame is built |
| `src/mines/model/MinePassage.cs` | `MinePassage`, mine coordinates, width and walkable length |
| `src/mines/model/MineSupports.cs`, `src/mines/model/MineSafety.cs`, `src/mines/model/MineSection.cs` | Support points, safety settings and the collapse chance for a new section |
| `src/mines/MineSteelSupports.cs` | Stages a cast Steel beam in Supply, sets the fitting task and records the first steel support |
| `src/mines/model/SteelSupportFitting.cs`, `src/mines/display/SteelSupportFrame.cs` | The two carriers turn and raise the beam, brace the posts and hammer the pins |
| `src/mines/MineCaveIns.cs` | Cave-in rolls, closed passage, worker deaths and the incident date |
| `src/resources/GatherRules.cs` | One table of how each resource is gathered: its item, the tool it needs or that helps, the by-hand factor, its chip, whether it is dug up whole, plucked whole or caught, its job, its sting and the tool that spares it |
| `src/falling_trees/TreeFalls.cs`, `src/falling_trees/TreeEscape.cs`, `src/falling_trees/model/FallingTree.cs`, `src/falling_trees/model/FallingBody.cs`, `src/falling_trees/model/TreeFall.cs`, `src/falling_trees/model/CrushedAnimal.cs`, `src/falling_trees/model/StruckAnimal.cs`, `src/falling_trees/model/Spook.cs` | Felled trees on their way down: how each one falls or rolls off a building, what its trunk and branches strike, and who runs from it |
| `src/resources/wood/model/FallenTrunk.cs` | Where a felled tree's trunk lies and how the axe cuts it into separate Logs |
| `src/resources/wood/model/HandheldSaw.cs`, `src/resources/wood/display/HandheldSawShape.cs`, `src/resources/wood/display/SawStroke.cs` | Sawing a grounded Log from one end, and the saw, grip and stroke the player shows |
| `src/resources/wood/display/TrunkShape.cs`, `src/resources/wood/display/FallenTrunkProp.cs` | The trunk cut out of a felled tree's own model with its branches broken short, how it comes down with the tree and sinks to the ground, and where the axe meets it |
| `src/resources/wood/model/LogSplit.cs`, `src/resources/wood/display/LogSplitMotion.cs` | Which cutter finished a Log, and how the axe strike scatters its pieces |
| `src/resources/Loose.cs` | Loose stones, sticks and the chips a pickaxe knocks off rock |
| `src/actors/player/actions/digging/Digging.cs` | Stumps and bushes: what a felled tree leaves, the valley's bushes, digging either up and building over them |
| `src/world/environments/terrain/plants/nettles/Nettles.cs`, `src/world/environments/terrain/plants/nettles/display/NettleShape.cs` | Nettles coming up at nightfall, and a nettle plant's stems, leaves and flower strings, and the scanned sprigs its item is made of |
| `src/firebugs/Firebugs.cs`, `src/firebugs/display/FirebugShape.cs`, `src/firebugs/display/FirebugProp.cs`, `src/firebugs/FirebugChase.cs` | Firebugs coming out at night, their flight from players and a net's catch; a firebug's model and its glow; the showcase's player chasing firebugs for a recording |
| `src/diary/model/Diary.cs`, `src/diary/model/DiaryDay.cs`, `src/diary/model/DiaryFind.cs`, `src/diary/model/DiaryFindDef.cs` | The diary: its days and their text, where each part of it turns up, each player's finds and read days, and who sees a page lying in the world |
| `src/diary/display/PageShape.cs`, `src/diary/display/PageProp.cs` | A loose page's model, floating on the lake or fluttering down off a tree |
| `src/items/lanterns/Lanterns.cs`, `src/items/lanterns/display/LanternPanel.cs` | Portable lanterns, filling and placing them, and the page that opens a carried or placed lantern |
| `src/items/lanterns/display/LanternShape.cs`, `src/items/lanterns/display/LanternModel.cs`, `src/items/lanterns/display/LanternProp.cs` | The jar, wooden frame, steel lid and handle, visible firebugs and green light |
| `src/items/lanterns/display/LanternWear.cs` | Lanterns hanging from the player’s hand, belt, backpack or shoulders |
| `src/actors/player/actions/digging/GroundHoles.cs`, `src/actors/player/actions/digging/display/HolePanel.cs` | Held shovel work, empty holes and the hole's input slot |
| `src/actors/player/actions/digging/Beach.cs`, `src/actors/player/actions/digging/display/CoastView.cs` | Beach sand, tide, and the exposed soil after a dig |
| `src/world/environments/terrain/plants/trees/TreePlanting.cs`, `src/world/environments/terrain/plants/trees/LeafSpots.cs`, `src/world/environments/terrain/plants/trees/display/TreePlantingShape.cs` | Tree planting and growth, leaf spots and their acorns, and the dig outline, hole and nub |
| `src/world/environments/terrain/plants/trees/display/MangroveShape.cs` | The mangrove's low crown, prop roots and rooted stump |
| `src/world/environments/scenery/model/Scenery.cs` | The baked scenery spots, the ground they may stand on, and which are loose pieces or bushes |
| `src/packing/Packing.cs` | Packing stations |
| `src/jobs/Jobs.cs` | The jobs and their table, a worker's job list with its haul groups, and adding, moving and grouping its entries |
| `src/jobs/WorkerJobs.cs` | A worker's job list read top down, the round each job is done for, deliveries, and the bellows and fire jobs |
| `src/actors/player/temperature/rescue/TemperatureRescue.cs`, `src/actors/player/temperature/rescue/RescueCarryView.cs` | Carries the same unconscious player to shade or warmth and draws them in the carrier's arms |
| `src/actors/workers/medical_leave/MedicalLeave.cs` | Schedules paid days of recovery in Town from a worker's missing health |
| `src/jobs/heavy_carry/HeavyCarry.cs`, `src/jobs/heavy_carry/HeavyCarryRoute.cs` | Reserve both ends of a heavy load, join the carry, then route and move the load and carriers as one. |
| `src/jobs/hauling/Hauling.cs`, `src/jobs/hauling/Carry.cs` | The Haul job: the best carry across a haul job's places, the carry in hand and what a hauler says |
| `src/jobs/hauling/PlaceHaul.cs` | The part of the Haul job each kind of place extends, and the four haul rules its carries come under |
| `src/jobs/hauling/TakeBack.cs` | Where a worker takes a load nothing else takes: the nearest building whose output filter lets it out |
| `src/buildings/stations/StationHaul.cs`, `src/farms/FarmHaul.cs`, `src/mines/MineHaul.cs`, `src/packing/PackerHaul.cs`, `src/storage/StoreHaul.cs` | What a crafting station, a farm plot, a mine site, a packing station, and a chest or placed crate offer a hauler |
| `src/jobs/gathering/Gathering.cs`, `src/world/environments/water/WaterGathering.cs` | The Gather job at resource spots, and the lake's version of it, which fills bottles |
| `src/buildings/stations/model/ToolSlotRule.cs` | What one of a station's tool slots takes: a kind of tool at a tier or better |
| `src/buildings/stations/model/BatchFor.cs` | `BatchFor`, whether a station has a batch in progress and whether it came from what the station produces or the waiting queue |
| `src/buildings/stations/display/SlottedTool.cs` | A tool lying in a station's slot, at the bench and the anvil, showing the grade slotted |
| `src/jobs/crafting/Crafting.cs`, `src/packing/PackCraft.cs` | The Produce job at a station, and the packing station's version of it, which packs crates |
| `src/world/environments/terrain/Terrain.cs` | The fixed valley map, with the beds under the lake and the sea |
| `src/actors/player/death/Deaths.cs`, `src/actors/player/death/model/DeathCause.cs` | A player falling or drowning, the recovery box their belongings wait in, the respawn countdown and skipping to dawn while downed without a cabin |
| `src/items/containers/bottles/Water.cs` | The refillable three-liter bottle and drinking at a water source |
| `src/items/containers/barrel/Barrels.cs`, `src/items/containers/barrel/model/Barrel.cs` | Portable and placed steel barrels; a portable barrel holding liquid is an item object with its liters |
| `src/items/containers/buckets/model/Bucket.cs`, `src/items/containers/barrel/BarrelHaul.cs` | Steel buckets, and the Haul job's water work: barrels filled and dry farm plots watered from the worker's tool slot |
| `src/items/containers/buckets/BucketPouring.cs` | Pouring out the selected bucket while right-click is held: onto open ground, or watering a farm plot or planted sapling |
| `src/items/containers/barrel/model/WorkerWaterAction.cs` | The haul actions sent to the window for rendering |
| `src/items/containers/barrel/BedtimeWater.cs` | Cabin water at bedtime and its effect on dawn's needs |
| `src/items/containers/Pouring.cs` | Pouring a vessel's liquid into a station or a cabin's roof barrel, at any fill, filling vessels with room from it or from a barrel put down on one, setting a container's fill in its cell, and what can be eaten or drunk where it lies |
| `src/items/containers/model/Vessels.cs` | What a bottle, bucket or barrel holds, read from its object: liters, liquid, look, and counts of alike ones |
| `src/actors/player/Players.cs` | Per-player state, the command dispatcher, and players arriving and leaving |
| `src/network/Net.cs` | The ENet connection, joining by machine key, and sending and merging world updates |
| `src/Server.cs` | The headless server every game runs on: the world, its ticks and its saves |
| `src/Session.cs` | Where a window stands with the game it started |
| `src/network/WorldUpdates.cs` | World updates as entries, their differences and compression |
| `src/UpdateJson.cs` | How an update's entries are written: fields at their default left out |

UI and input:

| File | Owns |
| --- | --- |
| `src/Game.cs` | Creates and holds the interface's parts, routes input and runs the main game loop |
| `src/menus/PauseMenu.cs` | The pause menu with the Goal Log, Controls and hosting |
| `src/goals/model/Goals.cs` | Goal names, details and the conditions that reveal and complete each goal |
| `src/goals/display/GoalLog.cs` | The active and completed goals, their details and building and item links to the recipe map |
| `src/goals/display/GoalPopup.cs` | The popup at the top of the screen when a goal appears or is completed, with its chime |
| `src/diary/display/DiaryPanel.cs`, `src/diary/display/DiaryCell.cs`, `src/diary/display/ReadingSheet.cs`, `src/diary/display/FallingApart.cs`, `src/diary/display/FindPrompt.cs` | The Diary panel of paper cells, a day opened large to read with its writing falling apart where it says so, and the pop-up a find waits behind |
| `src/ui/UiKit.cs` | What the interface's parts share: `UiKit` (the world, the pause, how a player action runs, the buttons), `LiveUpdates`, `LiveText` and `MovableWindow`, a window the player drags into place |
| `src/ui/PageHeader.cs` | The icon, title and actions at the top of a page |
| `src/Icons.cs` | Item and building icons, cached as they are first asked for |
| `src/ui/Hud.cs` | The top-right corner with the clock, season and frame rate counter, and the mode and death labels |
| `src/ui/ToolsWindow.cs` | The Tools window beside a building's page, which unrolls from a roll |
| `src/ui/TapeWindow.cs` | The window in the left third of the screen that shows a picture drawn on the side as an old tape would: a cabin's door from inside, and a den's wolf in a crawl |
| `src/ui/DayDial.cs` | The sun and moon on the clock's arc, with the next tide forecast on the moon |
| `src/MessageStack.cs` | The fading message stack at the top of the screen |
| `src/actors/player/death/display/RecoveryPrompt.cs` | The "Skip to morning?" prompt |
| `src/buildings/sulfur_quarry/SulfurQuarry.cs`, `src/buildings/sulfur_quarry/SulfurQuarryHaul.cs` | Crater-floor placement, open-air mining and hauling Sulfur to settlement storage |
| `src/buildings/sulfur_quarry/display/SulfurQuarryPanel.cs`, `src/buildings/sulfur_quarry/display/SulfurQuarryProp.cs`, `src/buildings/sulfur_quarry/display/SulfurQuarryCrewView.cs` | Quarry crew, pallet and visible handling of Sulfur |
| `src/mines/display/MinePanel.cs` | The mine's building steps, miners and outputs |
| `src/ui/WorkerHats.cs` | Hats showing open and assigned crew places at a mine or tunnel |
| `src/Style.cs` | The shared enamel camp-gear look (speckled enamel boards with a cream rim, beige wells, cream slots, brick for what is active or wanted, Fredoka and Nunito) and the heat and cart-road dials |
| `src/SidePanel.cs` | The side panel: opening and closing its pages, selecting what it inspects, its size, and `PageMemory`, what outlasts a page |
| `src/BackpackDrawer.cs` | The backpack drawer above the hotbar |
| `src/InspectPage.cs` | Picks the page for the selected thing or worker, and `ThingPage`, the base of a page about one thing, with the hard hat button that fills the Worker assignment window |
| `src/PagePanel.cs` | `PagePanel`, the base of every page |
| `src/buildings/stations/display/AssemblyPage.cs` | Shared recipe card, materials, overall progress, numbered stage and action for staged assemblies |
| `src/buildings/stations/display/ProcessRow.cs` | The process row every station shares and the fuel row under its bar |
| `src/jobs/display/JobRow.cs` | A place's job buttons, their worker lists and what each job is called |
| `src/jobs/display/WorkerListOrder.cs` | The availability order shared by the crew and station assignment lists |
| `src/jobs/display/WorkerWindow.cs` | The Worker assignment window a page's hard hat button opens beside the panel |
| `src/jobs/display/ProduceLine.cs` | The Currently producing line and its dropdown of what a place's workers make |
| `src/storage/display/FilterWindow.cs` | The filter window beside the panel |
| `src/items/display/ItemMoves.cs` | What clicking an item does: reach, refusals and the crate-in-crate warning |
| `src/items/display/Grid.cs` | Draws the icon-slot grids |
| `src/items/model/Item.cs` | One unit with properties of its own: its kind, the key an object is found by, when it expires and what it holds |
| `src/items/display/Badge.cs` | The count pill on an item slot, green with the firebug count on a lantern's slot |
| `src/items/display/ItemSlot.cs` | The cream item slot, which tells plain, right, double and Alt-clicks apart and shakes on a refusal |
| `src/items/display/HeldCursor.cs` | `HeldCursor`, the held stack or building plan drawn by the mouse |
| `src/items/display/SlotInput.cs` | What a click does on an item slot |
| `src/HotbarStacks.cs` | `World`'s hotbar slots bound to backpack stacks: binding, waiting slots and reading what a slot shows |
| `src/HeldStacks.cs` | `World`'s held stacks: picking up, running commands marked "from held stack", letting go, and the lock on held units |
| `src/buildings/stations/display/StationPanel.cs` | A station's page: recipe board, process row and bellows, with its tool slots in the Tools window beside it |
| `src/buildings/stations/display/StationSlots.cs` | `StationSlots`: a building's item slots and a station's process row |
| `src/crafting/display/CraftPanel.cs`, `src/crafting/display/CraftButton.cs` | The crafting menu and the Craft button shared with stations |
| `src/buildings/stations/display/RecipeBoard.cs` | The recipe board the crafting menu and every station show, a recipe's hover popup, and the crafting menu's queue strip under the work |
| `src/buildings/stations/display/RecipeDetails.cs` | A recipe's details shown larger beside the panel when the player selects a recipe card |
| `src/crafting/display/RecipeMap.cs` | The Recipe map overlay, category layout and item details |
| `src/land_claims/display/LandOwnershipMap.cs`, `src/land_claims/display/LandOwnershipChart.cs` | The Land ownership overlay, explored terrain, claim boundaries and hovered claim details |
| `src/geological_surveys/GeologicalSurveys.cs`, `src/geological_surveys/display/GeologicalSurveyPanel.cs` | Survey orders, the geologist's visit, the temporary surcharge and the report alongside the Land ownership map |
| `src/geological_surveys/display/GeologistShape.cs`, `src/geological_surveys/display/GeologistTent.cs` | The visiting geologist's field outfit and canvas tent |
| `src/geological_surveys/GeologistWalk.cs`, `src/geological_surveys/display/GeologistFieldwork.cs` | The geologist's route through camp, foot placement and note taking |
| `src/geological_surveys/model/GeologistEscape.cs` | The geologist's flight, return to camp and fall under a wolf |
| `src/crafting/display/MapItemLink.cs` | A link to an item or building that hides its identity until discovery and greys it until made |
| `src/crafting/model/MapDiscovery.cs` | Which map entries are made, seen by the player but not made yet, or undiscovered |
| `src/crafting/display/ItemTree.cs` | The Recipe map's Item tree, with branches for direct uses and station recipes |
| `src/crafting/display/ItemTreeBranches.cs` | The lines from the selected card to each branch and its cards |
| `src/crafting/model/RecipeItemUse.cs` | The direct roles an item plays in a recipe |
| `src/crafting/model/MapBuilding.cs` | Buildings, their costs and the material their cards branch from |
| `src/crafting/model/ItemTreeActions.cs` | The direct actions an item enables outside crafting and construction |
| `src/crafting/model/RecipeItemRole.cs` | The roles and the order of their branches |
| `src/crafting/display/MapTree.cs` | The arrows from materials to products in a category |
| `src/crafting/display/MapNode.cs` | An item card with its icon, source and links to required tools and additional resources |
| `src/crafting/display/MapSlot.cs` | The filled, faded or dashed icon slot shared by cards, the details panel and the legend |
| `src/PageText.cs` | How panels word durations and costs |
| `src/BlackHole.cs` | The crate-in-crate warning, collapse shader and game over screen |
| `src/trade/display/MarketPanel.cs` | The trading post market, hiring offers and price sheet |
| `src/actors/workers/display/CrewPanel.cs` | The crew cards and a worker's page, with their hands and tool slot |
| `src/actors/workers/display/CrewWorkerWindow.cs` | The worker page opened beside the crew overview |
| `src/actors/workers/model/WorkerTier.cs` | Base, Motivated and Skilled, a worker's tier from hiring onward |
| `src/actors/workers/safety/` | Station warnings and workplace incidents, with their effects on workers |
| `src/trade/schematics/` | Metalworking book orders, reading and the settlement’s knowledge of schematic plans |
| `src/buildings/coke_oven/` | The Beehive coke oven, its loading steps and hatch, the bottom window and the loading, firing, raking and fall animations |
| `src/buildings/industrial_coke_furnace/` | The furnace charge, molds, spills, worker jobs, controls and animation |
| `src/showcase/IndustrialCokeFurnaceReview.cs` | Exported-game fixtures that operate the furnace and show each outcome |
| `src/showcase/CokeOvenReview.cs` | Beehive coke oven review fixtures for the player, an ordinary or Skilled loader, and a fatal slip |
| `src/jobs/display/JobList.cs` | A worker's jobs as rows in order, with haul groups, dragged by their grips to another place |
| `src/StageTrack.cs` | Stages on a line, for a farm plot and a mine |
| `src/farms/display/FarmPanel.cs`, `src/farms/display/FarmValveHandle.cs` | A farm plot's stages and cleanup view, input column, harvest row, soil water bar and quarter-turn irrigation valve |
| `src/buildings/sleep/cabins/display/CabinPanel.cs` | A cabin: its door and key, the roof barrel and the shared sleep controls |
| `src/food/model/FoodEffects.cs`, `src/food/display/FoodEffectRow.cs`, `src/food/display/FoodEffectBadge.cs` | Reusable effects from eating, their live countdown and the active badges beside the Layer switch |
| `src/food/display/FoodDescription.cs` | Hunger and food effects in item tooltips and the Recipe map sidebar |
| `src/buildings/sleep/SleepCycle.cs`, `src/buildings/sleep/straw_bed/StrawBed.cs` | Individual sleep, accelerated time, outdoor bed expiry and salvage |
| `src/buildings/sleep/display/SleepPage.cs`, `src/buildings/sleep/straw_bed/display/StrawBedPanel.cs` | Shared sleep controls and the straw bed’s remaining life |
| `src/buildings/sleep/straw_bed/display/StrawBedModel.cs`, `src/buildings/sleep/straw_bed/display/StrawBedView.cs` | The straw bed and a player lowering onto it or getting up, transferring weight from boots to a palm, then the hip and forearm |
| `src/buildings/sleep/cabins/CabinApproach.cs`, `src/buildings/sleep/cabins/Doorways.cs` | The walk to a cabin door, stepping in and out, following, knocking, standing aside and the key |
| `src/actors/workers/breaks/BreakSeats.cs` | Reserves campfire and ground seats for workers at lunch or with nothing to do, and lights the campfires they sit at |
| `src/actors/workers/breaks/CampfireMusic.cs`, `src/actors/workers/breaks/model/` | Rolls instruments for idle campfire visits, schedules solo clips and one song per trio, and holds the recording lengths and beat times |
| `src/actors/workers/breaks/display/CampfireMusicView.cs`, `src/actors/workers/breaks/display/CampfirePerformance.cs`, `src/actors/workers/breaks/display/CampfireInstrumentShape.cs` | Poses the worker's hands on a guitar, harmonica or drum and nods listeners on the recorded beat |
| `src/actors/workers/breaks/display/CampfireMusicAudio.cs` | Plays campfire recordings from the workers and fires, and gives a nearby song room in the soundtrack |
| `src/actors/enemies/wolf/DoorCheck.cs`, `src/actors/enemies/wolf/model/DoorCheckStage.cs` | A wolf at the door of a cabin with someone inside: scratching, going away from a locked door, forcing an unlocked one and taking a player out |
| `src/actors/enemies/wolf/DoorTug.cs` | A wolf tugging a player back out of a cabin's doorway, letting go and handing a badly hurt one to the takedown |
| `src/actors/enemies/wolf/WolfBodies.cs` | How wolves at a player keep their distance: closing in only to biting reach, and stepping aside from another wolf's body |
| `src/actors/enemies/wolf/WolfTurns.cs` | How a wolf's body turns, as it is drawn: a calm one turning round where it stands, about its hips, before it walks off |
| `src/actors/player/model/Knockdown.cs` | Where a player knocked or tugged off their feet is as they go over onto their back: tip, hips and throat |
| `src/actors/combat/model/Shove.cs` | The push and recovery a boar charge or a falling tree's branches leave on a player, worker, courier or the geologist |
| `src/buildings/sleep/cabins/model/CabinTreads.cs` | How high a cabin's step and floor stand at a spot |
| `src/buildings/sleep/cabins/model/CabinRoof.cs`, `src/buildings/sleep/cabins/model/CabinLadder.cs` | The plane of a cabin's roof, and its ladder with the way a worker hauling water goes up it and across the roof |
| `src/actors/enemies/wolf/model/DoorCheckPath.cs` | Where a wolf checking a cabin's door stands at each moment of it |
| `src/actors/enemies/wolf/WolfFeeding.cs` | Where wolves stand to feed round a body lying on its back, facing in to it and clear of each other and of the wolf pinning it |
| `src/buildings/sleep/cabins/model/Doorway.cs` | `Doorway`, what a player is doing at a cabin's door |
| `src/surface_crossing/SurfaceLip.cs`, `src/surface_crossing/SurfaceCrossing.cs`, `src/surface_crossing/CrossingMotion.cs` | Find ledges, choose a crossing by the signed height change and carry walkers across |
| `src/surface_crossing/model/SurfaceCrossingTier.cs`, `src/surface_crossing/model/LedgeRule.cs`, `src/surface_crossing/model/CrossingRange.cs` | The nine crossings, which ledges a walker's route may cross, and the crossing a walker reports to other machines |
| `src/actors/Momentum.cs` | How the player's movement answers the keys with a runner's weight: setting off, halting, swinging round to a new way and turning round |
| `src/actors/player/model/PlayerState.cs`, `src/actors/player/model/HeldStack.cs`, `src/actors/player/model/Command.cs` | One player's saved body and belongings, a held stack, and the commands a guest sends its host |
| `src/world/environments/badlands/model/BadlandsTerrain.cs` | The Badlands ground survey, the far mouth, the river and streams, walkable ground and matching ground heights |
| `src/world/environments/badlands/model/BadlandsExploration.cs` | Which Badlands tiles the settlement has seen |
| `src/world/environments/badlands/model/BadlandsGrowth.cs` | Badlands grass, reeds, birches, oak groves, rocks and bushes |
| `src/world/environments/badlands/model/BadlandsWildlife.cs` | Deer and boar routes and how far each animal walks on the world's clock |
| `src/world/environments/badlands/BadlandsBoars.cs`, `src/world/environments/badlands/model/BadlandsBoar.cs` | A boar's health and movements when it leaves its route to forage, raid a farm plot, charge or react to a shot |
| `src/actors/bats/BatColonies.cs`, `src/actors/bats/model/BatHabitats.cs` | Bat habitats and colony sizes, shared between the cave roosts |
| `src/actors/bats/model/BatFlightPath.cs`, `src/actors/bats/display/BatView.cs`, `src/actors/bats/display/BatModel.cs` | Bats hanging from the rock, flying through the caves and foraging outside |
| `src/actors/wildlife/deer/DeerHabitat.cs`, `src/actors/wildlife/deer/model/ValleyDeer.cs`, `src/actors/wildlife/deer/model/DeerHoofprints.cs` | Valley deer visits, saved identity and movement, carcass meat and hoofprints at browsed bushes |
| `src/actors/wildlife/deer/display/ValleyDeerView.cs`, `src/actors/wildlife/deer/display/ValleyDeerModel.cs`, `src/actors/wildlife/deer/display/ValleyDeerShape.cs` | The valley deer and hoofprints, and the red deer model and its gait |
| `src/actors/wildlife/deer/DeerDefense.cs`, `src/actors/wildlife/deer/model/DeerBody.cs`, `src/actors/wildlife/deer/display/DeerPose.cs` | Valley deer fleeing, kicking, charging and falling, the parts a weapon or pointer can meet, and the poses for each stage |
| `src/saltpeter/Saltpeter.cs`, `src/saltpeter/display/SaltpeterShape.cs` | The saltpeter deposits set in the walls of the cave's passages, their drawn size and their meshes |
| `src/explosives/Explosives.cs`, `src/explosives/model/Blast.cs`, `src/explosives/model/BlastVictim.cs`, `src/explosives/model/BlastVictimKind.cs`, `src/explosives/model/BlastRock.cs` | Explosive charges: putting down, picking up, lighting the fuse with a torch or flint and steel, and what a blast kills, destroys and breaks |
| `src/explosives/display/ChargeProp.cs`, `src/explosives/display/ChargeShape.cs`, `src/explosives/display/ChargePanel.cs`, `src/explosives/display/FuseGauge.cs` | A charge on the ground with the spark on its fuse, its panel and the burning fuse drawn in it |
| `src/items/shotgun/Shotguns.cs`, `src/items/shotgun/model/Shot.cs` | Makeshift shotguns: the shells and spent casings in their barrels, a shot's pellets and what they hit, the reload and the casings it drops; and a shot as the windows are told of it |
| `src/items/shotgun/ShotgunParts.cs` | The loose crafting ingredients a misfire leaves beside the shooter |
| `src/items/shotgun/display/ShotgunShape.cs`, `src/items/shotgun/display/CasingsProp.cs` | The shotgun with its hinged barrels and rope lashings, a shell and a casing, and the spent casings that fly out and lie on the ground |
| `src/items/shotgun/display/ShotgunView.cs`, `src/items/shotgun/display/AimGait.cs` | The shotgun in a player's hands, at the shoulder and tilted onto the aimed spot, lowered or opened to reload, in one hand beside a torch, the feet that step any way under the aim, and a shot's flash, smoke and pellet streaks |
| `src/items/shotgun/display/AimDot.cs` | The red dot the pointer becomes while a shotgun is held ready |
| `src/items/shotgun/ShotgunReview.cs` | The `--shotgun-scene` scenes: aiming, stepping, shooting, reloading, the opening that only throws the casings out, the sprint, close kills, the butt, the torch hold, the first-person look, the fatal misfire, servicing and the press |
| `src/buildings/stations/weapon_station/WeaponService.cs`, `src/buildings/stations/weapon_station/model/WeaponServiceState.cs` | The Weapon station's service work and the slots for the weapon before, during and after it |
| `src/buildings/stations/weapon_station/display/WeaponStationProp.cs` | The weapon station: its bench, the shell press that turns to its worker and its lever |
| `src/actors/combat/model/Wound.cs`, `src/actors/combat/display/WoundView.cs` | What a close shot did to a body, and its drawing: the raw end, the limb lying apart and the holes |
| `src/explosives/display/BlastView.cs` | A blast's flash, fire, smoke and flying earth, the stones that roll from broken rocks, and the torn body parts and blood |
| `src/world/environments/caves/CaveBlockage.cs`, `src/world/environments/caves/display/CaveBlockageProp.cs` | The far exit's stone deposit and its falling rocks |
| `src/world/environments/caves/model/CaveDaylight.cs`, `src/world/environments/caves/display/CaveMouthLight.cs`, `src/world/environments/caves/display/CaveSunshaft.cs` | Sunlight entering the valley and Badlands cave mouths and the light it scatters inside |
| `src/world/environments/tunnel/TunnelProject.cs`, `src/world/environments/tunnel/TunnelProject.Rubble.cs`, `src/world/environments/tunnel/model/TunnelStage.cs` | Progress at the single surveyed site, individual charge spots, the wall-mounted charges, common fuse, supplies and completion |
| `src/world/environments/tunnel/display/TunnelFuseView.cs` | Burning cord and ember from its free end to each charge, driven by the fuse timer and the blast sequence |
| `src/world/environments/tunnel/display/TunnelLightView.cs`, `src/world/environments/tunnel/display/TunnelHeadlamp.cs` | Daylight at the mouths and working headlamps |
| `src/world/environments/tunnel/display/TunnelRubbleShape.cs` | The sloping bank of fallen rock across the passage and the small piles behind the shovelers |
| `src/world/environments/tunnel/display/TunnelCrewView.cs` | The worker's shovel stroke, toss to a pile, pickup and carried stone |
| `src/world/environments/tunnel/display/TunnelGps.cs`, `src/world/environments/tunnel/display/TunnelPanel.cs`, `src/world/environments/tunnel/display/TunnelSpotPanel.cs` | Direction to the valley marker and controls for each stage |
| `src/world/environments/tunnel/model/TunnelTerrain.cs`, `src/world/environments/tunnel/TunnelProject.Geometry.cs` | The straight floor, limits of the excavation and work spots between the valley cliff and the tunnel’s Badlands entrance |
| `src/world/environments/tunnel/display/TunnelShape.cs`, `src/world/environments/tunnel/display/TunnelView.cs`, `src/world/environments/tunnel/display/TunnelMarkerProp.cs` | The rock, grey masonry and cutaway, together with the survey board and explosive spots |
| `src/world/environments/badlands/display/BadlandsView.cs`, `src/world/environments/badlands/display/BadlandsMesh.cs`, `src/world/environments/badlands/display/BadlandsPlants.cs`, `src/world/environments/badlands/display/BadlandsPortal.cs` | Chunked Badlands rock and ground, its grass and reeds, the steppe's foliage and dry leaves, and the far cave arch |
| `src/world/environments/caves/ValleyCaves.cs` | The caves' passages and places in valley coordinates, from the hand-drawn map: X1, the campfire room, the skeleton's end, the dead ends, the blocked exit and each den's crawl |
| `src/world/environments/caves/model/CaveMap.cs`, `src/world/environments/caves/model/CaveTunnel.cs`, `src/world/environments/caves/model/CaveBend.cs`, `src/world/environments/caves/model/CaveSpot.cs` | A cave as passages of bends half a metre apart: where a player can stand and slide, the ceiling over them, routes between places, and the open space the rock is drawn round |
| `src/world/environments/caves/model/CaveRock.cs`, `src/world/environments/caves/model/CaveGround.cs` | The rock round the passages broken into flat faces, and the floor and walls read from it for walking |
| `src/world/environments/caves/model/CaveNoise.cs` | Repeatable noise for the passages' wander and the rock's faces, the same on the server and in every window |
| `src/world/environments/caves/Caves.cs`, `src/world/environments/caves/model/CaveStance.cs`, `src/world/environments/caves/model/CaveTorchHeat.cs` | Walking in through X1, along the passages and out, the torch that burns in a crawl, the blocked exit, the old campfire and what a new world's caves hold |
| `src/world/environments/caves/CaveDens.cs`, `src/world/environments/caves/model/CaveHunt.cs`, `src/world/environments/caves/model/CaveDenStage.cs` | The dens' guards: growl, chase, kicks, the bite, the drag into the den, the fight out of the crawl and the chase out of the caves |
| `src/world/environments/caves/model/DenDrag.cs`, `src/world/environments/caves/model/CrawlBlows.cs` | Where a dragged player is held and where the guard stands to hold them, and where a crawling player's boot and fist are, measured on the drawn models |
| `src/world/environments/caves/display/CaveMesher.cs` | The rock's triangle meshes, one for each eight-metre square of ground |
| `src/world/environments/caves/display/CaveView.cs` | The cave's meshes and remains in the game's own world, built on other threads while the game loads |
| `src/world/environments/caves/display/CaveGait.cs`, `src/world/environments/caves/display/CavePoses.cs`, `src/world/environments/caves/display/CaveDrag.cs` | A player's figure bent over, on hands and knees, kicking, punching, and dragged by a wolf by the leg or the arm |
| `src/world/environments/caves/display/CaveDenView.cs` | How a den's wolves are posed in the caves, and the window onto the guard from the player's head |
| `src/world/environments/caves/display/CaveMapView.cs`, `src/world/environments/caves/display/CaveMiniMap.cs` | The caves on the underground layer, with the den mouths, and the small map of them round the player for work on the caves |
| `src/world/environments/caves/display/CaveRemainsModel.cs`, `src/world/environments/caves/display/CaveFindModels.cs`, `src/world/environments/caves/model/CaveRemains.cs`, `src/world/environments/caves/model/CaveFindKind.cs`, `src/world/environments/caves/model/CaveFinds.cs` | Skeletons, loose bones and a skull, and the models of what is found in and by the caves |
| `src/world/environments/caves/display/CaveTorchAudio.cs` | The hiss and the groan of a torch burn |
| `src/actors/enemies/wolf/WolfPatrols.cs` | Wolf dens, the wolves they let out, patrols, smell, howls and the way home, and the dens a blast has brought down |
| `src/actors/enemies/wolf/display/DenView.cs` | Each wolf den's rock and dark mouth, and for a fallen den the hollow in the slope and the rock fall in its crawl |
| `src/actors/enemies/wolf/WolfHunt.cs` | The pack hunting a player or the geologist, closing in, leaping, pinning and backing off from firelight |
| `src/actors/enemies/wolf/WolfPrey.cs` | The position, reach and damage rules for the person a wolf hunts |
| `src/actors/enemies/wolf/WolfSnap.cs` | A wolf's bite: picking its landing ahead of its prey, leaping there and closing its jaws |
| `src/actors/enemies/wolf/WolfCounter.cs` | A struck wolf's sideways hop, skid, run, bound behind the attacker and pivot |
| `src/actors/enemies/wolf/WolfMeals.cs` | Wolves eating the bodies left by combat: finding the nearest, eating it for an hour, turning on a player they see, and going home fed |
| `src/actors/enemies/wolf/WolfDeer.cs` | Wolves pursuing and biting valley deer, claiming and defending deer carcasses, and recording the latest valley night they ate deer meat |
| `src/actors/enemies/wolf/WolfFollow.cs`, `src/actors/enemies/wolf/model/FollowStage.cs` | Follow mode: campfire and torch circles, and a torch follower bracing, running or standing its ground |
| `src/actors/player/Swings.cs`, `src/actors/player/model/Swing.cs`, `src/actors/player/model/SwingShape.cs` | Players' swings: when a swing lands, the path of its blade, flame or fist, and whom it touches |
| `src/actors/combat/Footing.cs` | How high each actor's feet are, where blows, shots and bites meet it, and how high a wolf's jaws reach |
| `src/actors/combat/CombatImpact.cs`, `src/actors/combat/CombatCorpses.cs`, `src/actors/combat/model/HumanCorpse.cs` | Combat damage reports and the pose, identity and lifetime of bodies left behind |
| `src/actors/player/model/WeaponSwing.cs` | The motions and contact shapes of tool strikes, including the bucket's loose bail |
| `src/actors/enemies/wolf/model/Wolf.cs` | `Wolf`, a wolf as the world saves it |
| `src/actors/enemies/wolf/model/Den.cs` | `Den`, a wolf den's mouth, door and clearance |
| `src/actors/model/IWalker.cs` | `IWalker`, anything that walks the map on its own, along a route around what blocks it |
| `src/CampfirePanel.cs` | A campfire |
| `src/resources/display/ResourcePanel.cs` | Shared resource inspection with stock slots and any extra controls |
| `src/resources/display/ResourceList.cs` | The work order's list beside the worker's page: Pick manually and one choice per gather job |
| `src/storage/display/PilePanel.cs` | A pile or compost heap |
| `src/storage/display/ToolRackPanel.cs` | A tool station |
| `src/items/containers/barrel/display/BarrelPanel.cs`, `src/items/containers/barrel/display/CarriedBarrelPanel.cs` | Water and hauling on a placed barrel and the water slot in a backpack barrel |
| `src/items/containers/crates/display/CratePanel.cs` | A placed crate with its filters and Haul job, and a packed crate opened from the backpack |
| `src/actors/player/death/display/RecoveryBoxPanel.cs` | A recovery box |
| `src/PlansPanel.cs`, `src/BackpackPage.cs` | The building plans and the backpack page |
| `src/StoragePanel.cs` | A chest or other plain storage |
| `src/packing/display/PackerPanel.cs` | The packing station panel and its good picker |
| `src/ui/NeedsPlate.cs` | The HUD health, hunger and thirst vials, player temperature gauge, the bank and the red damage edges |
| `src/EndingScreen.cs` | The one-time ending screen |
| `src/menus/StartMenu.cs` | The main menu and its save, load, options, join and Controls screens |
| `src/menus/ControlsList.cs` | Key caps and actions on the shared Controls screen |
| `src/Saves.cs`, `src/Settings.cs`, `src/Launch.cs` | The save slots with quick save and load, the settings file and the command line |
| `src/actors/player/PlayerControl.cs` | The player in the world: walking, gathering, lifting crates, placing buildings, the remove selector, clicking things and using Space, and `ClickMode`, what the next click does |
| `src/actors/player/InteractionApproach.cs` | The player's cancellable walk to a selected thing before using it once |
| `src/actors/player/WorkSpotPull.cs` | The walk at a worker's pace to the work spot of a station whose page is open, after half a second without input |
| `src/actors/player/WalkKeys.cs` | The movement keys and Shift held by code that plays the player: the performance run and the firebug chase |
| `src/ui/Hotbar.cs` | The tool belt: illustrated menu badges and nine saved item/plan references, assignment and use |
| `src/ui/BadgeStamp.cs` | The stamp animation shared by toolbar badges revealed during play |

Rendering and sound:

| File | Owns |
| --- | --- |
| `src/world/display/WorldView.cs` | The 3D scene, orthographic camera, picking, lighting and world animation |
| `src/world/seasons/display/SeasonLandscape.cs` | The season's colours, wildflowers, tree canopies and snow |
| `src/falling_trees/display/CrushedBody.cs`, `src/falling_trees/display/CrushedAnimalsView.cs`, `src/falling_trees/display/KnockedOver.cs` | A body pressed flat under a trunk with its blood spreading, the small animals a tree killed, and an animal thrown onto its side and getting up |
| `src/props/display/Thrown.cs` | A dug out stump or bush or a chip thrown through the air |
| `src/actors/combat/display/CombatReactions.cs`, `src/actors/combat/display/HumanCorpseProp.cs` | Keyed hit recoil and the fall from the last visible living pose |
| `src/actors/combat/display/LocalCombatWindup.cs` | The attacker’s provisional pose while the server confirms the swing |
| `src/world/display/WorldScene.cs` | Ground dressing, particles and the animation review |
| `src/world/environments/terrain/display/TerrainView.cs` | Mountain and valley terrain through the Terrain3D plugin |
| `src/world/environments/mountain_stairs/MountainStairs.cs`, `src/world/environments/mountain_stairs/model/MountainStairSegment.cs` | Mountain stairs placement, carving, construction and walking geometry |
| `src/world/environments/mountain_stairs/display/MountainStairProp.cs`, `src/world/environments/mountain_stairs/display/MountainStairsPanel.cs` | Survey marker, treads, landing and the segment’s construction page |
| `src/world/environments/volcano_crater/VolcanoCrater.cs`, `src/world/environments/volcano_crater/model/SulfurDeposit.cs` | Volcano crater terrain, walking surface and finite Sulfur deposits |
| `src/world/environments/volcano_crater/display/SulfurDepositProp.cs` | Sulfur deposit crusts and the shared piece for the item icon and piles |
| `src/world/environments/terrain/display/BedMap.cs` | The baked map of where the drawn water lies, which the terrain draws its beds by |
| `src/world/environments/scenery/display/EnvironmentPlacement.cs`, `src/world/environments/scenery/display/GroundDressing.cs` | Grass, ferns and flowers from the baked placement, cleared around buildings and paths |
| `src/paths/display/GravelPathView.cs` | Laid gravel paths as the ground draws them: the map of how far each spot is from the gravel's edge |
| `src/items/stone_brick/display/StoneBrickCutting.cs` | The bench stone and the point on each face its chisel cuts |
| `src/items/stone_brick/display/StoneBrickShape.cs` | Rough-cut stone brick shared by the item, bench and pier |
| `src/paths/display/GravelPathShape.cs` | One gravel path tile as a model, for the plan's icon, its ghost while placing and the remove selector's red pad |
| `src/buildings/display/RemovalMark.cs` | The red mark on the building or gravel path tile the remove selector points at |
| `src/WorldLook.cs`, `src/world/environments/scenery/display/Wind.cs` | The sound listener, the wind and the grass parting round the people in sight |
| `src/world/environments/terrain/display/FootpathWear.cs` | Footpaths worn where the player and workers walk, and their growing back |
| `src/actors/display/Footsteps.cs` | Which footstep sound the ground gives at a spot |
| `src/fishing/display/FishSchoolView.cs` | The fish school patches the water shader draws as moving shadows |
| `src/fishing/FishingRod.cs`, `src/fishing/model/FishingCast.cs`, `src/fishing/display/FishingRodPanel.cs` | The rod's lure slot, casts, bite timing and its line |
| `src/fishing/FishPreparation.cs`, `src/fishing/model/FishPreparationBalance.cs` | Cooked fish and Canned fish, and the batch quantities and nutrition required to register their recipes |
| `src/fishing/display/FishingRodView.cs`, `src/fishing/display/FishingHud.cs` | The rod, line and bobber on the water, and the player's bite cue |
| `src/fishing/FishNets.cs`, `src/fishing/model/FishNet.cs` | Setting, filling and retrieving a Nettle fish net from a rowboat |
| `src/fishing/BoatFishing.cs`, `src/fishing/model/BoatFishingTrip.cs` | A worker's round trip from a Pier to set or lift a net and bring the catch ashore |
| `src/fishing/display/FishNetHandlingView.cs`, `src/fishing/display/FishNetCastPose.cs` | The rowboat cast and haul |
| `src/fishing/display/FishNetLandingView.cs`, `src/fishing/display/FishNetView.cs` | The net entering the sea, its spray and foam, and the float that marks the deployed net |
| `src/fishing/display/FishNetShape.cs` | The folded Nettle fish net |
| `src/world/environments/water/display/LakeAppearance.cs` | The lake and sea surfaces, their tiles, the water and lily pad materials, and the water's clock |
| `src/world/environments/water/LakeIce.cs`, `src/world/environments/water/display/LakeIceAppearance.cs` | The lake freezing from the shore, ice holes, thin ice and the nearest safe place for a recovery box |
| `src/world/environments/water/model/IceCrack.cs`, `src/world/environments/water/model/IceFall.cs`, `src/actors/player/display/IceFallView.cs` | Weight on cracked ice and the struggle to climb out after it breaks |
| `src/world/environments/water/display/ShorelineAppearance.cs` | The sand and stony bank strips along the lake and the coast, and the coast's water |
| `src/world/environments/water/model/OffshoreWater.cs` | The swell beyond the ferry lanes, the change in its wave height and the end of navigable sea |
| `src/world/environments/water/display/LakeDressing.cs` | The lake's bank, water, stones, reeds and lily pads |
| `src/world/environments/water/model/ShoreLook.cs`, `src/world/environments/water/model/WaterBody.cs` | The shore photoscans' looks, and the sea's and the lake's waves and colours |
| `src/paint_filter/display/PaintFilter.cs` | The paint filter over the drawn world ([assets/environment/paint_filter](../assets/environment/paint_filter/README.md)) |
| `src/world/display/WorldModels.cs`, `src/ModelKit.cs`, `src/*Shape.cs` | Build the models (see [assets/README.md](../assets/README.md)) |
| `src/glass/display/GlassBlowingView.cs` | The glass blowing pipe, its grip and aim, and the molten glass and finished jar in motion |
| `src/items/containers/glass_jar/display/GlassJarShape.cs` | Open glass jar meshes and translucent finish for the icon, hands, and heaps |
| `src/actors/display/ActorRig.cs`, `src/actors/display/HumanShape.cs`, `src/actors/display/HardHatShape.cs` | The person model, its joints and the shapes of its body and hard hat (see [assets/README.md](../assets/README.md)) |
| `src/actors/display/Outfit.cs`, `src/actors/display/BodyBuild.cs` | The colours a person is drawn in, and the game's and the slim build of a body |
| `src/actors/display/ActorAnimation.cs` | Picks actor actions and gives their keyframed poses |
| `src/actors/display/RakeStroke.cs` | The rake's ground stroke and both hands' grips |
| `src/actors/model/BodySide.cs` | Which side of a body is its left and which its right, and which side a spot is on |
| `src/actors/enemies/wolf/display/WolfModel.cs`, `src/actors/enemies/wolf/display/WolfShape.cs` | Builds the wolf and poses it: its gaits, leap, howl, tug, recoil and fall |
| `src/actors/enemies/wolf/display/WolfCounterPoses.cs` | Poses the wolf's sideways hop, sliding paws and forepaw landing |
| `src/actors/display/Turning.cs` | How an actor's head, then body, turn toward where it heads, with inertia |
| `src/surface_crossing/WalkingSurfaces.cs`, `src/surface_crossing/model/IWalkingSurface.cs` | Combines the walking heights provided by world objects with walkable tops or floors |
| `src/actors/enemies/wolf/WolfJumps.cs`, `src/actors/enemies/wolf/model/WolfJump.cs`, `src/actors/enemies/wolf/model/WolfJumpKind.cs`, `src/actors/enemies/wolf/display/WolfJumpPoses.cs` | Wolves jumping up and leaping down ledges, the jump saved with the wolf, and its poses |
| `src/actors/display/SurfaceStep.cs` | Samples the walkable height under each boot on slopes, steps and stairs |
| `src/surface_crossing/display/SurfaceCrossingPose.cs` | Times the weight shifts and places hands and boots across a ledge |
| `src/actors/display/ActorState.cs` | How a player or worker is drawn: where, facing which way, doing what, and at which doorway stage |
| `src/actors/display/ArmReach.cs` | Putting a hand on a point: the arm's joint angles for it, and a pose with the arm moved there |
| `src/actors/display/StrikePoints.cs` | Where a blow lands its tool on what is worked: a trunk's side, a rock, a mine's rock face, a work top or a stump's foot |
| `src/actors/player/display/FallBackView.cs` | A player knocked or tugged off their feet falling onto their back, and their hands at the wolf |
| `src/actors/combat/display/ShoveView.cs` | The swept boot, stumble, fall and get-up after a boar charge or a falling tree's branches |
| `src/buildings/sleep/cabins/display/DoorwayView.cs`, `src/buildings/sleep/cabins/model/DoorShown.cs` | Players at cabin doors: stepping in and out, following, knocking, standing aside and squeezing past with a palm on the frame |
| `src/buildings/sleep/cabins/display/CabinModel.cs`, `src/buildings/sleep/cabins/display/CabinShape.cs`, `src/buildings/sleep/cabins/display/HutProp.cs` | Builds the cabin's model, its wall shell, roof and interior, and the cabin as drawn: its door, window and lamp |
| `src/buildings/sleep/cabins/display/CabinWaterModel.cs` | Exterior ladder, roof walk points and the mounted barrel's feet and fill opening |
| `src/items/containers/barrel/display/VesselShape.cs`, `src/items/containers/barrel/display/BarrelProp.cs` | Steel barrel, its tap and sliding bung, and the bucket and its bail, shared by placed, carried, heaped and icon views |
| `src/items/containers/barrel/display/WorkerWaterView.cs` | A worker's carry, fill, ladder climb and pour poses |
| `src/buildings/sleep/cabins/display/StairSteps.cs` | A pose's boots fitted onto the cabin's steps |
| `src/buildings/sleep/cabins/display/DoorKeyView.cs` | The round lock of a cabin's door with its key in it, drawn into a picture for the cabin's page |
| `src/buildings/sleep/cabins/display/InsideDoorPOV.cs` | What a player inside sees of a wolf forcing the door: a dark cabin with copies of the wolves and the player taken out, in a window that shows it as an old tape ([assets/environment/vhs](../assets/environment/vhs/README.md)) |
| `src/farms/display/FarmShape.cs` | Tilled soil, wheat, crop mesh cache, damaged crop remains, churned soil and hoofprints |
| `src/farms/display/CottonShape.cs` | Cotton shoots, leafy plants and ripe plants with open bolls |
| `src/farms/display/FarmSoil.cs` | Damp soil and standing puddles |
| `src/mines/display/MineModel.cs`, `src/mines/display/MineShape.cs`, `src/mines/display/MineRockShape.cs`, `src/mines/display/MineProp.cs` | Builds a mine's model and the outcrop at every cliff, and the mine portal and outcrop |
| `src/mines/display/MinePassageView.cs` | The mine cutaway, excavated face, falling supports and rubble |
| `src/mines/display/MineCaveInView.cs` | Falling stones, hard hat impacts and the advancing rubble that buries workers |
| `src/actors/enemies/wolf/display/DoorCheckView.cs` | A wolf at a cabin's door: its scratching paw, prying snout, steps, launch, and how far it has levered and pushed the door open |
| `src/actors/enemies/wolf/display/TugView.cs` | A wolf tugging a player out of a doorway, wolves reared up onto the player's arms, and the lunge onto them as they fall |
| `src/actors/enemies/wolf/display/FeedingSpots.cs` | Where a pinning wolf's forepaws stand on the chest |
| `src/IconRender.cs` | Renders item and building icons from the models (`./build.py icons`) |
| `src/audio/Sounds.cs` | Plays sound effects |

Checks and review tools:

| File | Owns |
| --- | --- |
| `tests/<feature>/` | Every check of a feature, as a player or worker sees it, beside its steps, such as `tests/hauling/`, `tests/storage/`, `tests/trade/`, `tests/tools/`, `tests/workers/jobs/`, `tests/chains/` and `tests/actors/player/` |
| `tests/SimulationChecks.cs` | The runner of every simulation check, `SimulationChecks.Run` (`SELF-TEST PASS`), which calls each feature's `Run` |
| `tests/*Checks.cs` | Simulation checks of the features that have no folder yet |
| `tests/*Steps.cs` | Steps several features' simulation checks share |
| `tests/NetScene.cs` | `NetScene`, one feature's scene in the network session: what the host puts down, the host's half and the guest's |
| `src/GameChecks.cs` | Input/UI checks through real input events for the features that have no folder yet, and the runner of them all, `Game.RunUIChecks` (`UI-TEST PASS`) |
| `tests/crafting/RecipeReadyUIChecks.cs` | Every station recipe brought to the point where its next tick starts the batch, by Craft and by hand, and refused short of it with a shake and a message |
| `tests/crafting/RecipeCardUIChecks.cs`, `tests/crafting/RecipeCardUISteps.cs` | The text and icons on each hand and station recipe card fitting inside its rim, with and without its tool |
| `src/NetChecks.cs` | The host and guest network session (`NET-HOST PASS`, `NET-GUEST PASS`): joining and playing each feature's `NetScene` (`Game.NetScenes`), then leaving and reconnecting in a separately timed check against the same settlement |
| `src/ServerChecks.cs` | One window playing on the real server process (`SERVER-TEST PASS`) |
| `src/InputSteps.cs`, `src/PanelSteps.cs`, `src/SessionSteps.cs` | Steps several features' UI and network checks share, and `Game.TestClean`, which fails a UI check that leaves a mess |
| `tests/crafting/RecipeReadyUISteps.cs` | Steps that open a fresh station for a recipe, give and load its items and fuel, and expect a batch to start or be refused |
| `src/showcase/Showcase.cs` | The review scenes behind `--showcase` |
| `src/showcase/CaveSurvey.cs`, `src/showcase/CaveWalk.cs`, `src/showcase/CaveTour.cs` | Cave review fixtures: `--cave-survey` stands the player along every passage and measures how lit the floor is, `--cave-walk` walks them on along their passage for a recording, `--cave-tour` walks every passage both ways with the keys and keeps a picture of each stop |
| `src/playtest/ReviewDrive.cs` | Plays the window from a command file behind `--drive`, for the `playtest` skill |
| `src/performance/PerformanceRun.cs` | The rendered performance run's window half: sprinting the route by day and night, sampling frames, writing results |
| `src/performance/PerformanceStage.cs`, `src/performance/PerformanceFixture.cs` | The run's server half, and the staffed camp it plays |
| `src/performance/PerformanceRoute.cs` | The run's sprint from the beach past the camp and the lake to the valley's top corner |
| `src/performance/ResidentMemory.cs`, `src/performance/model/PerformanceSample.cs` | Reading resident memory without allocating, and one sampled frame |
| `src/buildings/sleep/cabins/DoorwayReview.cs` | The `--doorway` scenes: two players and wolves at a cabin's door, outside it or inside behind it, moved by a script and run by the game's rules |
| `src/actors/enemies/wolf/WolfReview.cs` | The `--wolf-scene` scenes: wolves turning on a patrol, turning to a player they smell and howling, feeding on one they brought down, eating a body, following one with a torch, assembling a pack at a campfire, and fighting one with an axe |
| `src/intro/WorldIntro.cs` | The intro film behind `--render-intro`: its shots, film camera, lighting, fades and sound cues |
| `src/intro/IntroSets.cs`, `src/intro/IntroPoses.cs` | The film's office, rented room, alley and train car, and the poses nobody strikes in the game |
| `src/intro/display/BossFace.cs` | The boss's face, with a mouth that moves as he shouts and teeth that come loose in the close-up |
| `src/intro/display/FilmFace.cs` | The film's close-up eyes and brows, with the gaze and expression set per pose |
| `src/intro/display/HeroFace.cs` | The hero's face in the film: those eyes and brows, and a mouth that tightens with worry and opens to eat |
| `src/intro/display/IntroLandscape.cs` | The film's trail dressing and shore stones, independent of the playable map |
| `src/intro/display/CatgirlPage.cs` | The web page on the hero's screen in the film: three catgirls dancing inside a browser window |
| `src/intro/display/Catgirl.cs` | A catgirl of that page: face, hair, ears, tail, hands with fingers and one of three outfits on the person model's slim build |
| `src/intro/display/CatgirlDance.cs`, `src/intro/display/DanceFrame.cs` | The catgirls' dances: one the two at the sides do in step, and the solo of the one in the middle; and a moment of a dance |
| `src/intro/IntroMovie.cs` | Plays the film over the start menu when the game opens, until it ends or Esc skips it |
| `tools/intro_film.py` | Draws the film's frames and writes its sound cue sheet |

### Simulation, view and UI

Keep balance and recipe values in `GameData` and `GameTables`, apart from the rules in the simulation code.
Keep rendering and input separate from state transitions, so headless checks can exercise gameplay rules without relying on screenshots.
Headless UI checks still cut the cave rock used for walking at startup, but do not build the meshes used to draw it.

- `tests/EconomyChecks.cs` measures real workers through a day and checks the economy rules.
- `tests/performance/AllocationChecks.cs` holds ticks to their allocation budgets.
  `tests/pipes/PlumbingAllocationChecks.cs` applies the tick budget to pumping into two barrels.
- `tests/chains/ProductionChainChecks.cs` has workers alone run the berry, bread, canned stew and steel pickaxe chains to a sale.

### HUD and backpack

Health, hunger and thirst are HUD icons.
Coins are a backpack item that stacks to 1000.

Every page shows the backpack in one place, a drawer above the hotbar, while the player has it open
(`BackpackDrawer.Opened`).
A page that works with the backpack fills the drawer with its own grid (`PagePanel.BagGrid`), and any other gets a plain
one, so the backpack works the same under every page.
`Opened` is the only state that says whether the player wants it: the drawer shows while it is set and the page fills
the drawer, unless a list picked from by click takes the drawer's room (`BackpackDrawer.Crowded`).
A new page opens the backpack when `PagePanel.OpensBackpack` says so: only the backpack's own page, storage
(`Thing.IsStorage`) and a crate or barrel opened from the backpack.
So a click on a station or a worker, or the crafting menu, leaves the backpack as it was, and a click on a chest
opens it.
Tab shows or hides the drawer under the open page and keeps the page (`SidePanel.ToggleBackpack`).
Over a list that hid the drawer, Tab shows it again and the list makes room above it.
With no page open, Tab opens or closes the backpack's own page.
Closing the panel closes the backpack.
On a page about a building or an opened crate (`PagePanel.StoresFromHotbar`), the drawer's Ctrl- and Shift-click (`BackpackDrawer.Store`) also runs for one on a hotbar slot.
The stacks that page takes are rimmed in brick and the rest are faded.
The drawer's close button closes the backpack, so the next building opens without it, unless that building is storage.
The side panel only shows the building and sizes itself to what it holds.

### Multiplayer

Every game runs on a `Server`, alone or together, which owns the only simulation and has no player of its own.
The window that starts a game runs it as a headless child process of the same executable (`--server`).
The server takes the first free port from `Net.DefaultPort` (24565) itself when it starts serving, since a port a window picked could be gone by the time the server came up, and writes it to a file named for the window's process.
A run of the checks starts its windows with `--default-port` and a port block of its own, which a window hands on to its server, so checks never meet a game being played or another run.
A server process logs to `user://logs/server.log`: sharing the window's log, each start would rotate the window's older logs out of the folder.
`Net.Log` prints the port the server took, connecting, joining, refusals and leaving on both ends, so a failed join can be traced from either computer's log.
The window joins it over localhost like any guest, showing a starting screen until it does.
`Session` says where a window stands with the game it started: starting it, playing it, away from it to join another, or going back to it.
The UI and network checks run the server inside the window, under a branch with its own `SceneMultiplayer`, so they can set its world up directly; the UI checks pump the line themselves (`Game.Settle`) rather than wait for it.
`src/ServerChecks.cs` and the performance run play on the real process, which plays the fixture with `PerformanceStage` driving it.
The review fixtures run their world in the window, which ticks it whenever it is not on a server.
The server ends when its owner leaves, or when nobody has joined for 30 seconds.

`SaveState.Players` holds one `PlayerState` per player playing now, and `SaveState.Absent` the rest of the world's players, each by the key of the machine they play from (`Settings.MachineKey`).
A save writes them all in `SaveState.Party` and leaves out the top-level player fields, which pass through to `SaveState.Actor`.
`SaveState.Owner` names the machine that last started the world.
The server sends everyone away on start (`World.Vacate`), then the starting machine takes the world over with the owner's player (`World.Claim`), so a save keeps its player on another computer.
`World.Arrive` brings back a machine's player, else the unclaimed one, else a newcomer, and `World.Depart` keeps a player who leaves.
A save holds `SaveState.Version`, raised whenever a change would make saves written before it load wrong, and `World.Deserialize` refuses any other version: nothing converts an old save.
`Saves.Write` writes the world beside the slot's file and renames it over, so a write that fails leaves the earlier save.

Player actions run in the acting player's context (`World.As`).
In a guest's copy, `World.Forwarded` sends each action to the host as a `Command`, named by its `Verb`, instead of changing the copy.
Guests walk locally and send their position, gather target and held item.
A host-made move such as a respawn bumps `PlayerState.Warp`, so it wins over the guest's own position.

Shared rules:

- Sleep is individual. The clock runs faster only while every present player is asleep and no sleeper outside a locked cabin hears a wolf.
- Wolves each hunt one player (`Wolf.Target`).
- Messages reach the acting player unless they concern everyone.

#### Network updates

An update holds only what changed since the last one the guest confirmed.
The host keeps each recent update as one JSON entry per thing, worker, wolf, trade cart, ferry, player and player's backpack.
Shared entries hold the clock, the remaining state, worker jobs, gravel paths, steel pipes, stripped sand and packed crates.
A guest copies each changed entry whole, so the clock and the backpacks have entries of their own: an update in which only time passes and a player walks copies two small entries.
Entries leave out fields at their type's default and write a fresh inventory as `{}` (`UpdateJson`).
A field whose new object starts elsewhere is marked to be always written, which `MultiplayerChecks` enforces.
A changed entry whose field names or order changed is sent whole.
When the field order matches, the host and guest step through the fields once to write or apply changed values.
`tests/pipes/PipeWaterUpdateChecks.cs` checks that a pipe water update preserves the host's fields and field order.
`WorldUpdates` writes them into reused buffers and keeps the last update's array for every entry that did not change, so only changed entries allocate (`tests/performance/AllocationChecks.cs`).
The welcome is a guest's first update, with the fog uncovered so far.

- Updates go unreliably on their own channel, so a lost one never delays the next.
  Other players and wolves glide between updates.
  When a bite lands, the host takes the target's latest movement report and allows for the distance they moved.
  Observers align the landing wolf and its target to the same update. The target keeps their own movement input.
  A reliable sound message carries the first-hit effect even when the update showing the wince is lost.
- The whole world after a long stall, or a change too large for one packet, goes reliably on a third channel, so messages and actions never wait behind it.
  Each is sent once and later updates build on it. Repeating it until the guest confirms it would fill the line and hold up the actions too.
- Guests merge entries into their copy in place, so panels and the view keep their objects, and touch only entries that differ from what they show. A change to numbers alone is set directly (`WorldUpdates.SetNumbers`); anything else reads the entry whole.
- The server writes every entry for each update and compares the bytes. With 876 things that costs 0.7 ms of its own process; marking what changed would save most of it, and one mutation missed would leave a guest's copy wrong without a sound.
- A player keeps only the updates the server can still build on: confirmations only move forward, so nothing older than the update just taken's baseline is needed.
- Each action carries where the guest stood, so the host checks reach from there rather than from a position still gliding in.
- `Net.SendEveryUpdate` turns off ENet's throttle: it read the hitch of loading a game as a slow line, and let through one update in 32 for several seconds.
- An action's result comes back with a later update. A window checks what it can before sending, and `Net.Made` names a new mine or worker so the panel opens on it. Panels refresh with every update while `Net.AwaitingAnswer` holds, and a page draws itself again when what sets its layout changes (`PagePanel.RedrawOnChange`), since drawing it right after an action would show the world before the answer.
- Leaving waits for the server to confirm before the line closes, so actions still in flight arrive; the owner's server closes instead, and the line going is the confirmation.
- Joining another game from your own autosaves it and leaves with `Game.StepAway`, which keeps its server up: a failed or cancelled join goes back to it, and after a good one it ends with nobody in it, 30 seconds later.
- Everything the view drives from a count the server keeps is drawn at the last value the window received, on the game's own time, never run on by a clock of the window's own: a stump or bush leaning as it is dug, a thrown wolf carcass, a mine's frame, a forge's heat and gauge, a ferry's way along its lane, a worker's water and tunnel work, a Pier's building, the time of day the sun and light show, and the sea's and lake's waves (`LakeAppearance.Advance`, `WaterBody.SeaRise`). On a guest's window such a motion moves with each update, thirty times a second.
- A player whose line drops lets `Net.Retry` join the same address again until `Net.ReconnectLimit` runs out. A new connection gets a new id, and takes the machine's player over from the old line, which the server may not have noticed has gone. Only the same window can: each sends its process id, because two windows on one computer share a key. It goes on trying while the server says the game is not open yet, as after the host loads a save.
- Until the owner opens the game, the server refuses peers that are not on this computer. Only the owner can save; any player can hold the world, and it stands still while all of them do.
- The server's welcome says whether the player owns the game, from their machine's key, so an owner who types their own game's address into the join popup still owns it.

Factorio instead runs the same deterministic simulation on every machine and sends only inputs (lockstep).
This simulation uses floats and frame-length steps, so it is not deterministic, and with hundreds of objects the deltas stay small.

### Models and picking

Every world object is a low-poly model assembled from Godot primitive meshes in code.
Meshes and materials are cached by parameters, so repeated objects share resources.
`WorldModels.Warm` builds one model of every kind in each of its looks while the world loads, and `WorldView` draws them behind the ground for its first frames, so a building, crate, carcass or wolf that first appears mid-game builds no mesh, material, shader or pipeline; the three trade carts are built then too and reused for every trip.
One tile is one world unit and an adult is about 1.65 units tall.
The default camera is orthographic with a 30° pitch, giving a 2:1 isometric footprint.
It keeps the player a little below the middle of the screen, and stays put when a side panel opens,
so a double click lands on the building the first click picked.
The overhead camera eases through a quarter turn with each bracket press without changing its pitch or zoom.
If another press changes its target while it moves, it keeps its turn speed and eases toward the new target.
The movement keys turn with the view, so W and the up arrow still move the player up the screen.
In a turned view, foreground mountains are cut away where they hide the valley floor, but still cast their shadows.
The first-person preview switches the same camera to a perspective at eye level.
`FirstPersonCamera` turns the camera from mouse motion and rotates walking directions to match.
`WorldView` casts the same picking rays from the eye, and shows the sky, distant terrain and live objects without fog.
The first-person camera hides the local player's head so its view from the eyes can show the body, hands and tools.
Both cameras see the same animated body, including the hands, weapons and local wind-up.
Aim and movement still follow each camera's controls.
`FirstPersonSky` is created when the preview first opens and draws a sun or moon following the world light's arc.
Overhead view uses its own ambient sky resource and a solid background.
Cabins, downed players and underground pipe work keep the overhead view.
The sun and moon share one shadow map across this view.
Its shadow offset is just large enough that the ground does not shade itself in thin stripes up close, and small enough to keep the shade near feet, trunks and low props, while ambient occlusion shades creases.

Picking and canopy fading use the same per-kind vertical hit cylinders (`WorldModels.Hits`).
Hover labels name buildings, resources and workers in the world.
The shore label reads “Collect water”.
Other objects under the cursor take priority over the extra width of an old tree’s trunk.
If the full moon's waterline can reach the tree's original trunk base, a mangrove grows from that same spot (`WorldModels.IsMangrove`). The waterline follows the bends at the edge of the drawn sea (`Beach.CoversTreeBaseAtHighTide`). The same tree is a mangrove at any tide and after loading a save.
The object id chooses one of three variants per species and decides which species grows beyond the reach of the tide.
A tree's height comes from its id too (`TreePlanting.Tallness`). `TreePlanting.BaseScale` sizes its model and hit boxes from 0.9 to 1.5.
The bake stands each tree's lowest point on the ground, which on a spruce and one oak is a hanging branch, so their baked trunks start up to 1.8 m higher; `Tree3DShape.Add` carries such a trunk down to the ground with a stem that widens toward its foot.
A stump keeps the id of the tree that left it (`Thing.OfTree`), so its model stands where that tree's trunk did (`DugProp.Seat`) and is as thick as the trunk was at the ground (`Tree3DShape.Foot`): a birch leaves a thin stump and an oak a stout one.
A felled mangrove falls from the cut above its prop roots. As the tree grows, the cut stays within reach of the axe. The rooted stump keeps the tree's turn so its roots stay where they grew. The visible roots of the tree or stump take the pointer when there is no other object under it.
A stump with no tree on record, such as a showcase's or one in an older save, is shaped as if a tree with the stump's own id had left it.
Fading swaps in cached alpha-blended copies of a model's materials, so faded trees still share a handful of materials.

### Actor animation

Actor animation is driven by gameplay state.
`ActorAnimation` maps state to an action and returns keyframed joint angles (`Pose`) for any time.
`ActorRig` applies them to a hierarchy of hips, torso, head, shoulders, elbows, thighs, knees and ankles, lifting the hips so the lower foot stays on the ground unless `Pose.Hips` sets their height.
A change of action blends from the old pose into the new one over `ActorAnimation.BlendSeconds`, while the body turns toward where it moves, so standing up from a squat into a jog is one motion; a blend into or out of a set hip height, such as a run's bounce, keeps the feet out of the ground.
Moving is built from real walking and running mechanics, checked against Muybridge's photographs and gait studies.
The player jogs (`ActorAction.Jog`) and sprints with Shift (`ActorAction.Run`); workers and the cart courier walk (`ActorAction.Walk`, `Carry` with a load).
The player's pace is a run's, not a walk's: past about two metres a second a walk turns into a run.
In all three:

- The clock moves with the ground the actor covers, `ActorAnimation.Stride` metres a cycle of two steps, so a planted foot holds its place on the ground whatever the speed.
- A planted leg is solved to keep its foot where it landed as the body passes over it, and the swinging leg follows a smooth curve that joins the planted leg's motion at push-off and landing.
- Each arm swings with the opposite thigh to balance it, the shoulders turn against the hips, the torso tips over the planted foot, and the head keeps the eyes level.

A walk:

- Each foot is down for a little over half the cycle, so both are down for a moment after each landing.
- The heel lands a quarter of a metre ahead of the hips with the toes up, and the foot rolls down flat.
- The knee gives under the weight and straightens as the body vaults over the leg; once it would have to straighten further, the heel lifts and the foot rolls onto its toe to push off.
- The hips are highest over each planted leg and lowest while both feet are down, about four centimetres apart.
- The swinging knee folds to clear the toe a centimetre or two above the ground, then straightens to land on the heel.

A sprint and a jog share their mechanics and differ in timing and form:

- Each foot is down for under a fifth of a sprint's cycle, about a tenth of a second, and about a quarter of a jog's; the rest of each step is spent in the air.
- The front of the boot lands about a third of a metre ahead of the hips; the knee gives under the weight, then the heel lifts and the foot rolls onto its toe to push off.
- The hips bounce as gravity moves them: a parabola while both feet are off the ground, and a dip on the planted leg that takes the landing speed, six to seven centimetres in all.
- The swinging heel folds up under the hip, the knee drives forward and up, and the shin reaches out and sweeps back to land; a sprint folds and drives higher.
- The feet land close to one line, and the trunk leans into the run, more in a sprint.
- The elbows stay bent, most in front, bringing the hand up toward the chin.

Players and workers turn as people do (`Turning`): the head turns toward a new heading first, about 0.2 seconds ahead of the body, which follows on a critically damped spring and covers 90% of a quarter turn in 0.3 seconds.
The body leans about the feet toward the inside of the turn, by the angle that balances turning at its speed against gravity, up to `Turning.MaxBank` (8°) in a sprint and `Turning.MaxJogBank` (1°) at a walk or jog.
A half turn swings round the way the body already turns, or the way the head looks.
A body turns to the way it goes from `ActorState.FacesItsWayFrom` metres a second up, judged by its pace so it turns alike at any frame rate; slower or standing with nothing to face, it finishes turning the way it last went, so a short step turns it all the way.
A player standing by a station they work faces the station, and Space with no key held swings that way.

The window moves its own player through `Momentum`, near wolves as anywhere, so a run has weight.
Setting off builds up pace over `Momentum.StartSeconds`, and letting go of the keys brakes to a stand over `Momentum.StopSeconds`.
A key for another way swings the run round to it at `Momentum.SwingRate`, a quarter turn in 0.15 seconds, without slowing, so the player can weave and run in circles.
A key for about the opposite way brakes the run over `Momentum.BackSeconds`, stands `Momentum.TurnSeconds` to turn round and runs back.
The step the run is in (`Momentum.Step`, a `MoveStep`) is set on `PlayerState.Step` and carried to other machines, and the view shows it (`ActorAnimation.InStep`):
the `Halt` of a stop, and the `Brake` lunge of a turn round: front heel planted ahead, the weight sunk onto the bent back leg, leaning back with the arms forward.
A halt is played once and outlasts the stop itself (`ActorAnimation.HaltSeconds` against `Momentum.StopSeconds`): the boot further forward in the run comes down on its heel as far ahead as the body still has to go and stays where it landed while the hips come over it, the trailing boot comes through the air and lands beside it, and the body sinks, rocks forward and stands, the arm against the braking leg dropping last (`ActorAnimation.Halting`, which `ActorState` feeds the distance travelled, so no boot slides).
A running player's trunk also tips forward as they speed up and back as they slow (`ActorState.SurgeLean`).
A swing roots the player from its start until its blow has landed and they have recovered (`Swings.Cooldown`, or a weapon's `WeaponSwing.Duration`).
The root comes from the swing itself, not from the key: the window roots its player when the swing it asked the server for goes out (`PlayerControl.SwingAsked`), lets go if the server refuses it (`PlayerControl.SwingRefused`) and holds for the swing's length once any swing of its player begins (`PlayerControl.Swung`), so Space and a right click root alike.
A torch's wave and a net's sweep for firebugs are made on the move (`Swings.Roots`): the legs keep going the way the body travels, backwards when the aim is behind it, on a stride that follows the ground covered, and the trunk turns over them to the swing's aim, so no boot slides whichever way it is swung (`ActorState.Update`, `ActorAnimation.Striding`).
A blow that does not bring them down, whoever dealt it, a wolf in the open or in a den or another player, knocks them `PlayerControl.KnockLength` the way it went and leaves them unable to move or swing for `PlayerControl.StaggerSeconds` (`PlayerControl.Struck`).
As a blow lands, the bodies within `World.HitStopReach` of it hold still for `World.HitStopSeconds`: the game stops the clocks of the wolves there for that long (`World.HitStopLeft`), a player's own window stops their walk, swing and stagger (`PlayerControl.Struck`), and the view holds their poses (`WorldView.HitStopped`).

#### Surface crossings

A building with a walkable top or floor registers an `IWalkingSurface` with `World.WalkingSurfaces`.
It reports its absolute height at points it covers and a nearby flag within two metres for edge probes.
`World.WalkingHeight` uses the highest reported surface where providers overlap, before falling back to terrain.
A provider can put the walking floor below the surrounding ground.
Where it names the object that owns the surface, that object's solid footprint no longer blocks the walker.
Unrelated objects still block both direct movement and searched routes.
The Pier reports its deck and each tread through the same query.

`SurfaceLip` brackets a sharp height change and samples across it to find the direction the face points.
Continuous slopes and grouped stair treads stay in the normal walking gait.
When a slope meets a lip, the pose uses the slope for the approach, exit and boot contacts.
`SurfaceCrossing` chooses a move from the signed height change and checks for room to carry it out.
`CrossingMotion` advances the player or worker from approach to exit, including when movement input ends during the crossing.
It moves them along the body's keyed path (`SurfaceCrossing.BodyAt`, from `CrossingProfiles`), the one the view draws
the body on, so the game has a climber where they are drawn, feet height included: a pull-up holds at the wall while
they hang and goes over the top quickly. The gait and lean pace an even walk between the two supports
(`SurfaceStep.Paced`), as on open ground. A walker's machine sends how far through the crossing they are
(`CrossingRange.Phase`), and other windows draw their feet as high as that point has them, at their place eased between
updates as every other machine's actor is.
Workers use the same crossings on their routes.
Wolves find ledges with the same `SurfaceLip` and get over them their own way (`WolfJumps`): up to
`SurfaceCrossing.TallestClimb`, the tallest climb of a person, pushing off the wall with all four paws above
`SurfaceCrossing.MuscleUpFrom`, and down to `SurfaceCrossing.DeepestDrop`.
A wolf's route search (`LedgeRule.Wolf`) and its patrol leave out taller or deeper ledges, and a lunge never crosses one.
A wolf hunting a player who stands out of its reach on top, with no way round, tries once, falls back and goes back to
patrolling, leaving that player alone until it is out of smell range.
The jump (`WolfJump`) is saved and sent with the wolf, so every machine draws the same one at the world's time into
it, where the game has the wolf, and `WolfJumpPoses` pins
its paws to the ground, the face and the top while the body passes over them. On a diagonal approach each paw finds the face on its own side. A wolf running
almost parallel to the wall turns toward it for the jump. A wolf climbs before biting prey across a ledge. A blow interrupts its jump.
The back stretches at takeoff, rounds as the hind paws sweep under the belly, and stretches again as the forepaws reach
for the landing. Each airborne leg folds its two joints together as the paw draws in.
The wolf gathers for a tall wall about two metres out and keeps moving through takeoff. At close quarters it backs
along clear ground and runs forward on the same line. A building or another ledge behind it can shorten the run-up
or leave only room for a short jump. The run-up is saved with the jump.
The wolf runs up the face with its chest upright and clear of the wall. Each forepaw plants near shoulder height and
pushes down as the shoulder rises over it. The first paw folds away from the face and swings up past the second
while the second is still planted.
The hind paws gather underneath and push the wolf into its flight over the lip. In each pair one paw plants lower
and lifts before the other.
Wolves stand on any walkable surface, such as the Pier's deck.
A player or worker hugging a barrel cannot make a crossing that puts a hand down: the hand step, leg over, muscle-up
and hand-braced landing.
The player stops at the edge and is told `SurfaceCrossing.HandsFullText` once, and a worker's route search leaves those
ledges out (`LedgeRule.HandsFull`), so the worker walks round by a lower way or shows as blocked.
The server sends the crossing's start and end while active, and whether the walker is continuing after a hand-braced landing.
Other machines use that range and the shared height query to fit the pose to the walker's streamed position.

`SurfaceCrossingPose` keys the body separately from the contact points, so a supporting boot or hand can stay on the
surface while the body moves.
The hand step lifts the lead boot before moving it over the face and keeps each knee bend continuous around a planted boot.
It keeps the same bracing hand throughout the plant and keeps a carried vessel upright, even if the torch must be stowed.
The hand-braced landing needs room on the lower surface for a palm. The palm and opposite boot stay planted while the
walker absorbs the impact with the other knee low.
The knee bends just enough to clear the floor without moving the boot.
The recovery shifts weight onto the boot and blends into standing or the walk gait according to movement input.
The two-handed climbs and the hand-braced landing stow held items in the drawing without changing the load or the selected slot.

Motion references include [stair motion capture](https://journals.plos.org/plosone/article?id=10.1371/journal.pone.0239148),
[one- and two-hand step demonstrations](https://www.youtube.com/watch?v=8LR6aA2JzsY),
[a side climb with two hands](https://www.uipmworld.org/sites/default/files/uipm_obstacle_training_tips_1.0_1.pdf#page=10),
[a climb-up photo sequence](https://motricidadehumana.org/wp-content/uploads/2015/08/parkour-techniques-and-movements.pdf#page=21),
and [landing motion capture](https://pmc.ncbi.nlm.nih.gov/articles/PMC7126243/#F3).

Digging (`ActorAction.Dig`) holds the shovel in both hands: the right on top of the handle and the left `ActorAnimation.ShovelGrip` down the shaft.
`ActorAnimation.DigKeys` give where the blade's tip is and how the shaft leans at each moment: driven into the ground ahead, leant on, levered up and thrown aside to the left.
Both arms are solved from there with `ArmReach.ArmTo`, and `ActorRig.Show` lays the shaft from the right fist through the left, so the blade goes where the keys take it.
The front boot stays flat and the back one on its toe at fixed spots, so neither slides as the hips go down and up.
The handle is kept ahead of the right side of the chest and below the shoulders: at the middle of the chest the folded right arm would lie inside the torso, and higher it would be in front of the face.

Players with a rake in the backpack and workers with one in hand rake leaf spots (`ActorAction.Rake`).
`RakeStroke` places both hands on the shaft and draws the teeth across the ground toward the actor's feet.
The leaf rustle starts as the teeth touch the patch.
The animation review clips are `player rake` and `worker rake`.

A player with something to make by hand squats over it, turning it in both hands (`ActorAction.Craft`), only while standing still.

The player's carried tool selects its matching action and the tool shown in hand.
Workers animate according to movement and an explicit transient `WorkerWorkState`, not localized or presentation status text.
The transient state is excluded from saves and recalculated on the next simulation tick.

Players and workers hug a carried steel barrel to their trunk with both hands on its front sides (`ActorRig.HugBarrel`).
A player carrying water in the barrel keeps a walking gait, with one or both feet planted through each step.
For a water haul, `WorkerWaterView` poses the worker using the water action, target and progress sent by the world.
A worker climbs the fitted ladder holding the vessel in one hand, walks across the roof, tips the vessel using both
hands, and returns down the ladder.
The stream starts at the vessel's lip and ends at the barrel's opening or at the soil when watering a farm plot.

At a packing station the packer stands behind the table (`World.PackStand`) and the `Pack` action rummages in the heap of goods, lifts a piece across and settles it into the crate, then turns back.
The player working a station they stand near packs the same way.

At a cooking table, which is only worked for the mortar's recipes and dough, the `Grind` action holds the mortar in hand (`ActorAnimation.StationAction`); kneading dough uses the `Pack` action, facing the table.
At a crafting bench black powder is ground the same way, and the explosive charge, which needs no tool, uses the `Pack` action.
A player making a mortar recipe from the backpack grinds standing, with the mortar's sound and no station (`ActorAnimation.PlayerAction`).
The left fist holds the bowl out in front, and the right takes the pestle twice round the bowl's floor, then lifts it and pounds.
Both arms are solved from where the hands have to be (`ArmReach.ArmTo`), so the pestle stays over the bowl.
`ActorRig` turns the bowl and pestle against their forearms in the resting pose (`ActorAnimation.GrindRest`), which keeps the bowl level and the pestle leaning toward its hand.
While someone grinds, the table's or the bench's own mortar is off its top (`WorldView.grinding`).
Likewise a bench's or an anvil's slotted hammer is off its top while someone swings it (`WorldView.swung`): a worker,
who works a station only with its slotted tool and is drawn with it, or a player who carries no hammer as fast
(`World.WorksWithSlotted`).

Felling a tree (`Chop`, `SteelChop`) is a stroke from the side: the axe is wound round to the left at shoulder height and swung across, almost level, into the trunk's flank.
The shoulders turn through the stroke, the grip turns the blade to cut sideways (`Pose.Grip`, which `ActorRig` applies at the right fist), and the left fist is put on the handle just past the right (`ActorAnimation.TwoHanded`).
Cutting a fallen trunk or splitting a Log (`CutGroundedWood`) brings the axe down onto the top of the wood.
The host sends the cutter and the spent Log together. A window already showing the Log finishes the cutter’s axe stroke and scatters short pieces of Wood at contact.
Sawing (`SawLog`) plants the player at the end of a grounded Log, with the left hand on its bark and the right hand pushing the blade along the grain. Sawdust comes from the line of the cut during the push.
An axe swung in the air with Space or a click takes turns between two strokes.
The first (`AxeSwing`, `SteelAxeSwing`) goes up overhead and comes straight down in front; the second (`AxeSweep`, `SteelAxeSweep`, `ActorAnimation.SweepKeys`) is wound far round behind the left shoulder and swept wide across the front at chest height and on round to the right, in one stroke.
A torch is swung bent over at the waist with the knees giving (`ActorAnimation.TorchSwingKeys`), so its flame passes low enough to reach a wolf.
The swing keeps the heading set by the pointer or the movement keys as it begins (`PlayerControl.Swing`).
With no movement key held, Space swings the way the body is drawn facing.

Manual bellows pumping, the unarmed punch and the axe swing trigger one loop of their action.
Each striking work action has an impact moment that shakes its target and spawns chips, leaves, soil, splashes or sparks; packing and grinding strike nothing.
The axe, pick and hammer land there (`ActorAnimation.ChopStrike`, `MineStrike`, `HammerStrike`), speeding up all the way into the blow; a punch draws the fist back first.
A dig strikes at `ActorAnimation.DigStrike` and throws its soil off the blade (`ActorRig.ShovelTip`) at `DigToss`.

A blow lands its tool's working end on what is worked, wherever within reach the worker stands (`StrikePoints`, `ActorState.Mark`): the axe's head on the trunk's side, the pick's point where its swing first meets the rock as it rests, leaving out the shake a blow gives it, or on the mine's advancing rock face (`MinePassage.Face`), the hammer's face on the anvil's or bench's work top, and the shovel's blade in the ground at a stump's or bush's foot.
Chips and soil fly from there.
Where the blow's own swing meets what is worked, the swing is cut short there (`ActorAnimation.Swing`).
Where it passes it by, the right arm is solved to reach it with the tool held in line with the forearm (`ArmReach.ArmTo`), the trunk turning to face it and leaning in or back as far as the arm needs; an arm that would have to swing behind the trunk or fold its elbow tight stops where its swing passes nearest instead.
A dig turns toward its spot, the hands go part of the way further out and the shaft leans out the rest, the trunk bending just far enough for both hands to keep hold.
The blow and what follows it move; the wind-up stays as keyed.

Work done in place stands both boots on fixed spots (`ActorAnimation.FeetOf`): a pose gives only its hip height, and the legs bend to it with the boots flat, a heel lifting only where the ankle would bend past 30° or the leg would straighten.
An action's key poses are made once (`ActorAnimation.ChopKeys` and the like): every worker and player is posed every frame, so a pose is worked out without allocating.
Pausing freezes animation and effects.

### Wolf animation

`BodySide` (`src/actors/model/BodySide.cs`) is the one place that says which side of a body is which: 1 its left, -1 its right, from the way it faces, standing or fallen onto its back.
A wolf that comes at a body from a side takes the side it is on (`BodySide.Of`, `BodySide.Free`) and stands out from it that way (`BodySide.Out`): taking an arm in a tug (`DoorTug.TakeSide`, `TugView.ShowHolding`), angling away from another tugging wolf (`DoorTug.HoldSpot`), pinning a tugged player from the side of them it stands on (`DoorTug.LetGo`), waiting behind a door (`DoorCheck.WaitSpot`) and choosing a spot to feed at (`WolfFeeding.Seat`, which counts a spot across the body a metre further off).
A wolf's own forepaws take the spots on their own sides (`WolfModel.Uncrossed`).

A wolf is drawn where the game has it, facing the way the game has turned it (`Wolf.Facing`, `WolfTurns`), eased between updates as its place is (`Net.GlideRate`).

Blows, shots and bites meet every actor where the game has its feet (`Footing`): on the ground, partway through a crossing,
in a wolf's jump over a ledge, on a cabin's ladder or roof, or on a boat's floor. A swing is followed from the swinger's
feet and a shot from the muzzle over them, so what is drawn off the ground is out of reach of what passes under it.
A wolf's jaws reach any part of a body from its own feet up to its top reared up (`WolfBodies.RearedTop`), so it bites a
climber hanging at a wall and not one who has pulled up past it.
The game turns its body as it is drawn turning: at a gallop, or scared off, fast (`WolfTurns.FastTurn`); reversing at a gallop it is drawn braking.
At a walk or a trot its body comes round over about a second (`WolfTurns.SlowTurn`) while its head turns ahead of it toward the way it means to go (`Wolf.Heading`, `Turning.Follow`), the spine curling into the turn by `WolfModel.CurlShare` of the head's lead and the tail swinging in after it, as a dog walking a circle bends.
Setting off more than 75 degrees from the way it faces (`WolfTurns.SetsOffWithin`), it turns round where it stands first and only then walks off.
A wolf on its way to a cabin's door turns to the way it walks the same way, but about its middle rather than its hips, since its door check brings it to an exact spot that a swing of its middle would carry it past; only at the door does its door check set the way it faces (`WolfTurns.Held`). Its head leads the turn toward the way it walks rather than toward its heading, which stays the one it patrols on after the door check (`WorldView`).
A wolf turning where it stands comes round about its hips (`WolfTurns.HipsBehind`), so the game moves its middle with the turn, and it is drawn with its forepaws stepping round when it turns faster than `WolfModel.StepsRoundFrom` (`WolfModel.TurnStep`).
Moving and turning are judged by pace, not by how far one frame took the wolf, so it moves and turns alike at any frame rate (`WolfTurns.MovesFrom`).
A wolf stepping aside from a packmate in its way does it without turning (`Wolf.SteppedAside`).

`WolfShape` builds one skinned wolf mesh on a skeleton of spine, neck, head, jaw, ears, upper lips, brows, a three-bone tail and four legs of three segments and a paw; `WolfModel` poses it.
The head has a broad skull with a ruff of fur spikes down each cheek, a mane of them round the neck and hackles along the back (`WolfShape.FurSpikes`), and fangs, front teeth and cheek teeth in both jaws.
The upper lips hang over the upper teeth on a bone of their own: `WolfPose.Snarl`, 0 to 1, lifts them and lowers the inner end of each brow.
A wolf snarls while it stalks behind torchlight, leaps, tugs, holds an arm, feeds, recoils from a hit, and stares in at a cabin's door; otherwise its mouth is relaxed.
Legs are placed by two-bone IK from where each paw should stand, with the front elbow bending back and the hind stifle forward as in a real canine (`WolfModel.Reach`, `WolfModel.ReachTo`).
No joint bends past a dog's range (Jaegger, Marcellin-Little and Levine 2002): the elbow stops 15 degrees short of straight and the stifle 18, the wrist opens 16 past straight and the hock stops 16 short of it; where the lowest segment's angle asked for would take the wrist or hock past that, the leg takes the nearest angle that does not, and a paw out of reach is reached for as far as the leg goes.
`WolfModel.Plant`, once the view has placed the model for the frame, holds each paw that comes down where its toe pads landed in the world while the body moves and turns over it, until its pose lifts it; a lifted paw goes on from where it left the ground to where its pose has it, lifting clear rather than dragging, and no part of a sole goes into the ground.
Standing, braced, feeding, howling, pinning, reared or recoiling, a paw left more than `WolfModel.StepAfter` from where its pose has it steps there, one paw at a time, and a paw its leg cannot keep where it stands steps too.
`WolfModel.SolePoint` gives the outline of each paw's underside, which the checks measure the ground against.
A stance moves the paw back at exactly the body's speed, so paws stay where they land; to push off the heel lifts about the toe pads (`WolfModel.PushOff`), and each swing leaves and lands moving as fast as the ground goes under it, so a paw neither slides as it lands nor as it leaves.
`WolfModel.Move` picks a lateral-sequence walk, a diagonal trot or a rotary gallop from the wolf's smoothed speed; the gallop folds the spine at the gathered float and stretches it at the extended one.
The gallop takes about two and a half strides a second, a few more the faster (`WolfModel.GallopStride`, after Heglund, Taylor and McMahon 1974), so a faster gallop mostly reaches further; it runs a little low (`WolfModel.GallopLow`) so the forelegs reach the ground ahead, and in its floats the body rises and falls under gravity, the legs taking its weight like springs on the ground between them (`WolfModel.Bounce`).
Galloping, the hind paws pass outside the fore, which land close to one line.
A change of motion, or of a motion's wary or calm form, blends from the last shown pose over a short smoothstep: the body's angles go in between and each paw goes from where it is in one pose to where it is in the other (`WolfModel.Blended`), so standing, walking, trotting, galloping, leaping and recoiling run into each other without a paw on the ground in both leaving it.
A wolf turns as people do (`WolfModel.Turning`, `WolfModel.Face`): its neck and head turn toward a new heading first and the body follows, leaning into the turn at a gallop; one struck turns straight to its hitter (`WolfTurns.StruckTurn`), and one tugging, lunging or feeding is turned by that motion.
Reversing at speed, a wolf's body faces the way it came for a moment while it moves the other way; it brakes then (`WolfModel.Brake`), the forelegs braced out ahead and the paws sliding, instead of running backward.
The path is the simulation's, unchanged: the brake is only drawn.

`WorldView` times the wolf against the player:

- a throat leap fixes its direction before it springs.
  The wolf rises under gravity and its jaws can catch the player at landing.
  On a hit the wolf keeps its jaws on the player's throat as they fall and while they lie on the ground (`Knockdown.Throat`);
- a wolf that recoils from a swing (`Wolf.Stagger` rising) hops back `World.KnockBackDistance` as the game throws it, moving only while in the air, at an even pace over `World.KnockBackSeconds` and rising and falling under gravity (`WolfModel.HopSeconds`, `WolfHunt.RecoverFromHit`), and ducks low once it has landed before rising wary; one pinning a player or feeding keeps its hold and recoils where it stands, and a feeding one then faces back in to its spot;
- a snapping wolf (`Wolf.Snap`) takes its last stride as a gallop run low, head down, ears flat and jaws wide open
  (`WolfModel.Gallop`), or sinks onto its haunches when it bites from where it stands; it springs out with its jaws
  open and shuts them as it lands.
  The forelegs absorb the landing as the wolf holds its place (`WolfModel.Snap`);
- a following wolf its player has walked up to (`FollowStage.Braced`) stands braced, low over forepaws set wide, ears flat and lips drawn back (`WolfModel.Brace`);
- a following wolf walking round its player turns its head to them for `GlanceSeconds` in every `GlanceEvery`, each wolf at its own moments by its id (`WolfModel.Glance`, up to `WolfModel.MaxGlance` from its body);
- a killing blow throws the wolf off its feet onto its side from the pose it was killed in (`WolfModel.FallFrom`), covering the knockback in the air at an even pace and dropping under gravity with its paws clear of the ground, and it lands with a bounce and lies limp.
- a howling wolf (`Wolf.Howl`) braces, lifts its chest and throws its head back, muzzle to the sky, its jaw opening as the note swells (`WolfModel.Howl`).

Wolf eyes glow faintly, so they show in the dark.

## Gameplay

### Valley deer

Deer climb between their mountain refuges and the lower ledges over rock steps. Wider slopes below the ledges lead into the valley.
While wolves are plentiful, two deer make short visits.
With fewer wolves in the valley, different deer can browse in the same area as they range farther from their mountain approaches.
Each visit lasts longer and up to five deer can visit when there are fewer wolves.
During the patrol window the count is the wolves out plus those due from dens that have yet to open.
Before the first departure is due and when wolves head home, the count comes from the standing dens.
A deer looks for berries in reach of its part of the valley and walks up to the bush to browse.
It takes up to three berries and leaves hoofprints there until noon of the next day.
Browsed bushes fruit again on the usual berry regrowth schedule.

The server saves and sends each deer's identity, location, facing, distance travelled, health, activity and time left in an action.
`DeerHabitat.Find` looks up a deer by ID. `DeerHabitat.Browse` takes berries from a reachable surface berry bush and records the hoofprints.
Selecting a deer shows its **Aggression** and the reason. The server uses that same herd distance to decide whether it flees or holds its ground.
A fleeing deer bounds faster than a player can sprint on open ground and returns toward its mountain route after putting distance between itself and the nearest pursuer.
A deer with support can kick with its front hooves. A stag faces the approaching player, lowers its antlers and stamps one forehoof before charging along that line.
If the charge hits a player at 50 health or below, the server records the death and the impaling stag on the victim's body. The body swings around the same tine as the stag lifts and shakes its rack. The final flick throws the body free. The arms and legs keep swinging in flight, and the hips land before the heels settle.
Both attacks use the usual combat and recovery rules. A player who survives the hit flinches in place.
`DeerBody` supplies the body sections used to pick, strike or shoot a valley deer. A hit can interrupt a stag before its charge lands.
In first person, inspection and melee targeting use the nearest hit when a deer and a worker line up. In the overhead view, the worker keeps priority.
A fatal hit keeps the deer and its ID in `DeerHabitat.Herd` with zero health and `DeerActivity.Downed`, so the body survives save and load and appears in every window.
The body cannot fight, browse or add to a nearby deer's Aggression. Its former route stays occupied while the body remains.
Players can recover raw meat within reach of an unguarded carcass. The server checks the carcass and backpack together and deducts the amount it gives the player.
A fully eaten or butchered carcass stays inspectable until dawn, then another deer can use its route.

### Player loop

The intended fresh-start loop starts by securing water, shelter and fire, then uses the steel axe the player carries:

1. Collect water, wood, stone and berries; build a cabin and campfire before dusk.
2. Fell trees with the starting steel axe, cut the fallen trunks into Logs and split grounded Logs into Wood. Pick up loose stones and gather berries by hand.
3. Build the rough-hewn Crafting bench with 10 Wood. Knap a Stone chisel and carve Wood parts for a Wooden mallet.
4. Use the Wooden mallet at the bench to make a Wood crate from 6 Wood.
5. Build a Trading post and sell crates of berries for a handheld saw and a steel pickaxe. Saw grounded Logs for Wood planks.
6. Mine iron and coal, and smelt iron in a stone furnace.
7. Build and operate a reinforced furnace (`reinforced`) to make steel.
8. Buy a steel hammer with more crates of berries, slot it in the anvil, hammer steel into steel parts there and make
   steel tools.
9. Pack two steel tools into a crate, sell it with another crate of berries through the trading post and use the proceeds to hire and assign a Base worker, with enough left for their first wage.

There are no iron tools; iron bars only go into buildings and steel.

#### Heavy carrying

`HeavyLoad.Of` supplies the physical dimensions and weight of a world Log or Steel beam. `Strength.Meets` compares the combined Strength of a crew against the weight of a lift or the resistance of a push. One ordinary person supplies one unit and either heavy load requires two. Digging continues to use its own work rates.

Felling with an axe leaves a stump and `ThingKind.FallenTrunk`. The fallen trunk keeps the tree's Wood yield in `Thing.Remaining`. Successive axe strokes cut it into one or two grounded `ThingKind.Log` loads, which together keep the same yield. The server gives Wood to the player or worker who splits a grounded Log with an axe.
The final stroke uses the same clearance check as lifting a Log. When no tested direction has room, the trunk keeps its Wood and its progress until the ground clears.
With a handheld saw selected and carried, holding a gather on a grounded Log works from either accessible dry end. The server counts the uninterrupted hold for each player and checks the currently selected tool, the working distance, whether a carry has been ordered, and the water depth at the player's feet and the working spot. One completed cut replaces the Log with `ThingKind.LoosePlanks` at the same position and rotation. The result saves and travels as a loose resource. An interrupted cut leaves the Log on the ground.

A producer can place a finished Steel beam with `World.Add` using `ThingKind.SteelBeam`, one remaining unit, and its ground position and angle.

`HeavyCarry.Start` assigns the two ends, then `HeavyCarryRoute` checks the two standing spaces and the length and width between them while translating or turning. The server applies the carrying player's movement input to the formation. The worker resumes the route after half a second without input. Carry orders are cleared when loading while the same load stays at its saved position.

#### Sawing station

The Sawing station preview plan uses the regular construction controls. Both operators work on dry ground.
Plan availability gates construction, Building plans, hotbar use and the Recipe map. Saved bindings and placed stations persist independently.
Placement checks owned land, level standing spots, the Workshop checkout area and full-size carry clearance at the delivery area.
A Log carry can target the Sawing station. The order reserves the frame, and the pair bring the Log alongside it parallel to the rollers.
Canceling, a failed route or the station coming down leaves the original Log where the pair stopped.
On delivery the world mounts its remaining Wood on the frame. Taking down the station returns a mounted Log to the delivery area.

The server records one operator at each end in `SawingState`, with player and worker IDs distinguished by their sign.
The `Saw` job walks a worker to a free end. A player can walk to one from the station page.
Taking an end keeps the player from hand crafting or working a nearby station by standing within reach.
A cut advances once per tick when two people are at their ends. The mounted Log and its unfinished cut save, and loading releases both grips.
The same state tells every window how far to draw the shared blade through the Log and where all four hands hold it.
When a delivery is in view, the carriers guide the Log onto sliding supports. It rolls into the cradle from where their hands held it.
The final stroke exposes the Wood planks on the frame. Both operators lift the blade, release the handles and step away.
Walking and route searches leave room for the handles beyond both ends of the frame.
The station puts loose Wood planks alongside its frame with the yield of the original Log.
The first stack slides down to the pickup spot. If a stack is already there, it stays in place as the next boards join it.
Loading or coming into view shows the current cut or finished stack directly.

#### Water

The player starts with one refillable bottle (`src/items/containers/bottles/Water.cs`); the player-facing rules are in [README.md](../README.md#food-water-and-time).
Filling it or drinking straight from the source takes one `GatherSeconds`.
Outside winter, every point on the lake shore is a collection target.
The ice front follows the lake's shoreline inward. A patch supports feet once covered. Open ice holes block walking.
At dawn each hole stops accepting casts and water collection. Its rim advances to the center in one game hour, or 35 seconds. The center stays impassable as long as water shows.
The same 24 game hours of thickening apply to the lake and to the fresh ice over each hole.
Only players crack thin ice, and only beyond the wading shallows.
A patch remembers how long it has borne weight. Leaving stops that clock. Returning to the same patch before it thickens resumes it.
After three seconds the patch breaks. Every player bearing weight there falls through and loses control.
Two attempts to push up against the rim break it away. Four seconds after falling in, the player drowns, even if they disconnected.
The recovery box rests one metre beyond the nearest safe footing on the ice or bank.
A held gather on solid ice with a pickaxe breaks through a lake tile. A separate gather over open water drinks or fills a vessel. The client sends the target tile and action to the server, which checks the tool, surface and reach.
Water collectors and water haulers use reachable ice holes, and haulers can also fill at placed barrels. At thaw, anyone over the deep lake returns to the bank, and recovery boxes, bodies and spent casings go there too.
`LakeIce.IsOpenHole` checks whether a point falls within the open water of an ice hole. Gathering water and casting a Fishing rod both check the opening.
Stations hold water (`Water.Liquid`) and jam (`BerryJam.Liquid`) in liters, with drawn droplet icons.
Stations and barrels hold liquids loose. The canning station uses one liter of jam and one tin can per batch.
`GameData.Vessels` lists each refillable vessel with each liquid it holds (`VesselDef`: the empty container's item, the liquid, its liters, and the look and name at each fill), and `src/items/containers/Pouring.cs` holds the rules for all of them.
An empty bottle, bucket or barrel is a plain item; holding liquid, it is an `Item` object whose `Contents` hold the liters, found by its key such as `steel_bucket#12` (`World.SetFill` changes a fill in its cell, `Vessels` reads it).
Storage names a container by its empty item, which takes only empty ones, or by a container holding a liquid at any fill (`World.HoldingOf`, shown as "Steel bucket of water"); no storage names a bare liquid; a tool rack holds buckets and bottles only empty, and `World.ReturnTool` sends a filled one to storage with the worker's loads.
A vessel put into a station whose recipe takes its liquid pours every liter it holds there and stays where it was, emptied (`World.PourVessel`); loading a batch pours from the least full first (`World.PourLiters`);
the liquid leaves only into vessels with room, fullest first (`World.Fill`), so taking it with none is refused (`World.FillBlock`) and the slot shakes.
Every move of a liquid or a vessel between boxes, by hand or by a worker, goes through `World.Carry`, which picks one of those or a plain transfer.
Loading a station by hand and a worker's delivery pass it what the input slot has left (`Inventory.SlotRoom`).
Station haulers fetch a liquid input in the fullest bottles storage has (`World.LiquidSource`), pour them all and store them again; leftover liquid leaves in vessels with room a hauler fetches (`StationHaul.RoomySource`), and a dismantled station fills the backpack's vessels and spills the rest.
When no bottle of Berry jam is available, a Canning station's hauler takes an empty steel bucket from a tool station first or from storage that gives it out, then fills it from a Cooking table's output (`World.FillHaulVessels`).
The bucket takes only the liters the assigned station has room for after the jam other workers already have on the way there.
While the hauler walks to fill the bucket, `Worker.Destination` is the Cooking table.
`Worker.CanningHaulTarget` holds the assigned Canning station through the pickup, delivery, and return of the empty bucket, including trips interrupted by an errand for Town prices.
No hand recipe takes a liquid, which `GameData` checks.

#### Steel barrels and buckets

A barrel holds up to 50 liters of one liquid, water or jam.
Holding liquid, it is an object whose contents keep the liters, so it keeps its liquid as it moves between a player, a
worker, the ground and a pile.
A cabin can only use a water barrel.
The ground barrel uses a one-slot tank and the same filter rules as a plain pile.
A cabin's only storage slot holds the actual barrel item.
The Roof barrel slot sits beside the cabin page in the Tools window (`ToolsWindow`), like a station's tool slots.
Refills update that item in place.
A backpack stacks empty barrels and carries up to one filled barrel. How full it is determines how much it slows the player.
Pouring into an empty stack keeps the barrel being filled in its original cell and requires room for the remaining empty barrels.
A worker with a barrel cannot carry other goods in their hands.

The steel bucket is a refillable 10-liter vessel.
Empty buckets stack where the inventory allows it.
A worker's tool slot holds one bucket or bottle, and a tool rack accepts both.
A water haul uses the tool slot to preserve the bucket or bottle and its fill throughout the trip.
Workers fetch water from the nearest full floor barrel or the lake.
If a building blocks the nearest shoreline point, the worker looks along the shore for open ground.
The worker keeps the chosen source and standing point while walking there.
If a worker cannot reach a barrel's pouring point, they move on to the next job they can do.
A cabin haul walks to the outside ladder, climbs, pours into the mounted barrel and climbs back down.
The game moves the worker the way the view poses them (`CabinLadder.Feet`): onto the ladder's spot as the climb begins,
up the rungs, across the roof to pour and back, feet height included, and the window draws the climb at the game's own
progress. The cabin offers Haul only while a barrel is mounted.
Every haul is drawn at the game's own progress.
Construction keeps the ladder approach on dry ground and clear of other buildings.

A player who sleeps in a cabin drinks from the roof barrel, leaving water for earlier occupants who have not turned in.
Sleepers fill bottles when the clock speeds up, or at dawn if time runs normally.
On waking, sleepers drink from what is left, in cabin-entry order when they wake together.

During the respawn countdown, a player with no cabin anywhere in the world is offered “Skip to morning?”.
It advances normal simulation through dawn, including needs, trades, production and wages.
In multiplayer it is available only when everyone is downed; a living player prevents a shared time skip.

### Goal Log

`Goals` reads the settlement's milestones and its history of obtained items to decide which goals are visible and
which are complete.
The initial goals can be completed in any order.
Building the bench or stone furnace reveals a related goal.
The first steel bar reveals Too soft and the first steel parts reveal Infinite power.
The first time a player sees a mineable ore deposit, the server records the discovery in `SaveState.Milestones` and
Steel tools appears for the settlement.
Finding loose ore on the ground leaves that goal hidden.
In the Stairway to heaven review fixture, the Goal Log points out the western rock face and describes building Mountain stairs to the crater.
The fixture reveals the goal through its own milestone. The settlement's first obtained Sulfur completes it, whether gathered by hand or produced at the quarry.

The first autumn dawn reveals Insulate pipes. Its count of protected sections is shared across players.
The goal is complete while there is at least one pipe tile and every tile is insulated. Laying another bare tile reopens it.

The first autumn dawn also reveals Winter is coming. The goal reads the saved day and the local player's backpack, including contents of carried crates.
Every item marked canned in the item table contributes what eating it from empty would restore, including the extra hunger from Well fed.
Dividing by one day of normal hunger drain gives the displayed days covered. The goal is complete while that supply covers at least 30 days.
Each window calculates the goal from the synchronized clock and its own player's backpack.

Each goal's `Goal.Items` holds the buildings and items its text names, buildings first, and its details link each to
the recipe map.
Infinite power links to the mine and to the item of each ore in `Cliff.Ores`, and lists a mine for each ore.
It is complete when a mine is open for every ore in that list.
NEET is complete after `GoalsDef.ProfitDays` consecutive days of at least `GoalsDef.DailyProfit` profit.
`SaveState.DayRevenue` collects returned sale coins.
At dawn the wages charged are taken off and the result joins `SaveState.Profits`.
Reaching the streak sets the `profit_week` milestone, which stays reached.
The open mines and profit milestone together unlock the ending.

`GoalPopup` compares each goal's status with the popups it has shown on every interface refresh, five times a second.
It queues a new popup for a goal that left `Hidden` and a completed popup for one that reached `Completed`, each at
most once a game, and shows them in turn.
A goal that goes from `Hidden` straight to `Completed` gets only the completed popup.
The diary goal's popup waits while the find pop-up or the reading sheet is open, and later popups go ahead of it.
`Game.OpenGoalFromPopup` puts back a held stack and ends any click mode or walk to a cabin, then opens the pause menu
on the goal over whatever is open, the ending screen included.
It skips the statuses a game already has, with no popups (`GoalPopup.SkipKnownGoals`), once the window has joined a
game and taken the server's first update (`Net.Joined`): a new game, a load, joining another player's game and
reconnecting.
It also skips them whenever the window's world is replaced (`World.Replaced`), so leaving a game for the start menu
or losing the line to the host drops the popups that game still had waiting.
The showcase skips them again after setting up its scene by hand.

### Survival and needs

Food, water, the day/night cycle, shelter, wages and wolf encounters support the production loop.

- Items carry what eating or drinking one restores (`ItemDef.Hunger`, `Thirst`), a `Food` flag and shared `FoodEffects`.
- Sleep restores `SleepCycle.HealPerSecond` health a second while hunger and thirst both stay above `SleepCycle.FedNeed`.
  Healing is prorated to the part of the tick before either need falls below the threshold.
- The server saves and sends each player's remaining time for Carb load, Protein recovery and Vitamins in `PlayerState`.
  Well fed is the part of hunger above 100%, so its countdown follows hunger drain rather than a separate timer.
  Protein recovery heals at the sleep rate without the sleep requirement, and adds to sleep healing, so a sleeper heals twice as fast.
  The sleep forecast includes both kinds of healing and accounts for Vitamins expiring before wake-up.
  Vitamins fills `PlayerState.BonusHealth`, which is part of total health and takes damage first.
  Healing fills normal health before the bonus, and expiry only removes total health above 100%.
  Bonus health continues the normal fill in a brighter color. Only health or hunger above 100% wraps to a second lap.
  Additional servings add their timed effects’ durations to the time left, without increasing their strength.
- Food is what wolves eat and compost will take, cooked or not.
  Wolves leave canned food (`ItemDef.Canned`) alone.
- An item that restores nothing, such as raw meat, wheat or dough, only says it needs cooking.
- `HungerHours` and `ThirstHours` in `GameData` set how many in-game hours a full bar lasts.

A player can sleep at any hour inside a cabin or on an outdoor straw bed. The cabin's Sleep button appears only inside.
`PlayerState.SleepingAt` identifies a sleeper's place. The window draws outdoor sleep on the straw bed without sheltering the player.
Lying down cancels an unfinished swing. A sleeper beside a glass furnace does not count as an operator.
`SleepCycle` speeds up the clock only while everyone is asleep, once an outdoor sleeper has lain down.
It adds normal simulation steps between frames instead of jumping over the night, up to 12× normal speed.
The extra steps use at most 4 milliseconds of work per frame before starting no more, so a busy world can slow down.
Outside a locked cabin, a wolf within a sleeper's sight radius triggers “You hear something” and restores normal speed, regardless of lighting.
A locked cabin prevents both the warning and the slowdown. Sleep keeps healing the player either way.
Hunger or thirst running out, an attack outdoors, or scratching at an unlocked cabin door wakes those affected and restores normal speed.
Sleepers can choose **Wake up** in a cabin or **Wake** on a straw bed.
A press of W, A, S or D also wakes a straw-bed sleeper. At dawn everyone still asleep wakes.
After an outdoor wake-up the window holds walking input through `StrawBedView.Rising`, then hands off facing the same way as the straw bed.
A straw bed takes twenty leaves, lasts three full days from `Thing.BedBuiltAt` and refunds only within one hour.

#### Sprinting

Holding Shift while moving sprints at `SprintSpeed` times the walking speed (`PlayerState.Sprinting`, sent by guests with their walk).
On a gravel path either is `GravelSpeed` times as fast ([Gravel paths](#gravel-paths)).
Hunger and thirst drain `SprintDrain` times as fast meanwhile.
Under 15% food or drink (`GameData.LowNeed`) the player cannot sprint and the screen edges pulse red.
As food falls under 20% (`GameData.GrowlBelow`), and with every further 5% gone (`GameData.GrowlEvery`), `stomach_growl` plays at the player.

#### Death and recovery boxes

A blast kills differently (`Deaths.Die(blown: true)`): the backpack is lost with no recovery box, and `PlayerState.Blown`
marks the player until they respawn, so the wake-up message names no box.

Death moves carried items to a recovery box and respawns the player after a 30-second timer in the free cabin nearest to where they fell, or at the clearing without one.
Recovery boxes are never automation storage and disappear once empty.
A box made for a player in the caves rests on the cave floor there (`Deaths.RecoveryBox`).

A player or worker killed in combat leaves a `HumanCorpse` for one in-game day measured from death, including across
a save and load. It does not block movement. When the living pose is visible, the body starts its fall from that pose.
A player impaled by a stag keeps their pack on the body, inaccessible, until the throw and landing finish.
The server then moves the pack into a recovery box beside the body.
For other surface deaths the linked recovery box stays at the original spot and waits for the body to clear it before drawing. Until a pinned player respawns, their living pinned pose is drawn instead
of a second body, and their body lies on where they lay, the way they went over (`PlayerState.DownedToward`), with
the recovery box past its feet; the wolves eating it stand round it there.

Wolves eat bodies (`WolfMeals`). When a player dies and leaves a body, the wolves that hunted them stop hunting and
eat (`WolfMode.Eat`, `Wolf.Meal`) the nearest body within `GameData.SmellRadius`. A patrolling or called wolf that
smells no player and no cabin with someone inside does the same. Each wolf walks to its body and feeds over it.
A body's `Thing.Progress` counts the seconds wolves have eaten it, once however many share it. After an hour of
eating (`GameData.HourSeconds`) the body stays for the rest of its day. Each wolf that was eating it is fed and
goes back to its den for the night (`WolfMode.Home`), and one still on its way to it looks for the next body.
An eating wolf notices only a player within `GameData.WolfSightRange` and hunts them. Bodies in the caves are not
eaten. A death that leaves no body, such as one from hunger or a blast, also stops the wolves that hunted that player
hunting them: they patrol and look for a body, and go home only once fed.

### Sight and fog of war

A player's **line of sight** is the circle of `SightRadius` (20 metres) around them, which ends where the grey fog starts.
"In sight" and "out of sight" mean inside and outside it; what a wolf sees is its own `WolfSightRange`.

Fog of war is simulation state.
`World.Look` runs every tick: it marks tiles within `SightRadius` of the player in `SaveState.Explored` and replaces `SaveState.Remembered` entries in sight with snapshots of the live things there.
`BadlandsExploration` remembers surface tiles in the same sight circle in `SaveState.BadlandsExplored`.
Both regions' explored tiles reach players on joining. Each window updates its fog as players explore.

`World.CollectKnown` gives what the overhead view draws and picks: live things in sight, snapshots elsewhere, nothing never seen.
The first-person view draws live objects across the valley. Picking and small details such as fitted tools use the nearby sight circle.
Snapshots are updated in place and keep only the look: no inventory, fire, heat or work in progress.
The view picks against what it draws but only returns things that still exist.

In overhead view only what is in sight is drawn every frame (`WorldView.SyncThings`).
A thing out of sight is drawn once as its snapshot, moved on far enough to finish whatever it was doing, and left alone until its snapshot changes, night falls or lifts, or it is seen again.
A change that did not happen in front of the player is not played when they see it (`WorldView.Watched`): a tree felled out of sight is a stump, a chest filled out of sight keeps its lid shut, and a chip or a building that appeared out of sight neither flies nor lands in dust.
A thing that leaves the world in front of the player may play its way out (`WorldView.Departs`): its model is kept until `WorldView.Depart` is done with it.
A rock or ore deposit mined of its last piece in front of the player breaks into chips with a puff of dust and crumbles away in a fifth of a second (`Prop.Crumbled`), though the depleted thing stays in the world.
A station or campfire burns fully while it has fuel, then dies down over half a second (`HearthProp.Burning`).
A felled tree topples over the stump that took its place, and its crown fades off the trunk it leaves.
A stump or bush dug out is thrown up, tumbles and shrinks away; one a building now stands over (`World.Clears`), or a gravel path tile lies on (`GravelPaths.Laid`), just goes.
A tree falls away from whoever landed the last blow, player or worker, the way its stump records (`Thing.FellToward`), so it falls the same way on every machine.
It turns about the foot of its trunk on the side it falls to, as a stiff pole hinged at its foot does (`TreeFall`): slowly at first, then faster, a taller tree taking longer and landing faster.
It starts upright at the speed a 5° lean would give it, and comes to rest where its trunk or a branch first touches the ground, between about 45° over and lying flat; its leaf cards bear no weight and lie flat on the ground where they reach it.
The shake of the last blow carries on as it goes over.
The trunk that stays is cut out of the tree's own model (`TrunkShape`), as thick and as crooked as it stood, with its twigs left off and its branches broken short.
It is cut in the background while the tree falls, rides down inside the tree, and sinks from where the tree came to rest to where it lies as the crown fades (`FallenTrunkProp.Sink`).
The sinking is only drawn: for the game the trunk lies there from the moment the tree lands.
The server works out the same fall (`TreeFalls`, `FallingBody`) and the view draws it from the same record (`FallingTree`), which is saved, so a tree half way down on loading finishes its fall.
A tree already falling when it comes into view, after a load or for a guest who has just joined, is drawn from that record where it has got to (`WorldView.MidFall`).
The fall never turns aside by more than `FallenTrunk.FarthestTurn`, so it cannot come down on whoever felled it.

Until the tree lies still, what its moving wood touches is struck once:

- The trunk of an adult tree at least 4 metres long (`FallingBody.Crushes`) crushes what it lands on to death. The body is pressed flat across the trunk (`CrushedBody`) and its blood spreads for 8 seconds.
- The branches take 15% of full health (`TreeFalls.CrownDamage`) and knock everyone down for `Shove.KnockdownSeconds`, whoever or whatever they are.
  Someone already held, such as a player pinned by a wolf or that wolf, is hurt without falling. So are people in a boat and a worker up on a cabin's ladder or roof.
  The geologist then walks back to the tent and joins the next round (`GeologicalSurveys.LeaveRound`). A courier's cart waits for them (`TradeOrder.Shove`).
  Wolves (`Wolf.Toppled`), valley deer and boars keep their own health. Rats, owls, firebugs and Badlands deer have none, so what the branches did to them is kept in `SaveState.StruckAnimals` for as long as they live.
  A Badlands deer follows the clock, and stays behind on its route by the time it lay down or ran (`StruckAnimal.Clock`).
- The trunk of a younger or smaller tree does what branches do. A sprout planted the same day has no height (`FallingBody.Falls`) and does nothing.
- A trunk at rest is harmless. It cannot be cut before then, so a woodcutter waits.

A building in the way holds the tree up at the angle its wood meets it. The tree then swings aside to the clearer side in `TreeFall.RollSeconds`, turning about its own length, and drops beside it. People inside are safe and the building is not damaged. A Tent shields everyone under its square roof, also from a tree that lands beside it (`TreeFalls.Shielded`).

A tree felled with an axe is warned of (`FallingTree.Warned`): `timber` sounds at the feller, and after about half a second everyone in its way but the players runs sideways out of it (`TreeEscape`). People wait there until it lands. Animals are spooked and run on for `TreeEscape.SpookedSeconds` after they are clear of it. Explosives warn nobody.
A spooked animal sets off the way it faces, turns in a curve as it gathers speed, looks ahead for open ground, and slows down before it goes back to what it does (`Spook`).
Each kind has its own top pace and speed of turning (`AnimalRun`).

- Workers leave their load. They and couriers, who keep hold of their cart, go at twice their usual pace (`TreeEscape.Hurry`).
- The geologist runs as from a wolf, out of the tent through its opening, then walks back to the tent and joins the next round.
- Wolves give up a hunt, a meal or a cabin's door for it and patrol on from where they end up. One in the air, pinning or tugging somebody, or already through the door stays.
- Valley deer and rats run on. Owls give up their hunt and climb away, and firebugs fly off.
- Boars leave what they were doing (`BoarMode.Fleeing`) and return to their route afterwards, as after a charge: they turn on the spot, walk back and turn the way the route goes (`TreeEscape.WalkHome`). They and Badlands deer run only where they can walk straight back.
- Badlands deer follow the clock, so one that runs is kept beside its route (`StruckAnimal.Aside`), walks back to where it left it and goes on from there, that much later.

The order of a courier a tree kills ends (`Carts.Crush`, `Carts.HurtByCrown`). What the cart carried waits in a recovery box: crates on their way to sell, the coins of a purchase not yet made, or what was being brought home.
An order saved before couriers could be crushed has no crates on record, so its box holds their price in coins. An empty cart leaves no box.
A dug out stump or bush is thrown straight up and comes back down in `Thrown.DugOutSeconds` under gravity, tumbling steadily over about its middle (`Thrown.DugOut`), and no part of it goes lower than it stood as it came out.
A chip knocked off rock flies in an arc under gravity, spinning steadily round its middle, lands where it lies and skids and turns to a stop over `WorldModels.ChipSettle`.
While it is dug at, a stump or bush leans further over with `Thing.Progress` (`DugProp`).
Work out of sight shakes nothing and throws no chips.
It is silent too, since `SightRadius` (20 metres) lies beyond the 16 metres a sound carries ([Sound effects](#sound-effects)).

`WorldView` hides wolves, workers and carts outside sight.
It draws one screen-wide quad after everything else, placing each pixel in the world from the depth buffer: black on unexplored tiles, a grey wash on explored ones, clear inside the sight circle.

### Rain and exposure

Each day has a 10% chance of rain. Of the rainy days, 70% have light rain and 30% have heavy rain.
Light rain lasts between one and three in-game hours. Heavy rain lasts between two and four.
The start time is chosen from the hours that let the shower finish by the next dawn.
The saved settlement seed and world clock give the server, a reloaded save and every connected player the same rain.
`Weather.RainAt` gives the rain reaching a point or a thing at ground level.
It uses the same roof check as `Weather.IsExposed`, which also works in clear weather.
Caves, the tunnel between its mouths, cabin roofs and Tents keep rain off the ground they cover. The surface above a cave remains exposed.
A Tent covers the whole 4 × 4 m square within its eaves and blocks walking only at its posts.
Building a Tent leaves room for usable stations under it. A new station must leave the posts and any fixed work spots clear.
A Tent's roof must also clear the current width of any standing tree trunk. Placement and growing trunks use the same overlap test for the roof.
The whole Tent can fit on the dry crater floor clear of the mountain stairs.
The overhead view lifts the roof when the player goes under it. Rain still stays outside the roof at its rendered height.

An exposed campfire goes out after 15 uninterrupted in-game minutes of heavy rain.
Its deadline is saved with the campfire. While heavy rain still reaches it, feeding it, stored wood and seated workers cannot relight it.

A place with repair work offers **Repair** in the Worker assignment window, including places that offer no other jobs.
An assigned worker gets a hammer from a tool station, walks to the place and works until its remaining work reaches zero. Motivated workers make 25% more progress per second.
The assignment stays on their list and waits for more work. The place saves its outstanding work alongside the worker's saved job list.
Each damage producer supplies the work its target needs and owns the conditions for using that target.
The showcase's damaged Anvil supplies repair work directly for reviewing the duty.

### Night and wolves

`WolfPatrols` (`src/actors/enemies/wolf/WolfPatrols.cs`) runs the wolves that hunt nobody; `WolfHunt.TickWolves` runs each player's hunters. `WolfHunt.TickGeologist` runs the same chase, bite and takedown for wolves hunting the visiting geologist.
Every wolf, like players and workers, moves only onto ground `World.CanStand` allows: `World.Slide` for a step that may slide along what blocks it, and `World.Travel` for a walk to a goal that routes around it.
`Travel` swerves round anything a route's straight leg clips instead of walking through it, and after a search finds no way it waits `RouteRetrySeconds` before the next.

- **Dens.** `WolfPatrols.Dens` are five small caves at the foot of the ranges, drawn as a mine's outcrop and tunnel at half size.
  The outcrop is solid like a mine's (`WolfPatrols.InOutcrop`), and nothing may be built within `Den.Clearance` of a door, so the wolves always have a way out.
  Each den holds its wolves in `SaveState.DenWolves`: `WolfPatrols.PackPerDen` of its pack lying at its back, and its guard (`Wolf.Guard`), which stays at the den's end of its crawl. A new world fills them (`WolfPatrols.Stock`).
  Each standing den has one departure slot for its `WolvesPerDen` wolves. Extra slots send one wolf each from randomly chosen standing dens, up to eight if enough wolves are available. The schedule counts the pack wolves still inside, including the nightly replacement if due. The slots span from `WolfPatrols.OpeningPhase` through 04:59, a minute before the 05:00 retreat.
  A den's own departure waits until no player sees its door. It first raises one wolf, its guard if missing or one of its pack up to `PackPerDen`. Once used, its slot stays in that day's schedule even if the den falls (`SaveState.DensOut`). An extra departure picks a standing, unwatched den with a pack wolf inside and records the latest slot used (`SaveState.ExtraDepartureSlot`).
  At dawn the valley reviews the previous night. If `WolfPatrols.LastDeerFeedingNight` records that night, the opening is 23:00. Each consecutive missed night moves it fifteen in-game minutes earlier within the new dawn-to-dawn cycle, even into daylight.
  Saves and world updates carry the number of missed nights reviewed at dawn and which departures have already happened. A meal during the current cycle changes the next opening at dawn.
  A wolf that comes home goes back into its den (`WolfPatrols.GoInside`). At dawn, every outdoor patrol wolf still out is put in its own den, or in the nearest standing one once its own is down. A guard still chasing a player it followed out of the caves keeps chasing.
- **Strength.** A wolf's health, bite and pace are `GameData.WolfHealth`, `WolfBite` and `WolfTrot`, the same every night: it has 160 health, stands two blows of a steel axe and falls to the third or fourth, and its fourth bite brings a healthy player to half health.
- **Patrol.** A wolf hunting nobody (`Wolf.Target` zero, `WolfMode.Patrol`) walks its `Wolf.Heading` at `PatrolPace` (half) of the trot it stalks at, a walk, and picks a new random heading it can take when the ground ahead is blocked or in campfire light.
- **Deer.** When a patrolling or called wolf finds no player, occupied cabin or human body, it can go after a deer in sight or a carcass within smell. A deer flees a wolf that closes in and can lose it on steep terrain. A wolf bites the same deer the player can hunt, through `DeerHabitat.Strike`.
  A wolf can claim a fallen deer regardless of who killed it. Wolves take separate places along the body, stop eating to fight an intruding player, and return when the player retreats.
  Shared feeding takes meat from each carcass at the same rate however many wolves eat there. A whole deer takes one in-game hour of feeding. Wolves eating at the end go home for the night.
  `WolfPatrols.LastDeerFeedingNight` is the `World.Day` of the latest dawn-to-dawn cycle in which a wolf began taking meat from a deer, or zero before any such meal.
  It updates on the first feeding of each cycle. Pursuing, claiming and player recovery leave the value alone. Save and world updates carry that same result.
- **Smell and howl.** A patrolling or called wolf within `SmellRadius` of a player out in the open takes them as its target.
  One that finds them beyond `WolfSightRange` first turns to them where it stands (`Wolf.HowlIn`): `WolfPatrols.HowlTurnSeconds` for half a turn from the way it was walking, and the square root of its share of that for a smaller turn, which is how long the view's slow turn takes.
  Then it howls (`WolfPatrols.Howl`), standing still, for as long as the howl recording plays (`LoneHowlSeconds` or `PackHowlSeconds`, `Wolf.Howl` counting down `Wolf.HowlLength`); one that finds them within sight goes for them at once.
  The night's first howl plays `wolf_howl`, a lone wolf, and later ones `wolf_howl_group` (`SaveState.Howled`).
  A howl is silent beyond `HowlRadius`, so a far pack sounds far; like every placed sound it fades with distance from the player and pans with its direction.
  The howl calls every patrolling wolf within `HowlRadius` to where it stood (`WolfMode.Called`, `Wolf.Call`); a called wolf still smells on its way and goes back to patrolling once there.
- **Approach.** After its howl a wolf trots at its player out of firelight until within `WolfSightRange`, then sprints (`Wolf.Galloping`) with one distant growl (`Wolf.Sprinted`).
  It runs at `WolfChase` times jogging speed and lengthens its stride to keep the same advantage over a faster runner.
  Within sight it closes in only to `WolfBodies.StandOff`, within biting reach, and backs off to it at a walk (`WolfBodies.BackOffSpeed`) from a player another wolf tugs toward it (`DoorTug.TuggedTo`).
  Wolves at a player keep their bodies apart (`WolfBodies.Body`, `WolfBodies.WolfHalfWidth`): one in another's way steps aside at `WolfBodies.SideStepSpeed`, unless it holds the player.
  A hunting wolf means to face the way it runs, or its player while it stands, creeps or backs off (`Wolf.Heading`, `WolfHunt.Face`), and its body turns that way (`Wolf.Facing`).
- **Bite.** Within `WolfSnap.Trigger` the wolf snarls and picks its landing (`WolfSnap.Commit`, `Wolf.SnapTo`): where its
  player will be after the last stride and the leap (`WolfSnap.Windup`, `WolfSnap.Flight`) if they keep their course
  at the jog or sprint they are in. It reckons from the newest position their window reported (`World.PlaceBiteTarget`), not from the server's
  glide behind it, and faces the landing (`Wolf.Heading`).
  While a bite goes by those reports the server's copy of the player moves only as they come in, so the pack keeps a
  runner's course until they have stood for `WolfHunt.CourseHeld` (`PlayerState.HuntCourse`).
  From then on it does not follow them: standing still and a straight run are bitten, and a turn, setting off or
  speeding up from a jog into a sprint gets clear, since it aimed for the pace they were in. Its jaws close early on a player in their way as they pass (`WolfSnap.Passes`, `WolfSnap.InJaws`), such
  as one who stopped, slowed or was staggered short of where it aimed.
  A runner coming at it who would be inside the leap by then is bitten sooner, as they come as near as it can bite
  from (`WolfSnap.SecondsToComeWithin`); one moving across or away gets the whole stride and leap.
  The wolf keeps to one line from where it springs to where it lands, facing along it.
  A window's reports can be a little ahead of or behind the server's clock, so in the air the wolf lengthens or
  shortens its leap by up to `WolfSnap.ReportGive` seconds of the player's run, as far as its line follows the way
  they ran (`Wolf.SnapGive`, `Wolf.SnapStretch`); across its line, its jaws still catch a runner that far along
  their way (`WolfSnap.Land`).
  Solid ground and buildings can stop the leap. At landing it hits only if its jaws reach the player's body and the way
  between them is clear (`WolfSnap.JawsAhead`, `WolfSnap.Reach`). Wolves approach the body
  on the doorway path (`DoorwayPath`), and their jaws can reach onto the exposed step.
  A hit leaves it skidding on along its leap for `WolfSnap.SkidSeconds` (`Wolf.Skid`, `WolfSnap.SkidLength`) before it turns and comes again. A miss costs it `WolfSnap.MissRecovery`: its run carries it on
  along its bearing in one bound (`WolfSnap.MissBound`, `WolfSnap.MissBoundLength`, `WolfSnap.Recover`), as far as the
  ground lets it, and it then stands staggering for `WolfSnap.MissStagger` (`WolfModel.Miss`).
  Either way it waits `WolfSnap.Rest` before starting another attack.
  A blow that lands first interrupts either leap. A torch wave can interrupt a normal snap's windup while the wolf is still wary.
  A bite that lands on a player in the open part of a doorway starts a tug (`DoorTug.TugOut`).
- **First hit.** A wolf that survives a weapon blow in the open winces, hops sideways, and slides on its forepaws.
  It takes a wide running arc into a second hop behind the line of the blow (`WolfCounter`). It lands on its forepaws first,
  slides its rear paws round them, and stands facing the player before it can start a bite.
  The wolf tries the other side if the first route is blocked. With no room, it uses its usual recoil and growl.
  Shelter and bodies that enter the route can cut the move short. A torch burn sends the wolf running off as soon as the recoil ends.
  A struck wolf runs thereafter (`Wolf.Aggressive`) and neither torch waves nor campfire light scare it.
  After a missed bite it holds for the usual recovery, then runs out and around the player (`Wolf.Circle`, `WolfHunt.CircleOnMiss`).
- **Home.** From `WolfRetreatStarts`, `WolfRetreatHours` before dawn, every wolf drops its hunt and runs to its own den's door, or the nearest standing den's once its own is down (`WolfMode.Home`), where it goes in; at dawn any still out are put in their den.
  A player a wolf had pinned goes free as it leaves.
  Patrolling, going home or losing its player (who sheltered or left the game) clears the wolf’s current attack, stance and repositioning (`WolfPatrols.Calm`). It still runs if it has been hit.

`CampfireHours` sets how long one log burns. A campfire with no wood left burns while workers sit at it.
Wary wolves hunting a player in campfire light use the same `WolfFollow` circle as wolves scared by a torch swing.
At a campfire the circle is centered on the fire and stays beyond its light.
A windup is stopped, but a leap already in flight finishes.
The same `World.FullPackAt` rule applies to both lights: once five wolves are nearby, they rush in and attack through it.
An aggressive wolf or one that stood its ground against a torch ignores either light, even without a full pack.
Inside a cabin (`SaveState.Sheltered`) the player is out of reach: their hunters go to its door (`DoorCheck.Follow`), or give up and patrol on away from a cabin they leave alone.

#### Cabin doors

`Doorways` (`src/buildings/sleep/cabins/Doorways.cs`) runs a cabin's door, which lets one player through at a time into a cabin that holds `Doorways.Places`, and `DoorTug` (`src/actors/enemies/wolf/DoorTug.cs`) a wolf tugging a player out of it; `World` holds one of each (`World.Doorways`, `World.DoorTug`) and ticks the doorway with the acting player.
A double click on a cabin, or its page's Enter button, starts a `CabinApproach` to `Doorways.DoorPoint`, using the same grid routes workers use to avoid obstacles.
The click's first press opens the page, which can put the page's windows under the pointer, so `Game._Input` hands the second press to `PlayerControl.WalkIntoClickedCabin` before the interface sees it.
`WalkSearch` checks nearby building footprints and spreads long searches across frames.
If a failed search saw a layout that has changed, the approach tries again with the current buildings.
The panel highlights Enter while finding a path and during the walk.
A second press or Escape cancels the approach, and an unreachable door ends it.
On arrival, `Doorways.Enter` starts the doorway animation.
What a player does at a door is a `Doorway` stage on `PlayerState.Door`, timed by `PlayerState.DoorTime`; while it lasts they are occupied (`World.Occupied`), as when downed, and any action they try is refused with "You are busy." (`World.Busy`); inside a cabin they are not.
Picking a hotbar slot, putting a held stack back, marking the ending seen and skipping to morning are not refused.
Building keeps `Construction.ApproachRoom` clear round every cabin's door spot, which needs dry, open ground.
Stepping out or waking in a cabin puts the player there. If a cabin from an older save has a blocked door spot, the player steps onto the first open ground round it (`Doorways.Doorstep`).

- `Entering` takes `Doorways.EnterSeconds`, or `Doorways.RushSeconds` for a player who sprinted there (`PlayerState.DoorRush`), then shelters them.
- A player who arrives while someone else steps in is `Following` until that one is inside, then steps in themselves (`Doorways.Ahead`).
  At the door of a cabin that is full (`Doorways.Inside`), locked with someone inside (`Thing.Locked`) or being stepped out of, they are `Knocking`: the door swings shut over `Doorways.ShutSeconds`, they step up to it, and from `Doorways.KnockLead` knock `Doorways.Knocks` times over `Doorways.KnockSeconds`, then stand free.
- `Doorways.TurnKey` locks or unlocks the door of the cabin the acting player is in, with `door_lock`; `Doorways.Leave` unlocks it first, and a cabin nobody is left inside is unlocked (`Doorways.UnlockEmpty`).
  A player wakes after death in the nearest cabin with a place left (`Doorways.HasPlace`), locked or not.
  Each arrival at a door is numbered (`SaveState.DoorArrivals`, `PlayerState.DoorQueued`), so whoever came to it first goes in first, and a wolf takes out whoever came in last.
- `Doorways.Indoors` is what wolves go by: inside, through the second half of `Entering` and the first half of `Leaving`.
- A bite or a leap landing on a player out in the open at a door (`DoorTug.TugOut`) has that wolf take them by the waist (`Wolf.Tugging`) and tug them back out along `Doorways.OutOfDoor`, `DoorTug.TugDistance` or as far as open ground runs with room for the wolf behind them (`DoorTug.TugDistanceFrom`), in `DoorTug.Tugs` tugs over `DoorTug.TugSeconds` (`Tugged`, or `TuggedOff` while knocking), the way `DoorTug.TugProgress` paces it, with one `tug_scream` through the tug.
  The world moves the player there when the tug ends; meanwhile the wolf lunges in at `DoorTug.LungeSpeed` and stands behind them with its jaws at their waist (`DoorTug.HoldSpot`), as far behind as its model reaches at the height the waist is drawn at, up on the cabin's step or off it, nearer as it rears back in a heave (`DoorTug.TugBite`, `CabinTreads.HeightAt`), or where it stood with no open ground there, and no other wolf leaps.
  A copy of the world on another machine keeps the wolves holding a tugged player on the body as it draws them (`DoorTug.KeepHeld`), so a copy behind the game's updates still has the jaws on the waist.
  A hit knocks the wolf back (`Wolf.Stagger`): the player stands free as far out as it got them.
  The wolf then lets go and bites no sooner than a second later; at half health or less it ends as the last tug lands (`DoorTug.Heave`) and it pins them, otherwise the player stands free where the tug left them, and goes in again only when they go for the cabin.
- While one wolf tugs, another that comes within `DoorTug.SideWithin` of the player takes the side it is on, or the other when that one is taken or has no open ground (`DoorTug.TakeSide`, `Wolf.Side`, a `BodySide`), one wolf a side.
  It bites once as it takes hold, or as soon after as its last bite is a second behind it (`DoorTug.BiteArm`, `Wolf.SideBitten`), lunges in to stand out at that side turned in to the forearm, with its jaws on it where the arm is drawn (`DoorTug.SideHold`), and bites no more (`DoorTug.Hold`) until the tug ends or it is hit.
  A wolf with no side to take, with both held, without open ground or not out of the door yet, waits at biting distance and snaps again once the tug has ended (`WolfSnap.Start`).
  While any of a tugged player's body is still in a cabin's door frame (`DoorTug.InDoorFrame`: further in from the door point than the door, less a body's half width), they have no sides to take, and every other wolf hunting them waits where it stands (`WolfHunt.Hunt`), so none comes onto the steps or into the cabin's wall.
  `TugView.ShowHolding` draws it there reared up (`WolfModel.Rearing`, `WolfModel.Rear`) as steeply as puts its jaws at the height of the player's forearm as their rig draws it, its forepaws on their flank and its hind paws on the ground.
  Each captured arm opens out at the elbow as the wolf takes its weight. With both arms held, the chest comes up.
- `Leaving` puts the player on the doorstep and takes `Doorways.LeaveSeconds`.
  Anyone knocking on that door goes `Aside` to `Doorways.AsideSpot`, a step along `Doorways.AsideWay`, and steps in once the leaver is through the doorway, in the order they came, while the leaver keeps `Doorways.MakeWay` to the other side; a player just standing at the door stays put, and the leaver ends `Doorways.ClearOf` beside them.
  The simulation moves them in along the side of the step (`DoorwayPath.Inward`).
  The view draws the two turning chest to chest as they pass (`DoorwayView.SqueezePast`).
  The one going in starts raising their right hand while they wait aside and keeps their elbow below the palm on the
  door frame (`ArmReach.Reaching`).
- A follower waits aside, out of the way, while the one ahead is tugged back out (`DoorwayPath.Follow`).

The simulation moves the player through each doorway stage (`DoorwayPath.At`), hurrying from the second tread.
The host sends the path's starting point and the current body position, and `DoorwayView.AtDoor` draws that position.
A tugged player faces the door, bends over and steps back with each tug (`ActorAction.Tugged`).
The wolf braces its forelegs and throws its weight back with its jaws on the player's waist (`WolfModel.Tug`).
To reach a waist up on the step it lifts its neck no more than `WolfModel.TugNeckRaise`, tipping its head down as the neck rises so the muzzle stays near level, and rears its chest for the rest (`WolfModel.ReachedUp`).
On the two treads of the step and the floor (`CabinTreads.StepEdges`) the body heads for the tread of the boot that bears its weight, rising onto the other boot's tread as one lifts off behind, and lowering ahead of a boot about to step down (`StairSteps.OnSteps`).
It gets there over several frames, carried from frame to frame in `ActorState.Lift`, never higher than a boot on the ground reaches down to its tread toe first, never lower than a leg bearing the weight alone bends, and never dropping faster than falling.
A knee bends to put a boot on a higher tread, so no boot sinks into the step; a boot a tug drags off a tread's edge hangs over the lower one while the body falls onto it.
Every takedown falls the player backward onto their seat and back (`ActorAction.FallBack`, `FallBackView.FallBack`, `Knockdown.FallPath`), facing the way the game records (`PlayerState.DownedToward`): the wolf after a leap; a leaping or pinning wolf puts its forepaws on the player's chest (`FeedingSpots.PawsOnChest`), astride with its hind paws wide of the legs, while the player's hands push its head off by the jaw within reach, or by the neck when the jaw is too close, elbows out at the sides (`WolfModel.NeckLine`, `ArmReach.ArmTo` with an elbow direction and `ActorRig.RollArm`), and every other wolf feeding there faces in to the body at the free spot nearest it, along a side or round the head or the feet (`WolfFeeding.Spot`, `WolfFeeding.Seat`), keeping that spot while it stays free. A spot is free while the space the wolf takes up through its pulls (`WolfFeeding.FeederSpace`, measured on `WolfModel.FeedingVolumes`) stays clear of every other wolf feeding at the body and of the pinning wolf where it stands once the player lies (`WolfFeeding.PinnerSpace`). A wolf that finds no spot free goes back to patrolling (`WolfFeeding.TakeSpot`), and a patrolling wolf passes over a pinned player or a body with no spot free (`WolfFeeding.RoomAt`). While a player is down, nothing nudges the pack apart (`WolfBodies.KeepApart`), so each wolf comes onto its spot and feeds.
The game walks it there and the view draws it there, its jaws at the body's side (`WolfFeeding.BiteAhead`, `WolfModel.FeedingBite`); a body left by a death lies where it lands (`CombatCorpses.Landing`), or for a pinned player where they lay.
Feeding wolves close their jaws low, rock back over their hind paws, then release and reach down for the next bite.
A wounded player tugged out falls backward still facing the door, and the wolf lets go, steps round to the side of them it stands on, their left for one straight behind them (`Wolf.LungeFrom`), and lunges onto the throat from there as they land (`WolfHunt.LungeStart`, `WolfHunt.LungeEnd`).
A wolf that leapt stands over the falling player with its jaws on the throat (`WolfHunt.OverThroat`, `WolfHunt.PinReach`), which the game follows down by the player's fall clock (`PlayerState.DownedFor`, `Knockdown.Throat`).
A player knocking on the door stands on the lower tread, with the front boot on the upper one, and steps back down off it when done, over `DoorwayPath.StepUpSeconds`, which the game times so blows and bites find the body there (`PlayerState.SteppingDown`, `Doorways.SteppingDown`).
#### Wolves at a cabin's door

`DoorCheck` (`src/actors/enemies/wolf/DoorCheck.cs`, `World.DoorCheck`) runs a wolf's door check at a cabin with someone inside, a `DoorCheckStage` stage on `Wolf.DoorCheck` at `Wolf.DoorCheckCabin`, timed by `Wolf.DoorCheckTime`.
A wolf whose player got inside goes there (`DoorCheck.Follow`), and so does a patrolling or called wolf within `SmellRadius` of such a cabin (`DoorCheck.Smell`), without a howl; a campfire lighting the door keeps both off it.

- `Coming`: the wolf nearest the door comes round to face it and goes straight up to `DoorCheck.ScratchAside` toward the free edge from `Doorways.DoorPoint`; the others wait `DoorCheck.WaitBehind` out from it, `DoorCheck.WaitApart` apart.
- `Scratching` lasts `DoorCheck.ScratchSeconds` with `door_scratch`.
  From a locked door every wolf there goes away, and a wolf with no way to a door gives up on it (`DoorCheck.GiveUp`); it leaves alone every cabin it gave up on (`Wolf.Tried`) until it has been out of smell range of that one.
  Until its snout is in the door a wolf turns to a player out in the open within `WolfSightRange`.
- `Prying`, `Opening`, `Staring` (with a growl) and `Launching` last `PrySeconds`, `OpenSeconds`, `StareSeconds` and `LaunchSeconds`.
  From `Prying` on the key does not turn, nobody steps in past the wolf, and nobody steps out from the first scratch on (`DoorCheck.Forcing`, `DoorCheck.AtDoor`).
- `TakingOut`: the wolf bites the last player who came in (`PlayerState.DoorQueued`), puts them at the door point as `Doorway.Tugged` and tugs them out as `DoorTug` does; the wolves that waited hunt that player.
- A struck wolf, an emptied cabin or a fire lit at the door ends the door check. One that ends as it launches itself into the cabin walks straight out through the door at a trot before it goes on (`DoorCheck.WalkOut`).

`DoorCheckView` (`src/actors/enemies/wolf/display/DoorCheckView.cs`) draws the door check from the stage and its seconds alone (`DoorCheckPath.Clock`), so the world and `InsideDoorPOV` agree.
The game stands the wolf where its door check has it at each moment (`DoorCheckPath.Placement`, `DoorCheck.Tick`), and the view draws it there.
The cabin's door opens outward, so the wolf cannot push it in.
It stands in front of the door's free half to scratch, its right forepaw raking the boards once for each scratch of the recording, then shuffles round to face the gap the free edge opens and puts its nose to the seam.
Prying, it hooks its snout behind the edge and levers the door out toward itself in three pries, its nose following the edge (`DoorCheckView.Nose`, `DoorCheckView.NoseTo`); then it walks straight on along that line, in between the door and its frame, stands with its shoulders in the doorway looking at where whoever is inside watches from, the inside view's camera (`DoorCheckView.Watcher`, `WolfModel.LookingAt`), and springs in (`DoorCheckView.PoseAt`, `DoorCheckPath.StandAt`).
Its paws stay where they stand while the body moves over them and step one at a time, timed by how far the body has come, each paw's height running from what it left to what it lands on (`CabinTreads.HeightAt`, `WolfModel.Stood`, `WolfModel.ReachTo`).
A paw stands on the highest tread under any part of its sole, from the heel to the tips of the toes (`DoorCheckView.Under`), so its toes are never in a tread's front.
Springing in, it starts from the height and tip it stands at in the doorway (`DoorCheckView.DoorwayLift`, `DoorCheckView.DoorwayPitch`); each paw stays where it stands as the body springs on until it lifts, the forepaws lifting flat before they fold and tucking under the shoulders clear of the floor (`DoorCheckView.TuckBelow`).
The door stands as far open as the wolf has levered and pushed it (`DoorCheckView.DoorDegrees`, `DoorwayView.PushDoor`): a table made once of the least opening that clears the hooked snout and every part of the wolf behind the door that is as high as the door's lower edge, which only grows and swings no faster than `DoorCheckView.SwingRate` until the launch.
On top of it the door rattles: at each pry it jumps a few degrees out off the snout in quick knocks that die away (`DoorCheckView.Rattle`), with `door_rattle` played `DoorCheck.RattleFrom` into each of the `DoorCheck.Pries` pries.
A player the wolf takes out is drawn from where they stood inside (`DoorwayPath.IntoCabin`).

A player inside the cabin sees the door from in there in `InsideDoorPOV`, a `TapeWindow`: a window three tenths of the screen wide and 72% of it tall in its left third, from `Prying` until the wolf has them; one left inside sees the other taken out for `WorldView.TakenOutSeconds` more.
Its picture is a cabin of its own in a viewport with its own world, lit only by dim moonlight through the door, where `WorldView.SyncInsideDoorPOV` copies the poses of the wolves at the door and of the player taken out as the world draws them (`ModelKit.CopyPose`).
The window draws that picture through the VHS shader.
`DoorKeyView` draws the round lock and the flat key in it that the cabin's page shows, seen from above and from the left, the key turning a quarter turn to the right from the first click of the lock's sound to its clack (`DoorKeyView.TurnFrom`, `DoorKeyView.TurnTo`) and lying across the lock while the door is locked.

The animation review's `player cabin` clip plays every stage at a cabin, `player jog back` and `player run back` a run braking and turning round, `player run side` a run swinging round each corner of a square, `player run stop` and `player jog stop` a run and a jog setting off and halting, `player torch move` a torch swung ahead, to each side and behind while jogging, and `player jog turns` and `player run turns` the keys A, W, D and S pressed in quick turn.
The door opens while someone steps in or out: it swings with `hut_door_normal` after a walk, and slams shut with `hut_door_escaping` after a run.
A swing eases in and out over `Doorways.ShutSeconds`; a slam from wide open speeds up all the way into the frame over `DoorwayView.SlamSeconds`.
The slam's sound and a chest's or crate's `close_chest` start as far ahead of the shut as each variant's loudest moment lies into it (`Sounds.Lead`), so it lands as the door hits its frame or the lid shuts; a slam's sound that builds up longer than the slam starts while the runner is still in the doorway.

#### Swings

`Swings` (`src/actors/player/Swings.cs`) runs a player's swings.
`World.Attack` swings the selected carried weapon, or the best axe or a fist with no weapon selected.
The attack command names the weapon, which the host checks against the backpack.
`World.UseTorch` lights the torch or swings it once lit.
Space attacks where the player looks in first person. Overhead it uses the held movement keys, or with none held the way the player's body is drawn facing, so a blow lands where it is seen to: the way just walked while the body is still turning to it, and after that wherever it was last turned, as by a swing aimed with the pointer.
Right-click attacks toward the pointer with a weapon selected. The shovel and bug net keep their normal jobs on right-click.
A swing hits during its stroke (`PlayerState.Swing`), not when it starts.
A player who goes down or indoors before contact lands nothing.
The overhead chop, torch and punch check for a hit at `ActorAnimation.Contact`.
A sideways axe sweep follows the bearing of the axe head through the forward stroke, checking only the part of
its arc the blade has just crossed.
Each body in the path can take one hit, so a person on the left can react before one on the right.
A swing's ground reach and height are given by its `SwingShape`:

| Swing | Shape | Passes over | Comes down to | Damage |
| --- | --- | --- | --- | --- |
| Overhead chop | `Swings.Chop`, against people | 0.5 to 1.35 m ahead, 10° left to 8° right of the aim | 0.7 m | 44 to 64 with a steel axe |
| Sideways sweep | `Swings.Sweep`, against people | 0.5 to 1.3 m out, from 138° left of the aim round the front to 62° right | 1.05 m | 44 to 64 with a steel axe |
| Torch | `Swings.Torch` | within 1 m, 52° left to 33° right | 0.65 m | 16 to 24 |
| Bug net | `Swings.Net` | 0.98 to 1.42 m out, from 55° left of the aim to 55° right, where the hoop's slant from behind the right shoulder to the ground at the left crosses the height a firebug flies at | any height | none: it catches firebugs |
| Punch | `Swings.Punch` | within 0.7 m, 10° to 35° right | any height | 8 to 12 |

Those shapes cover where the player's model carries the axe head (`ActorRig.AxeHead`), flame and fist through each
stroke. The sideways sweep keeps the same reach and height bounds as its active part travels across the arc.
When the sweep passes a person, the metal head must also reach them. A person closer than the blade goes is not hit.
For the other weapons, `WeaponSwing` moves the grip and turns the tool through a path shared by drawing and hit detection.
In a bent passage both follow the lower grip and forward shaft of the same swing.
The tool's working end traces a short sweep across the wolf's body between ticks, excluding the handle and the wind-up.
A wolf reacts at first touch and can be hit only once per swing. The rake and bucket come down from
overhead. The bucket's body trails the held bail, swings past it, then settles. A confirmed bucket hit plays
`bucket_hit`, once per wolf struck. Chisels and hammers start and finish on the same upright grip used while carried.
Against a wolf, a blow counts where it is drawn to land.
A wolf's hit body is the wolf as modelled: slices a tenth of a metre long from the tip of its tail to its nose, each as wide and as tall as the model is there (`WolfBodies.Drawn`, `WolfBodies.GapTo`), lifted with its back through a leap or a rearing (`WolfBodies.Top`).
A weapon's working end is traced against it (`WeaponSwing.GapDuring`), and so is the axe, head and handle, where the swing's pose carries it through its stroke (`Swings.BladeGap`, `Swings.BladeStroke`, `Swings.BladeRadius`, `Swings.HandleRadius`).
An overhead chop or a weapon's working end lands when it comes within `Swings.NearMiss` of the wolf, since from above a blow that near cannot be told from one that touches.
The sideways sweep gets that allowance only from the wolf's shoulders forward (`WolfBodies.Shoulders`): its blade passes at the height a wolf carries its shoulders, neck and head, so it clips those where it comes that near them and passes over the back of a wolf on the ground, and it catches one in the air or reared up.
The torch and the fist still go by their `SwingShape` and the wolf's line from tail to nose (`Swings.Touches`, `WolfBodies.Body`).
`WolfHitChecks` holds the slices to the model's mesh, and the verdict on a chop and a sweep to the mesh and the axe as the player's model carries it, for wolves all round the swing.
A right click on the drawn wolf aims the swing at the wolf (`WorldView.PickWolf`): the ground seen through its body lies well behind it.
Each wolf touched takes its own roll of the damage, the swing's own give or take its spread (`Swings.AxeDamage` times the axe's speed, `AxeSpread`), and is knocked back and left reeling (`World.Strike`).

A damaging swing can hit a worker or another player in its path.
The game tests the swing against the player's body where it is drawn (`World.BodyOf`), including at a cabin's door and during a tug out of its doorway. For a pinned player it tests the feet, middle and head where they lie (`World.BodyPart`). A wolf aims its bite at the same body (`WolfPrey.BitePosition`).
The server checks the body against the same swing and applies its damage once. It does not hit the attacker.
The axe, torch and fist pass below someone whose feet stand higher than the swing reaches (`SwingShape.High`).
A damaging contact sends one `CombatImpact` with the actor, position, direction and actual health taken.
Swing starts, whooshes and impacts travel reliably and in order.
The local window can show a brief wind-up on attack input before the server confirms it. The command order
matches the wind-up with its confirmation or rejection. No hit, whoosh or other window sees the provisional motion.
A new swing blends out of the last pose already shown instead of rewinding an earlier follow-through.
Each window draws a short blood spray at the impact. `CombatReactions` bends a struck person's torso and head briefly
over their current pose, then eases it back. Their movement and action are not interrupted by the visual reaction.
A miss shows the swing as before, with no impact. Wolf blows and reactions use their own movement but report their
damage through the same impact path.
Players use their usual health and recovery rules (`World.HurtByPlayer`). Workers start at 100 health. Damage is saved
and sent to other windows as `Worker.HealthLost`. At zero health the worker leaves the settlement permanently and
leaves their bag contents and tool in a recovery box (`World.HurtByPlayer`).
Workers with minor injuries heal at dawn. Workers missing at least 10 percentage points of health recover on [medical leave](#medical-leave).

#### Torch

A lit torch (`SaveState.Torch`, burn seconds left) burns as long as one log, only while `SaveState.TorchLit`; it stays in the backpack, burning out removes it, and a backpack with no torch left puts it out.
Lighting it takes `World.KindleSeconds` (`SaveState.TorchKindling`).
That same timer sets the pace of the strikes, including over the bent walk in a cave.
Each strike throws sparks from the torch head.
Underground, they fall toward the cave floor.
A sprint prevents starting and clears any lighting already in progress, so slowing down does not resume it.
Double-clicking the lit torch stows it with its remaining burn time. Taking a lantern in hand also puts out the torch.
Swings share the axe cooldown and flare the light (`World.TorchFlare`).
They put the torch out after `World.WildSwings` within `World.WildWindow` seconds.

While the torch burns and fewer than `World.PackSize` wolves are near:

- an unscared wolf creeps in at a third of its speed and can bite;
- a swing aimed within about 45° of a wolf in `World.ScareRange` puts it in follow mode (`Wolf.Follow`, a `FollowStage`; `Wolf.Following` while it backs off, circles or stands braced).

Once the pack is complete, swings no longer scare and the wolves attack.
A torch that lands on a wolf sets `Wolf.Flee`; it leaves alone one in the air or feeding.

**Follow mode** (`WolfFollow`) is what wolves a torch scared off do while it burns:

- **Backing off.** Every wave that reaches a wolf, a first one or one at a wolf already following, sends it walking back out to its circle (`FollowStage.BackingOff`), however near the player it was.
  Until it is `WolfFollow.BraceFrom` off, the rules below wait, unless the player comes after it: any step of theirs toward it (`Wolf.Watched`) makes a wolf with no other follower in their line of sight run as in **Alone**, and makes one among others stand its ground at once, as in **Among others**.
- **Circling.** They walk round the player about `World.StalkDistance` off without biting or leaping, never faster than a walk (`WolfPatrols.PatrolPace` of the trot), each the way round it was given at random as it began to follow (`Wolf.Round`).
  Wolves going the same way spread evenly: `WolfFollow.Arrange` orders them by bearing and turns that way's places to fit them, and each heads a little ahead of its place, going round the player and never across them.
  It heads along the line touching its circle where it stands, so going round never takes it nearer the player, where it would brace.
  The two ways walk in lanes a little outside and inside the circle, so wolves going opposite ways pass each other, and each wolf's place drifts ahead and back and its lane in and out at its own pace by its id; all of it stays within `WolfFollow.Wander` of the circle.
- **Bracing.** One the player comes within `WolfFollow.BraceFrom` of stops and stands braced (`FollowStage.Braced`) until they are `WolfFollow.BraceUntil` off again.
- **Alone.** At `WolfFollow.StandOrRunAt` a wolf with no other follower in the player's line of sight runs (`FollowStage.Routed`) at a gallop until it is out of the player's line of sight, or for `WolfFollow.RoutSeconds`, then patrols again (`WolfFollow.GiveUp`).
  It leaves that player alone until it has been out of smell range of them (`Wolf.Shunned`), as a wolf does a cabin it gave up on (`Wolf.Tried`).
- **Among others.** With more than one wolf following within the player's line of sight, the one walked at stands its ground: it growls every `WolfFollow.GrowlEvery` from `WolfFollow.GrowlFrom`, and at `WolfFollow.StandOrRunAt` every wolf hunting the player within their line of sight turns on them (`FollowStage.Bold`).
  Each attacks as a wolf does with no torch lit, leap for the throat included, and no torch wave scares it again; one out of sight keeps following.

#### Shotgun

`Shotguns` (`src/items/shotgun/Shotguns.cs`, `World.Shotguns`) runs the makeshift shotgun.
A shotgun is an item object found by its key, as a lantern is (`Item.Keyed`): its `Item.Contents` are its two barrels,
which hold shells (`Shotguns.Shell`) and the spent casings of fired ones (`Shotguns.Casing`), two at most in all
(`Shotguns.Valid`). So it keeps what it holds in any box, and a cell shows the shells in it (`Shotguns.Badge`,
`Shotguns.Name`).

- **Ready.** A player holds the selected shotgun ready unless they sprint, are downed, asleep, in a doorway, a cabin
  or a boat, or crawl (`Shotguns.Ready`, `Shotguns.Aims`). The window sends the way it points on the ground and how
  steeply up with each movement report (`PlayerState.Aim`, `PlayerState.AimPitch`), keeps its own, and moves its
  player without `Momentum` (`PlayerControl.ArmedWith`).
- **Aim.** The window finds the spot under the dot (`WorldView.AimPoint`): in the nearest animal, worker or other
  player its line of sight passes through, else on the ground or water it meets, else, looking over the horizon in
  first person, as far off as the player sees. `Shotguns.AimAt` turns that spot into the way and the tilt from the
  muzzles, which are `Shotguns.MuzzleHeight` over the shooter's ground (`Shotguns.Muzzles`); the tilt stays within
  `Shotguns.MostPitch`, as far as first person looks up and down.
- **Shot.** `Shotguns.Shoot` takes the gun's key, the way and the tilt from the command (`Verb.Shoot`), turns a shell
  into a casing, waits `Shotguns.ShotSeconds` before the next and throws `Shotguns.Pellets` pellets (`Shotguns.Fire`).
  Each shot counts toward `Item.ShotsSinceService` on that shotgun. The tenth leaves it Damaged. An empty click does not count.
  A Damaged shotgun misfires one time in twenty (`Shotguns.Misfire`) instead of throwing pellets.
  The blast takes half the maximum health of players, workers and wolves within one metre on the same level. If it kills the shooter, only their hands are missing on the corpse.
  `ShotgunParts` scatters every ingredient of the shotgun's recipe as a loose piece, without any shells or casings from its barrels.
  Players can pick up the parts, and other belongings still go into a recovery box on death.
  Each flies straight from the height of the muzzles over the middle of the shooter, within
  `Shotguns.SpreadDegrees` of the aim to either side and up and down,
  each the sum of two even rolls, so most fly near the middle, no further than the edge of sight
  (`GameData.SightRadius`).
  It stops in the first cover it does not clear (`Shotguns.Cover`): a grown tree's trunk
  (`TreePlanting.TrunkRadius`), a rock, a deposit or a building of `Shotguns.CoverKinds` on the shooter's own level
  by its footprint and its height (`Shotguns.Height`), the mountains, an outcrop, or underground the passage's wall
  (`CaveMap.Spot`); or in
  the ground or the water where it comes down (`PelletEnd.Ground`).
  A shooter standing inside a trunk shoots out of it.
  Nearer than that it stops in the first body it passes through (`Shotguns.Nearest`, `Shotguns.Meets`): a wolf's line
  of round sections, a boar's or a valley deer's body, a worker or another player on the shooter's level, from where their feet are (`Footing`) up as
  high as they stand for a swing (`Swings.TopOf`).
  A player is met where their body is drawn, as a swing meets them: at a cabin's door, along a tug, and, lying pinned,
  at their feet, middle and head (`World.BodyPart`).
  Every body takes its pellets' damage (`Shotguns.PelletDamage` each) as one blow through `World.Strike`,
  `BadlandsBoars.Hit` or `World.HurtByPlayer`.
- **Wounds.** A kill from within `Shotguns.CloseRange` rolls a `Wound`: a limb, or `Shotguns.HolesInTen` times in ten
  a hole in the torso or the head. It goes into the `CombatImpact`, onto the wolf's carcass (`Thing.Wound`) and into a
  person's `HumanCorpse.Wound`, so it is saved and sent with the body.
- **Reload.** `Shotguns.Reload` (`Verb.Reload`), or the gun by itself `Shotguns.ReloadDelay` after its last shell,
  starts a reload of as many shells as the barrels lack and the backpack holds (`PlayerState.ReloadShells`,
  `PlayerState.ReloadTime`). `Shotguns.Tick` throws the casings out at `Shotguns.EjectAt` (`Shotguns.Eject`), onto a heap
  already lying within a metre or as a new `ThingKind.SpentCasing`, and seats each shell at its moment
  (`Shotguns.Seat`). A sprint, a swing or another selection stops it where it is.
  With no shell to load, `Shotguns.Reload` alone still opens a gun that holds a spent casing
  (`PlayerState.Emptying`): the same opening and closing with no shell between them.
- **Casings.** A heap of spent casings is a loose piece only players pick up (`GatherRule.PlayersOnly`).
- **Butt.** With the shotgun selected `World.Attack` swings it as a `WeaponSwing` (`ActorAction.ShotgunStrike`), the
  model turned butt down like a hand tool (`ShotgunShape.AsTool`).
- **Service.** The Weapon station's **Service a weapon** card sits above the recipe groups and swaps the crafting area for the Service input, progress and output.
  Putting a weapon in the Service input starts service without another click. Any crafting batch already in progress finishes first, and the output must be empty.
  The service runs for `WeaponService.Seconds` while the station is worked, then puts the same weapon in the Service output.
  For a shotgun it resets `Item.ShotsSinceService` without changing anything in the barrels.

A shot reaches every window as a `Shot` (`World.ShotFired`, `Net.Echo`): who fired, from where and how high, and each
pellet's angle, tilt, reach over the ground and end (`PelletEnd`). The message is reliable, as the hits it explains are.
`ShotgunView.Show` kicks the shooter's gun, flashes a light and a cone at the muzzles, puffs smoke, runs a streak
along each pellet's way and throws dust where a pellet came down or splinters where it met cover.

`WorldView.AimsShotgun` gives a player who holds the shotgun ready the `ActorAction.Aim` action while they stand or
move: the body turns to the pointer as it turns to anything (`Turning`), and `ShotgunView.Pose` turns the chest the
rest of the way, so the gun points exactly where the shot goes while the feet catch up.
The gun's place is worked out from the rig's root (`ShotgunView.Shouldered`, `Lowered`, `OverTheHip`), each arm
reaches its grip (`ArmReach.Reaching`), and the model then hangs from the fist that holds it (`ShotgunView.Place`).
The barrels tilt about the butt onto the aimed spot (`PlayerState.AimPitch`, eased in `Hold.Pitch`), and the trunk
and the head go with them a little.
A kick drives it back and tips it up (`ShotgunView.Kicked`).
With a torch in the left hand (`Hold.OneHanded`) the right holds the gun alone: its stock under the arm
(`ShotgunView.UnderTheArm`), by the hip in a sprint (`ShotgunView.Trailed`), and clamped under the torch arm for the
reload (`ShotgunView.UnderTheTorchArm`), where it stays put while the right hand is off it.
The reload is drawn from its seconds alone (`ShotgunView.ReloadPose`): the gun comes down over the hip, the barrels
drop (`ShotgunShape.Open`), the right hand goes to the pocket and to the breech for each shell, and the gun comes back
up. With no shell to load the hand stays on the grip. Each casing thrown out flies from the breech to where it lies, tumbling, the second a moment after the first,
also onto a heap already there (`CasingsProp.Eject`, `CasingsProp.Fly`).
`AimGait` stands the boots: each stays where it landed while the body passes over it and swings to where the body
will be, any way the keys go, and a standing boot left behind by a turn steps back under the hips.
`ShotgunView.Place` puts each boot there with `ActorRig.PlaceBoot`.
In a sprint the usual run plays with the gun across the body.
The pointer is `AimDot`: a custom pointer over the world, or a dot in the middle of the screen in first person.

A wound shows on the body left behind (`WoundView`): a person's limb is hidden on the rig with its raw end left, and
the same limb of a spare rig lies apart (`SeveredLimb`); a wolf's leg shrinks into its joint on the skinned mesh
(`WolfModel.ShowWound`) and a plain leg lies apart; a hole is a patch of raw flesh on both sides of the chest or on
the head. A limb is drawn from the seconds since the kill: it leaves its joint, turns over, lands a step or two the way
the shot threw the body and lies in a pool. A body first seen later shows it at rest.

The weapon station's press (`WeaponStationProp`) turns to whoever works it and follows the shell's progress: the lever
comes down as the shell starts, is held, and comes up as it is done (`ActorAnimation.LeverPressed`), with both hands
on it and the weight over it (`ActorAnimation.LeverPress`, `ActorRig.HoldPumpHandle`).
Casings and the shotgun are made with blows on the top, as at a bench.

The animation review's `player shotgun aim`, `player shotgun step`, `player shotgun tilt`, `player shotgun shoot`,
`player shotgun torch`, `player shotgun sprint` and `player shotgun strike` clips show the stance, the steps, the
barrels tilted down and up, the shots with the reload, the same with a torch in the left hand, the sprint and the butt.

#### Mauling and wolf meat

At half health or less, an unprotected player can be pinned by a wolf that lands a throat leap.
The windup and fixed bearing work as in a snap. This leap can start further away (`World.LeapRange`) and stays in the
air for `World.LeapSeconds`.
A miss leaves the wolf recovering on the ground. Contact knocks the player onto their back and the wolf stands over them.
The pinned state (`SaveState.Mauled`) blocks movement and actions and drains health while the pack feeds.
The death that follows strips food from the recovery box, as does a death with a hunting wolf within `LeapRange`, such as one bitten down behind a torch.
Canned food and empty jam bottles remain in the box.

Killed wolves leave a `wolf_corpse` resource that yields raw meat, which the stone furnace cooks into edible meat.

### Resources

`ResourcePanel` shows gatherable items in read-only slots with live stock counts.
Leaf spots show a second slot for acorns, and the lake shows a water droplet in an unnumbered slot.

- The valley starts with leaf spots beside oaks and some mangroves where ground allows it (`World.LeavesPerSpot`).
- Loose stones and sticks (`loose_stone`, `stick`) sit on the baked scenery spots `Scenery.Loose` picks; `World.ScatterLoose` lays them when a world is made, and the view dresses the remaining spots with plants. Each gives 1 stone or 1 wood and does not come back.
- `World.Chip` drops a loose piece within `GatherRules.ChipReach` of the target on `GatherRules.ChipChance` of
  successful player or worker hits. A pickaxe chips rock and ore. An axe drops an acorn from a tree.
- A felled tree is taken out of the world and its stump (`stump`, `World.StumpWood`) put in its place by `World.LeaveStump`, as a thing of its own with a new id that keeps the tree's id in `Thing.OfTree`. A tree felled with an axe also leaves a fallen trunk beyond the stump with the same tree id.
- Plain bushes (`bush`, `World.BushLeaves`) grow on the scenery spots `Scenery.Bush` picks (`World.GrowBushes`), away from the clearing and the mountain feet.
- A stump or a bush is dug up whole (`GatherShape.Dug`, `Thing.IsDug`): digging adds to `Thing.Progress` at the shovel's speed until `GatherRules.DigSeconds`, then `World.Unearth` moves all it holds to the digger and removes it with a `dig_up` sound. The player's backpack must have room for all of it (`World.GatherBlock`), and a worker's hands are sized for it.
- Stumps and bushes never block building (`World.BuiltOver`): a new building, yard or crate clears away those on the ground it keeps clear of other resources (`World.ClearGround`).
- A berry bush holds `World.BushBerries` at the start and each time it fruits again. Regrowth is due `BerryRegrowHours` after the first berry was picked, whether or not the bush was picked clean. A bush due to refill during winter regrows at the start of spring.
- The berry planting fixture replaces a dug hole with a growing bush using 10 berries, 1 fertilizer and an initial watering. Its first fruit is due after two in-game days. When that falls in winter, the fixture follows the same spring rule as mature bushes.
- `Thing.FirstBerryFruitAt` saves and sends the first-fruit time while the bush is growing. Mature bushes use the same `ThingKind.Berries` as wild bushes, so the player, Gather workers and deer harvest them through the usual paths.
- Tin sits at the foot of a third cliff further inland. Like iron, it needs a pickaxe.
- Tin ore smelts into tin bars at the stone furnace, the anvil hammers a tin bar into 2 tin sheets, and a tin sheet
  makes 4 cans at the bench.
- The stone furnace burns 2 wood into 1 charcoal.

### Sand and tides

A shovel highlights the dry beach square it points at.
The held dig uses the same reach and work as digging a planting hole.
The server checks for dry sand and room for all 10 units of sand before starting and finishing.
A completed dig strips a one-meter square.
Digging it again before it refills says "No more sand left."
A rounded rim and sloping walls show the depth of the cut, with the compost pile's soil texture at its bottom.
Cuts that share an edge join across a continuous floor. The remaining rim rounds turns in either direction.
Gravel laid over a cut hides it until taken up. The tide still refills the cut while it is covered.
The view shows less of the floor behind the near rim at shallower camera angles.
Only the tile index is saved and shared with guests.
The sea recedes slightly past its original waterline at the new moon and covers the sand strip at the full moon.
The day dial shows the moon's lit side waxing and waning over the same eight-day cycle.
Hovering over the moon icon shows the days to `Beach.NextTide`, high at full moon or low at new moon, whichever comes next.
The tide clears each stripped square as water covers it. The low-tide waterline bounds walking throughout the cycle.

### Replanting trees

Selecting a shovel on the hotbar or double-clicking it in the backpack shows the placement outline.
Esc leaves the outline active while the shovel is selected on the hotbar.
Holding right mouse on open ground walks the player to the spot.
`GroundHoles.Begin` starts digging once the player is in reach.
The outline shows the target while held and lives in the view.
The server counts shovel work for each hold.
When enough work has accumulated, `GroundHoles.Finish` places a `Hole` on open ground away from sand if the player is still holding right mouse.
Releasing early discards the work.
The hole has one empty input slot.
Inserting an acorn spends one from the stack and replaces the hole with a selectable nub.
Empty holes disappear at dawn.
The remove selector, buildings and gravel paths can clear an empty hole.
`ResourcePanel` shows the wood count in a read-only item slot throughout the tree’s life.
Its status is **Planted** with a water slot until it takes five liters, then **Growing** until it becomes an **Adult tree**.

The full five liters start growth and are used up.
`Thing.NextTreeStageAt` holds the next date on the world clock and `TreePlanting` checks only trees ready to grow.
`Thing.TreeStage` records the completed days through saves, network updates and fog memories.
A replanted tree grows linearly for ten full days, then becomes an adult and puts down one leaf spot next to its trunk.
Size and total wood for an adult use a common logarithmic curve, so daily gains taper with age.
Each day adds the increase in whole wood units since the last, so it preserves wood already chopped.
The valley's starting trees first grow at evenly spaced times over one day.
If a clock jump leaves many trees due, growth work is spread over several ticks.
A growing trunk destroys buildings whose footprints it overlaps.
Cabin occupants are moved outside, stored items go to a recovery box, and any cart still on the road delivers its order.

`LeafSpots` gives each leaf spot a capacity of one or two acorns.
Each spot keeps its tree's id and growth stage. Its ground area widens with the tree and stays at its last size after felling.
When a player gathers leaves, they also take the acorns that fit in their backpack.
Foraging boars eat an acorn from the same stock without taking any leaves.
Leaves refill at dawn under live oaks. Leaves already on the ground can still be gathered after felling.
Missing acorns refill one at a time, every ten days from when the first acorn was taken.
Chopping out all its current wood fells the tree and leaves its stump.

### Lanterns

A lantern is an `Item` object with a permanent number, found by its key such as `lantern#17`.
Its jar, the item's `Contents`, holds its firebugs, each with the time it dies, including in a save or an update.
The placed lantern keeps that same object in `Thing.Lantern` and gives it back when picked up.
`Lanterns.Refill` moves as many firebugs as fit, shortest life first, without changing any expiry time.
Only live firebugs show through the glass. Their glow and the point light sit inside the jar.
The wooden foot blocks direct light beneath a placed lantern.
With one tenth of a full lantern's light per bug, ten bugs give 120% of torch energy.
The green light has no part in wolf behavior.

A double click takes it in hand. An equipped lantern follows the left hand through tool swings, the same as a torch. The lantern moves to the belt for bare-handed work such as twisting rope, and when carrying a barrel or bottle.
Hotbar slots 1–6 hang their lanterns from the belt, slot 7 from the backpack, and slots 8 and 9 from the shoulders.
All light regardless of the selected slot when they contain firebugs. Held and worn lanterns swing about their grips.
The same lantern shows only once if it is both bound and held in hand.
Right-click a lantern in the backpack, hotbar or world to see the Firebugs slot and access placement or pickup.
The Recipe map branches from Lantern to Firebug lantern.
The card shows its name and Firebug shortcut, and its details explain how to give the lantern light.
The first refill records that the settlement has made a Firebug lantern.
A carried or visible lantern with a live firebug also shows that entry as made.

### Rats, burrows, and owls

At nightfall, `RatBurrows` tries to put two occupied burrows on dry valley ground outside the players' sight.
Burrows stay at least 2.5 m apart and at most four can stand within 24 m of any burrow, including empty burrows.
If a building covers the entrance, its resident stays underground.
Each resident looks for a meal within 33 m of its burrow, takes one loose portion, nibbles, and returns.
Exposed food includes ordinary and compost piles, station input and output trays, and ripe wheat still in the field.
The latter returns the plot to fallow and leaves previously harvested goods untouched.
The rats leave covered chests, wood crates, steel barrels, and sealed cans alone.

At dawn, each rat that ate and survived stays and can establish one new burrow between 4 and 12 m away.
A fed rat that is still outside at dawn finishes walking home if the entrance is open.
It abandons the burrow if the entrance is blocked or it cannot get home in the first 35 seconds of the day.
Its resident comes out the next night.
A burrow without a rat shrinks until the soil has filled it two days later.
The server runs the nightly cycle and shares each burrow, including the resident's position and activity.
When a returning rat reaches home, the view carries its last steps through the opening with a forepaw reach, a hind-paw push, and the tail following into the soil.
At night, `Owls` looks for exposed rats through `RatBurrows.Burrows`, wherever players are.
An owl launches if at least eight mature trees stand within 14 m of the rat and the rat is at least 23 m from any owl already flying.
It follows the rat's above-ground position and takes it through `RatBurrows.TryHunt` when it reaches the rat.
A rat that gets inside first is safe.
The owl then climbs out of view.
The server saves and shares the flight, including the rat's burrow id while it is the target.

### Nettles and firebugs

`Nettles` (`src/world/environments/terrain/plants/nettles/Nettles.cs`) brings up `Nettles.PerNight` nettles once night has fallen (`SaveState.NettlesUp`
says tonight's have come, and day clears it), while fewer than `Nettles.Most` stand.
Each comes up on a random spot no player sees (`World.UnseenSpot`) that is bare (`Nettles.Bare`): ground to stand on
with no thing, yard, gravel path, beach, lake shore or den within 2 m.
The spots tried are seeded by the day, so each night's are its own and a loaded game tries the same ones as a game played through.

A nettle is a resource of the shape `GatherShape.Plucked`: one gather's time takes it whole and removes it
(`GatherRule.GoneWhenSpent`), and the backpack needs room for it first, as for a stump.
Its rule sets `ByHand` to 1.5, so the gather takes 3 seconds whatever is carried, a `Sting` of 1 health a second and
`Spares`, the tool kind that spares the gatherer.
`World.Gather` takes the sting off a player who carries no shovel; the death that follows is an ordinary one.
A worker always needs the sparing tool (`GatherRule.WorkerNeeds`) and takes it from a tool station like a needed one,
and it makes their work no faster.
Nothing the player reads says a shovel spares the sting; only a worker's status names the tool it waits for.

Nettle rope's recipe has a `MaxTier` of 0, so only the wooden mallet makes it ([Tools](#tools)).
`World.TooHardBlock` gives the recipe's `TooHard` words when every hammer a player has, slotted or carried, is too
hard: `World.QueueBatch`, `World.LoadBatch` and `World.SetRecipe` then refuse with them, so the station stays on
its recipe with the batches that waited, and the recipe's popup says them too in its tool line.
Putting nettles into the bench's slots by hand is not refused.
A recipe marked `RecipeDef.Twists` is worked in rounds (`ActorAnimation.StationAction`): by the batch's `Thing.Progress`,
`ActorAnimation.TwistRounds` rounds a batch, each a `TwistBlowShare` of mallet blows and then `ActorAction.TwistRope` with empty hands.

`Firebugs` (`src/firebugs/Firebugs.cs`) lets out `Firebugs.AtNightfall` clusters of firebugs as night falls and one
more for each whole hour of the night since.
`SaveState.FirebugsOut` counts the clusters let out tonight, caught or not, and day sets it back.
A cluster's first firebug comes out on ground to stand on that no player sees, `Firebugs.BuildingRoom` from every
building.
At `Firebugs.ThreeChance` it has two more, and otherwise one more or none at even odds (`Firebugs.LetOut`).
Each comes out at a random spot within `Firebugs.ClusterRadius` of the first, even where a player sees it.
One whose spot has no ground to stand on or is within `Firebugs.BuildingRoom` of a building is left out.
Each cluster is seeded by the day and its turn that night, so a night loaded part way lets the rest out where they would
have come.
By day it removes them all.
A firebug is a thing of the shape `GatherShape.Caught`, kept at its place: where it is now is `Firebugs.At`, its
place plus `Firebugs.Hover`, a slow swing by its id and the world's clock, so the host and every window agree on it
without an update while it hovers.
A catch adds a three-day expiry to that unit in its stack. The stack shows the average life of its surviving firebugs.
Expiry follows each firebug through moving, stacking, packing and loading. The world removes dead firebugs from inventories.
Its flight (`Firebugs.Flight`) is kept only while the world runs:

- **Dart.** A player out in the open within `StartleRadius` sets it darting straight away from them, up to
  `Swerve` to one side, at `DartSpeed` for `DartSeconds`. It turns back from ground nobody can stand on.
- **Rest.** It then stays put for `RestSeconds`, whoever comes near.

`World.SwingNet` (`Verb.SwingNet`) swings a carried net as `ActorAction.NetSwing`, with the axe's cooldown.
The net is swung in the right hand (`ActorAnimation.NetKeys`): taken up and back to the right of a trunk turned that
way, the left arm out ahead, then brought down on a slant across the front to the ground at the left, the wrist
turning the hoop's mouth to lead the stroke and turning it over at the end.
`ActorAnimation.Flow` carries the pose through those keys on one smooth curve, so the stroke does not stop at a key.
With a net selected, a right click on a firebug swings at where it is (`PlayerControl.RightPress`) instead of walking to it.
The swing lands like any other (`Swings.Tick`), and `Firebugs.Sweep` catches each firebug the `Swings.Net` shape
touches, a body `BodyRadius` wide at any height, into the swinger's backpack while it has room.
Every other firebug within `ScareRadius` darts off, resting or not, and so does one a full backpack could not take.
`CheckSwingShapesFollowThePlayersModel` holds the net's shape to where the model carries the hoop (`ActorRig.NetMouth`).

A firebug moves about, so it leaves no memory under fog (`GatherRule.Roams`).
An order from the resource list starts with a firebug in a player's sight.
A worker moving on to the next firebug goes to any that is out.
A worker with the job takes a bug net (`GatherRule.Needs`) and takes the firebug they reach at once, as a loose piece
is taken (`GatherRule.TakenAtOnce`); no worker is on duty while firebugs are out.
Held right mouse on a firebug catches nothing: `World.GatherBlock` asks for a swing.
A nettle blocks building like a berry bush.
A firebug takes no ground (`Thing.TakesGround`): buildings, yards, gravel paths, holes and nettles go where one hovers,
it stays, grass grows under it and the ground takes no contact shade.
A right click with the shovel out goes through a firebug to the ground under it (`PlayerControl.RightPress`).
`World.QuietNights` keeps nettles and firebugs from coming by themselves; a check session sets it (`Game.StartGame`),
since each thing takes its look from its id.

`FirebugShape` draws a firebug as a dark body, a lantern over it and a halo, and throws no light on the ground.
It glows steadily and, every 10 seconds at a moment of its own, half as bright again for about a second (`FirebugShape.Flash`).
It bobs about `FirebugShape.Height` and follows the world's position no faster than a dart, so the steps of its
updates never show.

`ItemDef.Description` is what the player says of an item. `ItemTooltip` gives it a quoted line under the name and status in a tooltip.

### Diary

`Diary` (`src/diary/model/Diary.cs`) keeps each player's diary in their `PlayerState`: `DiaryFinds`, the finds taken;
`DiaryRead`, the days opened; `DiaryFinding`, a find whose pop-up waits; and `FallenPage`, the page that fell off a tree
for them.
No thing's id is given out twice, so once that page is picked up or cleared away, `FallenPage` names nothing and needs no
reset.
`DiaryDay` holds the 12 days and their text, with `DiaryDay.Illegible` and `DiaryDay.Scribbles` where the writing is
drawn as scribbles and `DiaryDay.FallsApart` where it starts to fall apart, and `DiaryFindDef` the line of each find's
pop-up and the days it holds.
`GameData` checks that every day is in exactly one find.
Three finds lie in the world as things a player clicks, as the lake's page does (`Diary.PickUp`):
the pile by the cave's mouth (`ThingKind.CrumpledPage`, `DiaryFind.Droppings`, day 5), the diary beside the curled-up
skeleton (`ThingKind.CaveDiary`, `DiaryFind.Book`) and the half burned page on the old campfire in the caves
(`ThingKind.CaveAshes`, `DiaryFind.Ashes`).
The pile's pop-up asks Yes or No, and No leaves the page where it lies (`Diary.Leave`).
The pile stays for everyone once its page is taken, and `Diary.Left` tells whether a player's page still lies there.
The page on the campfire is gone for a player who has taken it (`Diary.ShowsTo`), which leaves them the campfire under it.

- **Lake.** A new game floats one `ThingKind.FloatingPage` on the shore at a seeded spot (`Diary.Float`).
  Where it is now is `Diary.FloatAt`, a slow drift by the world's clock along the shore and `Diary.FloatsFrom` to
  `Diary.FloatsTo` metres in from it, so the host and every window agree on it without an update.
  It stays for the others when one player takes it.
- **Chance.** Each of a player's own gathers of a tree, a berry bush or a leaf spot (`World.Gather`), and each square
  of beach sand they dig (`Beach.Strip`), rolls `Diary.FindChance` for the find it hides (`Diary.Roll`) until the
  player has it; a worker's gathering never does.
  A tree's page lands as a `ThingKind.FallenPage` on ground to stand on `Diary.FallNear` to `Diary.FallFar` from the
  trunk, for the chopper alone; any other find comes up in its pop-up at once.
  The rolls are seeded and start again with each world.
  `Diary.Quiet` stops them: `WorldSteps.EmptyWorld` and the check session set it, since a pop-up stops its player and a
  check that gathers would stop with it.

`Diary.ShowsTo` says who sees a page lying in the world: the lake's to every player who has neither taken it nor has its
pop-up up, and a fallen one to the player whose `FallenPage` it is.
`World.CollectKnown`, which drawing and picking go through, leaves out the pages hidden from the window's player.
A page leaves no memory under fog, is not one of `World.Structures`, and takes no ground (`Thing.TakesGround`): grass
grows under it and its coming and going leaves the ground dressing alone.
A fallen page keeps its place while its player is away, and they find it there when they come back.
A building, yard or crate put over it clears it away with the stumps and bushes under it (`World.ClearGround`), so a
later chop can drop their page again.
A save is refused when a player's `FallenPage` is an id not given out yet, names a thing that is not such a page, or
names one while they have its find already (`Diary.Valid`).
A left or a right click on a page walks the player over to it, as to a loose piece (`Thing.TakenWhole`), and
`Verb.PickUp` brings up its pop-up (`Diary.PickUp`); a fallen page leaves the ground then.
`World.Occupied` holds while `DiaryFinding` is set, so the player is busy.

`FindPrompt` shows the find's line and a Take button alone, or Yes and No for the crumpled page. Esc leaves it up.
No (`Verb.LeavePage`) closes the pop-up without adding the find, so the player can come back to it.
Take (`Verb.TakePage`) turns a page, puts the find in the diary, and opens the `ReadingSheet` on the find's first day,
with the Diary left closed.
`Hotbar.StampDiaryOnFirstFind` holds back the diary's badge, which shows once the player has a find, while the day the
first find opened is open, and stamps it into the row as that day closes, so the stamp shows where the Diary is kept: it
drops in large, tilted and faint, and settles with a small bounce.
The badge shows a dot while a found day is unread (`Diary.AnyUnread`).
`DiaryPanel` lays out a `DiaryCell` for each day in order, four to a row: a torn scrap with the page's icon on it.
A found day is bright, with its place in the diary in black over the icon and a brick edge while it is not read.
A day not found is greyed out, sheet and icon, with a faint question mark.
`ReadingSheet` writes the day in Caveat on a white sheet in the page model's proportions (`PageShape.Tallness`), with
the scribble glyphs in place of what cannot be read.
From `DiaryDay.FallsApart` to the paragraph's end, `FallingApart` moves each letter further off the line than the last,
as if written in the dark.
Opening a day sends `Verb.ReadDiary`, which a guest sends whatever its copy says: the day a find just taken
opens on reaches the guest's copy only with a later update.
The goal **A success story** (`GoalId.Diary`) reads the window's own player (`World.Me`), so each player sees their
own count, and completes with all 12 days.

`PageShape` draws a page as one cupped sheet with rows of ink.
On the lake it bobs and turns at the water's level where `Diary.FloatAt` has it.
A fallen page that appears in front of its player comes down from 3.2 m over `PageShape.FallSeconds`, swinging from
side to side less and less and tipping into each swing, to land flat where it lies, and rustles as it starts.

The lake's shallows can be waded: `Terrain.Open` counts ground up to `Terrain.Wade` metres in from the shore, so
players, workers and wolves walk there, and their feet go down to the lake's bed (`Terrain.BedDepth`).
`WorldView.StandsAt` places every body on it, standing, knocked down, pinning or feeding, and a wolf sets each paw on
the bed under it.
Loose pieces and pages can land there: `WorldView` draws everything lying in the shallows on the lake's bed, except a
page, which floats, a firebug, which flies, and a pump, whose intake is built into the water.
Building keeps out of them: a building's middle keeps `Construction.ShoreRoom` back from the shore, so a large one's
footprint may still reach over the shallows, and the spots it is worked
from (`Construction.WorkSpots`) need `World.CanStandDry`: a pump's handle, a cabin's ladder, a furnace's glass blower
and bellows spots and a packing table's packer spot.

### Tools

Tools carry a `Tool` kind (axe, pickaxe, shovel, hammer, chisel, rake, mortar, net, shotgun), a `Speed` and a `Tier` in `GameTables`:

| `Tier` | Material |
| --- | --- |
| 0 | wood or stone |
| 2 | steel |

Tier 1 is unused, since there are no iron tools.

`World.BestTool` picks the fastest carried tool at or above a tier.
Recipes name the tool they need, the lowest `Tier` that will do, and whether they can be made by hand (`Hand`).
So a steel chisel does everything a stone chisel does, faster, while the anvil, tin cans and gravel need a steel hammer
and the mortar a steel chisel.
A recipe may also name the highest tier that will do (`RecipeDef.MaxTier`) with the words a player is told who has only
a harder tool (`RecipeDef.TooHard`); `RecipeDef.MadeWith` says whether an item is a tool for it, and the tool lookups
that take a recipe (`World.BestTool`, `BenchTool`, `ToolInUse`) pass over a tool that is too hard.

`GatherRules` holds every resource's rule in one table: the tool it needs (an axe for trees, a pickaxe for boulders and deposits, a shovel for stumps and bushes), one that only speeds gathering up (a rake for leaves, which take three times as long by hand), the loose piece a pickaxe chips off it, and the job it belongs to (`GatherRule.JobName`).
A job is every spot yielding the same item unless a rule names its own: stumps go with trees and sticks as wood, while bushes are apart from leaf spots.
Stone, leaves, berries and loose pieces need no tool.
A work order from the resource list (`ResourceList`, beside the worker's page) stores its gather job without a spot until the worker can find a known one.
The list starts with Pick manually, then one choice for each job workers can do above ground, with loose pieces grouped with their sources.
Clicking a picked berry bush starts the same search from the bush.
The world's things are also kept by kind (`ThingList.Of`), so a search for one kind, such as tool stations, stores or campfires, and the tick, which runs only kinds that change by themselves, pass over trees and rocks.
Searches by place, such as what a player sees and room to build, still look at every thing.
Tool stations report changes to what they hold and to their filters (`Inventory.Changed`), so the world works out which tool kinds they give out only after a change, and a waiting worker checks that rather than every station.

Every tool and its parts stay reachable, which `CheckEverythingIsReachableFromFreshStart` verifies:

- a chisel is always 2 stone away;
- a mallet is a wood part;
- neither is sellable;
- the handheld saw, the first pickaxe or a lost axe is bought with coins from berry crates.

### Crafting and stations

Hand recipes queue in `PlayerState.Crafting`, one `Queued` entry per recipe with its count, and take their inputs at once.
The first one waiting moves to `PlayerState.Making` when work on it starts and can no longer be cancelled; the rest give their materials back when taken off.
They run at base speed times the tool's speed while the player carries it, and only while the player has stood still for `World.CraftSettle` (`PlayerState.Still`).
The queue is written by `QueueJson`, since the generic list writer allocates on every world update.

The bench runs at `BenchSpeed` times the speed of the tool in its own chisel, hammer or mortar slot (`Thing.Tools`), and like the anvil only while someone works it.
At a station someone has to work, a player can start a queued batch, and a paid worker can start one from the queue or from what it produces.
Once underway, either can work the batch (`World.Hammered`).
`World.PlayersWork` allows a carried tool while a player works an active batch or starts one from the queue.
`Thing.Batch` records whether there is a batch and where it came from (`BatchFor`).
A melted glass batch is re-queued only if it took a queued order.
The packing station has no queue: whoever works it packs.

A station counts batches of one recipe at a time: `Thing.Asked` is the recipe a player queued last and `Thing.Batches` how many of it still wait; a batch leaves the count as it starts.
`Thing.Keep` is the recipe workers keep it making once those batches are done, which the player picks in the Worker assignment window; "" is Nothing, where every station starts.
`Thing.Making` is the batch in progress, as `PlayerState.Making` is by hand.
`Thing.Recipe` is worked out, not stored: the batch in progress, else `Asked` while batches of it wait, else `Keep`; with none the station stands idle.
`World.Selected` is the recipe the station shows in its slots and outlines on the board: `PickedRecipe`, then `Recipe`, then `Asked`, then the station's default recipe.
`World.PickRecipe` sets `PickedRecipe` and clears the waiting batches if the station is idle, its input and output slots are empty, and any fuel in the fuel slot fits the selected recipe.
It leaves `Keep` in place. Haulers fuel the recipe in production, and the player can empty the fuel slot whenever it holds something.
The selected recipe stays visible until a batch starts, the player queues it or the worker assignment recipe changes.
Picking Nothing in the Worker assignment window with no batches waiting leaves the recipe it produced in `Asked`.
Saves and world updates leave out an empty `Keep`, count and batch, so a tree or a rock carries none of them.
`World.QueueBatch` adds to the count. The Craft button queues against the selected recipe, so a late command cannot turn the station back after its recipe has changed.
When a caller explicitly queues a turn to another recipe, the station first turns to it:
it drops the batches that waited and moves to the acting player's backpack what the new recipe has no use for: in `Thing.Inventory` all but its inputs, and the old products even where the new recipe uses them, and in the fuel slot (`Thing.Burner`) a fuel it does not burn (`World.Stays`).
It tops up missing inputs when switching recipes. Otherwise it loads the full inputs for every batch. Each batch loads the fuel for its full duration.
It leaves `Keep` as it is.
`World.SwitchBlock` refuses that turn while a batch is in progress or while the backpack has no room for what leaves (`Inventory.Fits`).
So batches only wait for the recipe in progress when there is one, and `World.Deserialize` refuses a save where they wait for another.
`World.Unqueue` takes waiting batches off the count.
The X in a station's `ProcessRow` calls `World.CancelBatch` to discard the batch without making anything or returning what it spent.
It shows only while `World.Cancellable` holds: a batch at full progress, waiting for output room, is made and stays.
`Keep`, the waiting count and whatever is still in the slots are unchanged.
`Thing.BatchNumber` changes when a batch starts, so a late click cannot discard the next batch.
`World.SetRecipe` sets `Keep` at any time and leaves the batches that wait; it refuses only a recipe whose tool is too hard (`World.TooHardBlock`).
The station turns to it once the batch in progress and the batches that waited are done and `World.Blocked` no longer holds, as haulers carry out what the old recipe left.
A station takes inputs for the selected recipe and the kept one, and haulers carry out only what neither takes.
A station starts no batch while its slots hold something that is neither such an input nor what its recipe makes (`World.Blocked`), as when a hauler delivers after the station has turned.
What no storage takes stays in the station. A finished batch waits for room in every output slot (`RecipeDef.OutputFits`).
Each output slot takes back by hand what that recipe makes, one stack at most (`StationSlots.StationSlot`).
Every move by hand into a station's slots goes through `World.HoldCheck`, which lets in only an input of the recipe it is on or keeps to, a vessel holding a liquid input, or what the recipe makes (`World.SlotsTake`); its fuel slot takes what `World.FuelBlock` allows.
`World.SourceFor` gives out those leftovers too, so a hauler fetches an input from storage or straight from the station that made it.
Every station page shows the same `RecipeBoard` and `CraftButton` as the crafting menu. The C menu also shows a `QueueStrip` under the work.
Clicking a card selects the recipe and opens its `RecipePopup` at `RecipeDetails.Zoom` in `SidePanel.Details`, left of the panel.
A guest sees a recipe pick as they make it. The server handles the pick and any following Craft press in order.
The guest drops the temporary selection once it has an update newer than the server's reply and shakes the slots if the server found them occupied.
A station shakes the input and output slots (`ProcessRow.Shake`) when `World.PickRecipeBlocked` keeps the current recipe selected, or when `World.BatchShort` reports a shortage for the Craft button's first batch.
The Craft button is a muted green rectangle with rounded corners and a dark hammer followed by `>>`. It is twice as wide as it is tall and centered above the batch time.
It shows the waiting count and has the shortcuts to make or undo one, five or ten batches. The enlarged details show recipe information and the Recipe map shortcut.
The C menu shows progress for the selected recipe when it is the one being made.
`RecipeDetails` closes on its button, on Esc and on a left or right press anywhere else, which still goes on to what is there, so a press on another card shows that card's details.
`ThingPage.Producing` fills the Worker assignment window above its jobs with a `ProduceLine`: Nothing, then the board's recipes under their group names; the Pier's open stage offers Nothing and Boat (`PierPanel.Producing`).
At a risky station the safety warning sits above that line and all job buttons.
The dropdown shows a pick at once and goes back to `Keep` if the server has not taken it after `Net.AnswerSeconds`.
The board lists recipe cards under Materials, Tools, Containers and Food using `GameData.RecipeGroups`. `PageMemory.ClosedGroups` keeps the groups the player closed, for every board.
Its list scrolls by itself: the board hands it to `SidePanel.ShowPageRows`, and `SidePanel.Fit` gives it the room the rest of the page leaves.
The panel keeps the list's place while the page draws again after selecting a recipe.
A card shows only its product and name, its picture faded while `World.HasToolFor` or the backpack falls short; `RecipePopup` shows the recipe name, lists what a batch takes, one line each, and says where the tool is.
Each row grows to fit its tallest card, including a wrapped name, with the text and icons centered vertically.
A station's tool slots are drawn in the Tools window, which follows the panel (`StationPanel.ToolSlots`).
`ToolsWindow` stands level with the page under the panel's title and opens rolled up: a roll of the blue board with an
arrow and "Tools" written up its side.
A click on the roll unrolls it (`ToolsWindow.Unrolled`): the roll moves left and the board appears behind it, with the
tools still in their places.
At the end the roll flattens into the board's left edge, which keeps the arrow and the word.
Each new page rolls it up again (`ToolsWindow.RollUp`).

The Recipe map badge on the bottom bar opens `RecipeMap` over the running game.
`UiKit.LinkRecipeMap` lets Alt-click on an item slot or recipe card look up its item through `RecipeMap.OpenAt` without
running the slot's usual action, including adding or removing a filter entry.
A station's fuel or tool slot links to the item it pictures even when that slot is empty.
A building or item link in the Goal Log uses the same entry point with the game still paused.
Closing the map returns to the panel or goal details underneath.
`PlayerControl.Update` moves nobody while it shows.
`MapDiscovery.Of` gives each entry one of three `MapState`s.
It is made when `World.Had` knows its item or `World.Reached` records its building.
Otherwise it is not made yet when the chain of something the player can see holds it, and undiscovered when none does.
A chain is the entry and, followed all the way down, its build cost, recipe ingredients, fuels and plainest tool, or the
`From` and `Also` items of its source.
The player sees every building, since the build menu lists them all, and every recipe made by hand, from a new game.
They also see what a built station makes, what their backpack holds, what a goal in the Goal Log names, and what is
gathered from things the settlement remembers, things in sight it does not remember such as firebugs, and explored
beach sand.
`MapDiscovery.ReadSeen` reads what the settlement has seen once, as the map opens, so what is first seen while it
is open shows the next time it opens.
`RecipeMap.Place` lays out each category's chain from left to right. The first item made from another goes on its line
and the rest go on lines below. When a recipe takes a spare root in the same category as a second ingredient, the
first column can hold that root beside the product, and the main ingredient connects from above.
`MapBuilding` attaches each building to the material it costs most, including the staged costs of a mine. When
materials tie, the first one listed is used. Marking a mine reveals its plan without marking it as built.
`MapTree` draws arrows to the products and highlights those connected to the chosen card.
A `MapNode` draws a filled icon slot for a made item, a faded slot with a greyed picture for one not made yet, and a
question mark in a dashed slot for an undiscovered one.
`MapItemLink` also hides undiscovered names and icons in the Item tree, chips, thumbnails and tooltips.
Undiscovered entries can still be found on the main map, but neither their details nor their Item trees open until discovery. The details panel shares the dashed badge.
Chips below a discovered card link to the required tool and extra ingredients or construction materials. A click on a chip scrolls to its item
and lights it briefly (`MapNode.Light`). A click on a card highlights it and shows its details in a vertical panel to
the right of the map. The panel's button leaves the map through `SidePanel.ShowRecipe`.
Alt-click on a discovered item's card, chip or detail thumbnail opens its Item tree within the same board.
`RecipeItemUse.Of` reads each recipe's inputs, accepted tools, fixed station tools and fuels to find direct uses only.
`ItemTree` groups recipe products under Fuel, Ingredient and Tool branches. It omits empty branches and shows a
product under each role the selected item plays in that recipe. The same tree branches to buildings that primarily
cost that material and lists the item's direct actions. Packing is not listed. `GatherRules` gives the gathering
actions one name for each kind of work. Digging up stumps, bushes, nettles and beach sand shares **Dig up things.**
Digging a hole stays a separate action because it yields nothing. Surface deposits use **Mine ores**, the mine face uses **Excavating a mine**, and fitting the frame uses **Building a mine**.
`GameData.MapEntryOf` resolves every container fill to its base entry, so every fill of a bottle links to **Bottle**.
`ItemTreeActions` uses the vessel table to give Bottle and Steel bucket the same **Transport liquids** action.
Liquids list **Drink** or **Food** based on what their filled vessels provide, not how to fill them.
Water also lists watering farm plots and saplings.
Crates and barrels list their uses, not opening or placing. The branch column centers vertically with the root,
so a single result needs no bend in its line.
**Weapon** marks the tools that can strike wolves, including Torch and Steel bucket.
Mortar and pestle appears only as a tool for its recipes.
A station's Recipes branch reads the recipes assigned to it.
Clicking a card returns to its place in the main map. Alt-clicking it opens its own item tree.
The Back button restores the main map at its previous selection and scroll position.

Each recipe names its `Group` (`RecipeGroup`: tools, materials, containers or food), which the recipe boards list it under.
`SaveState.Obtained` holds every item the settlement has gathered, grown, bought or started with; with what it made, which is among `SaveState.Milestones`, those are the items the recipe map shows as known (`World.Had`).
Everything such an item is made of is known with it (`GameData.EndsUpIn`), so no ingredient looks unmade beside its product: a new settlement's steel axe and bottle make their whole chains known. A filled vessel also makes the liquid it holds known.
Plumbing records the liquid when it reaches storage, and drawing liquid into a vessel also records it.
A save written before `Obtained` existed loads with it empty, so a raw resource it made nothing of shows as not made until it is gathered again.
`GameData.MadeFrom` gives the item another is made out of: its recipe's first input, or the first `From` of its entry in `GameData.Sources` when no recipe makes it.
`GameData.MapRows` names the map's rows and the items their chains start from, and `GameData.ValidateMap` checks that every item with its own map entry is on the map once.

#### Tool slots

`BuildingDef.ToolSlots` names the tool slots a station has (`Thing.Tools`), each with the tool it takes
(`ToolSlotRule`): a chisel, a hammer and a mortar at the bench, a mortar at the cooking table (`cooktable`), a steel hammer at
the anvil, and a steel chisel and a steel hammer at the weapon station.
`GameData` checks that a station has a slot for each tool its recipes need, taking the plainest one any of them asks for.
`World.SlotBlock` refuses a tool of the slot's kind below its tier, both for `World.SlotTool` and for a move by hand.
A recipe that needs a tool at such a station runs at the speed of the fastest of the slotted tool and those carried by players working there (`World.StationTool`).
Worked only by its crew, it runs with the slotted tool and waits when there is none.
At the cooking table it runs only while someone works it (`World.Worked(Thing)`).
The mortar's recipes and dough (`RecipeDef.Worked`) are worked, while jam and stew cook unattended and their worker only hauls.

#### Fuel

A recipe's `Fuels` list what it can burn. The fuel slot (`Thing.Burner`) holds the waiting stack.
`StationFuel` lights the first unit when stocked, then burns Wood for 5 seconds, Charcoal for 10 or Coal for 15.
`Thing.BurningFuel` and `Thing.Burn` keep the current fuel and seconds remaining across saves and guest updates.
The fire runs between batches and without heat or ingredients. An unfinished batch waits in place if the fire dies.
Craft loads enough whole pieces to cover each batch from a cold start, even with time or stock left. It fills an empty slot with the first listed fuel that can cover one batch, falling back to a partial supply when needed.
Changing recipes returns incompatible spare fuel to the player within reach. An incompatible fire shakes the fuel slot and delays the switch until that unit burns out.

- The fuel slot holds one kind at a time. `World.FuelOf` identifies compatible stock for the current recipe.
- `World.FuelFits` takes what the station's recipe burns, or with no recipe what any of its recipes burns.
- `World.BatchCost` lists materials only.
- Haulers bring fuel only while a batch is under way or its inputs are ready, as stocked fuel burns even at an idle station. They keep the burner topped up with what it holds, fill an empty one with the first listed fuel storage gives out, and carry a fuel the recipe cannot burn back to storage (`Worker.Fueling`).

The canning station (`cannery`) seals meat stew or jam and a `tin_can` into a canned good over fuel.

#### Anvil

An anvil only progresses while someone hammers it: a player standing within `World.WorkReach` (1 m) of its edge without walking or gathering (`World.AtStation`), or a paid assigned worker hammering at the station.
Its recipes need a steel hammer, slotted or carried by a player working it, and run at its speed.
It hammers a steel bar into a steel part or two steel sheets, and a tin bar into two tin sheets.
The containers are made of sheets.
A smith stays with a running batch and fetches the next load once it is done.

#### Furnaces, steel and glass

The Beehive coke oven (`beehive_coke_oven`) has a fixed recipe. Coal at the steps is the recipe input and the oven has no separate fuel slot.
**Load hatch** walks the player to the loading stand if needed and starts their load. **Work** brings a worker to the same stand. **Haul** stocks the input and takes finished Coke.
Each completed load spends four Coal and starts an ordinary station batch for three Coke in 24 seconds.
Haulers bring Coal to the steps. They collect or return Coke at the bottom window on the next side of the oven.
Choosing the Coke slot walks the player to the same window. A secondary press takes half, rounded up.
One operator opens the iron door, draws the Coke out with a rake and closes the door in three seconds.
The output stays in the oven until the stroke finishes. Walking away or interrupting the haul leaves the stock in place.
The saved and networked `CokeOvenRaking` tracks the operator, amount and progress separately from the batch.
A returning player can finish the stroke on a new peer unless someone else has claimed the window in their absence.
The saved and networked `CokeOvenLoading` tracks progress and identifies the loader for animation.
Placement reserves a radius of 2.24 m for the dome, door and steps. The loading stand lies 2.47 m from the center. The operator at the bottom window stands clear of the door swing.
The loader lifts the pan from the second step, climbs six steps with both hands on the grips, tips it over the hatch and backs down.
The whole action takes six seconds at normal work speed. The 24-second batch starts at the pour.
Four pieces of Coal slide off in turn. Each tumbles into the oven even if the loader leaves after the pour.
A manual load belongs to the saved player who started it, even when they return with a new network peer ID.
When an earlier oven save puts a loader inside the enlarged dome, the loader resumes at the new steps if clear.
Other walkers inside the dome move to open ground at its edge. Loading a save leaves nearby buildings in place.
The first loading tick can include the guest's arrival at the steps. Movement after that interrupts the load.
Before the pour, an absent loader's progress waits for them. Starting a fresh load from the steps clears the paused attempt.
Leaving before the pour leaves the Coal at the steps. Once tipped in, the batch no longer needs an operator.
An ordinary worker has about a 1 in 500 chance per load. The draw is keyed to the oven and batch attempt, so a reload preserves it.
A fall loses the worker and that load. The worker drops the pan, catches the rim and pitches through the hatch as sparks flare.
A Skilled worker skips the risk, and the player can load safely.

`Construction.PlanKnown` keeps the plan off the Plans page and refuses direct placement until the schematic progression grants it.
The Industrial coke furnace shows the molds on the shared recipe board. A mold's card and details count steel in the backpack, input slot, falling load and pot.
The refill icon above the input loads the pot independently of the mold. The bucket above the recipe shows the steel remaining in the pot out of 18 bars.
The progress bar under Craft shows only melting. The marked temperature dial sits beside the casting bar, which is visible as soon as the page opens.
The fuel row counts down the current Coke, with the time left above a shrinking bar. Other crafting stations use the same display for the fuel in use.
The Industrial coke furnace takes any number of Steel bars up to the pot's capacity of 18.
The operator loads up to six whole ingots per lift. Each drops directly from the loading pan into the open pot.
The first ingot over the rim commits that lift. The bars leave stock and finish falling even if the operator leaves. Extra stock waits in the slot.
The pot heats over 14 seconds to the steel line, then takes 2 seconds to melt a load. Each Coke supplies 60 seconds of fire.
The fire takes another Coke only while the pot holds steel or a casting needs remelting. If the fire dies, the pot cools over 14 seconds and the steel needs reheating.

Players and workers approach the loading pan and tap separately. Both ends of the tray stay accessible to carriers.
The server keeps the pot's contents, heat, remaining fire and melt time between pours. It sends those values and the current `CastingRun` with the furnace.
Holding Craft or Space walks to the tap and opens it. The server measures when the player releases the same control. A release before the flow starts cancels the pour.
An operator who leaves closes the tap. Steel already released finishes falling. The green zone in `PourGauge` marks a complete fill.
A short pour traps only the bars that left the pot. An overpour leaves the full casting intact and spends one surplus bar on Steel waste.
`SteelFlow` times the gate, the channel, the fall into the mold and the overflow. The gate finishes the current bar as it slides shut.
A spill reports nearby burns through `WorkerSafety.Report` when it hits the ground. The operator flinches but stays braced at the tap. A pot with just enough steel cannot overflow.
Ordinary workers can stop early or late. Skilled workers stop in the green zone and avoid refill burns.
After the pour cools, the same operator takes the mold lever and tips the casting onto the tray.
If interrupted before the casting slides free, the lever waits for an operator. Once the casting starts sliding it finishes the trip.
The saved stroke and casting travel together in `CastingRun` and the furnace progress. Only a short pour needs remelting.
`CastingReturn` pauses progress while the player or worker walks around the mold. Each trip takes one broken piece to the loading pan.
The first piece stays on the pan while the operator goes back for the second. An interrupted carry saves the pickup spot in `CastingRun`.
The operator tips both pieces back into the pot with the same pan used for whole ingots.
Each ingot clinks when the falling bar reaches the steel inside the pot. The pour sounds while steel flows. The overflow sounds at the rim. A splash and sizzle accompany the burn at ground level.

A `CastingPattern` in `GameData.Castings` describes the Steel bars required for one mold and the part it produces.
A mold with a heavy part emits one world object on the tray in front of the mold, using `HeavyLoad.Of` for its load and dimensions.
A mold with an inventory part puts one unit of the pattern's item in the furnace's output slots.
The furnace shows the selected mold on the bed, including while heating. The selected pattern stays fixed during pouring, tipping and remelting.
Changing molds keeps any other finished inventory parts in the process row’s side slots.
A Steel beam on the tray blocks every mold until the carriers take it away.

Both coke buildings use the Metalworking book as their schematic. `Mines` calls `Schematics.ReachTimberLimit` when the face reaches 20 m or a loaded mine has already reached that depth.
`SchematicGoal` supplies the book, its reveal milestone and the first build or recipe to show after reading. That first step's milestone completes the goal.
`TradeDef.SchematicGoal` ties the Town listing to the same goal. Show in Schematics opens the closest Trading post and scrolls to that book's listing.
Buy the book tracks the Town order, Read the book appears on delivery, and Build a Beehive coke oven appears after a player reads the carried copy.
Use a schematic book from the backpack or hotbar to read it and record a settlement milestone used by its plans.

The stone furnace smelts ore over coal or charcoal, and cooks and makes charcoal over wood, coal or charcoal.
The reinforced furnace (`reinforced`) burns coal only.
Its walking footprint extends 1.75 m behind the chamber center to cover the bellows.
The bellows footprint turns with the furnace, leaving room to approach the bellows 2.1 m behind center and the glass blower's work spot 1.7 m in front.
Placement requires dry, open ground for the bellows and keeps solid objects clear of both work spots when the furnace or an adjacent building goes up.
A walkable yard or straw bed can reach a work spot if it stays outside the bellows footprint.

Steel recipes consume iron bars and coal.
Steel only progresses while the heat is at or above the clear bar (`World.SteelHeat`, shown as 1450 °C through `World.Celsius`).
A cold batch pauses while the fire burns at the usual rate. It resumes once hot and fueled.
Once an active crew has the forge hot, it never falls below the bar while they are on duty.
A manual bellows stroke adds 145 °C for either recipe.
Space or Pump on a selected furnace routes the player to its bellows when out of reach, then presses once.
`InteractionApproach` walks to the working spot and calls the requested action once, here and at a water pump.
Movement input or a change of selection cancels the walk.
Pressing Craft for one batch at a station someone has to work walks the player the same way to `World.WorkSpot`.
`WorkSpotPull` starts the same walk at a worker's pace (`World.WorkerSpeed`) for a player idle for half a second who `World.Reaches` a station whose page is open, while `World.PlayersWork` holds there and the work spot is free.
`World.WorkSpotOccupied` checks for a worker working at the station or another player in working reach.
At a glass furnace, the player counts at the glass blower's spot only when it is their closest work spot.
A player unconscious from heat or cold cannot work either end of the furnace.
Input or a newly occupied work spot stops the walk at once. It resumes after the spot is free and the player is idle for another half second, except at a glass furnace's bellows.
The walk tries an unreachable spot again after the page closes, the player leaves its range, or the spot becomes occupied.

`GlassBlowing` runs a glass batch in the same station slots.
The Glass blowing pipe slot accepts exactly one steel pipe, which stays stackable outside the slot.
One player or worker works from each end of the furnace.
The glass blower faces the furnace and aims the pipe at the glowing center of the chamber.
A still player within 1 m of `GlassBlowing.BlowStand` counts as the blower, while the bellows take one within half a metre of theirs.
Once a player is the blower, their window walks them onto the spot after `WorkSpotPull.Delay` without input, with any selection, so the pipe reaches the fire.
At the rear a player pumps manually or a worker keeps the heat near 1,450 °C.
No progress is made with either operator missing or outside the working range.
Cooling below 1,300 °C leaves the fire running at the same rate.
After more than half a second above 1,600 °C, a batch loses its sand, keeps the pipe and retries with fresh materials when the furnace is ready.
The server sends the glass blower's id, overheat time and batch result to each view.
The view uses those values to pose the hands and mouth, set the jar on success or drop the molten glass on failure.

### Taking buildings down

`Construction.Dismantle` removes a building in reach and puts its cost, a supplied mine's materials and everything its boxes hold into the backpack, and the rest into a recovery box where it stood.
`Construction.DismantleBlock` keeps up a cabin someone shelters in and a trading post with a cart out.

The building plans' last cell (`PlansPanel`, named `remove`) sets `ClickMode.Remove`, the remove selector.
`Construction.RemovalAt` finds a `Removal` target under the pointer.
On the surface it picks a building first, then a gravel path tile (`GravelPaths.TileUnder`).
Underground it picks a visible steel pipe.
For a target within reach (`Construction.InReach`), `RemovalMark.Update` marks the model or tile in red.
A click runs `Construction.Remove` at once.
Right-click switches between the surface and underground.
Esc exits.

### Mountain stairs

A Mountain stairs plan places a survey marker at reachable dry ground on a valley rock face or snaps to the upper tread.
The player turns the segment in 15° increments. Placement samples the rock beneath the centre and both edges so the stairs follow the slope.
A turn of up to 45° joins the preceding segment. Its first treads change shape to meet the full width of the previous tread.
Marking is free. The panel shows the three stages with the same `StageTrack` as a mine. Players and workers share progress while trimming the rock with a pickaxe and fitting the steps with a hammer.
In between, the site accepts `MountainStairMaterials` from the player’s backpack or a worker hauling from output-enabled storage. Builders and haulers reach a joined site from the preceding upper tread. Both jobs end when the steps open.

`MountainStairSegment` defines the footprint and height at every tread. Each segment runs 7 m and rises 2.2 m in sixteen steps.
`Landing` and `LandingHeight` give the centre and height of the upper edge for connecting a destination.
`MountainStairs` supplies the completed treads to `WalkingSurfaces` for player movement, worker routes and boot placement.
`TerrainView` trims rock below the treads and blends the edge into the hillside.
`MountainStairProp` builds a masonry support that follows the ground and a guard rail on the downhill side.
The placement preview and the marked site show that same model as a translucent overlay, including any turn from the preceding tread.
The survey, trimming progress and direction of the turn save and travel with the segment.

### Volcano crater

The volcano crater and the approach below it are within the starting Valley claim.
The first marker stands on open ground in the western foothills, clear of the coal mine.
The route climbs the valley face in three traverses with two switchbacks. Its 26 Mountain stairs segments rise 57.2 m.
`VolcanoCrater` shapes the unworked rock independently of the stair cuts. The survey preview shows the next flight and trimming cuts only that segment.
The connected segments can cut deeper into the steep face above the foothills. The rock behind a mine or den ends at the back of its outcrop.
The dry floor and the terrain share the same contour, with a break in the rim level with the last landing.
The crater forms a bowl under open sky, with a broken crest, gullies in the inner walls and gentler slopes below its rim. Players and loaded workers use the same stairs and floor in both directions.
The overhead camera looks down more steeply around the approach and crater. A silhouette shows the player through cliff rock when it blocks the view.
Overhead clicks on the crater floor use its height for ground targeting and placement previews.
Two deposits where the inner walls meet the floor hold 12 Sulfur each. Players gather the yellow crusts by hand, leaving exposed rock as the crusts are spent.
The host owns the remaining stock.

A Sulfur quarry cuts a lower working floor into the crater. The round terraces surround three working positions. Twin ramps rise between timber retaining walls to a pallet just outside the cut.
The terrain and sunlight use the same cut. Footing and the overhead pointer follow the planks above the rock. Taking down the quarry restores the crater floor.
Each miner equips a pickaxe through the tool station rules and works a separate part of the exposed inner face.
A round has a strike, a lift and a walk up the ramps with the Sulfur in hand. The pallet receives one Sulfur after the worker unloads, regardless of the two hand deposits' stock.
Miners collect a load when the pallet fills. Haulers can pick up smaller quantities from the same pile.
Both deliver through the ordinary hauling rules for accepting stations and storage.
Quarry workers approaching from the valley enter the first stair from its apron to stay clear of the steep cut beside the treads.
The quarry, its stock, the crew's orders and any Sulfur already in hand are saved with other world objects and workers.
Loading resumes a miner's unfinished round from the saved assignment and timer, including the walk from the face to the pallet.
The Black powder recipe draws Sulfur from the same item stack whether it came from a hand deposit or the quarry.
`Queued.SulfurPaidBatches` counts the waiting hand batches of Black powder that paid for Sulfur. An earlier queue has zero.
Hand work starts the oldest batch first. Canceling removes the newest waiting batches first and returns Sulfur for the ones that paid for it.
A bench charges its ingredients when a batch starts, so earlier work can finish and waiting orders check their slots for Sulfur.

### Gravel paths

The Gravel recipe (`gravel`, a steel hammer at the bench) makes 10 gravel from 1 stone.
The Stone bricks recipe (`stone_brick`, a steel chisel at the bench) makes 2 stone bricks and 1 gravel from 1 stone.
The recipe map hangs each item under the first ingredient of its main recipe, and its details show any extra product or
other recipe that makes it. The chisel cuts successively dressed faces on a bench blank as the batch advances.
The last face leaves the shape used for a finished brick, and the mark the chisel aims for belongs to the visible face.
Each hammer blow on it plays `mine_ore`, the recipe's own sound (`RecipeDef.Sound`), in place of the bench's knock.
The gravel path is a building plan (`ThingKind.GravelPath`, 4 gravel) but never a thing: `Construction.Build` hands it
to `World.GravelPaths` (`src/paths/GravelPaths.cs`), which keeps the laid tiles.
A tile is a map tile, centred on whole coordinates like a building, saved as its place in the map's rows in
`SaveState.GravelPaths`.
`GravelPaths` keeps one flag a tile beside that list and brings the flags in step whenever another list takes its place:
a new game, a load, or a guest's update that brings other tiles.
The tiles have an update entry of their own (`EntryKey.Paths`), so only an update that lays or takes up a tile carries
them.
`GravelPaths.Revision` moves only when the tiles change.

- `GravelPaths.Block` refuses a tile only on water or cliffs, on a tile already laid, on a tile where a resource stands,
  with or without anything left on it (not a loose piece, a stump or a plain bush), out of the 5 tiles a building may
  be placed in, and without the gravel.
  Buildings and yards do not count either way, and `Construction.PlacementBlock` never looks at tiles.
- `GravelPaths.Lay` clears a stump or plain bush off the tile (`World.ClearTile`).
- `GravelPaths.TakeUp` (`Verb.TakeUpPath`) gives the cost back through `Construction.GiveBack`, which `Dismantle` also
  uses: into the backpack, the rest into a recovery box.

`GravelOutline.Distance` is the one definition of where gravel lies: within `GravelOutline.HalfWidth` (0.375 m) of the
paths' middle lines.
Those are each laid tile's middle, a line between the middles of tiles side by side, and a line between two tiles corner
to corner, whatever lies on the tiles between them; four tiles in a square count whole.
So a turn's inside corner is cut on the slant and a staircase of tiles has straight slanted edges.
`GravelPaths.Covers` reads it for the simulation and `GravelPathView` for the picture, so walkers are faster exactly
where gravel is drawn.
Workers step `GameData.GravelSpeed` (1.2) times as far in `World.Walk` when they stand on gravel, and
`PlayerControl.Walk` moves the player the same way; routes are found as before.
Wolves can catch a player running on gravel.

`GravelPathView` (`src/paths/display/GravelPathView.cs`) keeps a map of 8 texels a tile holding how far inside the
gravel's edge each spot is, a half at the edge.
It redraws only the tiles within two of one laid or taken up, when `Revision` moves.
The valley floor, the mainland beach and the raised sand island draw the same gravel photoscan where the map
passes a half.
Taller stones reach a little further. The plants' shader shrinks plants there to nothing.
The scan is the models' `Scan.Gravel` at the same size, so the gravel heap, the plan's ghost (`GravelPathShape`) and the
ground match.

### Steel pipes

`World.SteelPipes` keeps the underground pipe tiles apart from things on the ground and gravel paths.
`SaveState.SteelPipes` records each occupied tile's place in the map's rows, pipe shape, rotation in radians and insulation.
`SaveState.PipeRepairs` keeps the remaining work for each burst tile and travels in a separate network entry.
Older pipe tiles load as intact and uninsulated.
The tiles have a network update entry of their own (`EntryKey.Pipes`), so the guest receives them on joining and when
they change.
`SteelPipes.ConnectionMask` marks tiles that share a side and have pipe ends pointing toward each other.
A straight has two opposite openings, a tee has three, and a cross has one on all four sides.
An L-shaped elbow has two openings on adjacent sides.
Pipes that only touch at a corner are separate.
Each quarter-turn rotates the available openings.
The underground view darkens the surface and exposes an earth bed 0.9 m below grade.
Blueprint-blue lines mark the trench edges, pipes and inlets.
A pipe and its vertical inlet turn blue for water or red for jam, even at zero pressure.
Ground remains visible under people standing over the trench.
The Layer button below the left side of the status bar switches the view between the surface and underground.
In the underground view, a click opens the laid pipe's page (`PipePanel`).
Placement and removal project the pointer onto the bed.
Inspection tests each tube and riser so bare ground between junction arms stays unselectable.
A vertical pipe joins each building with plumbing to its inlet tile.
A pipe under an unfitted building has a short riser, with a dotted guide from its top to grade.
When buildings share an inlet tile, the riser reaches the highest connection on that tile.
An inlet tile without a pipe has only the dotted guide.
A pump or a building in `Plumbing.HasPlumbing` attaches to the pipe under its center.
The building's Plumbing slot accepts ten steel pipes to install its plumbing.
Explored ground remembers the building's visible plumbing when it leaves sight.
Space or Pump on a selected water pump walks the player to the bank-side handle if needed, then presses once.
The pump's intake supplies water below the ice without any open ice holes.
A worker finishes a round at the end of each pump stroke, then checks whether a higher-priority job is ready.
A pump stroke holds pressure while the handle moves.
Once it stops, pressure falls by ten percentage points per second.
The simulation integrates flow over each tick, including the moment pressure reaches zero.
The pressure dial shows the pump's flow from 0 to 5 L/s, with half-liter ticks.
`Plumbing` finds connected groups whenever the pipe layout changes.
Each running pump fills its own pipe first, then the connected pipes outward from it, up to one liter per tile.
Connected buildings share the remaining water evenly.
When a tank or recipe fills, its excess goes to other buildings that can take water.
When pumps stop supplying water, consumers can still draw the water left in the pipes.
Each pipe's liquid is saved and sent to guests separately from its shape, rotation and insulation.
Taking out a pipe spills the liquid it held, while the two sides keep theirs.
Building a link between lines that contain different liquids is refused.
`SteelPipes.BurstWetPipes` checks for uninsulated pipes holding water during winter before plumbing runs and after it moves liquids.
A burst spills the section's water, removes its connections and highlights the pipe orange in the underground view. A broken-pipe marker points out the tile underground and at the surface within sight.
Empty, insulated and jam-filled sections stay intact.
The crafting bench weaves two Cotton into one Cloth and combines it with two more Cotton and one Nettle rope for four Pipe insulation.
The Insulated pipe plan costs one Pipe insulation and one Steel pipe for a new section. An upgrade spends only the insulation.
An upgrade changes the existing tile in place. It keeps the rotation, connections, liquid, burst and Repair progress.
Insulation meets across matching pipe ends, including elbows and branches. Upgrading or removing a section also updates the wrap on its neighbors.
A worker must still finish repairing a burst section before it can refill. Taking up a section returns its Steel pipe.
The bank-side pump supplies the same network when the lake is frozen. Shutting a farm's irrigation valve stops its sprinkler demand, so the line below it can still fill and burst.
Repair duty uses the damaged pipe's map index as its target. A worker fetches a hammer and digs beside the tile, crouches to fix the exposed section, then backfills the hole.
A cabin blocks the ground above its pipes, so workers open the ground next to its ladder. The same repair progress drives the excavation and poses on the host, for guests and after loading.
The excavation follows the ends that match on neighboring tiles. It shows adjoining pipes entering the soil even where a burst has stopped flow between them.
Backfilling completes the repair and restores connections, provided the joined lines can share their liquid. Taking up the pipe also removes its Repair duties.
The save includes insulation and unfinished repairs. A version 58 build could read those saves under its older schema and drop the new fields on its next save.
To prepare a version 58 slot after merging, back it up and change only the top-level `Version` to `74` on a disposable copy.
Leave `SteelPipes`, `PipeWater`, `PipeJam`, `LakeIceHoles` and worker jobs as saved. The new fields default to intact, uninsulated pipes and no pipe Repair duties.
Verify the copy on a headless server before replacing the slot and keep the original backup.
`World.PipeReading` reports a tile's standing liquid and the highest available flow rate in L/s from connected pumps or barrels.
A barrel supplies 1 L/s plus 0.1 L/s per liter it holds, filling its pipe line even without a receiver.
A supply barrel keeps its liquid in the line rather than taking it back when the barrel empties.
When a lake pump is off, barrels balance at the difference in their rates.
Whole-liter transfer stops when two barrels are within one liter.
Only a cannery set to can jam draws jam from a pipe.
A connection keeps fractions in `Thing.PipedWaterRemainder` or `Thing.PipedJamRemainder`.
A receiver keeps a fraction until it can store a whole liter. A supply barrel can also leave part of a liter at its outlet.
An open farm valve sends each sprinkler's share straight into the soil reserve, fractions included. Water beyond its capacity runs off.
A closed farm valve removes only that receiver from the water share. Its inlet and the connected pipes can still fill and feed other receivers.
The measurements stay separate, even when a building is moved from one line to another.
A cooking table requests water for the next queued batch, or batch of what it produces.
A batch already being worked has spent its water.
A farm with plumbing takes its share in every crop stage.
The sprinklers top up the 10 L soil reserve and use any excess.
`Thing.ReceivingWater` switches the spray on for each tick that delivers water, including standing water from the pipes.
The spray stops as soon as delivery stops.
Growing crops continue to draw on the soil reserve.
`Construction` snaps the Steel piping plan to tile centers and lays it in the pipe layer.
In pipe placement, R turns the plan a quarter turn and T cycles its shape.
Left-click lays the pipe.
Right-click takes up the pipe under the pointer, even after the backpack runs out of pipes.
The underground remove selector also takes up a pipe within reach (`Verb.TakeUpPipe`).
The plan's materials return to the backpack or go in a recovery box through `Construction.GiveBack`.

### Storage, filters and automation

Inventories are slot grids with stacks of 64.
Tools, packed crates, bottles and lanterns take a slot each everywhere.
The layout is saved and synchronized: removing one stack never shifts unrelated slots.
Sort is the only action that packs and regroups stacks.
Item totals change only through `Inventory` methods, which keep them in line with the stacks.
Stacks are rebuilt from totals once, where the two can disagree: when a save loads, since one edited by hand can hold both.
A window's copy takes totals and stacks together from the server, so it does not rebuild.

The player moves items in and out of storage and stations within `World.ItemReach` (15 m, `World.Reaches`); gathering needs `World.Near`'s 3.2 m, and working a station and pumping need 1 m from its edge (`World.AtStation`).

Input rule for every item slot, in the backpack, storage and stations alike (`SlotInput`):

- LMB picks up the slot's stack onto the cursor, a held stack; RMB picks up half of it.
  RMB on a carried lantern opens the lantern instead.
- With a stack held, LMB puts it down on the slot clicked and RMB puts down one; what does not fit stays held.
  On another item's slot in the same inventory the two swap; back on its own slot LMB lets go of it.
- A held stack lands by the rules of where it is put: each slot sends its own command, the one its Shift- or Ctrl-click sends, with the mark "from held stack" (`World.FromHeldStack`, `Command.Held`, `ItemMoves.PutDown`).
  A station's input slot sends `LoadInput`, a fuel slot `LoadFuel`, a mine's input slot `SupplyMine`, a tool slot `SlotTool`, a crate's contents `MoveInCrate`, and storage `TransferSlot` or `Transfer`.
  The server runs a marked command only when the held stack lies where the command takes from, and on no more than it holds.
  A slot that refuses shakes (`ItemSlot.Shake`), and the stack stays held.
- Shift-click moves the stack clicked to the other inventory open, and Ctrl-click all of that item.
- Right-clicking open ground uses the selected hotbar item (`PlayerControl.UseSelected`): food and drink are taken (`Hotbar.TakeSelected`), and a weapon is swung at the pointer through the same `PlayerControl.Strike` that Space uses.
  Right-clicking a resource starts gathering, and holding the button on a placed crate or barrel starts picking it up.
  A hotbar slot's tooltip names what each mouse button does for that item, such as Equip for a tool or Eat for food.
  The Recipe map shortcut is named Recipe map, and a packed crate lists its goods without a prefix.
- A double click uses an item in the backpack or on the hotbar (`PagePanel.UseFromBag`, `Hotbar`): eats, drinks, lights or stows a torch, opens a crate as storage or selects a tool (`Hotbar.SelectTool`): on its hotbar slot, or in hand (`World.SelectInHand`, `PlayerState.InHand`) with no slot selected.
  On a slot with a use, a single click waits `SlotInput.DoubleClickMs` (200 ms) before it picks up. Food, bottles and torches allow `SlotInput.UseDoubleClickMs` (400 ms) in either inventory.
- A slot acts when the button comes up over it, as a plain button does, so a page that draws itself again never takes the slot away under a press; let go of anywhere else, it does nothing.
- A held stack put on a hotbar slot binds that exact backpack stack (`Inventory.Slot.Hotbar`, `World.BindHeld`), which the backpack rims; the binding goes with the stack and follows it into a stack it merges with (`Inventory.Slot.Empty`, `MoveSlotTo`, `Sort`).
  `PlayerState.HotbarSlots` holds plans, and items a slot waits for until `World.BindWaitingHotbars` binds the first stack of one to come in; `World.HotbarItem` and `HotbarStack` read a slot.
  A stack spent to nothing (`Inventory.Remove`, unlike a move out) notes its slot in `Inventory.UsedUp`, and the slot waits for its item again, so it binds the next stack at once.
  Ctrl batches from the backpack drawer and Store all carry the mark "spares only" (`World.FromSpares`, `Command.Spares`, `Inventory.SparesOnly`), which leaves bound stacks behind.
  Pouring from vessels with Ctrl includes hotbar-bound vessels and preserves their bindings.
- Esc, a click on open ground or on the interface anywhere but an item slot, or closing the side panel lets go of the held stack (`HeldCursor`).
- A held crate, barrel, lantern or building plan over open ground goes into placement, and back to the cursor over the interface (`PlayerControl.PlaceHeld`).
- A held stack put on storage clicked in the world goes into it; an item only selected on the hotbar never does.
- Bulk buttons and recipe batch actions say what they move.

A held stack never leaves its slot until it is put down (`Inventory.Slot.Held`, `HeldBy`).
Totals still count it, but `Inventory.Remove`, `TransferTo` and `Has` take only units nobody holds, so other players, workers and haulers cannot take it, and a station holding one starts no batch (`World.Stocked`).
Another player who tries is told so (`World.HeldByAnother`).
The server keeps only the slot each player's held stack lies in (`PlayerState.HeldSlot`), and builds the `PlayerState.HeldStack` a window shows from it each time it sends the player (`World.ShareHeldStacks`).
It lets go of the stack when the player is down, walks out of reach of the building it lies in, or leaves, and when its crate is put down or sold; a load starts with nothing held.

A worker's hands (`Worker.Bag`) work like a crate: `Worker.BagStack` (12) items in all, one stack or up to twelve kinds, for every load.
A barrel or a packed crate fills them alone, one at a time (`Inventory.CarriedBy`).
The one tool a worker holds lies in `Worker.ToolSlot`, which `Worker.Tool` names.
Both are boxes a player in reach of the worker (`World.Reaches`) picks up from and puts into as with a building's slots: anything goes into the hands, only a tool into the tool slot.

#### Chests

Chests have separate item allowlists for input and output.
A debug chest in a playtest save sets the inventory's `UnlimitedSlots` and adds a spare cell whenever the last one fills.
Its input and output filters start empty. Players can move supplies by hand or enable worker access in the filter window.
Storage with a filter window has `Inventory.Gated` set: there an empty list lets nothing through and `Inventory.Everything`, shown as an "A" cell, lets every item through.
`Inventory.Filter` keeps `Everything` alone in its row.
`World.Add` gives a chest and tool station an empty input list and `Everything` as output (`Inventory.GateNew`), and a pile, barrel and trading post empty lists; every crate's contents get the chest's lists when made (`World.NewCrate`), packed or not.
Any other box, such as a station's slots or a worker's hands, is not gated, and lets anything through its empty lists.
Automated deposits go to the nearest place that asks for the item, then to the nearest storage taking everything (`World.DepositFor`).
A load nothing takes goes back to the nearest building whose output filter lets it out, up to one stack of it (`TakeBack`, which `World` holds): storage by the output filter set on it (`Inventory.AllowsWithdrawal`), and a building with output slots by what it outputs, worked out from the building rather than stored (`TakeBack.Outbox`): a station its recipe's product, a farm plot its harvest and Organic waste, a packing station crates of its good.
A station's slots hold inputs and leftovers of other recipes as well as its product, so a stored output filter there would also stop haulers carrying the leftovers out.
With no taker found, a worker looks again every `JobListSeconds` (`Worker.LookAgain`) rather than every tick.
With none, the load stays in hand while the worker does only the jobs that need no hands: the job table's `JobDef.Hands` says which jobs carry loads (`World.NeedsHands`).
Asking for it are a chest, pile, placed crate or trading post whose input filter names it, a packing station packing it, a station whose recipe takes it as an input or burns it, a farm plot short of it for a sowing and a mine site short of it.
`World.Intake` gives each kind of place's one answer to which of its boxes takes a carried item now, and how many of it.
Automated withdrawals respect output filters.
Manual transfers ignore those filters.
A filter is a `FilterList`: its entries in the order they were named, each once, which the filter window's rows show.
The window's item list runs in `GameData.ListOrder`, with crates of goods after the items in their goods' order.
`GameData.Create` works `ListOrder` out once: what is gathered, grown or bought comes first, then materials, tools, containers and food, by the recipe that makes each item.
An item no recipe makes goes with the item it comes out of, so water goes with the empty bottle; a steel bucket or barrel at any fill stands with the empty one (`Item.KindOf`), and a part-drunk bottle with the full one.
In each group fewer making steps come first, and recipe map order breaks ties.
Making steps count the longest way through a recipe's inputs, or the items a source comes out of and also takes, from items that take no other item, such as wood.
Gathered water used to grow wheat adds no making steps.

#### Piles

Piles (`pile`) are 3×3 yards (`Construction.IsZone`, `ZoneSize`) that do not block walking.
`Construction.Snap` puts a new yard on the grid of the nearest yard within reach, and `ZoneBlock` lets yards touch but not overlap.

A pile takes part in automation like a chest.
Its input and output filters name the same one `World.PileEntry`: an item, a kind of crate (`World.MixedCrate` for crates of mixed goods), or a vessel's liquid for every fill of that vessel holding some, apart from the empty vessel.
A pile with none named takes nothing from workers.
The player sets it on an empty pile through `SetFilter`, or `World.PileFilters` sets it on a tick from the first resource put in by hand.
A pile's filter never holds `Inventory.Everything`.
It stays when the pile empties, and `SetFilter` and `ClearFilters` refuse to change it while the pile holds anything.
`HoldBlock` refuses any other resource, including for manual transfers.
`World.PileTitle` gives the panel and the hover label for a pile in sight the same title, using its resource name or **Compost**.

#### Compost

`World.SetCompost` turns only an empty pile with no filter into compost.
A compost pile (`Thing.Compost`) instead takes `Compostable` items (leaves, grass, Organic waste and anything with `food`) and gives `fertilizer`.
It turns `CompostBatch` of them into one fertilizer each in-game hour. Empty jam bottles remain in the pile.
It keeps the player's filters rather than setting its own, and `Thing.SkipFood` keeps workers from delivering food to it.
`DepositFor` ranks compost last for food, so harvests and berries go to storage first.
Only compost piles show a raised plank border around the pallets, even when empty.
Fog keeps the last seen border without keeping the pile's inventory.

#### Crates

A wood crate holds `CrateCapacity` (12) units.
A picked-up crate becomes an `Item` object found by its key, such as `crate#17`, whose `Contents` hold its goods; an empty one is the stackable item `crate`.
The object travels inside the box that holds it, in a save or an update alike.
`World.MoveInCrate` moves items between a packed crate in the backpack and the backpack; emptied, it becomes a plain `crate` in the same cell (`Inventory.Unpack`), as it does when the firebugs packed in it all die.
Filters name the kind of crate by its good (`World.CrateOf`), worked out from the crate's goods (`World.PackedGood`): routing hands the crate object to `Inventory.Accepts` and `Inventory.Wants` along with its key.
A crate of mixed goods stands under `World.MixedCrate`, which only a pile's filter can name.
A pile of crates holds crates of one good, or crates of mixed goods.
A placed crate takes part in automation like a chest, and its filters stay with its contents while it is packed.
No worker carries a crate into one, and its filters name none (`World.Nests`).

#### Packing station

A packing station (`packer`, `src/packing/Packing.cs`) packs the good in `Thing.Packs` into crates, anything a crate holds but crates and coins.
Its inventory applies the usual station limit to each input, the chosen good and empty crates.
Tools each take their own storage slot, with room for up to `CrateCapacity` tools.
`Thing.Output` holds the crate being packed.
Player transfers and worker deliveries use the same input limit.
Any excess already in a save can still be used or removed.
While worked like an anvil, it moves one item every `PackSeconds` into that crate, opening an empty crate for the first.
A full crate, or one of another good after the choice changes, waits in the output.

- Haul carries the crate to `DepositFor` and takes the station's leftovers to storage.
  It brings the chosen good and empty crates up to their input limits (`PackerHaul`).
  A batch is one crate.
- `DepositFor` counts the station as storage for its good, ranked with explicit filters, and accepts deliveries until the chosen good reaches its input limit (`World.PackingRoom`).
- A crate packed full is a round of the Produce job.

Putting a packed crate into a placed crate asks for confirmation.
If confirmed, it ends the run in a black hole with a reload or main-menu choice.

#### Tool station

A tool station (`toolstation`) holds tools, buckets and bottles in `World.ToolSlots` (4) slots. A jam bottle hangs on the same peg but is not offered for water jobs.
Its rack hangs whatever each slot holds.

### Workers

Workers are tracked individually.
`HireOffers` in `GameTables` gives each hiring tier its own downpayment and daily wage. Each worker keeps the wage they were hired on (`Worker.Wage`).
The current Motivated pace is 1.25 times Base for walking and active work.
The worker page reserves two rows for the carrying slots, and the grid shows the current `Inventory.ShownSlots`.

#### Jobs

The kinds of work are `JobKind`, each with an id in saves and commands (`JobKinds.Id`), and one table holds each job's title, hint, whether a round of it is a unit of the place's work, whether it carries loads in the worker's hands, the tools it takes and what it does (`World.Def`, `JobDef`).
A place offers some of them (`World.Jobs`), such as Produce and Haul at a crafting bench.
A job that several kinds of place offer is a class in `src/jobs/` that `World` holds: `Hauling`, `Gathering` and `Crafting`.
A place with its own way of doing it extends it in its feature's folder: every place that offers Haul has a `PlaceHaul`, the lake gathers through `WaterGathering` and a packing station is worked through `PackCraft`.

- Haul at a chest or placed crate carries out and fills it by its filters ([hauling](#hauling)).
- Stock brings tools from storage to a tool station.
- Tend fetches what a compost pile's filters take from storage and carries its fertilizer out.
- Deliveries runs price errands and carries the trading post's mail, other than coins, to storage.
- Net fishing rows a docked boat to set or lift a Nettle fish net, then carries the catch to storage.

A worker's list (`Worker.Jobs`) holds entries in order: a job at one place (`Duty`), or a haul group (`HaulGroup`) holding hauls.
`Worker.Duties` goes through every job in it, the hauls of each group included, without allocating.
`World.SetDuty` adds a job at the end of the list or drops it wherever it is, and `World.HasDuty` asks for one.

`World.WorkJobs` reads the list from the top each time: the first entry with something to do is kept to (`Worker.InHand`) for one round, then the list is read again.
The job in hand is `Worker.Assignment` and `Worker.Doing`.

- a delivery ends the round of a job that carries (`World.Deliver`);
- a crafted batch, a furnace batch at the bellows, a crate packed full, a piece mined, a harvest, a mine building stage and a fishing trip end it for the jobs the table marks, counted by the place (`Thing.Rounds`, `Worker.Mark`).

A job with nothing to do sets the status to what it lacks.
With none to do the worker sits at the nearest campfire as at lunch (`World.Idle`, `BreakSeats.Rest`), or with no campfire waits at the nearest trading post, shows the first job's status and reads the list again every `JobListSeconds`, or at once when the list changes.
A tool none of their jobs uses goes back to a tool station first (`World.JobUses`).
The simulation marks jobs blocked when a worker finds nothing to do, cannot reach their work, is on strike or a player is holding their whole load.
Lunch, ferry travel and medical leave are off-shift for the lists.
The work update carries the blocked flag alongside the worker's pose. The simulation calculates it again after loading.

`World.MoveJob` moves an entry from one `JobSpot` to another: a place in the list, or a place among a group's hauls.
Only a haul goes into a group, and a group moves with its hauls.
`World.AddHaulGroup` adds an empty group, and `RemoveHaulGroup` puts its hauls in its place as jobs of their own.
A haul group counts as one job, and its next carry is picked across all its places.
A command names the entry it moves (`World.JobKey`), so a move sent before the list changed is dropped rather than moving another entry.

On a worker's page `JobList` draws the list and turns a row dragged by its `JobGrip` into a `MoveJob`; each row shows what its place is set to make (`JobList.Made`).
The worker page and crew overview show haul groups while the worker has at least one Haul job, either on its own or in a group.

#### Hauling

A haul job carries one load at a time (`Hauling.Haul`).
Each kind of place offers its carries through its own `PlaceHaul` (`StationHaul`, `PackerHaul`, `FarmHaul`, `MineHaul`, `StoreHaul`, and `BarrelHaul`, which offers none), and the best is the hauler's plan (`Worker.Plan`, a `Carry`) until the load is picked up:

1. an input or the fuel slot holding less than one batch, and fuel the recipe does not burn, which leaves the slot;
2. an output that is full, or anything another recipe left in the slots;
3. the input or fuel covering the fewest batches;
4. the output holding the most.

Inputs and fuel fill to a stack (`Inventory.SlotRoom`); a farm plot's slots hold one sowing (`Farms.SowRoom`) and a mine site what it lacks.
A load of an item the recipe takes both as an input and as fuel is shared between the two slots as a batch uses them (`World.FuelSplit`).
Spare seed in a plot's output that no storage takes stacks up in the plot's own seed slot.
A load carried out of a place is as much as the place taking it has room for (`PlaceHaul.Taker`), and is sized again at pickup (`Hauling.Takes`), so none is left in hand when the place filled meanwhile.

A chest's or placed crate's hauler carries out what its output filter lets go to the nearest place asking for it (`World.AskerFor`), then fills it with what its input filter names (`StoreHaul.FillSource`, never for `Everything`); every such carry comes under the first rule.
Storage that asks for an item never passes it to other storage asking for it, nor takes it from one, so two never trade it back and forth.

#### Gathering and the bellows

A gatherer works at the player's pace, `World.GatherYield` pieces a cycle, until their hands are full (`Worker.Loading`), then delivers.
A gatherer whose spot is spent moves the duty to the nearest spot of the same job in `SaveState.Remembered` that still holds something (`World.NextSpot`): seen by any player, even if now under fog, never under black fog.
Spots that need a tool count only while the worker can get one (`World.CanWork`), and loose pieces come only after every other spot; a gatherer with no tool to be had for their spot goes to the nearest spot they can work at once (`World.OtherSpot`).
Woodcutters skip trees that have yet to become adults.
A woodcutter who fells a tree cuts its fallen trunk into Logs, then splits its grounded Logs, without waiting for a player to see them. When a shovel is available, they dig up that tree's stump before moving to another tree.
A worker carries one tool, so going between a tree and a stump takes a walk to a tool station to swap.
With none known they say so once, carry off what they hold and go on to their other jobs.
A worker with no duties sits at the nearest campfire, or with none waits at the nearest trading post.

Only one worker ever pumps a reinforced furnace: the bellows job has nothing to do while another worker has it in hand (`World.Pump`).
It also has nothing to do while the furnace neither works nor holds a batch to make, so a worker with both jobs hauls then.
A worker on Glass blower goes to the front only for the glass recipe, and leaves the pipe to a player standing there.
A glass worker who stops says what is missing or what is in the way.

#### Worker tools

A worker without the tool a job needs walks to the nearest station holding one, takes the best (`Worker.Tool`), and gathers at that tool's speed.
With none available they wait, show what they need and say it once in a message at the top of the screen.

`World.ReturnTool` walks a tool the job in hand has no use for, or any tool at dusk, back to the nearest station with room.
With no station the worker keeps it.
A dismissed worker's tool goes into their recovery box.

#### Schedule

At the `LunchHour` in `GameData` workers break for one in-game hour.
`BreakSeats` reserves the nearest available campfire seats, with up to six seats per fire.
It seats workers with nothing to do the same way at any hour; their ground groups gather round the nearest campfire rather than where they stand.
A worker who sat in the last tick keeps their seat while they still have nothing to do, so the crew still sitting when lunch ends stays put.
A campfire burns its wood as usual while workers sit at it; once it has none left, a worker sitting in one of its seats keeps it burning at `KindledBurn`, one second (`BreakSeats.Kindle`), and it dies down within that second once they leave.
A blocked walk releases its seat, and the worker remembers seats they could not reach until nobody is on a break any more, lunch or idle, or until the number of buildings that block walking changes (`BreakSeats.Prepare`), when every seat is tried again.
Workers on the ground keep their seats when the crew changes, unless they take a vacancy by a fire.
Workers without a fire seat sit on open ground in groups of up to three and face the center of their group.
When a worker cannot reach a group, they sit near where they stopped if there is room, or wait standing.

`CampfireMusic` rolls once when an idle worker sits in a campfire seat, and keeps the result until the idle visit ends.
If the fire is missing any instruments, there is a 25% chance of bringing one, with each missing instrument equally likely.
A campfire holds at most one guitar, one harmonica and one drum.
A listener who stays seated does not roll when a musician leaves.
Each instrumentalist at an incomplete trio's fire waits two to three seconds after a solo clip ends before the next,
and before the first one after sitting down.
Solo clips play 0.8 dB above the music volume, and guitar clips 6.6 dB above it.
When a fire has all three instruments, one worker on each plays one randomly picked song and its other idle workers nod.
After the song, each of the three plays solo clips as at an incomplete fire, with no second song until the fire no longer
has all three instruments.
Lunch and ground seats do not take part. Songs, solos and visit rolls travel in the live network update, not in saves.
The guitarist supports the neck from underneath, curls their fingers onto the fretboard and arcs the strumming hand
away from the body at either end of a stroke.

As dusk begins (`GameData.DuskStarts`, a tenth of a day before night) each worker puts their tool back and takes the
ferry to Town (`World.TownTrip`, [The ferry to Town](#the-ferry-to-town)).
At dawn they come back on it and walk to their jobs; a runner off for prices rides there and back.
A worker with no way to the ferry stays where they are, with the status `World.CutOff`, and the ferry leaves without them.
A worker walking to the ferry can still be handed things (`World.Reaches`), and one on the morning ferry in counts as on duty (`World.OnDuty`).
What a dismissed worker carried is left by the nearest trading post when they are in Town, aboard or wading (`World.Fire`).

Assignments and carried items are kept throughout.
A crew at lunch or signed out does not hold the forge at the clear bar or hammer an anvil, and cannot run price errands.
An errand already under way finishes first.

#### Medical leave

At dusk, `MedicalLeave` grants a full day in Town for every 10 percentage points of `Worker.HealthLost`, regardless of what caused the injury.
A worker with 70% health at dusk on Day 1 takes Days 2, 3 and 4 off and can take the ferry back at dawn on Day 5.
An injury that first qualifies after the shift is counted at dawn. Minor injuries heal overnight.
If the worker is still trying to reach Town at dawn, the return day moves back to allow all full days of recovery in Town.
At dawn on the return day the worker goes back to full health and can board the ferry back to the valley.
Their normal daily wage is due throughout. The worker keeps their jobs in order and takes them up again after coming ashore.
They can neither work nor start a price errand while on medical leave. A runner who has gone for prices brings them back after recovering.
The crew card and the worker page show the expected day back. `Worker.MedicalLeaveReturnDay` travels with the worker in saves and network updates.

#### Worker safety

A machine calls `WorkerSafety.RegisterWarning` when its world is set up, including in each window's copy.
Its `WorkerSafetyWarning` gives two short sentences, one naming the risk and one saying what a Skilled operator prevents.
`ThingPage` shows that warning at the top of the Worker assignment window as soon as the player uses the hard hat button.
`JobRow` labels the risky station's production job Work on the assignment window, crew card and worker page.

The machine decides when an incident happens, checking the operator's tier before applying its specific risk.
It calls `WorkerSafety.Report` once on the server with the cause as a sentence, the point where it happened, its operator when there is one, the machine's animation cue and positional sound, and any `WorkerSafetyInjury` entries.
Include one injury per affected worker, whether they are operating the machine or passing by.
Use `Recoil` for a blow without blood or `Blood` for a bloody impact with an optional fatal wound.
Use `WorkerSafetyInjury.Lost` when a worker dies where a body cannot be recovered.
Other fatal injuries leave the body with any belongings in a recovery box beside it.
A worker killed during another worker's job skips their turn even if they were in the crew at the start of that tick.
Surviving injuries change worker health and follow the ordinary medical leave rules.
An incident can also report a fault with nobody hurt, such as a defective product. The machine owns its product, player hazards and lasting changes to the station.

Every connected window gets a reliable, one-off message. The sound plays from the incident's position and fades by distance.
A machine's view can handle `WorldView.WorkerSafetyIncidentShown` to show its own motion or particles within surface sight.
Match the station kind and cue, and use the event's position and operator ID if the world update showing the injury or death has yet to arrive.
Use the ordinary world updates for any lasting mark or machine state that a later guest should see.
The one-off feedback stays out of saves. Health, medical leave, bodies and recovery boxes use the existing save and update paths.
The staged Anvil fault belongs to the Worker safety showcase.

### Trading and economy

Prices, wages and demand follow the rules in [ECONOMY.md](ECONOMY.md).

#### Market

The market accepts any packed crate.
`Market.Goods` lists every good Town trades with its price: a `Sells` entry for one it takes, a `Buys` lot for one it sells.
The game gathers them into `Market.Sells` and `Market.Buys` when it starts.
Goods outside `Market.Sells` are donated: they pay nothing and leave demand alone.
An empty crate in the market, left when the firebugs packed in it die, is donated as well and pays nothing, not even its crate price.
The returning cart names them.
A sale pays for every unit of its contents at the pre-sale price, plus the crates.

`Market.Buys` lists what Town sells and in what lot, as the [README price sheet](../README.md#price-sheet) shows.

#### Demand and prices

In `Market.Sells` each good's first `Steady` units sold keep the full price, and each crate's worth past them takes `Drop` off it.
A sale lowers the price only after it is paid.
A day restores what selling `Daily` units takes (`World.Demand`, which runs above 1 by the steady amount).
Buying costs a fixed 1.25× the base price.

#### Carts and coins

An order's cart is a traveller like a worker (`TradeOrder`, `Carts`): a courier pulls it from the trading post to the
ferry, rides to Town and back, and pulls it home, where `World.Arrive` settles the order.
It rolls where someone with their hands full could walk (`LedgeRule.HandsFull`), so it takes a Pier's stairs.
A trade takes as long as that takes. `Carts.SecondsLeft` estimates what is left for the market's road strip.
A cart with no way through waits and says so once (`Carts.NoWay`).
Purchases settle on return into the trading post's market output (`Thing.Output`), with overflow in a box beside it.

The trading post's input filter names the crates it asks for, or holds `Inventory.Everything` for every kind of crate it buys.
`DepositFor` treats a post as storage only for an item its filter takes, so workers deliver those crates there when it is the nearest storage asking for them; with `Everything` it ranks with storage taking everything.
With `Thing.AutoSell` set, the cart leaves on its own once every market slot holds a crate and a cart is free.
Sale coins land in the trading post's wage slot (`Thing.Wages`, coins only), whose coin stack (`Inventory.CoinStack`) is `Inventory.UnlimitedCoins`, so the bank has no limit.
Dawn wages, settled strikes and hiring payments draw on every wage slot before the payer's backpack; purchases come from the backpack only.

#### Price sheet

The price sheet stays open beside the trading post while the player ships, hires or edits filters.
The side panel sets its position after building the selected tab and price sheet, so its frame fits both when switching tabs.
Tools, Goods and Schematics open and close separately, and their open state lasts across page redraws.
A market entry with `TradeDef.SchematicGoal` appears in Schematics once that goal is active or completed.
`World.CanBuy` checks the goal both for the price sheet and when the server accepts a purchase.
Schematics use the same Town cart and market output as other purchases.
The price sheet shows `SaveState.Prices`, a snapshot of sale prices.
It is taken when a cart returns, or when a worker on the trading post's deliveries job comes back from a price errand (`Worker.Errand`).
Trades always use the live price, so the sheet can be out of date.

### Tunnel workers

The tunnel's work stages share progress across their workers.
Two workers with pickaxes can dig the utility tunnel, five with shovels can clear rubble, and five with steel hammers can line it.
Each stage takes three worker-days of actual work at the face, with walking, deliveries and breaks outside that time.
Masons work on separate bricks along both side walls. Each finishes the hammer swing before walking to the next brick.
The work stands advance as the face moves. A player with a pickaxe can hold right mouse on the rock face to dig
the utility tunnel alongside the crew. Each worker steps into reach, plants their feet for the pickaxe swing, and
strikes their own part of the face with the same rock chips, dust, sparks and sound as the player.
Timed construction at a tunnel, mine or Pier uses the same progress bar, with one builder's total working days above it.
The stage panel shows one hat per available crew place and identifies the assigned workers on hover.
During placement the cliff carries the outline of the planned entrance.
Once marked, either the entrance rock or the survey sign opens the Tunnel panel.
During rigging, **Haul** workers fetch available charges and carry each to its own empty wall spot.
The player can still supply a spot by hand and lights the common fuse when the last charge is in.
The interior uses the cave's dark surroundings and overhead cutaway around the player. All cave and tunnel mouths show the same sunlit view outdoors in either camera, bounded by each opening and dimming with the sun.
Worker headlamps switch on at the tunnel mouth and stay lit while the worker walks, waits, shovels or carries stone inside. The Badlands tunnel mouth and the natural cave
mouth are ten metres apart and each leads back to its own passage.

The charges go off 90 milliseconds apart. Each blast blocks a stretch of the widened passage. Shovelling reopens the floor from the valley end.
At the Badlands mouth the last two rubble slopes meet. Workers uncover daylight above the bank before the floor opens.
The site offers one **Clear** assignment. Shovelers work side by side and throw stone onto small piles behind their
positions. They finish their current stroke before leaving the face to carry stone.
They keep both hands on the shovel as they step up between strokes. Carriers prefer a full load, reserve it and
approach their piles from different sides. Equipped workers shovel whenever there is no load for them. Each new batch
stays where it was dug while workers carry earlier batches. A lone worker alternates between shovelling and carrying.
Each combined hour of shovelling produces 64 stone, and the stage's last part-hour its share of that. Carriers take up to 12 stone at a time to a chest, pile or placed
crate that accepts it, even after reassignment. They use storage on their side of the rubble until the passage opens.
Another tunnel worker can retrieve rubble left in a recovery box when its carrier leaves.
One worker at a time goes for each box (`Worker.TunnelBox`).
While no worker in the crew holds a steel shovel, the clearers say they need one rather than wait for rubble.
The supply stage waits until the crew has cleared the full length, finished its last shovel stroke and delivered
its last load.

Workers on Haul bring stone bricks and sand to the site, and a player can deliver them directly.
Water can be poured from vessels or delivered through the site's installed plumbing.
The site consumes the full order once any held supply stacks are released, then stops accepting deliveries.
The masons spread across two rows at the work face so all five have room to swing their hammers.
When the lining is complete, the site's tunnel work and Haul jobs come off every worker (`World.DropJob`).

### Mines

A mine (`src/mines/`, `Mine` in `GameTables`) is marked free and snaps to `Cliff.MineSpot`, between the cliff's two deposits.
The marked site opens a starter passage. The surrounding cliff and outcrop continue to block movement.
Delivering `Mine.Materials` moves it to `MineStage.Supplied`. A player or worker with a hammer fits the frame in `StageWorkdays` and opens it.

`MinePassage` measures depth inward from the mouth and distance across the passage from its centreline.
`At`, `Depth` and `Across` convert between mine coordinates and the valley map. `Contains` follows the widening entrance and stops at `OpenLength`.
`Face` gives the centre of the rock face. The floor is level with the valley, so players and workers walk across the mouth on the same map.
Like the utility tunnel, the mine switches to an underground view as soon as the player crosses its mouth.
The overhead view takes off the roof and leaves the broken rim of the far wall. First person shows the whole passage and its arched ceiling.
The rock walls have cave-like recesses outside the walkable floor. Excavation reveals them in place as the face advances.
The passage uses the same daylight through the mouth as the utility tunnel. Stepping outside restores the valley view.

Players and up to `Mine.Workers` assigned miners work the same face with pickaxes.
`Mines.AdvanceFace` advances it by `MinePassage.AdvancePerStone` per piece, up to the rock limit, and puts that stone into the mine output when excavating fresh rock.
`MineOre` gives each cliff a fixed total of 1,200 units, with two 64-unit surface deposits and eight 134-unit deposits inside the mine.
In each inland iron or coal mine, the two deepest deposits hold the other ore. The first cliffs of each ore keep all eight deposits of their surface ore.
The nearer iron cliff supplies the bars for the first mine frame, reinforced furnace, anvil and steel batch through the existing smelting recipes.
Two surface deposits at each cliff preserve access before the frame is fitted.
An advancing face exposes each interior deposit at a fixed depth and puts no ore into the stone output.
A player works the deposit with a pickaxe from inside the passage. A worker assigned to Gather goes through the entrance, works the deposit and carries its ore to accepting storage.
If an object blocks the centre of the passage beside the deposit, the worker looks for another clear stance within pickaxe reach inside the same mine.
`MineOre.MaximumRecoverableAt` gives the survey the original mine reserve by item at a `Cliff`. Exposed deposits retain their ore, including when an older inland mine exposed the cliff's original ore in a deep layer. The report counts the original reserve of each deposit even after it is spent. Surface ore and loose pieces are outside that reserve.
A surface deposit's loose chips come out of its supply.
The host saves and sends `Thing.MineExcavated`, partial face work in `Thing.Progress`, and each exposed deposit's remaining ore and `Thing.MineDepositOf`.
Spent deposits keep their records. A fully excavated passage with no ore left is exhausted.
Workers use different places across the face, visibly step forward as it recedes, then walk out through the mouth when carrying stone.
The mine stops advancing when stone output is full and reports once if there is nowhere to take it.
The fitted frame drops Build duties and keeps Haul and Mine. `MinePanel` lights the hard hats for workers at the face.

The open mine uses its former frame-material inventory for Supply. A miner takes Wood at the doorway,
carries it in their normal load slot, and pauses to seat the timber post. The view matches the miner's hands to the post as it turns upright. The mine spends the Wood and sets the installed timber support bit when fitting finishes.
The Timber support building plan snaps to exposed support points in the player's mine. The player walks to the same fitting stand as a miner and seats the post with the same animation.
The host saves and sends the player's fitting progress. It checks the stand and materials before spending one Wood from the backpack and setting the support bit at the end of the motion. The crew waits while a player is fitting the support it needs.
The passage is safe for the first 5 m. Work safely stops before opening a section at 5, 10 or 15 m until its support is fitted,
and stops at 20 m for steel. Missing earlier timber must be fitted when returning from Dig without supports.
When work advances the face to 20 m, `Mines.AdvanceFace` calls `Schematics.ReachTimberLimit` to reveal Steel supports and unlock the Metalworking book.
The player orders shared heavy transport from a cast Steel beam by choosing the mine as its destination.
The two carriers set the beam down in Supply aligned to the passage.
Building placement keeps the carry approach clear as soon as the mine is marked.
If something already blocks the usual drop or its approach, a delivery can use another spot that the carriers can reach with the beam and leave from toward the passage. The physical beam's saved position also identifies it in Supply.
A miner and a second available worker lift the beam, carry it through the portal and spend three seconds fitting it at the next steel support point.
The Steel support plan snaps to that point and lets the player take the miner’s end of the beam. The same heavy carry handles lifting, movement and fitting.
A save during a carry leaves the beam at the saved position. A miner can resume the carry or the player can choose the plan again.
The 3.2 m cast beam crosses the 2.86 m passage, with both ends embedded in the rock.
During fitting the host advances the beam’s `Progress` in seconds and moves the carriers to opposite walls.
Both windows draw the lift, the press against the posts and the hammer blows from that time.
Cancelling or loading clears the fitting time and leaves the beam where both carriers can pick it up.
`MineSteelSupports.FirstSupportFitted` fires once on the host and the saved milestone completes Steel supports.

Dig past the timber limit still requires supports, and permits timber at 20 and 25 m. Dig without supports skips fitting timber.
`Mines.SectionOpened` fires on the host when the first piece of rock is taken from a new 5 m section.
It supplies the mine, the section's starting depth, the chance from `MineSupports.CollapseChance` and the miner if a worker opened it.
An unsupported section has a 30% chance, while a timber-supported section at or beyond 20 m has a 5% chance.
`MineCaveIns` rolls this chance on the host. A cave-in closes the new section and destroys the nearest installed support.
The new rubble face lies halfway between the destroyed support and the next intact support or the portal.
With no installed supports it lies halfway from the start of the new section to the portal.
`MinePassage.Length` subtracts `Thing.MineRubble` from the deepest excavated ground. Ore records keep their IDs and amounts while covered, including spent deposits.
The fall moves players off the closed floor, including players signed out in the passage.
`WorkerSafety.Report` kills every worker on that floor regardless of duty and sends the positional impact cue.
`MineCaveIns.Buried` hides bodies, recovery boxes and Steel beams and blocks access until the crew clears their spot.
The `mine_cave_in` sound starts with loose gravel. `MineCaveInView` uses the preceding fatal hits to show workers bracing where they stood.
Stones strike their hard hats and the workers fall. The overhead camera follows the advancing rubble back to the player's new position.
`MinePassageView` keeps the rock face at the excavated depth. The roof breaks up in sections and the closest support tips as the rock comes down.
Small stones fall first, followed by larger blocks that settle in layers along the closed passage.
Each block keeps its place until a shovel clears that layer. A second collapse adds to the pile and loading a save shows the same settled rocks.
The mine returns to Work safely at once. `Thing.MineLastIncidentDay` drives the entrance board and its text in the mine panel.
The shovel clears one quarter-metre layer at a time without mining the same stone twice. Clearing uses the same support gates and `Mines.SectionOpened` risk as excavation.
Progress saved within either kind of section does not emit the signal again. Reopening a section that has since collapsed can emit it again.

An open mine saves and sends its safety setting, installed supports, rubble and last incident day. A worker carries the risky-wage flag through the day,
even after leaving the mine or returning it to Work safely. Any worker inside while either unsafe setting is active earns double
their full wage, accounted for in dawn payment or strike debt and the previous day's profit.

### The ferry to Town

`Ferries` runs the ferries and everyone's trips on them. A ferry is named by where it lands (`FerryState.Id`): a
finished Pier's id, or `Ferries.Shore` for the one off the open shore, which exists only while there is no Pier.
`Ferries.Muster` keeps that so on every tick and before anyone picks a ferry. A ferry whose Pier is gone leaves those
aboard, and those between it and the landing, in Town to come on another ferry, and those walking to it start over
(`Ferries.Strand`). A price runner left in Town that way comes back with the prices.

A landing (`FerryLanding`) has a gate, where travellers wait and step back onto ground they can walk, and the spot the
tip of the ramp rests on. At a Pier the tip rests on the end of the finger. Off the open shore it stops
`FerryLanding.StandOff` metres short of the low-tide edge, at the clear stretch nearest the oldest trading post
(`Ferries.Fix`).
A ferry sails along a lane (`FerryLane`): straight off the landing, then a bend onto the valley's line out to sea that
keeps clear of the sand island.

A ferry's round (`FerryLeg`):

| Leg | What happens |
| --- | --- |
| Away | Out of view. It waits for a call, or for `Ferries.TownSeconds` when it brings someone back from Town. |
| Inbound | It enters its lane as far out as no player sees it appear and slows toward the landing, creeping in over the shallows of the open shore. |
| Landed | The ramp comes down. Those due off start `ShoreGap` seconds apart off the open shore, one at a time. At a Pier they start `PierGap` seconds apart in pairs, side by side in two rows (`FerryPlan.Abreast`). Then those at the gate board the same way. It casts off once nobody is left to wait for. |
| Outbound | The ramp goes up and it sails out of view. Those staying in Town get off there, and a cart or a runner stays aboard for the way back. |

A traveller (`ITraveller`: a `Worker` or a `TradeOrder`) is at a stage of a trip (`Passage`).
`Ferries.Depart` and `Ferries.ComeBack` pick the ferry that gets them there soonest, counting the walk, the wait and
those already aboard, and `Ferries.Advance` moves them on.
Between the gate and their place aboard they follow `FerryWay`, on no ground the walk search knows: a wade and a hop
onto the ramp's tip off the open shore, then the ramp and the deck.
The first workers aboard take `FerryPlan.DeckSpots` and the rest a seat in the cabin, out of sight (`Ferries.Hides`).
Carts take `FerryPlan.CartSpots`, two a ferry.

A rider stands on a boat's floor as the hull floats on the waves at the game's time (`BoatHullPlan.FloatingPose`), and through a step aboard or ashore their feet
rise over the side on the way between the shore and that floor (`Boats.RiderFeet`, `Boats.StepHeight`), which the view
draws the step by. Every window draws the hull at the server's own place and heading and its crew at the server's time,
so they sit where the game has them.

Rowing boats and ferries keep clear of each other: a sailing ferry stops short of a hull in its way, a boat cannot row
into a ferry, and nobody leaves a boat where a ferry lands (`Ferries.Blocks`, `Ferries.LandsAt`).
A hull gliding from the slip stops only for a ferry lying at the Pier's end.

Ferries are saved in `SaveState.Ferries` and travel in update entries of their own (`EntryKey.Ferry`).
`FerryView` draws each on the sea at the tide's level with its ramp resting on its landing, and places riders on the
deck and ramp as drawn. `WaterMask` keeps the water from being drawn over the deck, as it keeps it out of a rowing boat:
an unseen sheet over the hull's opening marks what lies under it (`water_mask.gdshader`), and the water's shader skips it. A worker hops between the ramp's tip and the water (`ActorAction.Hop`) and splashes as they land.

### Wading

`World.WaterDepth` gives the metres of water over the ground at a point: the lake, a Badlands river or the sea at this
tide (`Beach.Depth`), and none on built decking.
`Wading.Pace` turns it into the share of their pace a walker keeps, from all of it at the edge to half knee-deep
(`Wading.KneeDeep`). Players, workers, carts and wolves on the move are slowed alike; a wolf's leap is not.
A chasing wolf matches its player's pace on dry ground (`World.DryPlayerSpeed`) and is then slowed by the water it wades
itself, so in the same water it closes on them as fast as on dry ground.
`ActorState.Wade` eases the same share into the pose (`ActorAnimation.Waded`): the body rocks, the feet land wider and
free arms come out. From half way to knee-deep a jog or run is drawn as a walk (`ActorAnimation.InWater`).

### Fish schools

Schools start in the freshwater lake and the sea, from near the shore to the waters on the way to the sand island.
A player wading near a school sends the fish away from the player. They spread slightly as they turn, then follow a curve through the same body of water to their new spot.
The old spot becomes open water as soon as the fish leave. The new spot becomes fishable when they regroup and stays there until disturbed again.
The server shares and saves each school's route and departure time. The window follows that route as the world clock advances.

`FishSchools.Target` takes a world point and the tackle's reach in metres, then tests the acting player's access on foot at the lake or sea shore, from a finished Pier or from a rowboat seat.
In winter, the lake's fish shadows show through the ice and casts land only at points within an open ice hole.
It checks the sea at the current tide and refuses the deck itself as a water target.
A missing target means the cast is invalid. A reachable target with no school is open water and gets no bite.
`FishSchools.WaterAt` checks which body of water covers a point, and `FishSchools.SchoolAt` finds the school containing a point in that water.
School exhaustion and replenishment remain open design choices.

### Rod fishing

Town sells the Fishing rod by the unit. A delivered rod has its own inventory key, so its loaded lures and snapped line follow it through a move or save.
Digging ground, digging up an object, and gathering from a leaf spot each give the player a chance to find a worm.
Right-clicking a carried rod opens the Lure slot. It takes one stack of worms or live firebugs, and a player can return the stack to the backpack before loading a different lure.
`FishingRod.MoveLure` moves the lures without changing a firebug's expiry time. `FishingRod.CastAt` uses one loaded lure when `FishSchools.Target` accepts the cast, including into open water.
Aiming onto solid ice keeps the lure. When ice holes start closing at dawn, the server clears the casts and reel animations at the lake.
The bite shows **Reel in** and the time remaining.
Reeling during the bite window gives one Raw fish, from either the lake or sea.
Reeling a larger fish starts a brief fight and commits the snapped line to the rod. Reeling before the bite or missing the bite leaves no catch.
`FishingRod.Restring` takes one Nettle fish line from the backpack and clears the rod's snapped line. The bench makes five line from one Nettle rope.
The server checks access, the selected rod and the bite window. Updates carry the cast point, start time, lure and bite deadline, and the backpack update carries the rod's line.
`FishingRodView` uses the shared start time to draw the hand lifting, the rod flicking forward and the bobber and lure arcing to the selected point. The line runs from the rod tip to the bobber throughout the cast.
On a successful reel the host adds the Raw fish to the backpack and shares a `FishingCatch` with its point and start time. The handle turns, the line shortens, and the fish comes up to the player's hand.
At an ice hole, the fish rises through the opening before it moves toward the player's hand.
An active cast or reel animation ends when a save loads or its player leaves. The rod's condition, remaining lures and caught fish carry over.

### Staged assembly panels

The Pier and Workshop share `AssemblyPage`. Under the work area heading, the recipe card shows the product and total materials for one build.
The input slots below show available supplies and the amount per build. The middle shows total working days and a single progress bar. The output slot shows the finished product.
Progress adds the time of all completed stages to the elapsed time in the current stage, divided by the full build time including launch or checkout.
The current stage number and name or a blocked exit appear below the row. The main action comes before the docks or receiving shelf.
Each building supplies its own rules for starting, leaving, supplying and assigning work. The Workshop input slots and receiving shelf share one inventory.

### Workshop

The Workshop plan is available from the start and builds directly with Wood and Stone.
The floor and the open apron beyond the exit turn with the plan. They must both be dry, level and clear on owned land.
The open side and timber floor are walkable.
The mine cart rails rest on wooden sleepers and the hoist hangs beside the assembly.
The walls, posts and receiving shelf block walking where they stand.
Worker routes check the same obstacles along each step, including walls that fall between tile centers.
The plan keeps other buildings, yards, mountain stairs and resources clear of the floor and apron.
Surface paths can run through the opening.

The Workshop's normal inventory is its five-slot receiving shelf. Players transfer parts using the same controls as storage.
Haulers deliver at `WorkshopSite.IntakeStand` and only bring what the current step still needs before it starts.
`WorkshopWork` travels in the building's save and network update. It names the project and step, the fraction worked, the shelf cell used for the visible component and the builder.
As at the Pier, the builder is a positive player id or a negative worker id. Zero means nobody is working.
Loading a save, stopping work or a player collapse releases the builder. Only one person at a time can advance the assembly.
Collapse leaves the player and the assembly in place. The host refuses further work by that player while they are down.
The host spends the full step's materials on the first work tick, so paused work resumes from its saved fraction without spending them again.
Each completed step makes the next one available. After the last, the builder walks behind the assembly and pushes it along the center lane while the route is clear.
The Workshop stays in place while an assembly is in the bay.

To add a product, register a stable project id in `GameData.WorkshopProjects` and describe the ordered work steps, their material counts and seconds.
Give `WorkshopProject.Icon` the product icon id used on both the recipe and output. Supply `WorkshopProject.Use` for manual work, with the product checking the action on the host.
Set `WorkshopProject.WorkStand` beside the assembly. It defaults to `WorkshopSite.WorkStand` for a full-width project.
Give each step a fitting position within reach of the builder there and the item id of any component to carry from the shelf.
The builder seats the part at `WorkshopRoute.Fitted`, braces it with one hand and strikes it twice with the flat face of the hammer.
Set the contact point for each new component in `WorkshopWorkView.StrikePoint` on the upper surface of its item model.
Set `WorkshopProject.PushAt` to the center of the rear handhold, relative to the assembly mount.
Draw the product's stages under `WorkshopProp.AssemblyMount`. The mount starts level with the rail tops at the bay center and drops to ground level on the way to `WorkshopSite.Checkout`.
Use the largest assembly's full size when checking the 3.2 × 4.8 × 2.6 m envelope and the room for operators on either side.
The product's job owns unlocks, tools, operator eligibility and assignment. It calls `Workshops.Start` to reserve the bay.
Bring the builder to `Workshops.BuilderStand` and pass that player or assigned worker to `Workshops.Work` on each active host tick.
The host moves the builder along the path. The view uses the same path to bring both hands to the part and the rear handhold.
Keep parts with a persistent identity in the product's own slots. The receiving shelf supplies the counted materials for each step.
For rails, parking, service and other output rules, the product checks its destination before starting checkout. It supplies the final handoff to `Workshops.Release` and accepts only once the output exists at the rotated checkout point.
A refused handoff leaves the assembly available to retry.

The Steam engine project fits the base, cylinder, flywheel and fittings before checkout. The manual Anvil makes the Steel parts and Steel sheets, and the Industrial coke furnace casts the Steam cylinder and Steam flywheel. Both small castings use the current refill, pour, cooling and mold lever cycle and enter the furnace inventory after tipping.
The player or a Skilled worker assembles the engine after the settlement reads the Steam technology book. The shared assembly page shows the whole build and the receiving shelf. Checkout records the first build for the schematic goal. The progression task connects the book's reveal.
The final engine is a pickup at the end of the apron. A machine with a `SteamEngineSlot` installs or removes the engine from an inventory. It supplies Coal and water when it calls `SteamEngineSlot.Run` on the host. The returned powered time ends when either supply runs out. The slot retains fractional Coal and water charges across ticks and saves.
The Workshop showcase uses the original mine cart to demonstrate the chassis, hopper and checkout. Its example order and materials are available only in the showcase.

### Sea net fishing

A crafting bench weaves 20 Nettle fish line into one Nettle fish net. The tool rack accepts the net and makes it available as a tool.
A player seated in an upright rowboat at sea sets the equipped net within four metres, in water that `FishSchools.WaterAt` and `FishSchools.SchoolAt` identify as a sea fish school.
The hull and net must both be short of `OffshoreWater.IsDangerous` at `BoatHullPlan.RoughWaterLimit`.
The ordinary round trip from a finished Pier to the outer sea school and back stays inside that limit.

`FishNets` records a fixed position and the world time at which the net finishes filling, one in-game hour after setting it.
A successful cast starts from the bench. The caster braces both boots on the rowboat floor, shifts their weight, and sweeps the net out sideways with both hands.
The low hand gives the weighted rim momentum while the high hand keeps the line. The trailing parts lag behind and the fine mesh fans out into a wide, uneven shape before settling.
The weighted rim touches down in sections. Each contact throws up a little spray and sends a broken band of foam and a ripple across the water as the spread net sinks below the surface.
The low cork float stays on the surface and rolls with the water. Its painted band starts orange and turns green when the net has filled.
The rider pulls up the center of the net, then the wet rim draws in beneath it as the net and fish clear the boat's side.
Other players see the cast and haul. Loading a save starts with the net in its saved state.
Either seat can lift a net within reach at any time, even after its school has left. The catch grows evenly to four Raw fish as the net fills, rounded down. The server returns the net only when it and the catch both fit in the backpack.
The net and its fill time save and travel with the world, even when a wader scatters its school. A retrieved net is removed before another player can collect it.
Deployed nets are saved in version 44. An older build refuses the save even when every net has been set and the backpack no longer holds one.
A save with no `FishNets` field starts with no deployed nets.

The boat offers Net fishing. The worker fetches a net from the tool rack, takes the oars of an unoccupied boat at a finished Pier and rows to a school.
After setting the net, the worker rows back to the Pier while it fills. The boat remembers that float for the return trip.
Workers use the same seated cast, water entry, and haul as players. The boat stops until the worker has both hands back at the oars.
With no float of its own, the worker can lift a ready net another worker is not already rowing out to lift. That includes a net left after a boat assignment changes. A player can lift a net at any stage of filling.
The same sea, reach and fill checks apply to the worker. Lifting puts the net in their tool slot and four Raw fish in their hands, which they carry to storage once ashore.

`BoatRoute` plans both legs in safe water using the hull's clearance against the shore, decks, ferries and other hulls.
The worker steps over the gunwale before casting off and again after mooring. They keep the boat occupied until they are ashore.
Taking the duty away or ending the worker's shift sends them back with any catch aboard. A blocked return waits for a clear route and a free landing.
Dismissal is available once the worker steps ashore. If a worker dies at sea and the hull survives, it stops where it is.
The trip and its catch are saved and sent to guests. The server recalculates the course as needed after loading or when a route is blocked.
Save version 48 protects a trip in progress after its duty was removed. If an unfinished return uses version 45, a version 45 build can load the file and silently lose the return trip, leaving the boat offshore.
To bring a save from versions 45 through 58 forward, back it up, set the copy's top-level `Version` to `74` and take the removed `planks` recipe out of crafting queues and benches. Workers in a save from before version 48 start without an active fishing trip.

School depletion and replenishment are open. Setting a net checks the current school location. Whether a catch takes fish out of a school, whether other nets or rods share that supply, and when a school can yield another catch depend on that decision.

### Fish preparation

With a fish preparation balance supplied, the Cooking table cooks Raw fish over fuel and the Canning station seals Cooked fish in tin cans over fuel.
Rod and net catches supply the same Raw fish item.
The Recipe map follows Raw fish through Cooked fish to Canned fish.
Canned fish has the same canned food flag as jam and stew, so the personal winter supply reads its nutrition from the cans in the player's backpack.
The check fixture supplies batch quantities and nutrition to exercise the two recipes. Settlement balance and Town trade rules for fish are open.

### Pier and dry dock

The Pier plan is free to mark and snaps to the low-tide sea shore, facing the local curve's outward direction.
Both the bank approach and nearby water must be open.
A marked site keeps its deck and steps clear of other buildings and reserves each boat's route to the three docks.
Deliveries open immediately. Once 100 wood planks and 100 stone bricks arrive, a builder can hammer the Pier together.
A player holding right mouse with a hammer and a worker assigned to Build share the same workday of progress.
A finished Pier's deck joins the world walk search. The ramp and berth access leave the sea below unwalkable.
When a player or worker crosses the deck, a straw bed, or the sloping sand of the island, each boot follows its own support from `World.WalkingHeight`.
At a single high edge the walker slows, lifts a boot clear of the face and plants it across the lip.
The hips move over the planted boot as the other leg comes through. On a shallow approach the walker steps across the face while continuing along the bank.
On descent the supporting leg bends before the lower boot takes the weight.
In first person the camera follows that weight shift and the body keeps facing the view while backing up or stepping sideways.
A shovel can still collect the original beach squares even where the steps overlap them.
The Pier blocks planting holes through the deck but does not change the beach tide, dig reach or sand yield.

A new Pier opens with its boat recipe unmarked. A player can deliver supplies by hand and start one hull at the shed.
Marking the boat recipe with the hard hat lets haulers supply it while a berth is free and lets an assigned builder start the next boat.
The open Pier calls that worker job Build boats, and the dry dock calls the player's action Build boat.
The builder spends a complete set of materials and reserves a berth on starting the hull. Removing the hard hat stops new work and leaves the current hull available to finish.
The builder goes to the shed door, then works on the keel and ribs, hull planks and launch in order.
The dry dock puts the material slots beside one `ProcessRow` bar, weighted by the time each step takes.
Under Docks, filled boat icons board docked boats. Outline icons show unoccupied docks, and tooltips distinguish
empty docks from ones reserved for a launch.
`Thing.BoatBuilder` names one active builder. A player stays in `PlayerState.PierShed` until leaving the shed or finishing the walk onto the open deck after launch.
A worker who stops working releases the shed. Neither leaving nor disconnecting resets the hull's stage or progress.
The shed roof stays in place and the player's camera keeps its position at the entrance while they work.
During launch the builder pushes against the stern and releases the floating hull at the end of the slip.
The empty boat runs along the finger, glides around its end and slows into its reserved dock on the far side. The boat waits when another hull crosses its path or a ferry lies at the Pier's end.
The dock shows an outline until the boat arrives and can be boarded.
A dry dock skips courses blocked by a neighboring deck. A hull already reserved for one can launch into another free dock.

### Rowing and landing

A boat carries two players. Seat zero rows and turns using W/S and A/D. The other player sits on the forward thwart.
The server handles oar input and moves the hull and both seats together.
The hull, end posts and oarlock blocks clear the deck, rub rails and slip timbers as the boat turns and rocks.
A boat launched from the dry dock passes above its own slip timbers until it floats clear. The timbers do not change where players
walk or dig sand.
A hull that already overlaps a deck can row out without moving deeper into it.
Boarding reserves a seat while the player crosses the gunwale. Leaving keeps the seat occupied until the player reaches shore.
A passenger stepping ashore keeps the rower in control. Returning during a crossing settles the player aboard or ashore. Boarding, landing and changing seats tell the windows to use their new positions.
As the rower steps ashore, a seated passenger stands, turns and moves to the oars. The passenger can row as soon as the rower lands and also takes over if the rower disconnects. A player returning at sea can rejoin their boat.
When the last live rider steps out at a Pier, any disconnected passengers who were still aboard return at that landing.
A returning boat moors at its current position and heading when the rower steps ashore within reach of a free berth at a finished Pier. Another boat occupying the space prevents a launch there.
A boat alongside the island or mainland stays afloat while its crew steps onto the sand.

The sand island rises offshore within the valley's exploration map. Its walking surface, the shape that stops a hull, and the drawn sand share the same shoreline.
The island comes into view as a boat approaches. The floating hull samples the wave phases used by the sea shader.
Beyond the sand island and ferry lanes, `OffshoreWater` sets the warning line, the rising swell and the end of navigable sea.
The sea shader and floating hulls use the same swells and shorter waves arriving from different directions.
The swells have sharper crests and broader troughs. They rise higher where they meet and break in patches of foam.
`BoatHullPlan.RoughWaterLimit` sets where a rowboat starts counting its time in dangerous water.
For sea routes, `OffshoreWater.IsDangerous` takes each position of the hull's centre and its hull's limit. A safe route stays shoreward of the limit for the entire trip, including the return.
This test covers the swell. The boat's movement still checks water boundaries, the island, decks and other hulls.
Returning to safe water clears that time. After four continuous seconds the hull overturns and every rider drowns, including a rider who disconnected aboard it.
The recovery boxes use the spot where each rider boarded. The overturned boat drifts shoreward until it is just outside the danger for its hull.
Once the overturned boat has finished drifting, a seated passenger in a stopped boat alongside can right it and cross to its oars.
The second boat keeps its rower. Each hull then moves and moors separately.
The exposure, the overturned hull's position and a player crossing for recovery use the same state in a save and in the guest's updates.
The island's low shelf exposes sand at low tide. Shovel work gives the mainland sand yield and writes to the same
stripped sand square set. Tide checks compare the island ground height with the same sea height the coast view draws.
A square that stays above high water does not refill. The shovel pointer and sand cut follow the raised island mesh.
Gravel prevents digging on both beaches. Taking up a tile exposes any existing cut, and the tide can refill
stripped sand under gravel.

### Farming

A farm plot (`farm`, `src/farms/Farms.cs`) is a walkable 6×6 zone that snaps beside piles and other plots.
The ground dressing clears meadow plants across the square.
`Farm` in `GameTables` defines the seeds and yield for each crop and the growth and harvest times they share.
`Thing.FarmCrop` selects Wheat or Cotton. The server accepts a change from a nearby player on a fallow plot after the old crop and its seeds have been removed.
Fertilizer, water, Grass and Organic waste can stay. Farm workers stock the selected seed, including seeds from the plot's own harvest.
The crop travels with the plot in saves, remembered views and network updates. Save version 74 prevents an older build from turning cotton back into wheat.
To upgrade a version 67 save, back it up and change only the top-level `Version` to `74` on a copy. Existing plots default to Wheat. Verify the copy before replacing a slot.

`Thing.FarmStage` is `Fallow`, `Growing`, `Ripe`, `Dead`, `Spoiled` or `Uprooted`.
A fallow plot sows itself from its own inventory outside winter. A plot cleared during winter can hold the next sowing until spring.
The soil water reserve keeps whole liters in the plot's input inventory and any remaining fraction in `Thing.FarmWaterFraction`.
It supplies one day of growth for every 10 L. Hand watering tops up to 10 L, and the Farm panel marks the healthy range of 5–10 L.
`Weather.RainAt` supplies 1 L per in-game hour of light rain or 10 L per hour of heavy rain to an exposed plot. Rain and sprinklers can raise the reserve to 25 L.
Above 10 L, the panel says Soaked. Shallow puddles collect in low spots and spread as the reserve rises. Crops keep growing at the usual rate while soaked.
A growing crop consumes water from the entire reserve. When nothing grows, excess above 10 L drains at the same rate and ordinary water stays available for the next crop.
`Thing.FarmSoakedSeconds` measures one uninterrupted soaking of a living crop. It continues through ripening and resets when the soil is no longer soaked or the crop is gone.
After a full in-game day, `Farms.Damage` kills growing plants or spoils ripe crops.
`Thing.FarmValveClosed` sets whether the connected sprinklers spray. The player turns the handle in the Farm panel, and a worker on Farm walks to close the valve at 10 L or to open it below 5 L.
`Thing.Progress` counts growing time, harvest work, or cleanup work. Growing time keeps its subsecond part in `Thing.FarmGrowthFraction`.
`Farms.CropLook` chooses bare soil, tilled soil, straws, green plants, ripe wheat or cotton, or damaged remains. Outside direct sight, a plot shows the crop last seen by any player.

The player harvests through `World.Gather` and assigned workers through `World.WorkFarm`, both adding to the one progress.
The yield goes into the plot's `Thing.Output`; nothing moves seed back into the plot's input slots on its own.

- A worker on Farm harvests ripe crops and clears the remains of damaged crops.
- The crew spreads across crop spots in a shuffled order for each plot. They use the same spots while their assignments hold and add work to the plot's shared progress.
- `Farms.Damage` replaces a living crop with dead, spoiled or uprooted remains and resets the work on the crop. The stage and cleanup progress travel with the plot in saves and network updates.
- Damaged plots wait for cleanup before sowing again. Cleanup shares the harvest work time and the farm's output, which must have room for all four Organic waste before the remains clear.
- `FarmPanel` shows a cleanup view while the plot is damaged, with stocked harvest slots available when cleanup needs output space. The panel returns to its growing controls when the plot is cleared.
- A worker on Haul keeps the input slots at one sowing, from the plot's own output first and then from storage, and carries out the rest (`FarmHaul`).
- `BarrelHaul` sends the hauler to fill a bucket when the growing plot is dry.
  The worker walks between four places on the plot, stops to tip part of the bucket at each and keeps the empty bucket.

## Intro film

The game opens with the film (`IntroMovie`): it plays `assets/intro.ogv` over the start menu, quiets the game's music
and takes every key and click until it ends or Esc skips it.
Review runs and checks open without it.

The movie is made in two steps: `./tools/intro_film.py` has the game draw the frames and write the cue sheet, and a
movie
tool outside this project turns them into `assets/intro.ogv` (see the `intro-film` skill).

- The film is a list of shots in `WorldView.IntroShots`, each a method that poses everything for a moment of its own
  clock.
  The clock moves one frame at a time, so frames are evenly spaced however long each takes to draw and save.
  Frames are drawn without waiting for the screen to refresh, and each is saved in the background while the next is
  drawn.
- It reuses the game's own models: the player's rig, the pack, flask, axe and torch, the trees, the valley with its
  shore and sea, and the fire pit. Walking and running go through the game's gaits.
- New for the film: the office, the rented room, the alley and the train car (`IntroSets`), a baseball bat, the boss
  (`ActorSkin.Boss`), the catgirls (`Catgirl`) and the poses in `IntroPoses`.
- During the rant the boss looks from the hero to the monitor, points it out and waits for an answer.
  His mouth follows the recorded speech.
  A ring builds under the final 1.4 seconds and carries through the hero's three-second stare into the lens.
- Both elbows hold their overhead bend as the hero swings the bat down.
  The barrel meets the top of the monitor and carries out to the side.
  As he leaves the desk, he raises the bat to his right shoulder (`SmashShot`).
- The bat starts to slow in the wide shot before the camera cuts closer (`BossImpactShot`).
  The office ambience, the monitor's last rattle, the bat's swing, the boss's scream and the impact all slow with it.
  The drawn-out slow-motion sound rises beneath them and fades as the camera returns to the wide shot.
  The office ambience returns to full speed with the cut.
  The higher grip keeps the barrel clear of the boss's lowered hands as it sweeps from screen right to left.
  The barrel slows and changes angle as it slides along the cheek.
  The brow and jaw fold around it at contact, and four teeth tumble out of the mouth on different paths (`BossFace`).
  The wide shot returns to the bat behind the hero's left shoulder and the boss already falling.
  The hero lowers and drops the bat, pushing into his run before the cut to the aisle.
  The boss curls on the carpet as the hero turns right past the last cubicle and runs along the wall.
  Some clerks rise from their desks to watch him (`OfficeEscapeShot`).
- At home at night, the hero hurries to pack under cool window light and a warm bedside lamp.
  He keeps checking the door, the camera cuts close to the zipper, and he swings the pack up onto his back
  (`PackingShot`).
- After packing, the hero sneaks through the alley with his pack on (`AlleyShot`).
  Alternating red and blue police lights spill from beyond the far corner onto brick and wet pavement.
  The hero sees the flashes and turns right into a dim side passage.
  The puddles follow the gravel height map.
- The hero walks past the ferns, stops to pick berries and is seen farther down the trail in a tracking shot.
  He plucks a cluster off a real twig of the game's berry bush and tips the fruit into his other hand
  (`BerryPickingShot`).
  The next shot follows that hand as he pops the berries into his mouth and chews without breaking stride
  (`ForestDepartureShot`).
  The track runs between ferns and canopies, with stones pressed into the earth and leaf litter along its margins.
  The trail and shore dressing belongs to the film (`IntroLandscape`).
  After the campfire, the camera cuts closer to two wolves approaching beyond the firelight.
  Their silhouettes and eyes show until the fade (`ShowNightWolves`).
  Their eyes are drawn larger than the game's, so they still show in the movie's small frame.
- Close-ups give the hero and the boss eyes and brows that move with the shot (`FilmFace`).
  The hero's face adds a mouth that tightens with worry and opens to eat (`HeroFace`).
- The hero's screen shows a web page of three catgirls dancing (`CatgirlPage`). The page is a small world of its own,
  drawn to a picture that a sheet over his screen wears; it is drawn again each frame only while his screen is seen.
  All three catgirls (`Catgirl`) share the same slim build (`HumanShape.Slim`), with a shaped face, defined shoulders,
  tapered arms, rounded thighs, defined knees, slim calves, articulated fingers, cat ears and a five-joint tail.
  The build follows front and side figure studies, with arms set back at the shoulders, thighs set into the pelvis,
  and slightly longer lower legs with the calf bulging behind the shin.
  Its trunk, limbs and palms are one skinned surface (`JoinedHuman`), which bends at the waist, shoulders, elbows,
  wrists, hips, knees and ankles.
  The build's trunk (`JoinedTrunk`) says where the arms and legs meet it, each as a distance from its own joint.
  The soloist's waistband, shorts and thigh-high socks are colours of that same surface.
  The five-second close-up starts square on to the dancers and moves around the stage to their left.
  The dancer on the left wears a maid's dress, the soloist wears a sleeveless collared blouse, ribbon tie, tailored
  shorts and thigh-high socks, and the dancer on the right wears a long black hoodie.
  All three dance at 135 beats per minute, on a clock that starts with the close-up of the screen.
  Pink and blue spotlights and the bars behind the dancers take turns pulsing on that beat, over a dim violet stage.
  The film plays no music under them; the beat they dance to plays only in the dance's preview.
  `CatgirlDance.PoseTime` holds each pose for two to four drawing frames, changing all three dancers together.
  Every step of the dance falls on one of those poses.
  In `CatgirlDance.Solo`, the middle dancer reaches up, sweeps her arms out, frames her face, crosses her knees,
  then steps wide and rings one eye, followed by a shoulder accent and the eye gesture on the other side.
  The two at the sides answer her gestures with `CatgirlDance.Chorus`.
  The dancers put their weight into the beat, then rebound, with heads and wrists following the hips.
  Each step places the hands and ankles and sets the hips' height, all for the slim build.
  `ArmReach.WithHandAt` bends the arms from that build's shoulders, and the legs bend to keep the planted feet where
  the step puts them.
  The person model has joints the game's own poses leave at rest, which any rig has: the chest turns on the belly at
  the waist (`ActorRig.BendChest`) and the hips tuck, turn and tilt (`TurnHips`), both kept until set again; and each
  foot tips at the ankle (`RollFoot`), on top of the pose shown.
  Each thigh tips out on its own through `Pose.SplayL` and `Pose.SplayR`.
  `Catgirl` adds wrists that bend, twist and tip, a head that nods, turns and tilts, and a turn of the whole body.
  A `DanceFrame` also holds where the dancer stands, so the soloist can move her weight over a planted leg.
- The paint filter is drawn wider over the source frames (`WorldView.IntroPaintWidth`) so the strokes still read
  after the movie is shrunk to 480×270.
  The movie keeps 15 frames a second and adds light JPEG blocks for its pre-rendered look.
- The camera is the game's own, switched to perspective and placed per shot at eye level. A dome around it draws the
  sky,
  since the game's sky is one flat colour that only a view from above hides.
- Indoor shots hide the valley and light their set with the sun as a key light. Valley shots run the game's own
  lighting,
  wind and waves at a set time of day, with fog of war lifted, every tree shown and none faded.
- Sounds are not played while drawing: each is written to a cue sheet (`cues.tsv`) as its moment, its name and its
  level,
  then settings. A game sound goes by its name in `assets/sounds`, and music or one of the film's own recordings by its
  folder and name under `assets`, such as `intro/boss`. A cue's `from` and `length` take a part of a file, `far=1` makes
  it distant, `muffled=1` leaves only its low part as if heard through a wall, `rate` plays it faster or slower, and a
  `stop` cue fades out the music track that is playing.
- A hand goes to a thing through `Reaching`, which bends an arm of a pose so its fist lands on a point: packing at home
  and touching the sea use it over the game's crafting squat.
- A pose's elbow folds only forward. `ArmReach.WithHandAt` also turns the upper arm about its own length
  (`ActorRig.RollArm`), so a forearm can lie across the chest: by the fire his arms are crossed, each palm on the other
  shoulder.

## Sound and music

### Sound effects

Sound effects are one-shot MP3s in `assets/sounds`, apart from a held sound's looping WAV (below); `x_1.mp3`, `x_2.mp3`
and so on are variants of one sound `x`.
Each play picks a variant other than the previous one, with small random changes in volume and usually pitch.
Anvil strikes, mine cave-ins, the wolves' howls, the mortar and the two goal popup chimes keep their pitch (`Sounds.KeepsPitch`).

A held sound loops for as long as its source holds it again each frame (`Sounds.Hold`), one sound a source.
It starts at a random moment of its recording and fades in and out over 0.15 seconds, so it neither clicks on nor cuts
off, and it has players of its own, so a burst of one-shots never cuts it off.
It plays from its source's place, which it follows, so unlike a one-shot it keeps that place within a metre of the player.
Its recording is a WAV imported to loop forward (`edit/loop_mode=2` in its `.import` file, where 1 means no loop).
A WAV starts at any moment at no cost, while an MP3 decodes from its beginning to get there: 9 ms of stall for a start
8 seconds into the groan, against 0.05 to 0.17 ms for the WAV.
`sting_groan` is the one held sound.
The host marks each player whom a gather stung on that tick (`PlayerState.Stung`), and every machine holds the groan for
each player so marked, at the player's own spot or, for another player, at theirs.
A gather the backpack has no room for, or one out of reach, stings nobody and makes no groan.
A world held still by a menu stings nobody either, so nobody groans.

A sound with a world position is heard by its distance from the player, whatever the zoom.
It plays at full volume at the player and fades with the square of the distance left to its reach, where it is silent: half way there it plays at a quarter.
Its reach (`Sounds.ReachOf`) is:

- 16 metres for most sounds;
- `HowlRadius` for an explosion, a mine cave-in or a shot
- twice `WolfSightRange` for the growl of a wolf breaking into its sprint, so it plays at a quarter from where the sprint starts;
- `HowlRadius` for a howl.

A sound with no position, such as the local player's footsteps or a hotbar click, plays at full volume.
A sound within a metre of the player plays with no place too, so a long one such as the stomach's growl stays centred while the player walks on.

Sounds come from three places:

- The simulation names discrete events through `World.Sound` (a fire catching, a wolf bite, a cart's payment). Extra sleep steps do not play sped-up sounds.
- The view plays sounds tied to animation timing: footsteps by ground type (`Footsteps.Sound`: gravel paths, water, rock, grass), axe, pickaxe, anvil and bench impacts, a shovel going into the soil and throwing it aside, hammer blows on a mine's frame, rustles of hand picking and packing, butchering, the mortar, blows landing on wolves, bellows pumps, storage lids, the cabin door and a felled tree.
- `Net.Do` gives a player's inventory moves and spending a sound by item kind, sent to that player, when the action made none of its own.

A tree felled in sight takes about 1.7 seconds to come to rest when it is among the shortest and 2.5 when among the tallest, depending on the way it falls, its top landing at 6 to 13 metres a second (`TreeFall`).
It is heard twice after the yell, each sound started by the animation so both land on their moment whatever the tree's height:

- As it starts to go: `tree_crack`, about a second of cracking or less, or for the tallest three in ten `tree_bend`, 1.8 seconds of wood tearing that lasts about as long as their fall.
- As the trunk reaches the ground: `tree_crash`, the boom and the crown settling.

A tree that meets a building thuds on it first.

The crack and the crash play lower and slower the taller the tree, from a tenth above their recorded pitch to a tenth below (`Sounds.Play`'s `pitch`).

### Music

Music in `assets/music` crossfades between playlists over four seconds at nightfall and dawn, including during sleep.
Each playlist keeps its place for the running session, so music longer than its part of the day carries on next time.
Every playlist plays its tracks in order, then wraps back to the first.
The cave playlist replaces outdoor music underground and crossfades to the far-side exit track when the player comes
within 12 metres of that end.
The options screen sets the music volume, stored in the settings file.

Each campfire song and solo starts at a time on the world's clock, so a player approaching a fire or joining a game hears
the recording already in progress. Playback near the start uses the full recording, and audible poses follow playback.
The simulation keeps more precision between steps than it writes to saves or updates, so the world clock keeps pace
with the recording even in a long-running settlement.
The campfire song takes over the soundtrack inside firelight and fades with distance. When the world pauses, so does the
campfire song, and the soundtrack returns until play resumes.
The server reports the pause and sleep speed-up in updates, so a brief gap in updates does not pause a song.
A late update does not replay audio the listener already heard, and the soundtrack returns when the audible song ends
even if an update is late.
Campfire recordings go quiet during the sleep speed-up and resume at the current position if still in progress.
Songs are Ogg Vorbis so they can start partway through without decoding from the beginning. Solos are shorter MP3 clips.
The music volume applies to both. `CampfireBeats` times the trio and listeners against measured beats, including tempo
changes. Solo strikes and strums follow their clips' measured contacts, and a harmonica stays at the lips while it sounds.

## World map

The world is a fixed 216-tile valley defined in `src/world/environments/terrain/Terrain.cs`:

- sea past the coast;
- mountain ranges beyond a valley half-width that narrows inland;
- a lake whose shore function bounds both walking and the drawn water.

### Land ownership

`LandClaims` defines the starting claim over the Valley and gives the Badlands three comparable areas: a northern band and two claims across the rest.
`LandClaims.At` returns a claim by surface point. `LandClaim` exposes its fixed ID, name, bounds and price. `World.LandClaims` supplies settlement ownership and the footprint check.
Surface construction checks the footprint at the snapped site. Caves keep their existing placement rules. Claim ownership is independent of movement, hand gathering and survey eligibility.
`Construction.Build` records the first Badlands build attempt and any build refused for ownership. The server records those milestones before returning a refusal to the player.
The first Badlands build attempt stamps the **Land ownership** badge into the toolbar using the same animation as the Diary. An ownership refusal reveals **Private property** in the Goal Log.
`LandOwnershipMap` shows the owner and price of the claim under the pointer or the claim the player has selected.
`LandOwnershipChart` opens centered on the player, supports panning and zooming, and can fit both regions at the same scale.
It draws claim boundaries only where their inside edge has been explored.
`LandClaims.Buy` verifies the selected point and claim ID on the server and pays the claim's price from the bank first and the acting player's backpack second.
The settlement's purchased claim IDs travel in the shared network state and are saved with the settlement.

### Geological survey

`SurveyZone` uses the claim returned by `LandClaims.At` and divides its bounds into four quarters. A stable zone ID combines the claim ID and the quarter.
The order command checks the chosen point against the server's exploration map. It uses the same rules for all claim owners.
`GeologicalSurveys.Order` checks that the quote still matches and the settlement has room for a pending order before spending coins from the bank, then the acting player's backpack.
`GeologicalSurveyOrder` records the zone, day, paid price and outcome. A pending order activates **Accommodate the geologist**.
On the next dawn the geologist takes an offered cabin if it is unlocked and still has room. While the geologist is inside, they use one of its places. Otherwise they pitch a tent near the starting camp. The settlement can offer an available cabin after the tent goes up.
The geologist wears a broad field hat, a rust-red shirt and a teal satchel carrying a rolled map and rock hammer. A body or blast keeps the geologist's appearance after the visit ends.
The server keeps the tent in one place while the geologist takes notes and walks out to a clear side of camp and back, then ducks through the tied flaps and steps out again.
The geologist tries the other side on the next walk and skips the outdoor walk if both paths are blocked.
The map marks the lodging. Attacks follow the geologist's position.
The window uses the shared clock to plant each foot on the route and guide the pencil across the notebook.
By dusk the geologist is back at the entrance for the night.
An unoccupied wolf may hunt the geologist outside the cabin. Campfire light deters wolves under the same rules as for players. Construction leaves the tent and its entrance clear for as long as the tent stands. The geologist places the tent so their standing point at the entrance clears existing campfires.
`GeologicalSurveys.Publish` marks the matching pending order published on the following dawn if the geologist survives. A death fails the order and starts any configured surcharge from that day. A failed zone can be ordered again.
A geologist in the open runs from the nearest visible wolf within the usual sight radius unless firelight deters it. He returns to the entrance when the danger passes.
Wolves aim their leaps at his path. Below 50% health he is vulnerable to a throat leap. A pin stops him until the wolf lets go or dies, and the pack deals the same damage as it would to a pinned player.
The server saves the geologist's lodging, health, escape, fall direction, time pinned and most recent loss and sends the visit with the order records. The base quote is 100 coins.
`GeologicalSurveys.Report` lists each `Cliff.MineSpot` within the published zone and reads its original mine reserve from `MineOre.MaximumRecoverableAt`.
The report marks sites even beyond existing exploration within its zone. Terrain fog stays in place.
A save stores a leaping wolf's chosen landing as two coordinates.
In a save from version 58 or earlier, the visit starts empty when absent. For a published report in an older showcase save, replace its `"Published": true` with `"Status": 1` on the copy.
`MineOre.Valid` accepts the original ore in previously exposed deep layers, keeping deposit IDs, remaining quantities and excavation depth.

### Caves

`ValleyCaves` lays the caves out in the rock round the valley's inland end and behind both cliffs, from the hand-drawn
map.
On that map the two long inner lines are the valley's cliffs, with X1 and the den mouths on them, and only the outer
lines are passages: none runs in the valley.
Each den hangs off the passage behind it by a low lead-in and eight metres of crawl, the only way to it.
One passage dips three metres to cross under the low way from X1 to the campfire room.
It stays level until rock stands between the two, so no ledge runs along them.
A passage marked as gated has six metres of crawl in its middle (`GateLength`): the ways to the skeleton, to both dead
ends and to the blocked exit, the three ways onto the outer loop, and one stretch of each long passage toward dens 3,
4 and 5.

The far mouth opens onto the Badlands (`BadlandsTerrain`).
Its ground is surveyed once on a metre grid and drawn with the same triangles used for walking heights.
A short cave apron overlaps the surface floor, so either direction crosses without a gap.
The deposit blocks a body on either side until the last falling stone has settled (`Caves.ExitBlocked`).
The exterior is a rocky grassland 368 metres wide and 320 deep, with bunchgrass between layered cliffs and tablelands,
built at load time so the view is complete from the entrance.
Its birches, rocks and bushes are world things a new world gets (`BadlandsGrowth.Sow`), on the same scatter the grass
and reeds come from, each on dry ground off the pass's trail and at least `Room` from anything else.
Their ids are bumped to the birch species, and some birches off the water's green and some bushes have dry leaves,
picked by id (`BadlandsGrowth.Dry`).
Small oak groves stand on dry ground at the edges of the cliffs in a new world.
Each oak starts with an ordinary leaf spot beside it.
A river and two streams run through it as short straight reaches (`BadlandsTerrain.Channels`).
Their beds are part of the surveyed ground, so the water's surface is the ground mesh's triangles cut at
`BadlandsTerrain.WaterLevel`, and a player wades wherever the bed lies within `WadeDepth` of it: along the banks.
The river is deeper than that all the way across the map, so nobody crosses it on foot.
Deer and roaming boars take their places from the world's clock (`BadlandsWildlife.At`).
A boar leaves its route to reach a nearby leaf spot with acorns, and returns to its route after eating one.
It lowers its head once it can reach the leaves and waits three in-game days after eating before foraging again.
A roaming boar that does not set out for acorns can walk to a nearby growing or ripe farm plot on reachable, dry Badlands ground.
It chooses a reachable crop spot within the plot. Its approach and hoofprints lead to that spot.
It spends 4.6 seconds rooting at the crop, pushing its snout into the soil and flicking it aside with each stroke.
Then `Farms.Damage` leaves the plot `Uprooted` and the boar returns to its route.
The plot keeps torn plants and churned soil until normal Farm cleanup. It keeps split hoofprints until noon the following day, even if the soil has already been cleared.
A nearby player on a clear stretch of dry ground draws it away from roaming, foraging or a raid in progress.
It turns toward the player, braces, then charges along that line. Its tusks hurt a player they reach, and it pauses before moving again.
A surviving player stumbles for two-thirds of a second, or falls and gets back up over 1.5 seconds if the hit leaves them
below half normal health. The host moves them along the charge on dry ground and holds their controls until recovery.
`Shove` carries the struck side, push and recovery into saves and player updates so each window can draw the same steps and fall.
Pellets hit the same parts of the boar the aim dot picks. A hit makes it reel, and a fatal hit leaves it where it fell.
The host saves the location, health and current action of each boar that leaves its route, and sends them when a player is on the Badlands surface.
The raid's plot and crop spot travel with the boar. The damaged stage and the hoofprints' crop spot, time and direction travel with the farm plot, even when no player is in the Badlands.

### Bat roosts

The campfire room and the high chamber at the end of the inland side passage hold the valley's bat roosts (`ValleyCaves.BatRoosts`).
The underground layer shows the number of bats belonging to each roost.
By day bats hang from the drawn ceiling. At dusk they drop and fly along the passages through X1 into the valley.
They forage outside at night and return through X1 before dawn. Bats leave and return at slightly different times.
Their route and wing motion come from the shared clock, so players see the same bats (`BatFlightPath`, `BatView`).

`BatHabitats` gives each region its extent along and across the valley's axes, minimum and maximum bat population, the number of trees per additional bat, and the largest change per night.
`BatColonies` counts standing trees. A tree's contribution grows with its age up to adulthood, and an acorn or stump contributes nothing.
The valley starts at the size its forest supports. At dawn, the colony moves toward the size the current forest supports by up to three bats, with four surviving even when there are no trees left.
The population belongs to the host and is shared in world updates and kept in the save. If the save has no population for a habitat, it starts from that habitat's current trees.
`BatColonies.Population` gives the population for a habitat after that dawn's change.

### Saltpeter

`Saltpeter.Furnish` sets the deposits of a new world from a fixed seed: about one every 24 metres along each passage
that is not a room or a crawl, each with 10 to 200 saltpeter and more small ones than large.
A deposit sits in the face of the drawn wall to one side of the passage (`ValleyCaves.Wall`), where there is floor to
stand on in front of it, and its `Thing.Rotation` points into the rock.
At dawn `Saltpeter.AtDawn` takes the valley population after `BatColonies.AtDawn`. The minimum colony leaves one small deposit, and larger colonies can leave more and bigger deposits.
The server chooses unused mineable wall sites in a shuffled pool, taking care to leave room around cave objects and players. Each new world starts at a random place in that pool and saves its next place as `SaveState.NextSaltpeterSite`.
The server saves which sites have held deposits, so a mined-out wall stays bare. Used sites are skipped and blocked sites can be tried on a later dawn. Added and removed deposits travel in ordinary thing updates.
It is a resource of the caves (`Thing.CaveFloor`) mined with a pickaxe, drawn at `Saltpeter.Size` of what is left in it.
Its model is a vein of crusts (`SaltpeterShape.Seam`), each rooted behind the wall's face where that face really is
(`SaltpeterShape.Wall`), so the crowns stand out of the uneven rock.
The crusts take no shadows, since the wall's own shadow would cover what stands so little out of it.
The caves keep no memory of what was seen, so `Saltpeter.Look` adds the `saw_saltpeter` milestone the first time a
player has a deposit in sight, which the recipe map reads.

### Explosive charges

A charge on the ground is a `ThingKind.ExplosiveCharge` thing. `Thing.Fuse` holds the seconds its lit fuse still burns.
`Explosives.Tick` burns fuses down on the server and sets off each charge that runs out (`Explosives.Explode`):

1. Everything within `BlastRadius` on the charge's level is collected: the surface, or the cave floor within the same
   reach in height.
2. Players in reach, or inside a cabin, aboard a boat or on a Pier in reach, die with `Deaths.Die(blown: true)`.
   Workers in reach are removed (`World.Lose`), and so are valley wolves and a den wolf out after a player.
3. Each thing in reach is felled, broken, cleared or destroyed (`Explosives.BlastThings`, `Construction.Blast`,
   `Boats.Destroy`, `Piers.Destroy`). The blast keeps where each broken rock or deposit stood (`Blast.Rocks`), so each
   window rolls rubble from it. Another charge has its fuse cut to a moment. Gravel path tiles and pipes in
   reach go too.
4. `WolfPatrols.Blast` brings down each den whose mouth, or whose end of its crawl underground, is in reach
   (`SaveState.DensDestroyed`, one bit a den). No wolf leaves such a den at dusk, none comes at a player in its
   crawl, and its wolf is gone, in the den or out of it in the caves. The crawl is closed `WolfPatrols.CrawlFall`
   metres in (`WolfPatrols.Buries`, asked by `Caves.Move` and `Caves.MoveGuest`), and a player past that is put out
   at the fall. `DenView` hides the den's rock, has `TerrainView.HollowDen` lower the ground's heights to a bowl
   where it stood, and shows the rock fall in the crawl. `GroundDressing` clears the meadow from the bowl and
   darkens its ground. A den that stands again in a replaced world gets its slope back.
5. The blast is added to `SaveState.Blasts` with its victims and stays there a few seconds.

`SaveState.Blasts` travels in the world's state entry, so every window shows a blast it has not shown yet
(`BlastView`), whatever it missed on the line. A person's parts are a fresh `ActorRig` taken apart (`ActorRig.Sever`).
A recipe marked `RecipeDef.Hidden`, as black powder and the charge are, stays off the recipe map until a player holds
its product or its first ingredient shows (`MapDiscovery.Shown`).

A cave is passages of bends (`CaveMap`): each bend has a floor point, half the floor's width and a ceiling.
A player underground has a floor height (`PlayerState.CaveFloor`) beside their place on the ground, which tells two
passages apart where one crosses over the other.
The host takes a guest's report of where they stand underground, or back out on the surface, however far it is from
the last one, as it does in the valley, so reports lost on the line cost nothing (`Caves.MoveGuest`).
The valley's wolves neither smell a player in the caves nor count them as watching a den (`World.Unseen`).
The rock walking reads is cut for every square on other threads when a window loads and when a server starts
(`CaveGround.CutAll`).
Where a body can stand is read from the rock as it is drawn (`CaveGround`), so open floor that shows can be walked.
The drawn floor under the point must lie within 0.3 m of the passage's own, so a shelf in a wall is not walked on.
Where passages overlap, a point belongs to the one on the walker's own level (`CaveMap.Spot`, `CaveMap.Level`), and
the rock there is shaped by the lowest of them.
The body is then tested against the rock at the knee and the shoulder, measured over the passage's own floor so rubble
at a wall's foot is not climbed: at its middle and at 12 points on a ring `CaveMap.BodyRadius` round it
(`CaveGround.Pokes`), adding up how far each lies inside the rock.
A body fits where that sum is no more than `CaveMap.Grazes`, a graze, which is the threshold for a gap to be
passable.
The sum grows smoothly as a body moves into a wall, so a step along a wall is told from a step into it.
The rule depends on the point and its passage alone, never on where the body came from, so a step a body took it can
always take back, and nobody gets stuck.
`CaveMap.Slide` tries the step, the step with its part into the wall taken out, both also pulled off the wall, and the
step turned aside every 10° out to 90°, and keeps whichever fits and gets furthest the way the step went, which slides
a body along a wall and round a corner without catching on its bulges.
Where none of those fits, as when a body walks at a slant into a crawl narrowing ahead, the step, straight and turned
30° and 60° each way, is pushed sideways out of the rock half a step at a time, keeping all its way forward.
The way out of the rock is read from how the poking changes a few millimetres to each side (`CaveMap.Into`), so a
body touched on both sides at once in a narrow crawl is pushed from the nearer wall.
A body that comes within `CaveMap.Margin` of the rock also eases off it a little with each step, unless that would
take back most of the step's way forward.
A step longer than `CaveMap.LongestStep`, as after a slow frame, is taken as several short ones.
Someone already poking into the rock, after a load or a wolf's drag, may step anywhere that pokes in less.
`CaveGround` cuts the rock of each eight-metre square the first time it is needed and keeps it; a window cuts every
square on other threads while it loads.
The faces cut back from the passages' smooth shape only a little near the floor (`CaveRock`), so the floor's edge is
smooth and close to the smooth shape.
`CaveChecks` walks out by key presses from every fork and end and every sixteen metres of every passage, and requires
a way back from each spot reached.
It has a player follow the middle of the passages through every junction each way, and walks every passage end to end
both ways, steering by the eight key directions in three lanes and freely down the middle, at the real speed of each
stance, and requires that they never stand still (`CaveTourSteps`), at 60 frames a second and, near the walls, with
slow frames mixed in.
`CaveTour` (`--cave-tour <folder>`) does the same walk in the real window by holding the keys through the game's own
input, and keeps a picture of every place the player stops, with the last two seconds before it.
A key event sent to the game can be lost, so it sends any key again that the game reads otherwise.
`--cave-tour-only` picks walks and `--cave-tour-hitch` holds up every frame, to walk as on a busy computer.
The ceiling over a player makes them stand, bend or crawl (`CaveStance`). Bent or crawling they move at
`Caves.LowSpeed` and cannot sprint; where they can stand they move as they do outside.

What stands alone can be built where a player underground can stand upright (`Caves.BuildsBelow`, `Caves.Fits`):
`Construction.PlacementBlock` asks the cave floor in place of the valley's ground, and `World.Settle` rests the new
thing on the floor (`Thing.CaveFloor`).
A player walks round it (`Caves.Move`).
Workers keep to the valley: every search a worker's job makes for storage, a station, tools or a campfire passes over
what has a cave floor, `World.Nearest` does too, and `World.Assign` refuses it.
The old campfire is a campfire like any other, laid cold, with the half burned page (`ThingKind.CaveAshes`) lying on it.
The page shows only to a player who has not taken it, so their click takes the page first and reaches the campfire
after.
A step into X1's mouth from the valley takes a player underground and a step back out brings them up (`Caves.Enter`,
`Caves.Move`).
Beyond the skeleton, the far exit holds a stone deposit (`CaveBlockage`) with 100 stone, using ordinary pickaxe gathering.
Its remaining stone is shared and saved. Its final mining time is kept in `Thing.Progress`, so the exit remains
closed for the final collapse. The upper pieces break loose as the deposit is mined. On the final blow, boulders and smaller stones roll toward the exit, back into the cave and across the passage. The walking route winds between the larger rocks.
From outside in daylight, the valley mouth lies in the cliff's shadow. From inside, daylight reaches down the first stretch of tunnel.
At the far exit, shafts appear one by one during the last 30 stone. Each gap admits light at a different angle and for a different distance.
As the last rocks fall, the bright opening to the steppe comes into view and daylight lights the surrounding cavern. Both mouths go dark at night.
What lies in the caves is a thing with a floor height too (`Thing.CaveFloor`): the finds, and the recovery box of a
player who died there.

The rock is drawn in the game's own world, under the mountains, so the player, lights, camera and interface are the
game's own.
`CaveRock` turns the smooth space round the passages into flat faces at two sizes, each cut back from the wall and
never forward into where a player walks.
Where one passage runs under another, `CaveMap` closes the rock over the lower one, so the upper one keeps its floor.
`CaveMap.Rock` leaves out a wall thinner than `CaveMap.ThinWall` between two passages on one level, so they run
together there and a fork opens out until its corners are that thick.
Two passages that only carry on from one another, end to end, have no wall between them to leave out.
`CaveMesher` meshes it in eight-metre squares on other threads while the game loads (`CaveView`).
Each corner of a mesh carries the way the smooth rock faces there, its height over the walls' broken top edge and
over its passage's floor, and that floor's height.
The overhead view cuts the rock along the top edge. At a fork the edge drops close to the floor and rises again
along each branch, so a wall between passages cannot hide where to turn.
It leaves out a wall seen from behind by the way the whole rock faces, not face by face, so no single face of it is
left hanging, and keeps a low rim at the wall's foot (`kerb`) to show where the wall stands.
It also leaves out, round the player, the rock of a passage on a level above theirs (`level_above`, `level_clear`),
so a passage that crosses over theirs does not cover it.
Outside, round the mouth, the rock shows its front as any model does.
The rock casts its shadows from a second, plain copy of each mesh, whole, so a wall left out of view still stops
light.
Only its faces turned toward a light cast them, so a light held into a wall at arm's length still lights its passage.
A face is lit on the side a triangle shows its front to, whichever way the smooth rock faces there, and a floor
counts as facing up, so a floor is never lit from below.
`CaveSurvey` (`--cave-survey`) stands the player along every passage and measures how lit the floor round them is,
for a look at every dark stand after a change to the rock or its light.
Between forks the overhead view shows walls higher than the ceiling where one can stand and barely over it
in a crawl, so a crawl reads as low.
In first person the rock closes overhead. The lower faces of each passage are reflected about the middle of its
ceiling height, so its upper walls and ceiling follow the floor through bends and forks.
The same underground lights illuminate both views.
At X1 the first metres keep their roof even in the overhead view, and the mountain is left open by the terrain's shader
(`cave_mouth`), so X1 shows as a hole at the foot of the cliff.
Outside the cave the rock is cut off a little behind the mountain's face (`CaveRock.Smooth`), and none is drawn on the
valley's ground, so the terrain draws the cliff and only the hole shows, with a broken edge.
The hole starts just behind the face all along it (`cave_face`, square to the face, which leans across the way in).
In front of it the ground is let down to the valley's level in a narrow worn way (`ValleyCaves.MouthWay`), so the
ground runs level into the hole, and the cave's floor lies just under it across the first metre in.
Daylight reaches the cave floor and walls just inside the valley entrance, including when seen from outside.
Inside X1, daylight scatters through dust over the rock, but the empty cave background stays black.
An unlit black box behind the cave rock hides distant ground and sky seen through gaps.
The rock's shader (`cave_rock.gdshader`) lays the cave rock scan on each face along the axis it faces most.
A faint strip of smoother rock catches the light near forks, bends and passage ends.
It fades along straight stretches, including where the ceiling changes height.
A little of the player's strongest carried light scatters onto the rock in their shadow. It has the same reach as
the lamp and the walls still block it.
In the overhead view the shader leaves out rock that stands between the camera and the player.
While the window's player is underground, `WorldView.ShowCaves` hides the valley, the sun and the sky's light, and
the view goes dark for a moment at each change.

A den's guard is one of the world's wolves (`Wolf.Guard`), sent to every window like any other and drawn on its cave
floor (`Wolf.CaveFloor`) where the game has it. `CaveDens` brings it out at the nearest player within six metres of its
den along the crawl, turns it on another who comes nearer unless it has one in its jaws, and keeps its fight with them
in `Wolf.DenHunt`. In the crawl the wolf moves along the crawl's middle line; out of it, it closes straight in along
the player's own passage and runs the passages to them from another (`CaveMap.Walk`). A player who gets out of the
caves has it after them: it runs to the nearer way out and comes out into the valley, where it hunts them as the pack
does, by day as by night, and goes back into its den once it loses them. A wolf of the pack whose player goes into the
caves runs to X1 and in after them (`CaveDens.GoIn`), fights them as a guard does on their feet, and goes home through
the passages to its den's crawl. A kick or punch reaches for the wolf, its chest or its muzzle, as far as the leg or arm
stretches (`CrawlBlows`), the view drawing the limb there, and lands only where the limb meets the wolf's body as drawn.
Valley wolf code leaves a wolf on another level alone, as blows, shots and blasts do.
Beaten, it falls as any wolf does and leaves its carcass on the cave floor (`World.WolfFalls`).
Dragging a player, the game stands it where its jaws, as drawn tugging, reach the boot or wrist the player is drawn held
by (`DenDrag`, measured on the drawn models), and through a bite it moves its body forward of its feet as far as its
snap is drawn surging (`CaveDens.Lunge`). A player it drags into the den is eaten by it and the den's pack, which get
up and feed at their sides until the player is up elsewhere, then lie down inside again.
`CaveHunt.Front` tells that the player faces the wolf: their blow is then a punch and the wolf takes their arm, and it
keeps `CaveDens.HeadAhead` further from the place the game has them at, since their head is toward it.
The window onto the wolf is a `TapeWindow` (`src/ui/TapeWindow.cs`), which `InsideDoorPOV` is too: the cabin's draws a
world of its own, the den's the game's world.

The Layer button shows the passages and the five den mouths from above (`CaveMapView`).

`World.Scatter` places resources with a seeded generator, trees more densely toward the mountains.
`World.Deserialize` also refuses, rather than repairs, a save that is incomplete, names unknown items, marks or counts batches of a recipe at a station that does not make it, or holds player needs out of range.
Workers use grid detours around water and buildings.

## Development and verification

[AGENTS.md](../AGENTS.md#checks) lists the checks and [RELEASE.md](RELEASE.md) the development flow.
The network check's guest joins through a relay in `build.py` that adds about 80 ms of delay and 5% packet loss each way.
Through it the guest chops the wolf its swing is aimed at, misses one to the side, and is bitten by a wolf on the host.

### Platform

The project targets Linux x86_64 and Godot's Forward+ (Vulkan) renderer, whose device selection prefers a discrete GPU.
First-time setup requires internet access; interactive play requires a supported graphics driver.
The export is a runnable prototype.
