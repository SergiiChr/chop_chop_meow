# Economy rules

Prices, wages and demand live in `src/world/model/GameTables.cs`.
`tests/EconomyChecks.cs` runs these rules on every `./build.py check` and prints the numbers it measured as `Economy:` lines in `build/test.log`.

To tune: change the data, run the tests, and read those lines before and after.

A Crafting bench costs 10 Wood. It makes a Wood crate from 6 Wood with a Wooden mallet in 10 base seconds. A chisel makes 2 Wood parts from 1 Wood in 10 base seconds, by hand or at the bench.

At the crafting bench, one stone makes two stone bricks and one gravel with a steel chisel, or ten gravel with a
steel hammer. Either recipe takes 10 base seconds.

One steel bar makes one stackable steel pipe at the anvil with a steel hammer in 10 base seconds.
A pipe tile costs one steel pipe.
A building takes ten steel pipes in its Plumbing slot.
The Water pump costs four steel bars, ten stone and four wood parts. Under steam, it burns one Coal per 16 seconds and draws one liter of water per 8 seconds directly from the lake.
A reusable bottle takes one steel sheet and one wood part at a bench with a steel hammer.
An empty lantern takes one glass jar, one steel sheet and one wood part at a bench with a steel hammer.
Up to ten caught firebugs fit inside.
Town sells a Fishing rod for 25 coins. At the crafting bench, one Nettle rope makes five Nettle fish line.
Restringing uses one Nettle fish line. The crafting bench weaves a Nettle fish net from 20 Nettle fish line without a tool.

A weapon station costs ten planks, two steel sheets and four steel parts.
The Workshop costs 32 Wood and 24 Stone. Its plan is available from the start.
There, one steel pipe makes ten shotgun shell casings with a steel chisel in 10 base seconds, one casing, one black
powder and one steel part make one shotgun shell in 2 seconds at the lever, and two steel pipes, two wood parts,
two steel parts and one nettle rope make a makeshift shotgun with a steel hammer in 10 base seconds.
None of them is traded. A spent casing picked up again is a casing for the next shell.

Tunnel lining consumes 400 stone bricks, 100 sand and 300 liters of water.
The utility tunnel, rubble clearing and lining each cost three worker-days at the face, excluding trips for tools,
settlement storage and the lining supplies.
Clearing yields one stack of 64 stone per hour of shovel work, and the last part-hour its share, carried to storage in loads of up to 12.
The caves start with 13 saltpeter deposits of 10 to 200 saltpeter each. At dawn the minimum colony of four bats can leave one new deposit of 10 saltpeter on an unused wall.
Each eight additional bats can leave one more deposit. The full colony of 28 bats can leave four deposits in a night, each holding 10 to 200 saltpeter. In between, the range of deposit sizes grows with the colony.

The volcano crater's two hand deposits supply the first batches that use Sulfur. For repeat production, a Sulfur quarry needs an equipped crew and accepting storage.
Black powder uses one in-game Sulfur per batch.

## 1. Prices and whole chains

Each good Town trades has its `Price` in `Market.Goods`, and the crate has `Market.CratePrice`.
A good in the middle of a chain, such as flour, dough or an iron bar, has no value of its own.
A good is judged by its whole chain: every step from the ground up against what a crate of it sells for.

The Land ownership map lists each Badlands claim at 5,000 coins. The bank pays first, then the buyer's backpack covers the remainder. A geological survey costs 100 coins and uses the same payment order.

A crate's chain cost is:

- the worker-days of every step, measured by running real workers through whole days (gathering, water, each station), at a worker-day's cost (section 2);
- the coins spent buying what a harvest uses up: a farm plot sows 1 seed and 1 fertilizer, gets 2 seeds back and buys the fertilizer;
- the Wood crate itself, made from split Wood, and packing it at a packing station, measured the same way: one worker packs 19 crates a day.

The estimate leaves out deliveries between stations, watering trips to farm plots and hauling to market.

A farm plot's work comes from its data: a harvest takes 1 worker-day (`FarmDef.HarvestWorkdays`) and gives 4 Wheat or 4 Cotton after 3 days of watered growth (`GrowDays`).
Town sells Cotton seeds like Wheat seeds, four per crate at 1 coin per seed plus the crate.
At the crafting bench 2 Cotton make 1 Cloth. The remaining 2 Cotton, that Cloth and 1 Nettle rope make 4 Pipe insulation.
Each recipe takes 10 seconds before work speed modifiers. One insulation covers one existing pipe. A new section also costs 1 Steel pipe.

The table shows the growth wait and the days one worker needs to make a crate from nothing, including a quarter of a harvest for a crate of bread.
One wheat grinds into 1 flour, kneads into 3 dough and bakes into 12 bread, a crate.
Meat comes from wolves the player kills at night, which no worker's day accounts for, so goods made from it are not costed.

The check fails if a crate of any costed good sells for no more than its chain costs.
A crate is judged at the full price, which a whole sale gets (section 3).
Measured, at 18 coins a worker-day, a crate of 12 and full price:

| Good | Worker-days | Labor | Bought | Cost | Sells for | Profit | Waits | One worker |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Berries | 0.57 | 10 | 0 | 10 | 13 | 3 | | 0.6 days |
| Bread | 0.40 | 7 | 0.8 | 8 | 30 | 22 | 3 days | 3.4 days |
| Canned jam | 11.10 | 200 | 0 | 200 | 963 | 763 | | 11.1 days |
| Steel axe, pickaxe, shovel | 1.11 | 20 | 0 | 20 | 471 | 451 | | 1.1 days |
| Steel hammer | 0.70 | 13 | 0 | 13 | 243 | 231 | | 0.7 days |

Not costed: raw meat, burnt steak, meat stew and canned meat stew.
A crate of canned jam needs 240 berries and 6 tin ore. Town buys the cans, not loose or bottled jam.
The `Economy:` lines print this table on every run.

## 2. Hiring

### Cost

The economy checks use the Base daily wage of 18 coins for one worker-day. The downpayment is excluded from that calculation.
Base hires cost 60 coins up front, Motivated hires cost 120 with a wage of 25 per day, and Skilled hires cost 250 with a wage of 50 per day.

Wages are paid at dawn from the trading posts' wage slots first, where sale coins land, and then from the backpack.
The slot has no limit, so every sale coin lands there.
Workers on medical leave receive their full daily wage.
Workers who spent time inside a mine while either unsafe setting was active receive twice their full wage for that day.

### Output

Worker output is measured by running one worker through a whole day: walking, hauling, lunch and the ferry to and from Town included, with chests 2.5 tiles away and steel tools at the bench.
A product's worker-days are its materials' worker-days plus one over its station's daily output.
Each good is judged by a full crate of it, making and packing the crate included.

- A hired berry picker barely breaks even: 0.9 to 1.25 times a worker-day's cost. Bushes fruit once a day (`BerryRegrowHours`), so one picker brings in two crates of berries a day, within what Town takes at the full price.
- A worker in a steel tool chain earns at least 4 times their pay.
- A cook earns at least 1.5 times their pay.
- A longer chain earns more per worker-day than a shorter one, comparing tools with tools and food with food.
- Goods made from meat are left out: meat comes from wolves at night, when workers are home.
- A harvest takes 1 worker-day and returns 4 wheat, 1 seed beyond the one sown and 1 grass for 1 fertilizer; each wheat becomes a crate of bread, so a bread chain earns about 4 times its pay.

### Measured output

The `Economy:` lines in `build/test.log` list each job's output per worker-day and each product's coins per worker-day for a crew sized so no one waits.
A starter crew of one worker per job (ore, coal, wood, stone furnace, reinforced furnace, anvil and bench) is held back
by the reinforced furnace, and still earns several times its pay.

Wood burns for 5 seconds, Charcoal for 10 and Coal for 15 at crafting stations.
Craft loads whole pieces for each full batch. A 12-second stew loads three Wood, two Charcoal or one Coal.
Leftover fire time can carry into the next batch. A stocked station also burns fuel while idle.

The Beehive coke oven spends four Coal per load and finishes three Coke in 24 seconds. Coke has no Town price. The Metalworking book has a base price of 60 coins and costs 75 from Town.

The Industrial coke furnace holds up to 18 Steel bars. A Steel beam uses six.
One Coke heats a cold pot in 14 seconds and burns for 60 seconds in total. Melting a load takes 2 seconds at working temperature.
The fire takes another Coke while there is steel in the pot or a defective casting to remelt. Without fuel, the pot cools in 14 seconds.
Remelting recovers the steel in the defective casting. An overflow also spends one bar on Steel waste. Steel beams and Steel waste have no Town price.

A Steam cylinder or Steam flywheel takes two Steel bars from the Industrial coke furnace’s pot. The furnace burns Coke as it heats and melts steel.
A Steam engine takes one Steam cylinder, one Steam flywheel, two Steel parts and two Steel sheets. The Workshop uses 18 base seconds of fitting and 5.5 seconds of checkout.

The Steam press costs 10 Stone bricks, 4 Steel bars and 4 Steel sheets. The Steam engine fits separately.
One Coal and one liter of water cover six seconds of powered operation. A partial charge stays available for the next batch.
For a player or a base worker, Steel parts, Steel sheets and Tin sheets take about 1.39 seconds under steam or 2.78 seconds at the Anvil with a Steel hammer.
Steel pipe takes about 2.78 seconds under steam or 5.56 seconds at the manual Anvil.

A Grain mill batch grinds 16 wheat into 16 Flour in 32 powered seconds on 4 Coal and 8 L of water. The mortar recipe takes 10 base seconds of attended work per Flour, or 160 seconds for the same 16 wheat.

## 3. Demand

Each good Town takes has `Daily`, `Steady` and `Drop` in its `Sells` entry in `Market.Goods`:

- A sale pays every unit at the price before it, so selling in bulk loses nothing; the sale then lowers the price.
- The first `Steady` units sold keep the full price. Past them, each crate's worth sold takes `Drop` off the full price, down to a quarter of it.
- A day restores what selling `Daily` units takes, so selling each good's daily amount every day is sustainable: the next day's sale pays the same.

| Good | Daily | Steady | Drop per crate |
|---|---|---|---|
| Berries | 36 (3 crates) | 36 | 5% |
| Raw meat and burnt steak | 24 (2 crates) | 24 | 5% |
| Bread, meat stew, canned jam and canned meat stew | 24 (2 crates) | 24 | 5% |
| Steel axe, pickaxe, shovel and hammer | 12 (1 crate) | 0 | 50% |

- Food is a steady staple: its daily amount sells at the full price, and past it the price slips slowly.
- Tools react sharply: a crate of one tool sells at the full price and takes half off it, so a second sale straight after fetches half. A day wins back half the full price.
- Selling past the basket keeps that good cheap for days.

Tools bring in most of a day's basket, food somewhat less and the crates a little; the `Economy:` lines give the totals.

## 4. Trade

- Buying costs 1.25 times the base price, crate included for boxed goods. Sale prices never exceed the base, so buying to resell always loses.
- A sale pays back each crate's price. Count crates as packaging that pays for itself, not as profit.
- The cheapest way to recover a lost axe is berries: a steel axe costs about four crates of berries.
- The handheld saw costs 49 coins. One person takes 8 seconds of sawing to turn a full Log into 20 Wood planks, before walking to the Log or picking up the boards. Smaller or partly split Logs give their share of 20, rounded up.
- In the Sawing station preview, two people cut one full Log into 20 Wood planks in 1.8 seconds of active work. Add each Log delivery, the walks to the joint saw and picking up the output to measure the whole job.
