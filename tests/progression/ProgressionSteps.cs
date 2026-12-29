using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static PlayerSteps;
using static WorldSteps;
using static GatheringSteps;

/// <summary>Steps of the playthrough from a fresh start: its stages, and selling at the trading post and buying from it.</summary>
internal static class ProgressionSteps {
    /// <summary>Puts full crates of an item on a trading post's cart, sells them and takes the coins once the cart is back.</summary>
    public static void SellCrates(World world, Thing sign, string item, int crates) {
        for (int i = 0; i < crates; i++) LoadCrate(world, sign, item, world.Data.CrateCapacity);
        Require(world.Sell(sign), $"the trading post should send {crates} crates of {item}");
        UntilCartsReturn(world);
        CollectCoins(world, sign);
    }

    /// <summary>Takes the coins in a trading post's wage and output slots into the backpack.</summary>
    public static void CollectCoins(World world, Thing sign) {
        world.Transfer(sign.Wages!, world.Backpack, Inventory.Coins, sign.Wages![Inventory.Coins]);
        world.Transfer(sign.Output!, world.Backpack, Inventory.Coins, sign.Output![Inventory.Coins]);
    }

    /// <summary>Buys one of an item at a trading post and takes it into the backpack once the cart brings it.</summary>
    public static void BuyOne(World world, Thing sign, string item) {
        Require(world.Coins >= world.LotPrice(item), $"the backpack should hold the {world.LotPrice(item):0.00} coins one {item} costs, not {world.Coins:0.00}");
        Require(world.Buy(sign, item, 1), $"Town should sell a {item}");
        UntilCartsReturn(world);
        Require(world.Transfer(sign.Output!, world.Backpack, item, 1) == 1, $"the bought {item} should arrive at the trading post");
    }

    /// <summary>A stone chisel from loose stones opens wood crafting by hand, which leads to the bench, its mallet and crates.</summary>
    public static Thing MakeCratesFromGatheredMaterials(World world, Thing tree, Thing stone, Thing bush) {
        GatherUntil(world, tree, "wood", 128);
        Require(world.GatherBlock(stone)?.Contains("pickaxe") == true, "a boulder should wait for a pickaxe the player does not start with");
        // A chisel and the trading post that sells the first pickaxe take 6 stone, picked up loose.
        for (int i = 0; i < 6; i++) PickUp(world, world.Add(ThingKind.LooseStone, Site(4 + i, 4), 1));
        // Four crates buy the pickaxe, four buy the saw, two buy the steel hammer and one goes with the first steel tool sold.
        GatherUntil(world, bush, "berries", 132);

        CraftByHand(world, "stone_chisel", 1);
        CraftByHand(world, "wood_parts", 2);
        CraftByHand(world, "wood_hammer", 1);
        Require(world.Backpack["wood_parts"] == 3, "hand crafting should turn wood into parts");
        Require(world.Backpack["wood_hammer"] == 1, "hand crafting should turn wood into a mallet");
        var bench = BuildAt(world, ThingKind.Bench, Site(28, 28));
        Require(world.SlotTool(bench, "wood_hammer") && world.BenchTool(bench, "hammer") == "wood_hammer", "the mallet should go into the bench's hammer slot");
        world.QueueBatch(bench, "crate", 10);
        CompleteBatches(world, bench, "crate", 10);
        world.Collect(bench);
        Require(world.Backpack["crate"] == 10 && world.Reached("crate"), "the bench should make crates from split Wood with the Wooden mallet slotted");
        return bench;
    }

    /// <summary>The first pickaxe is bought with berry money: four crates of berries pay for it.</summary>
    public static Thing BuyFirstPickaxeWithBerryCrates(World world, Thing iron) {
        var sign = BuildAt(world, ThingKind.Signpost, Site(34, 25));
        SellCrates(world, sign, "berries", 4);
        Require(world.Reached("sold"), "selling crates of berries should meet the sold milestone");
        BuyOne(world, sign, "steel_pick");
        Require(world.GatherBlock(iron) == null, "the bought pickaxe should unlock mining deposits");
        return sign;
    }

    /// <summary>Sells another four berry crates after Town has restocked its demand and buys the handheld saw.</summary>
    public static void BuySawWithBerryCrates(World world, Thing sign) {
        Work(world, world.Data.DaySeconds, () => world.UnitPrice("berries", buying: false) >= world.Data.Market.Goods["berries"].Price);
        SellCrates(world, sign, "berries", 4);
        BuyOne(world, sign, HandheldSaw.Item);
    }

    /// <summary>
    /// Two more crates of berries buy the steel hammer the anvil needs, which only Town sells before there are
    /// steel parts.
    /// </summary>
    public static void BuySteelHammerWithBerryCrates(World world, Thing sign) {
        Work(world, world.Data.DaySeconds, () => world.UnitPrice("berries", buying: false) >= world.Data.Market.Goods["berries"].Price);
        SellCrates(world, sign, "berries", 2);
        BuyOne(world, sign, "steel_hammer");
    }

    /// <summary>
    /// Mined ore and coal become iron bars at a stone furnace and steel at a reinforced one, and the bought steel hammer
    /// hammers steel parts at the anvil for two steel pickaxes at the bench, which also makes two more crates.
    /// </summary>
    public static void MakeSteelToolsFromMinedOre(World world, Thing stone, Thing iron, Thing coal, Thing bench) {
        // Isolate the production steps from combat. Campfires no longer stop a complete pack.
        if (!world.Dusk) RunUntilPhase(world, world.Data.DuskStarts + .01f);
        RemoveWolves(world, _ => true);
        ShutDens(world);
        GatherUntil(world, stone, "stone", 52);
        GatherUntil(world, iron, "iron_ore", 26);
        GatherUntil(world, coal, "coal", 19);
        // Smelting and the first steel sale run on into the night.
        // The work sites stand by two campfires, stocked to burn through the night.
        foreach (var site in new[] { Site(25, 26.5f), Site(31, 28) }) {
            var fire = BuildAt(world, ThingKind.Campfire, site);
            Require(world.Transfer(world.Backpack, fire.Inventory, "wood", 3) == 3, "a campfire should take wood to burn through the night");
        }
        var furnace = BuildAt(world, ThingKind.Furnace, Site(25, 25));
        world.SetRecipe(furnace, "iron_bar");
        world.LoadBatch(furnace, 13);
        Require(furnace.Inventory["iron_ore"] == 26 && furnace.Burner!["coal"] == 13,
                "loading the furnace should transfer the recipe inputs, and one fuel per batch into its fuel slot");
        CompleteBatches(world, furnace, "iron_bar", 13);
        world.Player = furnace.Pos;
        world.Collect(furnace);
        Require(world.Backpack["iron_bar"] == 13, $"player should collect bars actually smelted by the furnace from mined ore: {string.Join(", ", world.Backpack.Items.Select(p => $"{p.Key}={p.Value}"))}");

        var reinforced = BuildAt(world, ThingKind.Reinforced, Site(31, 25));
        world.SetRecipe(reinforced, "steel_bar");
        world.Player = reinforced.Pos;
        int bars = world.Backpack["iron_bar"];
        world.LoadBatch(reinforced, 2);
        Require(reinforced.Inventory["iron_bar"] == 4, "the reinforced furnace should load iron");
        Require(reinforced.Inventory["coal"] == 4, "the reinforced furnace should load coal");
        Require(reinforced.Burner!["coal"] == 2, "the reinforced furnace should load coal fuel into its fuel slot");
        CompleteBatches(world, reinforced, "steel_bar", 4, true);
        world.Player = reinforced.Pos;
        world.Collect(reinforced);
        Require(world.Backpack["steel_bar"] == 4 && world.Backpack["iron_bar"] == bars - 4,
                "two smelts of iron bars and coal should make four steel bars from real inputs");

        var anvil = BuildAt(world, ThingKind.Anvil, Site(28, 25));
        world.Player = anvil.Pos + Vector2.One;
        Require(world.SlotTool(anvil, "steel_hammer"), "the bought steel hammer should go into the anvil's hammer slot");
        world.QueueBatch(anvil, "steel_parts", 4);
        CompleteBatches(world, anvil, "steel_parts", 4);
        world.Collect(anvil);
        world.Player = bench.Pos + Vector2.One;
        world.QueueBatch(bench, "steel_pick", 2);
        CompleteBatches(world, bench, "steel_pick", 2);
        world.Collect(bench);
        world.QueueBatch(bench, "crate", 2);
        CompleteBatches(world, bench, "crate", 2);
        world.Collect(bench);
        Require(world.Backpack["steel_pick"] == 3, "the bench should craft two steel pickaxes from steel parts alongside the one bought from Town");
        Require(world.Backpack["crate"] == 2, "the bench should craft crates from split Wood");
    }

    /// <summary>A crate of steel pickaxes and one of berries sell for enough to hire a Base worker and pay their first wage.</summary>
    public static void SellSteelToolsForTheFirstHire(World world, Thing sign) {
        var data = world.Data;
        // One more crate of berries goes along, so the sale covers the hire and the worker's first wage.
        LoadCrate(world, sign, "berries", data.CrateCapacity);
        LoadCrate(world, sign, "steel_pick", 2);
        Require(world.Backpack["steel_pick"] == 1, "the player should keep a pickaxe for gathering stone after the sale");
        Require(world.Backpack["crate"] == 0, "both crates the bench made should be on the cart");
        Require(world.Sell(sign), "signpost should dispatch a crate of steel tools and one of berries");
        float beforeReturn = world.Coins;
        SafeTick(world, 10);
        Require(world.Coins == beforeReturn && world.Orders.Count == 1,
                "steel-tool payment should remain in transit until the cart is home from Town");
        UntilCartsReturn(world);
        CollectCoins(world, sign);
        var offer = data.HireOffers[WorkerTier.Base];
        Require(world.Coins >= offer.Upfront + offer.Wage,
                $"returned cart should fund hire and first wage: coins={world.Coins}, upfront={offer.Upfront}, wage={offer.Wage}");
    }

    /// <summary>
    /// The hired worker, given the player's axe in a tool station, fells wood into a chest, which builds the opening
    /// cabin and campfire.
    /// </summary>
    public static void SupplyOpeningCampWithHiredWorker(World world, Thing sign, Thing tree, Thing stone) {
        var data = world.Data;
        var worker = world.Hire(sign);
        Require(worker != null, "sale proceeds should fund a new worker");
        // Selling for the first pickaxe takes the opening day, so a worker hired at night starts in the morning; the night's wolves are not what this checks.
        for (int i = 0; i < 4000 && !world.OnDuty(worker!); i++) { SafeTick(world, Step); RemoveWolves(world, _ => true); }
        var chest = TakeEverything(world, BuildAt(world, ThingKind.Chest, Site(37, 25)));
        // A woodcutter takes an axe from a tool station, so the player racks theirs: a station is 8 planks and 4 stone.
        GatherUntil(world, stone, "stone", 4);
        var treeForPlanks = world.Add(ThingKind.Tree, Site(36, 19), 42);
        HoldGather(world, treeForPlanks, 20);
        HoldGather(world, world.ThingsOf(ThingKind.FallenTrunk).Single(t => t.OfTree == treeForPlanks.Id), 6);
        var log = world.ThingsOf(ThingKind.Log).First(t => t.OfTree == treeForPlanks.Id);
        world.Me.Selected = HandheldSaw.Item;
        world.Player = HandheldSaw.Stand(world, log, world.Player)!.Value;
        world.Gather(log, 8);
        PickUp(world, world.ThingsOf(ThingKind.LoosePlanks).Single());
        Require(world.Backpack["planks"] == 20, "a full Log should supply twenty Wood planks for the tool station");
        world.Me.Selected = "";
        var station = TakeEverything(world, BuildAt(world, ThingKind.Toolstation, Site(37, 28)));
        Require(world.Transfer(world.Backpack, station.Inventory, "steel_axe", 1) == 1, "the player should rack their axe in the tool station");
        var workerTree = world.Things.FirstOrDefault(t => t.Kind is ThingKind.Tree or ThingKind.Log && t.Remaining > 0);
        Require(workerTree != null, "a remaining tree should be available for the hired worker");
        world.Assign(worker!, workerTree);
        Require(worker!.Assignment == workerTree!.Id, "player should assign the hired worker to the resource");
        Require(worker.Jobs.Count == 1, "the hired worker should have one duty");
        Require(World.HasDuty(worker, workerTree.Id, JobKind.Gather), "the hired worker's duty should be gathering from that resource");
        Require(world.Reached("assigned"), "assigning a worker should reach the assigned milestone");
        for (int i = 0; i < 480 && chest.Inventory["wood"] == 0; i++) SafeTick(world, Step);
        Require(chest.Inventory["wood"] > 0 && worker.Bag["wood"] == 0,
                "hired worker should gather actual wood and deliver it to a built chest");
        // Reuse the worker's real gathered output after lending them the player's axe.
        for (int i = 0; i < 8000 && chest.Inventory["wood"] < 26; i++) SafeTick(world, Step);
        world.Player = chest.Pos;
        Require(world.Transfer(chest.Inventory, world.Backpack, "wood", 26) == 26, "worker output should fund the shelter and fire");
        GatherUntil(world, stone, "stone", 12);
        var lake = world.Add(ThingKind.Water, Terrain.WaterPoint(Terrain.Spawn), 9999);
        world.Player = Terrain.WaterPoint(Terrain.Spawn);
        world.Gather(lake, data.GatherSeconds);
        world.Player = Site(3, 3);
        Require(world.Construction.Build(ThingKind.Hut, Site(5, 3)) != null, "gathered materials should build the opening shelter");
        Require(world.Construction.Build(ThingKind.Campfire, Site(3, 6)) != null, "gathered materials should build the opening fire");
    }
}
