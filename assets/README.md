# Assets

The world uses low-poly 3D models, with baked meshes for trees, berry bushes, the dug hole, four foods and the glass jar.
There are no world or character sprite sheets.
The only 2D images are interface icons.

## Art direction

The art direction is natural and modern rather than fantasy.
Buildings are DIY:

- a cinder-block furnace with a steel stovepipe
- a propane-tank forge on an angle-iron stand, fed by a plywood lever bellows with a heat gauge
- an OSB cabin on block piers with a corrugated shed roof, solar panel and fixed steel ladder
- a plywood storage box
- a dropped canvas backpack
- an anvil on a welded stand, with its slotted steel hammer lying on the stand in front of it while nobody swings it
- a rough-hewn Crafting bench with thick split-timber slabs on splayed legs, a vise, and slotted tools that leave the top while someone uses them
- a Workshop built from braced timber and salvaged roofing sheets, with a hand hoist over the mine cart rails
- a welded Steam press on a concrete base, with a sliding die, two control handles and an engine mounted beside the work surface
- slatted wood crates
- a market post with a mailbox
- a fieldstone campfire
- a shallow, rounded bed of pressed autumn leaves with a rough straw rim
- an open timber Tent with rope lashings and a thick pitched roof of overlapping leaf bunches
- the visiting geologist's canvas wall tent with tied flaps, guy ropes, stakes and a rolled blanket

Trees whose bases flood at high tide are mangroves. Elsewhere the object id picks broadleaf oak, spruce or silver birch. Each species has three variants.

## 3D models

### Changing a model

To change a model, edit its builder.
Sizes are in world units: one tile is one unit and an adult is about 1.65 units tall.

Keep each model under its triangle ceiling, counting everything visible:

| Model | Ceiling |
| --- | --- |
| Person or animal | 5,000 |
| Building, station or mine | 2,500 |
| Tree variant | 12,000 |
| Bush, rock, deposit, crop or other prop | 3,000 |
| Carried or dropped item, icon-only model | 1,000 |

Detail past these does not show at the game's camera distance and costs frame time across many instances.

The Grain mill uses the installed Steam engine model with an exposed flywheel, crank, reciprocating piston and coupling. Smoke rises from the chimney during milling. Its open timber hopper shows the wheat load and a Flour sack appears at the discharge spout.

### Station scale and work areas

Use these small stations alongside a standing player about 1.65 m tall when laying out new buildings.
Measurements are in metres. Work spots are measured from the station's center to where the operator plants their feet.

| Station | Model at work height | Parts and working space |
| --- | --- | --- |
| Stone furnace | Top plate 1.14 × 1.00 m at 0.85 m high. Flue reaches 2.05 m. | The firebox opening is about 0.48 × 0.36 m. Ore and fuel go into the station, which runs on its own. Leave access for loading and hauling. |
| Industrial coke furnace | The melting pot has a 1.31 m rim at 1.52 m above the ground. A folded steel hood leads to a flue 2.68 m high. The tap shaft sits at 1.06 m. | Refilling and pouring have separate work spots on opposite sides. The 3.2 m Steel beam mold rides low on the bed, with clearance to lift from both ends and carry straight out. |
| Beehive coke oven | The stone footing is 3.5 m across. The brick dome rises 1.62 m to a hatch 0.94 m across. | Six stone steps rise to a landing at 1.44 m. The loader stands 2.47 m from the center. The steps and closed door fit inside the 2.24 m placement radius. The bottom window needs a clear approach for the door swing and rake. |
| Reinforced furnace | Tank 1.06 m long and about 0.79 m across. Chamber mouth centered at 0.90 m. Flue reaches 1.95 m. | The bellows extend about 1.7 m behind center. Their walking blocker reaches 1.75 m. The bellows operator stands 2.1 m behind center and the glass blower stands 1.7 m in front with a steel pipe measuring 0.90 m loose. |
| Sawing station | The rollers hold a 2.8 m Log at 0.91 m. | Operators stand 1.98 m from center at opposite ends. The delivery area is 2.05 m to the roller side, with the Wood planks set down on the other side. |
| Anvil | Casting spans 0.72 m, including the horn. Work face is 0.84 m high on a 0.52 × 0.40 m stand. | An iron, steel or tin bar model is 0.72 × 0.21 × 0.20 m. The player's work spot is normally 0.95 m from center. Leave room over the face for the hammer and beside it for stock that overhangs. |
| Steam press | Base 1.95 × 1.72 m, work face 0.91 m high, head 1.64 m high. | The operator stands at the two front handles. The removable Steam engine sits beside the die, its flywheel visible while it turns. |
| Workshop | Stone and timber floor 7.4 × 8.5 m. The mine cart rails are 5 cm wide and 56 cm apart from center to center. The receiving shelf is at 0.84 m. The opening between the posts is 4.2 m across and its header is 3.05 m above ground. | Keep assemblies inside 3.2 m wide × 4.8 m long × 2.6 m high. The operator stands beside the assembly and the hauler can reach the shelf behind them. The open ground beyond the opening carries an assembly until its last end is outside. |

Lay out each new station with its largest input, tool, mold and finished part at their in-game size.
Place the standing operators with their hands on the controls or part, and check the tool swing, lift or pour through its full motion.
Allow for about 0.44 m across a standing body at floor level, then use the loaded person's or crew's full width at turns and exits.
Check the path from outside to each work spot and out with the finished part, including when another operator is at work.
Turn the station through every allowed placement angle and compare the walking footprint with the visible equipment from above and at the gameplay camera angle.

### Assembly and shared helpers

Models are assembled from code-built or baked Godot meshes.

- `src/world/display/WorldModels.cs` — world objects, wolf carcass and trade cart.
- `src/jobs/heavy_carry/display/HeavyCarryProp.cs` — the cut-barked Log and Steel beam. Both carriers crouch to grip the underside of the top flange, lift the beam clear of the mold and release it after setting it down.
- `src/resources/wood/display/FallenTrunkProp.cs` — the fallen trunk lying at the ground's slope, with the cut at the stump end and snapped branches toward the tip.
- `src/resources/wood/sawing_station/display/SawingStationProp.cs` — the timber frame, sliding supports, feed rollers and joint saw. Both pairs of hands guide the Log, then follow the grips on the same moving blade through the lift after the final stroke.
- `src/buildings/display/BenchShape.cs` — the Crafting bench's split-timber top with bark edges, trimmed legs and wooden pegs. The vise and slotted tools sit on its hewn face.
- `src/resources/wood/display/HandheldSawShape.cs` — the handheld saw's closed wooden grip and tapered steel blade. Its full silhouette fits the icon, and the same model hangs in the tool station and follows the player's right hand. Sawn Wood planks lie lengthwise where the Log was.
- `src/mines/display/MinePassageView.cs` — fitted timber supports along the passage, with the crossbeams hidden in the overhead cutaway.
  A steel support seats the cast 3.2 m I-beam across the roof on two flanged posts with footplates and driven pins.
  Each support uses the same frame for its plan icon, snapped preview and installed model.
  Wood in Supply uses the mine’s existing pile of logs beside the entrance. Steel beams are set down in front of the portal.
  The first rolling stones knock down the miners. The closest support buckles as the roof falls toward the portal.
  `MineShape.Rubble` supplies four 20-triangle fragments for the broken roof. Their rock grain turns with them.
  A five-metre section uses up to 1,500 triangles of loose rock.
  A board at the portal reads out the days since the last incident.
- `src/ferry/display/FerryModel.cs` — the ferry to Town: a welded steel workboat with a plank deck, a plywood cabin under
  a corrugated roof, an outboard motor, tyres for fenders and a ramp at the bow that drops onto the landing.
  The shared water mask spans its sides so no wave shows on the deck.
  It keeps to a building's triangle ceiling.
- `src/saltpeter/display/SaltpeterShape.cs` — pale saltpeter crusts set into a cave wall as a climbing vein, fitted to the wall each deposit sits in, and one piece for piles, loose heaps and the icon.
- `src/items/display/ItemShape.cs` — the explosive charge, a tin can bound with two turns of nettle rope with a fuse out of its powder, and black powder as a dark mound whose surface is drawn as coarse grains.
  `src/explosives/display/ChargeProp.cs` adds the spark that runs down a burning fuse.
- `src/fishing/display/FishingRodShape.cs` and `src/fishing/display/FishingGoodsShape.cs` — the wooden rod with a steel reel, Raw fish, Cooked fish, Worm, and the coils of Nettle fish line.
  `src/fishing/display/FishingRodView.cs` draws the rod from the player's grip and the bobber at the cast point, with the line between them.
  Canned fish uses the tin can model in `src/items/display/ItemShape.cs` with a blue label.
- `src/fishing/display/FishNetShape.cs` builds the folded Nettle fish net and its rounded cork float with rope lashing and a painted band.
  `src/fishing/display/FishNetMesh.cs` draws the fine strands and the oblong weighted rim as the net opens and bunches.
- `src/actors/enemies/wolf/display/DenView.cs` — each wolf den, from the mine outcrop's shape at half size, and the rock fall in a fallen den's crawl, from the rolling stone shapes.
- `src/explosives/display/BlastView.cs` — a torn wolf as lumps of fur, blood pools, and the loose-stone shapes that roll from a broken rock and fade away. A torn person is the game's own person model taken apart.
- `src/world/environments/badlands/display/BadlandsWildlifeShape.cs`, `src/world/environments/badlands/display/BadlandsWildlifeView.cs` — a slim deer, with or without antlers, and a heavier boar, each walking a four-beat gait on jointed legs.
  References are the [NPS mule deer](https://www.nps.gov/articles/000/mule-deer.htm),
  [Animal Diversity Web's wild boar](https://www.biokids.umich.edu/critters/Sus_scrofa/) and
  [Muybridge's sow walk](https://www.nga.gov/artworks/220463-plate-number-673-sow-walking).
- `src/actors/bats/display/BatModel.cs` — small brown cave bats with scalloped two-part wings that fold around the body when they hang from the rock.
- `src/actors/wildlife/deer/display/ValleyDeerShape.cs` and `ValleyDeerModel.cs` — red deer with a four-beat gait on jointed legs.
  Stags have a heavier chest, a dark neck and broad branching antlers.
  The legs support the deer as it walks upright on the rock, and the neck bends from the shoulder as it browses.
  `DeerPose.cs` stages the bound, the raised forehooves of a kick and the lowered antlers of a charge.
  References are the [British Wildlife Centre red deer](https://britishwildlifecentre.co.uk/planyourvisit/animals/red-deer/) and
  [NPS mountain goats](https://www.nps.gov/articles/mountain-goats.htm).
- `src/actors/wildlife/deer/display/ValleyDeerView.cs` — deer plant their hooves beside a bush, reach for the berries and lift their heads to chew. Pairs of dark, split hoofprints follow the ground beside a browsed bush.
- `src/world/environments/caves/display/CaveRemainsModel.cs` — cached meshes for a stretched-out skeleton, the side-lying curled skeleton at X2, and a skull.
  Loose bones have curved shafts and distinct joint ends, and rest across one another.
- `src/world/environments/caves/model/CaveRock.cs`, `src/world/environments/caves/display/CaveMesher.cs` — the caves' rock, meshed from the passages' shape in flat
  faces while the game loads: floors, walls and the rock just inside X1.
  `assets/environment/cave/cave_rock.gdshader` lays the cave rock scan on every face, with a smoother, paler strip
  where the passage floor is worn. At a fork the overhead view cuts the walls down to reveal each branch.
- `src/world/environments/caves/display/CaveBlockageProp.cs` — separate stones across the far exit, falling from the upper face as mined,
  with rounded, uneven boulders and smaller stones that roll on their own faces. They use the same scan as surface stone.
- `src/world/environments/tunnel/display/TunnelShape.cs` builds the fractured rock and the stone lining of the tunnel.
  Its finished mouths have wedge-shaped arch stones, staggered grey masonry, a mossy top course and sloping wing walls.
  The chipped lip of each unlined mouth follows the sampled cliff surface. Soil blends into the stone threshold
  beneath the footings. The retaining wall sits back in the excavation. Its outer courses taper into the bank
  and take on the colour of the surrounding rock.
  The placement outline follows the same surface at the valley entrance.
  The raw walls have fractured ledges and the floor has a worn centre and raised edges. Both use the cave rock scan.
  The finished vault has staggered courses of dressed stone and raised arch ribs. The overhead cutaway shows the
  curve of the far wall. Stone flags with a shallow crown and long edging stones cover the lined section of floor.
  The foot of the digging face slopes toward the workers. The overhead cutaway hides the exterior rim.
  The last course frames the daylight at each end and meets the paved sill. Headlamps illuminate the exposed rock.
  `TunnelRubbleShape` embeds rounded boulders in a solid slope, with smaller fragments at its foot.
  At the far mouth, the two slopes meet at a lowering ridge. Removing the upper layers exposes the sky.
  From either approach, only the exposed side of the collapse is drawn.
  Smaller stones collect in two piles behind the shovelers. `TunnelCrewView` follows a stone from the shovel blade
  to its pile and shows the stone in a carrier's hands on the way out.
  `TunnelMarkerProp` draws the survey board and charge recesses. `TunnelFuseView` draws the cord, charred section
  and moving ember from the wooden block outside to the last wall charge.
- `assets/environment/cave/sunshaft.gdshader` softens the beams through the gaps in the far cave deposit.
  `exit_daylight.gdshader` shows the bright landscape within each cave and tunnel mouth. The height of the last tunnel rubble sets the lower edge of the daylight.
- `src/world/environments/caves/display/CaveFindModels.cs` — the pile and its crumpled page, the diary, the half burned page, and the lost
  pickaxe and torch.
- `src/world/environments/terrain/plants/trees/display/TreePlantingShape.cs` — the dig outline, the Pirate Kit hole scaled to fit the outline, and the planted nub.
  The tree appears after the first full day of growth and scales a little larger at each stage.
- `src/actors/display/ActorRig.cs` — player, worker, courier and the intro film's boss and catgirls, and the tools
  they hold: the steel shovel is a spade with a bar across the top of its handle and a pointed blade, laid through both
  fists while digging. The rake reuses its tool-rack mesh and is laid through both fists while raking.
- `src/intro/IntroSets.cs` — the intro film's office floor, rented room, alley and train car, and its baseball bat.
- `src/intro/display/CatgirlPage.cs` — the web page of dancing catgirls on the hero's screen in the intro film.
- `src/intro/display/Catgirl.cs` — a catgirl of that page: the person model's slim build with a face, hair, cat ears,
  a tail and hands with fingers.
  Her outfit is a maid's dress, a sleeveless blouse with shorts and thigh-high socks, or a long black hoodie.
- `src/ModelKit.cs` — shared primitive, material and fade helpers.
  A material is flat colour or one of the surfaces wood, metal, stone, cloth and earth: the colour stays the model's
  own tint, and the surface lays a photoscan's grain and bump over it in the model's own space, in the material's detail
  layer, so the marks stay put as it moves and a model's own albedo texture stays free.
  `Scanned` draws rock, cave rock, coal, soil and gravel with their own colour, bumps and the engine's parallax.
  The model carries its place on the scan in world units: stone and coal rocks, loose stones and coal, cave interiors,
  the farm field, the compost mound, the gravel heap and the gravel path tile.
  The beach cut uses the same sand and soil scans in `sand_cut.gdshader`, which follows the view through the rounded
  opening to show the sloped wall or the soil floor.
  The four tiles at each corner shape the rim, and the view follows the same floor across joined cuts.
  Heap pieces are those meshes shrunk to a heap's size with their place on the scan kept, so a heaped stone or lump
  shows the scan finer than in the world.
  A rounded shape has the scan draped over it from the top down (`NatureShape.Draped`), so only its hidden underside
  bunches, and is shaded smooth; each replaced rock stays under 500 triangles.
  `Mat` makes a flat material and `Wood`, `Metal`, `Stone` and `Cloth` a surfaced one for primitives; `Vertex` dresses
  a mesh that carries its own colours and `Dress` any standard material. The foliage surface is laid on the plain
  bushes by their own shader (`NatureShape.ScrubMaterials`). Skin, hair, fur, glass, leaf cards and flames stay flat.
  The surfaces' grain and bump textures and the scans' colour, bump and height maps are in `models/surfaces/`, packed
  by `tools/surface_textures.py`.
- `src/buildings/tent/display/TentProp.cs` — the Tent assembled from four lashed timber posts, roof beams and a thick roof with curled leaves layered in uneven bunches. The overhead cutaway keeps the roof shadow when the player stands underneath.
- `src/buildings/sleep/straw_bed/display/StrawBedModel.cs` — a shallow leaf bed with a folded-leaf rim. Its model and sleep pose references are in [straw_bed/references](models/straw_bed/references/).
- `src/items/containers/bottles/display/BottleShape.cs` — refillable steel flask with a wood stopper. Icons, heaps, the tool rack and actors' hands use this model. The gauge uses blue for water and #9b2f4f for jam and stays dark when empty.
- `src/items/containers/barrel/display/VesselShape.cs` — a ribbed 50 L steel barrel with a tap and a movable bung in its recessed lid,
  and a 10 L tapered steel bucket with a hollow interior and a wire bail with a wood grip.
  World props, carried props, heaps and icons use the same shapes.
  Water levels share the vessel's icon.
- `src/buildings/sleep/cabins/display/CabinWaterModel.cs` — the exterior ladder's rails and rungs, and the roof barrel's four feet
  and fill opening.
  The mounted barrel uses the ground barrel's shell turned sideways.
- `src/items/ingots/display/IngotShape.cs` — shared tapered cast ingot with beveled ends, metallic finish and casting mark; used by ingot icons, and by heaps as six-packs. Each bar takes its item's colour, which tells them apart: iron dark grey, tin pale, steel blue.
- `src/items/display/ItemShape.cs` — one small model an item for icons and piles, each a mesh that carries its own colours.
  The icon shows the model as built, and a heap is made of pieces of it.
  - Built in code: the acorn with its brown cap, wood parts (a handle with a knob, a grip and two pegs), steel parts (an axe head, a sledge head and a
    six-sided collar, none with a handle), steel and tin sheets (three in a loose stack, the top one with its near
    corner bent up), the open tin can with its ribs and bent-up lid, the two sealed cans with their paper labels, the tied sheaves of grass and wheat, the flour sack tied with a
    ribbon, the open sacks of fertilizer, wheat seeds and cotton seeds, cotton bolls, folded cloth, rolled pipe insulation, dough on a floured board, and coins.
    The cotton boll has four tufts in a split dry husk. The icon adds a clipped stem, ribs on the husk and smaller tufts.
  - The open glass jar shares its translucent material across the icon, heap and glassblowing pose.
    The heap uses a lighter mesh with the same proportions and open rim.
    The mesh comes from NVIDIA SimReady via Patch. See [glass jar credits](models/glass_jar/README.md)
    and the [glassblowing pose and prop reference](../docs/art/glassblowing-reference.md).
  - Baked from Kenney's Food Kit and recoloured to the game's palette: bread (the round loaf), raw meat (the ham on the bone), burnt steak (the cooked steak, charred) and the bowls of meat stew and crushed berries (the bowl of soup). `tools/food_models.py` bakes them into `models/food/`; see [food/README.md](models/food/README.md).
  - Light copies of models the world already shows, for heaps alone, since their icons come from those models: the hand tools and the torch with their cylinders redrawn on six sides, the rake, the mortar turned on fewer sides, the cargo crate, the bottle lying on its back, a single berry, a log, a board, one boulder of the world's stones, one lump of its loose ore and coal, one charcoal briquette, and six cast bars stacked three across three.
  - Each good says how its heap is laid (`Lay`): neat grids for boxes, sacks, jars and six-packs; rows for logs, boards, tools and bottles, which lie the same way; loose and turned any way for stone, ore, coal, charcoal, berries, bread, meat and parts; and one mound that swells for leaves, sand, gravel and compost.
  - Gravel and black powder are mounds whose surface is drawn as loose grains that stand out of it by parallax
    (`ModelKit.Grains`), each in its own colour and grain size, in the icon and on a pile alike. Gravel has a few loose
    stones at its foot as well. The grains' shade, bump and height maps, `grains_*.png` in `models/surfaces/`, are
    drawn by `tools/grain_textures.py`.
  - Cans heap as six-packs and bars as six-packs stacked three across three; a compost pile is a mound of soil with leaves on it and scraps poking out, whatever it holds.
  - Cans in a heap are plainer than in their icons: no rim, rib, lid, bare tin or mark, which do not show at the game's distance.
  - A heap shows as many pieces as its triangles allow, so a full pile and a fully stocked packing station stay under their ceilings whatever the good.
- `src/items/shotgun/display/ShotgunShape.cs` — the makeshift shotgun: two steel pipes lashed side by side over a
  wooden fore-end with three turns of nettle rope in three places, hinged to a steel block, with a brass bead at the
  muzzles. The hand-cut stock is one piece from the block to the butt, held to the block by two steel straps along the
  top and the bottom of its wrist, with two bolted clamps round them.
  The barrels are a node of their own that drops open, and the heads of the shells or spent casings in them show in
  the opened breech. The hands and the icon use this model; a heap uses a lighter one, each lashing a single band,
  one clamp and no straps, bolts, bores, hammer pads or knots (`detailed: false`).
  A shell is a steel tube with a brass foot and a wax-red crimp, and a casing the same tube open at the top; their
  icons show three, two standing and one lying (`ItemShape`).
  `CasingsProp` lays up to six spent casings on the ground, each new one flying there from the opened breech.
- `src/buildings/stations/weapon_station/display/WeaponStationProp.cs` — the weapon station: the crafting bench's
  timber table with a steel plate on its top, a red cast shell press on a turning base with a long lever and a wooden
  knob, a tray of shells and a tin of powder. The press, its lever and its ram are nodes of
  their own.
- `src/actors/combat/display/WoundView.cs` — what a close shot leaves on a body: raw flesh where a limb came off, a
  wolf's leg as a tan and pale lump to lie apart, and patches of flesh for a hole through the chest or in the head.
- `src/items/stone_brick/display/StoneBrickShape.cs` — a split-faced grey brick with clipped corners, shared by the stone brick heap,
  icon, bench and pier. The heap lays bricks in rows, and the icon shows two offset bricks.
- `src/items/stone_brick/display/StoneBrickCutting.cs` — the rough bench stone and two partly dressed forms. The last form uses
  the finished stone brick mesh. Each form gives the chisel and chips a point on its worked face.
- `src/items/charcoal/display/CharcoalShape.cs` — charcoal as three pressed briquettes: six-sided logs with a hole through the middle, two lying and one leaning on them, in one mesh that carries its own colours. The icon shows the three as built, and a heap is made of single briquettes.
- `StockPile` in `src/buildings/display/PileShape.cs` — a good heaped on any model: pieces of the good on a pad, more of them the more there is, drawn in one batch.

### Showing piled resources

Show resources piled on or beside a model with a `StockPile`, never with meshes of the model's own, so a good looks the same in every pile.

- Build it with where its middle stands, the pad's width and depth, the triangles a full heap may take and a scale.
- Sync it from the view with `Fill(item, share, data)` for a share of a full heap, or `Show(item, count, data)` for a number of pieces.
- `PileShape.PlacesOf` lays any good out: the ground level fills from the middle out, each level above is one piece smaller each way and stands over the gaps of the one below, and a piece is added only after those it rests on. Any number of pieces therefore makes a heap, and it need not be a full pyramid.
- A change in how much shows sets one count; another good swaps cached meshes, materials and places. Nothing is built once warmed.
- Every item has a piece of its own in `ItemShape`; an item the data does not know heaps as tinted blocks.
- Preview a pile of every good, eight to a row, and a compost pile: `./build.py play -- --showcase --goods --goods-share 0.6 --goods-pile 3`. `--goods-share` sets how full they are and `--goods-pile N` looks at the Nth, from 0.
- Storage piles, the furnace's fuel and the packing station's goods use it.

### People and animals

- `src/actors/display/HumanShape.cs` — the common neutral torso and continuous skinned limb profiles for players,
  workers, couriers and the geologist. It shares five neutral mesh resources (hips, torso, leg, left arm and right arm) across all
  human roles and player shirt colors. Each actor keeps its own skeletons and pose. Cached three-color texture palettes
  preserve sleeve/skin, trousers/boots and sole transitions using the fade-compatible StandardMaterial3D path.
  It also holds the dancers' shared slim build, with a shaped face, defined shoulders, tapered arms, rounded thighs,
  shallow kneecaps, and longer lower legs with calves set back from the shins.
  The soloist's shorts and thigh-high socks are colours of her legs.
- `src/actors/display/JoinedHuman.cs` — the dancers' trunk, legs, arms and palms as one skinned surface, which bends
  across the waist.
  `JoinedTrunk` holds the trunk's rings and where the limbs meet them.
- `src/ActorShape.cs` — profile, skinning and curved strap builders. Outfit colors use cached palette materials rather than duplicating body geometry. These meshes are cached across actors while each rig poses its own joints.
- `CourierShape` — fits a reflective hi-vis vest and curved cap to the same core, with the common face details.
- `src/geological_surveys/display/GeologistShape.cs` — a broad felt field hat with a leather band, a short beard and a teal canvas satchel slung over the rust-red shirt. Leather loops secure the rolled map and rock hammer to the satchel.
- `src/geological_surveys/display/GeologistFieldwork.cs` — the geologist holds an open notebook and a pencil, follows the page with the pencil tip and bends under the tent roof.
- `RatModel` shares low-poly body and tail meshes with separate paws for the running gait and a head for feeding.
  `RatBurrowModel` makes the bare earth rim and shaded opening, which shrink together after the resident leaves.
- `OwlModel` uses broad, jointed wings, a pale face and a short tail fan. The feet swing forward as the owl reaches a rat, and the wings flap as it climbs away.
- `src/actors/enemies/wolf/display/WolfShape.cs` — one cached skinned wolf mesh on a skeleton: deep chest, full belly with a slight tuck, a croup sloping into heavy thighs, thick maned neck, wedge muzzle with a jaw and teeth, upright ears, legs with elbows, hocks and paws, and a three-bone brush tail. The coat darkens along the back, warms to tan on the flanks and pales underneath.
- `src/actors/enemies/wolf/display/WolfModel.cs` — poses the wolf skeleton for gaits, standing, leaping, pinning, feeding, recoil and falling, with IK legs and blending between motions.

### Buildings and stations

- `src/buildings/workshop/display/WorkshopShape.cs` — the timber frame, corrugated roof, hand hoist, tool rack and mine cart rails.
  `WorkshopProp.cs` draws the stock on the receiving shelf, moves a component from its shelf cell to its fitting point and carries the assembly through the opening.
- `src/buildings/workshop/display/MineCartShape.cs` — the wheeled chassis and open hopper of the original mine cart for the Workshop showcase and its `mine_cart.png` recipe and output icon.
- `src/items/steam_engine/display/SteamEngineShape.cs` builds the banded horizontal boiler on two saddles, the flanged Steam cylinder, raised Steam flywheel, chimney, rear handhold and steel fittings.
  The finished pieces appear on the assembly as the builder fits them. The engine keeps the same heading when it leaves the bay.
  Piles and packing stations use a lighter model with the same raised flywheel and chimney.
  `MetalShape` turns the stepped metal profiles of the boiler, chimney, flywheel, cylinder and furnace.

- `src/piers/display/PierProp.cs` — individual timber planks, stone brick footings and a staggered low shed wall, with three mooring cleats and
  an open-front shed with a bench, tools and a slip into the sea. The raised deck clears high tide. The roof stays in place as the builder works inside the open-front shed.
- `src/boats/display/BoatShape.cs` and `src/boats/display/BoatModel.cs` — a wide-transomed wooden boat with curved
  strakes, fitted ribs and two benches. The dry dock and the water share the same hull. Oars stow in the empty boat
  and pivot in the oarlocks under the rower's hands. The hull tilts and rises with the tide and waves. A water mask (`src/world/environments/water/display/WaterMask.cs`, shared with the ferry) follows the inner edge of the gunwales so the floor stays dry.


- `src/buildings/sleep/cabins/display/CabinShape.cs` and `src/buildings/sleep/cabins/display/CabinModel.cs` — the cabin's shared sloped wall shell with door and window openings, its continuous corrugated roof, and a simple interior. The interior has contrasting wall lining, a wooden floor and a sleeping platform, visible through the open doorway.
- `src/buildings/industrial_coke_furnace/display/` — the Industrial coke furnace has a steel frame around staggered brickwork, a folded hood, a banded flue and a lined melting pot on a shared bed with the mold.
  The loading pan holds six 0.50 m ingots side by side on three rails above the bin. A separate chute feeds Coke to the firebox below.
  The operator raises the grip with both hands. Each whole ingot slides off the pan, clears the lining and falls onto the layer below.
  The pan returns to the bin before the next lift. Up to three layers glow, soften and sink at different rates as liquid rises between them.
  `CastingMotion` lowers the surface in the pot as the operator lifts the gate with a crank. Steel travels along the channel and falls from its lip.
  `MoldFlow` follows the stream into the mold. The beam fills from the center to both ends. Excess steel runs across the full top flange and over the rim beside the crank.
  `SteamMold` replaces the long trough with a short mold widened at the cylinder flanges or a round mold with six cores between the flywheel spokes.
  The wheel lies flat on the bed. Both molds use the same castings as the finished engine.
  Droplets scatter at each impact. The pool spreads and cools into Steel waste at the burn site.
  After cooling, the operator takes the mold lever. A rigid link raises the back of the mold while the front wall folds down.
  The casting slides onto the tray. Carriers lift the beam from there. For a short casting, the operator lifts each piece from the tray with both hands, walks it around the mold and sets it on the loading pan. The two pieces slide down the rails together as the operator tips the pan.
- `src/buildings/coke_oven/display/` — short staggered courses of firebrick on a stone footing. The blackened throat widens into the chamber, where embers glow through a broken crust during a batch. A stone arch frames the bottom window. Its strapped iron door swings on two hinges. A wooden shaft carries a broad iron blade that draws loose pieces of Coke over the sill. Both hands grip a folded iron pan 32 cm wide. Four pieces of Coal share the same mesh and turn independently as they fall through the hatch. Coke uses a small cluster of faceted pieces in the icon and in piles.
- `src/buildings/display/FurnaceShape.cs` — shared bevelled block faces, a recessed firebox, a shaped steel coping plate and a coal pile of irregular broken slabs with broad fracture faces. The furnace's outdoor `StockPile` shows its selected stocked fuel, a piece for each one up to a small heap, and disappears when that slot is empty.
- `src/buildings/display/ForgeShape.cs` — the reinforced forge's continuous rounded tank shell, fitted steel bands, recessed refractory chamber and continuous teardrop bellows boards. Its shared meshes keep separate animated bellows pivots and heat glow.
- `src/buildings/display/AnvilShape.cs` — the anvil's shared cast body with a curved waist, bevelled working face and swept horn.
- `src/buildings/display/ChestShape.cs` — the hollow wooden chest: bevelled shell and lid, fitted corner guards, loop handles and rear hinge hardware.
- `src/buildings/display/BenchShape.cs` — shared workbench planks with bevelled edges, fitted aprons and lower stretchers, and a mounted vise with separate jaws. The slotted chisel, hammer and mortar keep their visibility handles.
- `CookShape` — caches the cooking table's recessed masonry hearth, bevelled timber joinery, grill and open stew pot, hollow mortar with fitted pestle, and fire mesh, plus the bowl and the pestle as separate meshes for `ActorRig` to put in a grinding actor's hands. `WorldModels.CookingTable` holds the independently visible `Glow` and `Mortar` handles, the light and smoke vent, and the hit volumes.
- `CanneryShape` — caches the cannery's bevelled steel stove with an open firebox and flue, fitted timber counter, shaped stockpot and lid with open handles, and hand press with cans. Bevels are limited to broad edges. Simplified can profiles and omitted covered caps keep the model light. The fire, light and smoke controls are on `WorldModels.Cannery`.
- `WorldModels.PackingStation` — a long waist-high table with a sage-painted top, sled-footed legs, straw on the shelf, kraft paper and a twine spool, built in `BenchShape.Packing`.
  - The crate being packed sits open on the table only while packing goes on.
  - Beside it a heap of the good grows toward a full one at a crate's worth: the same pieces a storage pile shows for that good, at half their size.
  - Up to three lidded crates stack beside the table, one for each empty crate the station holds.
  - Fully stocked it stays under its ceiling of 2,500 triangles, whichever good it heaps.
- `RackShape` — caches the tool station's fitted concrete feet, bevelled planks and cap, and shaped hand tools.
  Each peg shows what its slot holds, including a bucket hung by its bail or a bottle clipped around its neck.
- `PileShape` — four pallets in a square, sharing one cached mesh.
  Each has pale wooden boards with narrow gaps, raised on blocks over two low runners.
  It also lays out every good across the four pallets, taking each piece from `ItemShape`.
  `WorldModels.SyncPile` fills the pile's `StockPile` from its inventory, the fuller the pile the more pieces, while
  `WorldView` keeps its sight guard, so a remembered heap shows in fog.
  If the remembered compost mode changes, the old heap is hidden until the pile is in sight again.
  A compost pile adds a raised border of two stacked planks on each side and shows one mound for all it holds.
  The 6×6 farm yard has a dirt pad inside a fitted log frame.
- `MountainStairProp` draws the survey marker, staggered stone slabs with worn edges, masonry support and downhill guard rail. The treads share their dimensions with the walking surface.
- `VolcanoCrater` shapes the spurs, broken crest and inner gullies above the western foothills. Terrain3D draws weathered rock on the walls and ash on the basin floor.
  `SulfurDepositProp` fits a yellow mineral layer and clusters of Sulfur to the wall and its foot. The crusts come away as the deposit is worked, and their pieces are used for the item icon and the heap.
  The rim and exposed rock take their direction from [Smithsonian Global Volcanism Program crater photographs](https://volcano.si.edu/gallery/ShowImage.cfm?photo=GVP-00778) and [wall deposits](https://volcano.si.edu/gallery/ShowImage.cfm?photo=GVP-00783).
  `SulfurQuarryProp` curves the terraces around a round working floor, with exposed Sulfur and fractured spoil. The cut ends against timber retaining walls on either side of the ramps. The Sulfur heap grows with the stock on the pallet at the top.
  `SulfurQuarryCrewView` keeps the Sulfur visible as miners lift it, carry it up the ramps and unload it onto the pallet.
- `GravelPathShape` (`src/paths/display/GravelPathShape.cs`) — one gravel path tile on its own, a flat round pad as wide
  as a path in the gravel photoscan, for the plan's icon and its ghost while placing. Laid tiles are drawn by the
  ground, joined to their neighbours ([DESIGN](../docs/DESIGN.md#gravel-paths)).
- `FarmShape` — caches the farm's ten shaped soil rows and three seeded variants of sprouts, green plants, ripe wheat and cotton with white bolls. Wheat has tapered leaves, triangular stems and shaped grain heads. A plot uses one crop mesh for its current stage.
  Dead crops have short, wilted leaves. Spoiled wheat droops with dark heads.
  Uprooted crops lie sideways on churned soil. A separate trail of split hoofprints follows the boar's approach and remains through the next morning.
  `FarmSoil` darkens irregular patches on the pad or rows as the plot fills with water, retaining the soil scan.
- `CottonShape` builds sixteen branched plants on the soil ridges. On ripe plants, each branch and the crown carry an open boll.
  The four quarters of [cotton.svg](models/cotton.svg) supply a veined leaf, a leafy twig, a white tuft and a pointed husk.
  The leaves fold along their midribs and four cupped tufts form each boll.
- `MineShape` builds a portal frame, a tapered entrance, the recessed rock walls and floor, and the fractured rock face.
  Interlocking boulders and smaller stones jut out from the working face.
  The mine uses the cave rock scan and an uneven rim. `MinePassageView` reveals rock in place as the face advances.
  Crossing the mouth switches to the underground view and lights the opening with `CaveMouthLight`, shared with the utility tunnel.
- `MineRockShape` — a continuous single-mesh outcrop at the cave mouth. Its rear is embedded beneath the mountain triangles sampled by `MountainShape`. The middle cliff columns are removed, and the mountain triangles are clipped around the tunnel to leave its interior clear.
- `CrateShape` — shared hollow shipping-crate body and lid meshes: chamfered slats with real gaps, end handholds, fitted corner battens, nail heads, floor planks and two low runners. Each crate has its own rear lid hinge and lifting body transform.
- `SignpostShape` — the market post's shared fitted signboard, mounted blackboard, pallet, rounded sheet-metal mailbox and separate order flag. Two decorative storage crates reuse `CrateShape`. The chalkboard uses a static generic price label, without live market values. The mailbox flag animates with the order state. The picking volume covers the board and storage.
- `SteelPipeShape` — a slim hollow steel tube, shared by the item and plan icons and the placement ghost. Thick turns of cloth cover connected insulated sections through bends and branches. Two raised Nettle rope ties secure each end of the wrap.
  Straight, tee, cross and elbow pieces meet side to side at the tile edge, with matching walls and bore.
  Storage piles show lighter tubes in stacked rows. [Plumbing design reference](../docs/art/plumbing-reference.webp).
- `PipeExcavations` — the uneven cut through the turf above a burst pipe. The banks and loose clods beside the opening use the farm's soil scan.
  The cut follows the pipe and exposes its couplings. The worker fills it with the piled earth after the repair.
- `WaterPumpShape` — a bolted steel pressure chamber with a sliding piston, a straight hand lever, and a pivoting link.
  Its enclosed elbow meets the underground pipe beneath the center of the tile, and its needle reads pressure.
  The operator plants both boots and leans into the longer stroke, holding the handle through its slower return.
  The handle and piston are selectable as they move through the stroke.
  [Pressure pump reference](../docs/art/pressure-pump-reference.webp).
- `InstalledPlumbingShape` — the cabin's wall riser into its roof barrel, the placed barrel's low feed and valve,
  and the cooking table's brass tap over a steel splash plate.
  Each quarter of a plumbed farm has a short dark metal sprinkler head just above the soil.
  Each supply comes up through the middle of the building's base.
  `FarmSpray` draws a low crown at each head and loose drops that fall onto the tilled rows.
  The spray follows the Water / Splash effect in [Patch Pixel Effects](https://patch.gg/patch/pixel-effects).
- `FirePitShape` — the campfire's shared ring of eleven irregular faceted fieldstones, ash bed and fitted split Wood with charred ends. A separate shared flame mesh has the flicker pivot, smoke vent and day/night light handles.

### Carried and dropped goods

- Nettle rope's icon is KayKit's Rope bundle A, baked like the food models and recoloured nettle green; its heaps are
  made of a lighter bundle built in code (`ItemShape.RopeBundle`).
  The bundle has 1,248 triangles, over the ceiling for an item model.
- The bug net (`ActorRig.Tool`) is a steel handle of two tubes gripped by its black rubber grip, a brass collar, a wire
  hoop and a long bag of white netting, seen through, that narrows to a rounded end; the icon, the heap and the
  player's hand show the same model.
- The firebug item (`ItemShape.Firebug`) is a beetle with dark wing covers and a yellow-green tail.
- `LanternShape` adds a wooden foot and grip, and steel lid and handle to the glass jar.
  Its icon, ground and hand models share the jar mesh. Worn and heap models use a lighter version of the same profile.
  The firebugs light the inside of the jar. When placed, the wooden foot blocks direct light beneath it.
  Its green light has the reach of a torch, with each live firebug supplying 12% of the torch's baseline light energy.
  Preview it using `./build.py play -- --showcase --lantern`, with `--night` or `--dark`.
  Append `held` or `full-wear` directly after `--lantern` to inspect the lanterns on the player.
  Add `--lantern-motion` to see the lanterns swing while the player starts, jogs, sprints and stops.

- `BackpackShape` — dropped inventory. The body reuses the player's cached six-ring canvas backpack profile through `ActorShape.Backpack`, laid on its back in a ground pose. `BackpackShape` adds ground-resting webbing: slack shoulder straps, a carry loop, a fitted dark opening and a separate curved access flap. The flap animates as the storage lid and has a fog-memory guard.
- `CartShape` — caches the courier cart's hollow tapered tray with a folded rim, continuous pull frame and hand grip, fitted bed supports and axle, dished wheels and handled payment case. Cart loads reuse a `CrateShape.Cargo` version of the slatted crate, omitting hidden interiors and small hardware at this scale. The six crate slots, loose-goods/cash visibility, wheel pivots and courier animation are independent. The courier uses the shared human rig.
- Carried goods on all human roles reuse the same cached `CrateShape.Cargo` mesh as cart loads. It is fitted to the centered carry volume and shared visibility handle. All roles cradle the load from below, with horizontal forearms and the crate seated above the palms.

### Nature

- The winter lake's ice shader draws the same fish school shadows as the water, softened by frost.
  The radial coordinates of the lake mesh and the distance from each ice hole's rim give the time the ice formed.
  Translucent points advance unevenly from the shore and each ice hole's chipped rim. Older ice turns frosty.
  Cracks fork beyond the player's boots into neighbouring tiles. Only the patch underfoot bears the player's weight.
  The player reaches for the rim twice. Each slip releases droplets at both fists and breaks off uneven pieces of ice.
  Record `--showcase --lake-ice freeze` for the two-day time-lapse, `--showcase --lake-ice hole` for the rim closing at dawn and `--showcase --lake-ice fall` for the struggle. The review holds the light at daytime.
- `src/world/environments/terrain/plants/nettles/display/NettleShape.cs` — the nettle, whose leaves are cut out of the
  texture of Poly Haven's photoscanned Nettle Plant at its lightest level of detail, drawn 1.6 times lighter and a little
  greener.
  A plant in the world is built in code: a clump of eight thin stems 0.85 to 1.05 units tall, about waist height, each
  with six pairs of the scan's leaves that turn a quarter round from pair to pair and get smaller towards the top, and
  pale yellow strings of flowers hanging under its three middle pairs.
  The stems and strings take their flat colours from two squares painted into an empty corner of the texture.
  It comes in one of three looks by its id, 1,200 triangles each.
  The item's icon is the scan's tallest sprig at 3.4 times its scanned size, 935 triangles, and a heap is made of the
  smallest.
  Preview nettles and firebugs with `./build.py play -- --showcase --firebugs`, by day with `--day-phase 0.3`.
- `src/firebugs/display/FirebugShape.cs` — a firebug in the air: a dark body with a lantern over it and a soft halo.
- `src/diary/display/PageShape.cs` — a loose diary page: one cupped sheet of aged paper written over in rows of ink,
  built in code after the sheets of NVIDIA's SimReady "Paper" (`paper_stack_a05`, CC BY 4.0), which served only as a
  reference; nothing of it is in the game.
  Preview the floating, lying and falling pages with `./build.py play -- --showcase --diary --diary-fall`.

- Tree3D 1.1.0 supplies the baked tree and berry-bush geometry. Preview it with `./build.py play -- --showcase --trees`.
- `src/world/environments/terrain/plants/trees/display/Tree3DShape.cs` loads shared tree and berry-bush meshes, and cutout foliage shader materials that sway in the wind (`src/world/environments/scenery/display/Wind.cs`) and have a blended twin for fading. It also adds the stem under a tree's baked trunk that starts above the ground; a berry bush gets none.
- `src/world/environments/terrain/plants/trees/display/MangroveShape.cs` builds a low crown above curved prop roots that reach down into the shore. The roots stay with the stump when the tree falls. Its bark and leaves use the existing tree textures, and its crown uses the same wind, shadows and fading.
- Preview the berry bushes in their five stages, from full to picked clean, with `./build.py play -- --showcase --bushes`. Berries attach to foliage-card twigs and thin out in stages as they are picked. The same view shows plain bushes and stumps, one of each half dug out.
- `assets/models/tree3d/` contains the baked meshes, SVG leaf/bark textures, triangle manifest and upstream license notices.
- Regenerate Tree3D output with `./tools/tree3d.py`. Native authoring binaries stay in ignored `.tools/tree3d` and are not needed to play. See [tree3d/README.md](models/tree3d/README.md).
- `src/world/environments/scenery/display/NatureShape.cs` supplies shared meshes for stumps, plain bushes, fruit, rocks, ore deposits and loose ore: vertex-coloured, or for stone and coal smooth with a scan draped over them.
- `NatureShape.Ore` and `NatureShape.OreChips` — color-neutral host/seam and fractured chip geometry shared by iron and tin deposits for each of three seeded variants. Cached material palettes distinguish rusty iron and pale tin. A coal deposit is the stone deposits' rock group (`NatureShape.Rocks`) drawn as the coal scan. Seams are clipped flush into the four-boulder profiles along continuous bedding planes. The tin-ore icon is rendered from the deposit; coal and iron inventory icons use their separate loose-ore models.
- `NatureShape.Scrub` — a plain bush's lobe, a lightweight shape that reuses the resource bush's folded-leaf builder. A bush is a world thing of three lobes (`WorldModels.Shrub`), each a little different in size and green by the bush's id. `NatureShape.ScrubMaterials` holds one material for each of a lobe's five greens, all of one shader, which sways a lobe in the wind, parts it around a walker and lays the foliage grain over it in its own space. Bushes cast shadows and stand on the baked scenery spots `Scenery.Bush` picks.
- `LeafShape` — one shared mesh of twenty-four pointed, folded autumn leaves with tapered stems for the leaf spot.
  Three fixed seeded layouts add variation alongside the ID-based yaw.
  A fully raked leaf spot is hidden. Leaf spots under live oaks reappear at dawn.
  All vertices fit inside the picking radius and height.

## Icons

### Model icons

`icons/` holds icons rendered from the game's own models by `./build.py icons`.
The hotbar prefers them over everything else.
Rerun the command after changing a model.

They cover every item, every building, the Boat, the fallen trunk, the Log, the workers' hard hat and the loose diary page the Diary's cells show.

How they are framed:

- Items show the part of a model that shows them in the world, such as a storage pile's split Wood.
- Wood shows as a short split wedge with bark and pale grain, Wood planks as three boards, and Wood parts as a handle, a grip and two pegs.
- Goods that no world model shows have a model of their own in `ItemShape`, and show one of it.
- The hard hat is the one workers wear, seen from nearly level so its rounded crown, low ridge and short peak show apart.
- Berries show as a small heap of the bush's berries.
- Buildings show as placed, with a finished mine, a ripe farm and a pile full of logs.
- Tools are seen from the side, head up and to the right, and show only the head end (`IconRender.HeadShare` of their length): the head tells one tool from another, and a whole handle leaves it a few pixels at icon size. Everything else is seen from the game camera's angle under the game's sunlight.
- That sunlight comes from the camera's left, so the sides it sees on the right are in shade: a model shows what tells it apart on top or on its left.
- Chisels and hammers have a model per grade. The bench shows the slotted grade lying on its top, and a held hammer shows its own grade.

### SVG glyphs

`ui/` holds hand-written SVG icons:

- Colored menu illustrations named `menu_*` for Build, Backpack, Crafting, Recipe map, Crew and Diary on the bottom bar.
  They sit on matte rounded-square badges and keep their own colors.
  The Crafting header and the trading post's Workers tab use the same illustrations as their bottom-bar badges.
- Line glyphs named `line_*` for panel controls and status badges, tinted in code.
  The building plans use a trash can for the remove selector, jobs use a minus, and the close buttons use an X.
  Crafting and the Goal Log use the same chevrons to show whether a group is open.
- `trade_cart.svg`, `prices.svg` and `mailbox.svg` are colored illustrations for the trading post.
  The cart carries crates, and the chart on the price sheet pairs a green rising line with a red falling line.
  `hardhat_illustration.svg` shows the worker's tall hard hat on the price errand button.
- Food effect glyphs show a sprinting boot for Carb load, a heart with a plus for Protein recovery, a heaped bowl for
  Well fed and a shield for Vitamins. Their badges have distinct colors and sit to the right of the Layer switch.
- `scribble_word.svg` and `scribble_line.svg`, the scribbles a diary day shows where its writing cannot be read: cursive
  loops and arches drawn by a one-off script, whose line, size and spacing go further wrong letter by letter, as
  writing in the dark does, ending in a stroke trailing down the page.
  They are imported at twice their size so they stay sharp.
- `fresh_water.svg` and `berry_jam.svg`, the loose liquids stations hold.
  Fresh water is a blue droplet like the thirst icon, and Berry jam is a rounder drop with a berry mark.

The Craft button uses a dark tint on `craft_button.png`. Its hammer shape comes from the Crafting menu icon (`menu_crafting.svg`).

`ui/` also holds two pictures drawn by an image generator from the explosive charge's icon, for the fuse in a charge's panel:

- `fuse_cord.png`, a straight length of twisted nettle rope, which `src/explosives/display/FuseGauge.cs` draws pale where
  the fuse is still to burn and darkened where it has burned.
- `fuse_spark.png`, the spark at the place the fuse burns.

Both were cut out of a plain background with ImageMagick. Playing does not generate anything.

## Fonts

`fonts/` holds the interface typefaces under the SIL Open Font License, with licence texts beside them.

- Fredoka for headings.
- Nunito for text.
- Caveat for the diary's handwriting.

All three are variable fonts weighted in code.

## Sounds

### Music

`music/` holds the ambient music as 192 kbps MP3.

- Daytime plays `path_to_lake_land.mp3`, `mystic_theme.mp3`, `jazz_jazz_music.mp3`, `jazz_bar.mp3`, `lofi_soul.mp3` and
  `groove_soul.mp3` in order.
- Night plays `forest.mp3` and `soft_jazz.mp3` in order.
- `eerie_crime_background.mp3` and `ominous_horror_soundtrack.mp3` play in turn underground.
- `quiet_perseverance.mp3` plays near the blocked far-side exit.

The cave tracks are used in the game's soundtrack under the [Pixabay Content License](https://pixabay.com/service/license-summary/).
[Eerie Crime Background](https://pixabay.com/music/mystery-eerie-crime-background-310155/) is by Universfield,
[Ominous Horror Soundtrack](https://pixabay.com/music/mystery-ominous-horror-soundtrack-312558/) is by TrenoX8, and
[Quiet Perseverance](https://pixabay.com/music/modern-classical-quiet-perseverance-306991/) is by fhcomposer.

Every ambient track is normalised to -18 LUFS integrated loudness with true peaks below -1 dBTP, so tracks switch without a jump in volume.
Measure a new track with ffmpeg's `ebur128` filter, then apply the gain that brings it to the target.

Credits: Alexandr Zhelanov ([soundcloud.com/alexandr-zhelanov](https://soundcloud.com/alexandr-zhelanov)) and Augmentality (Brandon Morris).

The following tracks are used under the [Pixabay Content License](https://pixabay.com/service/license-summary/).

- `jazz_jazz_music.mp3` is [Jazz - Jazz Music](https://pixabay.com/music/traditional-jazz-jazz-jazz-music-630211/) by Andrii Hroza (andriih).
- `jazz_bar.mp3` is [Jazz Bar](https://pixabay.com/music/traditional-jazz-jazz-bar-592657/) by Aurec.
- `lofi_soul.mp3` is [Lofi Soul](https://pixabay.com/music/lofi-lofi-soul-588903/) by ZephiraMusic.
- `groove_soul.mp3` is [Groove Soul](https://pixabay.com/music/funk-groove-soul-317798/) by The_Mountain.
- `soft_jazz.mp3` is [Soft Jazz](https://pixabay.com/music/smooth-jazz-soft-jazz-621606/) by AtlasAudio.

The campfire songs are [American Western Country](https://pixabay.com/music/modern-country-american-western-country-576992/)
and [Country Music](https://pixabay.com/music/traditional-country-country-music-576986/), both by Monume on Pixabay.
The full songs are Ogg Vorbis so they can start partway through when a listener comes within earshot.
Both are normalised to -18 LUFS integrated loudness.

### Sound effects

`sounds/` holds the sound effects as 320 kbps MP3, apart from the loops `sting_groan` and `steel_pour` in WAV, converted from the supplied files
and peak-normalised.
Variants of one sound are matched in loudness, and a numbered suffix marks them.

The Steam engine's three `steam_engine_chuff` variants come from [David Lawrence's public-domain recording of a narrow-gauge Steam engine](https://commons.wikimedia.org/wiki/File:Steam_engine.ogg).
The chuffs at 27.1, 27.4 and 27.6 seconds are cut to mono, pitched down and equalized for more weight. The Grain mill, Steam press and Water pump play the variants at the engine's exhaust strokes.

Each ingot landing inside the Industrial coke furnace plays one of three `ingot_clink` variants.
Each pairs one of the forging strikes below with a Kenney metal clink and the hollow attack of freefire66’s Bucket Hit.
The three layers play at lower pitches and the hollow ring fades before the next ingot lands.

The Industrial coke furnace uses effects generated with OpenAI Sound and mixed with bottles'
[Sizzle / Acid Burn](https://freesound.org/people/bottles/sounds/382313/) (Freesound, CC0 1.0), recorded on a hot frying pan.
The `steel_pour` loop layers slow folds of wet clay and bubbling mud over the low rumble of moving lava.
The ends overlap in a crossfade so the flow can continue through the loop.
At the mold rim, `steel_overflow` uses a shorter, heavier surge from separate parts of those sounds.
At ground impact, `steel_splash` layers two heavy clay splats with smaller blobs and lets the sizzle die away last.

The anvil, weapon station and steel support pins use three `anvil_work` variants.
The strikes at 0, 6 and 9 seconds come from ldezem's [recording of forging hot steel on a Lokomo anvil](https://freesound.org/people/ldezem/sounds/386121/) (CC0 1.0).
Each is mixed to mono, softened in the ringing frequencies, faded out over its decay and matched in loudness.
The supplied metal strikes play as `flint_strike` when lighting a torch or fuse.

The campfire's solo sounds are mono MP3s with the leading silence cut and short fades at the ends.
The loudest 400 ms of each cut is brought to -22 LUFS.
`campfire_drum_1`, `campfire_drum_2` and `campfire_drum_4` were almost all bass under 100 Hz, which small speakers do
not play. They are brightened with ffmpeg first, `highshelf=f=300:g=12,equalizer=f=2000:t=o:w=2:g=6`, and limited to
-2 dB peaks after levelling.
`campfire_drum_4` has little above 500 Hz to raise, so it stays the dullest of the four.
Each `campfire_guitar` strum is cut to 2 s, fading out over its last half second.
The harmonica chords of 0.15 s or less were left out.
The originals come from Pixabay under the [Pixabay Content License](https://pixabay.com/service/license-summary/):

- `campfire_drum_1` and `campfire_drum_2` are a single kick and the four-kick loop from LazyChillZone's
  [Simple Drum Kick Loop](https://pixabay.com/sound-effects/musical-simple-drum-kick-loop-230756/).
- `campfire_drum_3` is the whole [Drum Beat 02](https://pixabay.com/sound-effects/musical-drum-beat-02-36276/)
  from freesound_community. `campfire_drum_4` is IFM123's
  [Awesome Kick Drum](https://pixabay.com/sound-effects/musical-awesome-kick-drum-41824/).
- `campfire_guitar_1` and `campfire_guitar_2` are u_op8btczor7's
  [Guitar F Strum](https://pixabay.com/sound-effects/musical-guitar-f-strum-508252/) and
  [Guitar C Strum](https://pixabay.com/sound-effects/musical-guitar-c-strum-504874/).
- `campfire_guitar_3` and `campfire_guitar_4` are SOUND_GARAGE's
  [Em Guitar Chord Strum 1](https://pixabay.com/sound-effects/musical-em-guitar-chord-strum-1-309534/) and
  [Em Guitar Chord Strum 8](https://pixabay.com/sound-effects/musical-em-guitar-chord-strum-8-309539/).
- `campfire_harmonica_1` through `campfire_harmonica_17` are individual chords from Samuel_Copier_Country's
  [Cowboy with a Diatonic Harmonica](https://pixabay.com/sound-effects/musical-cowboy-with-a-diatonic-harmonica-267513/).
  `campfire_harmonica_18` through `campfire_harmonica_28` are chords from the same artist's
  [Wild West Harmonica](https://pixabay.com/sound-effects/musical-wild-west-harmonica-267552/).

These were made with ffmpeg from Kenney's sounds:

- `mine_ore`: a pickaxe strike is an anvil clink pitched down over the rock footstep and a low axe knock.
- `bellows_pump`: shaped brown noise over a soft, muffled fire catch.
- `start_fire`: a thruster burst pitched down and muffled into a soft whoomp.
- `torch_out`: the same burst, lower and darker, fading out over most of a second.
- `bench_work`: the axe knock, and two lower thumps made from it, one over a heavy wooden knock.
- `take_down_building`: four plank drops a fraction of a second apart, each quieter than the last.
- `grind_mortar`: snow footstep grains for the pestle's two rounds and a light tap as it comes down, one 1.8 second loop.
- `rustle`: cloth handling, for packing crates and for picking plants by hand.
- `butcher_carcass`: knife slices pitched lower and muffled, so they read as tearing meat.

`wolf_hit`, `place_building`, `rail_clink` and `buy_coins` are Kenney's punch and wood impacts, metal clinks and coins as they are.

`bucket_hit` is freefire66's [Bucket Hit](https://freesound.org/people/freefire66/sounds/175948/) from Freesound
(CC0 1.0), also released on [Pixabay](https://pixabay.com/sound-effects/film-special-effects-bucket-hit-89027/).
The Freesound preview is mixed to mono, trimmed to the hit and its decay, faded at both ends and peak-normalised.

`goal_new` is universfield's "New notification 040"
([Pixabay 493469](https://pixabay.com/sound-effects/technology-new-notification-040-493469/)).
`goal_completed` is universfield's "New notification 067"
([Pixabay 138695](https://pixabay.com/sound-effects/film-special-effects-new-notification-067-138695/)).
Both are recordings supplied for this project.
Each is mixed to mono, has the silence cut from its start, is faded at both ends and peak-normalised.

`dig_earth`, `dig_toss` and `dig_up` are cut with ffmpeg from "Digging with shovel" by freesound_community (Pixabay 63069), a recording supplied for this project: four cuts of the blade going into soil, four of soil thrown off it and one heavy heave of earth for a stump or bush coming out.
Each cut is faded at both ends, and the cuts of one sound are brought to one mean level.

`wolf_howl` (a lone wolf, the night's first howl), `wolf_howl_group` (the pack answering) and `hire_sign` (a pen signing paper, cleaned of rumble and room noise) were supplied for this project.

`wolf_growl_approaching` variants 3–5 are cut from [Very angry dog](https://freesound.org/people/locontrario23/sounds/395921/)
by locontrario23 (Freesound, CC0 1.0), also published on
[Pixabay](https://pixabay.com/sound-effects/nature-very-angry-dog-101287/).
Each growl is faded at both ends and matched to the mean loudness of the first two variants.

`wolf_snarl` is [six_as_growl_female.wav](https://freesound.org/people/xpoki/sounds/432751/) by xpoki
(Freesound, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)): the Freesound preview, faded at both ends.

`rake_leaves` uses three pulls cut from [Pushing Leaves](https://freesound.org/people/jimmybombimmy/sounds/368022/)
by jimmybombimmy (Freesound, CC0 1.0), also published on [Pixabay](https://pixabay.com/sound-effects/film-special-effects-pushing-leaves-31404/).
Each cut is faded at both ends and peak-normalised.

`door_knock` is "Door bang 1.wav" by freesound_community (Pixabay 14449), a recording supplied for this project: its three knocks on a door, each cut into its own variant, faded at both ends and brought to one mean level.

`door_rattle` is "Rattling door" by alegemaate ([freesound 364682](https://freesound.org/people/alegemaate/sounds/364682/)), released under CC0 1.0: the two rattles of freesound's preview of it, each cut into its own variant, faded at both ends and brought to one mean level.

`door_lock` (a key turning in a lock, with the silence cut from both ends) and `door_scratch` (four scratches on a door) were recorded for this project by its author, faded at the ends and peak-normalised.

`beehive_coke_oven_fall` remixes the existing `wood_rocks_inventory`, `takedown_scream`, `bucket_hit` and `rock_blast` clips into a Coal slip, short cry and hollow impact. The main impact lands 0.35 s into the cue.

`tug_scream` is the first second and a half of "Male horror scream" (Pixabay 123080), and `takedown_scream` is "Man pain scream 02" (Pixabay 567205) with the silence cut from both ends: recordings supplied for this project, faded at the ends and brought to one mean level.

`footsteps_default` is cut with ffmpeg from "Footsteps_Grass_1" by freesound_community (Pixabay 6810, artist SilentStrikeZ on Freesound), a recording supplied for this project: six single steps, each 0.34 seconds from just before the foot lands, faded in over 15 ms and out over its last 120 ms.
Each step's loudest 400 ms of heard loudness, counting the silence after it, is brought to -23.3 LUFS, the mean of the steps it replaced.

`footsteps_gravel` is cut the same way from "Going on a forest road gravel and grass" by freesound_community (Pixabay
6404, artist straget on Freesound), a recording supplied for this project: six single steps on gravel, each 0.34 seconds
from just before the foot lands, with the same fades.
Each is brought to the grass steps' -23.3 LUFS by the same measure, and plays at the same level in the mix, so a step on
gravel is no louder than one on grass.

`page_turn` is cut with ffmpeg from "Foley paper handling & page turning SFX" by lenspulse (Pixabay 584919), a
recording supplied for this project: its three page turns, each cut into its own variant, faded at both ends and brought
to one mean level.
`paper_fall` is the first four seconds of "Rustling paper" by freesound_community (Pixabay 46380), a recording supplied
for this project, faded at both ends and brought up to just under full scale.

`sting_groan` is "Male Groan of Pain" by DRAGON-STUDIO (Pixabay 357971), a recording supplied for this project: mixed
to mono, since what differs between its two channels is 44 dB quieter than the groan, faded in over 10 ms and out
over its last 60 ms so its loop does not click, and peak-normalised.
It is a 16-bit WAV, which Godot imports compressed (QOA) and set to loop, because the game starts it at a random
moment and an MP3 would stall the frame getting there ([DESIGN](../docs/DESIGN.md#sound-effects)).
A torch burn in a crawl plays a short part of that groan with a generated scorching hiss on each hit.

`stomach_growl` is "yet more stomach sounds" by freesound_community (Pixabay 97719, artist Darsycho on Freesound), a recording supplied for this project, with the silence cut from both ends: four seconds of three rumbles.

The tree sounds are cut and mixed with ffmpeg from three recordings supplied for this project, a tree bending and two trees falling:

- `tree_crack`: the cracks before each fall's landing, the bend's creak and its loose ticks, and one fall's crack laid over the other's cracks.
- `tree_bend`: the bend's 1.8 seconds of tearing, cleaned of background noise; its creak, ticks and last tearing joined into one; and a fall's crack leading into the tearing slowed down.
- `tree_crash`: each fall from its landing on, the first fall's second thud over the other's settling crown, and both landings mixed at different pitches.

Each variant's loudest tenth of a second is brought toward one level, with a limiter taking at most 4 dB off the peaks, or 6 dB off a crack's.

The shotgun's sounds are cut with ffmpeg from four recordings supplied for this project, used under the
[Pixabay Content License](https://pixabay.com/service/license-summary/), each mixed to mono:

- `shotgun_shot` is the first second of freesound_community's
  [shotgun shot](https://pixabay.com/sound-effects/film-special-effects-doom-shotgun-2017-80549/), faded out over
  its last fifth of a second and levelled to -16 LUFS, as the explosions are.
- `shotgun_shell_in`, a shell pushed into a barrel, is freesound_community's
  [Shell Load](https://pixabay.com/sound-effects/film-special-effects-shell-load-87813/) with the silence cut from
  both ends, peak-normalised.
- `shotgun_break`, the barrels dropping open and snapping shut, is the second of the four sounds in melbeebelbee's
  [Gun Full Reload Spaced](https://pixabay.com/sound-effects/film-special-effects-gun-full-reload-spaced-385104/),
  peak-normalised.
- `shotgun_empty`, the click of an empty shotgun, is the two clicks of SoundReality's
  [Button 3](https://pixabay.com/sound-effects/film-special-effects-button-3-214381/) with the silence cut from both
  ends, peak-normalised.

Spent casings reaching the ground play `rail_clink`.

Credits: Kenney ([www.kenney.nl](https://www.kenney.nl)) and Little Robot Sound Factory ([www.littlerobotsoundfactory.com](https://www.littlerobotsoundfactory.com)).

`mine_cave_in` uses iwanPlays' [Bricks/Stones/Rocks/Gravel Falling](https://freesound.org/people/iwanPlays/sounds/567249/) (CC0 1.0).
The mono mix starts with a few settling pebbles. The main fall starts 0.42 seconds later, slowed to 90% with a lower layer at 60% for the heavy impacts.
It fades as the last stones settle and measures about −16 LUFS.

`explosion`, an explosive charge going off, is [Explosion](https://pixabay.com/sound-effects/film-special-effects-explosion-80108/),
and `rock_blast`, laid over it when the blast brings down a wolf den, is
[Explosion FX](https://pixabay.com/sound-effects/film-special-effects-explosion-fx-343683/).
Both are recordings supplied for this project, used under the
[Pixabay Content License](https://pixabay.com/service/license-summary/), mixed to mono, levelled to -16 LUFS and faded
out over their last quarter second.

### Intro film

`intro.ogv` is the intro film the game opens with: 480×270, 15 frames a second, Ogg Theora with Vorbis sound.
It is made from frames the game draws ([README](../README.md#intro-film)); make it again after changing a model it
shows.

`intro/` holds the sounds only the film uses, mixed into it with the game's own sounds and music; a `.gdignore` keeps
them out of the game.

- `hit.mp3`, `boss.mp3` and `bag.mp3` — the bat on the computer, the boss yelling and a bag being packed and zipped,
  supplied for this project.
- `tinnitus.ogg` — 4.4 seconds of Klangkobold's "Tinnitus".
  It builds under the boss's voice and carries into the stare.
  [Pixabay recording](https://pixabay.com/sound-effects/film-special-effects-tinnitus-7048/) ·
  [Original recording, CC0](https://freesound.org/people/Klangkobold/sounds/455304/).
- `train.mp3` — six seconds of "Inside old train" by kokoreli777 (Pixabay 169418).
- `slow_motion.ogg` — the slow-motion sound under the bat swing, synthesized for this project from descending harmonics and filtered noise.
- `office.mp3` — thirteen seconds of "IT office 3" by thellywellyn (Pixabay 535970).
- `office_room.mp3` — thirteen seconds of "Office ambience 01 (owi)" by freesound_community (Pixabay 57193), laid over
  it.
- `dance_beat.ogg` — twelve beats of drums, bass and synth chords at 135 beats per minute, synthesized to time the
  catgirl's dance in its preview; the film does not play it.
- `mouse_click.ogg` and `mouse_release.ogg` — the first mouse click and mouse release of Kenney's
  [UI Audio](https://kenney.nl/assets/ui-audio) pack, CC0 1.0, downloaded from Patch's asset library (patch.gg).

The train and office recordings were downloaded from Pixabay; their titles and authors are as the downloads' file names
give them.

## Provenance

The ground textures in `environment/terrain3d/textures/` are packed from two [ambientCG](https://ambientcg.com)
photoscans, Grass004 and Rock030, released under CC0 1.0; `tools/ground_textures.py` downloads the pinned
1K PNG archives, checks their SHA-256 and packs them at 512 px with `tools/pack_textures.gd`.
The model surfaces in `models/surfaces/` come the same way from Wood049, Metal038, Rock030, Fabric061, Ground037 and
Moss002, packed at 256 px by `tools/surface_textures.py` with the same script: a grain EXR holding each pixel's
brightness around the photoscan's mean as a multiplier, at the ground's detail strength, and the normal PNG. The cloth
weave keeps all of its contrast and is drawn coarse, since a fabric scan is nearly even at the game's distance.
The scans come through the same script at their full 1K size, so their marks stay sharp at full zoom: rock from
ambientCG's Rock026, cave rock from its [Rocks016](https://ambientcg.com/view?id=Rocks016), coal from its Rock035 and
gravel from its Gravel004, which the ground also draws on gravel paths.
Soil comes from the Poly Haven photoscan Red Laterite Soil Stones by Amal Kumar, released under CC0 1.0.
The shores in `environment/lake/` are two [Poly Haven](https://polyhaven.com) photoscans by Rob Tuytel, released under
CC0 1.0 and drawn with their own colours and parallax, both at 2K and one tile 15 world units: Aerial Beach 01 for the
sea coast's sand, and Coast Sand Rocks 02 for the mossy, stony ground around the lake.
Worn ground and the woods' floor in `environment/terrain3d/` are the Poly Haven photoscans Brown Mud Leaves 01 and
Forest Ground 01 by Rob Tuytel at 2K, and the meadow's moss patches are Aerial Grass Rock by Rob Tuytel at 4K, all
released under CC0 1.0 and drawn with their own colours and parallax.
`tools/polyhaven_textures.py` downloads the pinned JPEG colour, OpenGL normal and height maps and checks their SHA-256.
The water in `environment/lake/` is a port of the
[Realistic Water Shader](https://godotshaders.com/shader/realistic-water/) by UnionBytes (Achim Menzel), with its demo
project's normal, flow, foam and caustic textures, all released under the MIT licence in `environment/lake/LICENSE`.
`tools/water_textures.py` downloads the pinned textures and checks their SHA-256.
The meshes in `models/food/` are baked from four models of [Kenney's Food Kit](https://kenney.nl/assets/food-kit), released under CC0 1.0, as [Patch's asset library](https://patch.gg) serves them: re-packed, with the texture inside the file, and scaled to real size.
`tools/food_models.py` downloads the pinned files, checks their SHA-256 and bakes them with `tools/bake_models.gd`.
The meshes and the texture in `models/nettle/` are baked from two CC0 1.0 models as [Patch's asset library](https://patch.gg) serves them:
[Nettle Plant](https://polyhaven.com/a/nettle_plant) by Rob Tuytel and Rico Cilliers (Poly Haven), at its lightest level of detail, and
[Rope bundle A](https://kaylousberg.itch.io/rpg-tools-bits) by Kay Lousberg (KayKit RPG Tools Bits).
`tools/nettle_models.py` downloads the pinned files and checks their SHA-256; `tools/bake_cards.gd` bakes the two nettle sprigs the item is drawn with, each with its place on the shared texture, saved at 512 px, and `tools/bake_models.gd` bakes the rope bundle's palette colours into its corners.
A firebug's glow colours follow the fireflies effect of [pixelfx](https://patch.gg/patch/pixel-effects), Patch's pixel
effects library (MIT), which adapts Sprite Fusion's open-source fireflies by Hugo Duprez (MIT).
The dug hole comes from Kenney's Pirate Kit under CC0 1.0. [Kenney's Pirate Kit](https://kenney.nl/assets/pirate-kit)
Patch supplies the GLB. [Hole asset page](https://patch.gg/create/toolbox/assets/kenney:pirate-kit/hole.glb)
`tools/bake_models.gd` bakes its palette and 286 triangles into `models/hole.res`.
The source GLB has SHA-256 `5d237b5bb48dee8ebb05dafda086fde907c34364fcfe3e4d6a65386db48ce4f8`.
[Download the source GLB](https://assets.patchusercontent.com/sha256/5d237b5bb48dee8ebb05dafda086fde907c34364fcfe3e4d6a65386db48ce4f8/hole.glb)

No other external game art or third-party packs are used.

### Badlands steppe

`src/world/environments/badlands/display/BadlandsMesh.cs` builds the rocky ground from `BadlandsTerrain`'s metre grid.
`environment/badlands/ground.gdshader` blends the valley's rock, grass and soil scans with subtle weathered strata.
`BadlandsPlants` reuses the valley's meadow grass and Tree3D bushes and birches, with dry and green foliage, and builds reed clumps in the lake reeds' sizes and colours.
The river and streams are the ground mesh cut at the water's level and drawn with the lake's water material.
`BadlandsPortal` draws the far cave mouth, with its opening aligned to the overlapping cave floor.
All meshes and materials are prepared during loading and included in the world warm-up.
