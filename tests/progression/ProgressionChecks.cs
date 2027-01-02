using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static EconomySteps;
using static PlayerSteps;
using static ProgressionSteps;

/// <summary>
/// Checks of the way from a fresh start to the first hired worker: that everything can be reached, and a playthrough
/// of it with real recipes and trade delays.
/// </summary>
public static class ProgressionChecks {
    public static void Run(GameData data) {
        Test(CheckSplitWoodStartsWoodworking, data);
        Test(CheckEverythingIsReachableFromFreshStart, data);
        Test(CheckPlayerProgressesFromRawMaterialsToFirstAutomation, data);
    }

    /// <summary>The chisel shapes split Wood into parts, the bench and crate need split Wood, and only sawing makes planks.</summary>
    private static void CheckSplitWoodStartsWoodworking(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "wood", 17);
        Give(world, "stone_chisel");
        Require(!world.Craft("planks"), "a chisel should not be able to make Wood planks by hand");
        CraftByHand(world, "wood_parts", 1);
        Require(world.Backpack["wood_parts"] == 2, "a chisel should make two Wood parts from one Wood");
        CraftByHand(world, "wood_hammer", 1);
        var bench = BuildAt(world, ThingKind.Bench, Site(28, 28));
        Require(world.Backpack["wood"] == 6, "the Crafting bench should cost ten Wood");
        world.Player = bench.Pos + new Vector2(1.2f, 0);
        Require(world.SlotTool(bench, "wood_hammer"), "the Wooden mallet should fit the bench");
        world.QueueBatch(bench, "crate");
        CompleteBatches(world, bench, "crate", 1);
        world.Collect(bench);
        Require(world.Backpack["crate"] == 1 && world.Backpack["wood"] == 0, "the Wooden mallet should make the standard Wood crate from six Wood");
        world.QueueBatch(bench, "planks");
        Require(bench.Batches == 0 && data.RecipeOf("planks") == null, "Wood planks should have no chisel recipe at the bench");
    }

    /// <summary>
    /// Every item and building available in normal play must be reachable from a fresh start with only gathering, recipes and berry trade, using schematic books once Town lists them. The tools that unlock the loop must never be lost.
    /// Trees need an axe, deposits a pickaxe and beach sand a shovel. Stone, berries, water and loose pieces need no tools.
    /// </summary>
    private static void CheckEverythingIsReachableFromFreshStart(GameData data) {
        var fresh = new World(data);
        var have = new HashSet<string>(fresh.Backpack.Items.Keys) { "stone", "berries", Water.Liquid, "raw_meat", "nettle" };
        var built = new HashSet<ThingKind>();
        var heavyCastings = new HashSet<string>();
        bool HasTool(string tool, int tier = 0) => have.Any(id => data.Items[id].Tool == tool && data.Items[id].Tier >= tier);
        for (bool grew = true; grew;) {
            grew = false;
            if (HasTool("axe")) { grew |= have.Add("wood"); grew |= have.Add("acorn"); }
            foreach (var ore in new[] { "iron_ore", "coal", "tin_ore", Saltpeter.Item }) if (HasTool("pickaxe")) grew |= have.Add(ore);
            if (HasTool("pickaxe") && HasTool("hammer") && built.Contains(ThingKind.MountainStairs)
                && data.MountainStairMaterials.Keys.All(have.Contains)) grew |= have.Add(SulfurDeposit.Item);
            // Crates of berries sold at a signpost buy what Town sells, the first pickaxe among it.
            if (built.Contains(ThingKind.Signpost) && have.Contains("crate") && have.Contains("berries")) foreach (var item in data.Market.Buys.Keys) grew |= have.Add(item);
            if (have.Contains(HandheldSaw.Item) && HasTool("axe")) grew |= have.Add("planks");
            if (HasTool("rake")) grew |= have.Add("leaves");
            if (HasTool("net")) grew |= have.Add("firebug");
            if (HasTool("shovel")) grew |= have.Add("sand");
            if (HasTool(GroundHoles.Tool) || have.Contains("leaves")) grew |= have.Add(FishingRod.Worm);
            if (have.Contains(FishingRod.Item) && (have.Contains(FishingRod.Worm) || have.Contains(Firebugs.Item))) grew |= have.Add(FishingRod.RawFish);
            // A full vessel bought pours its liquid, and a vessel filled with its liquid is a full one.
            foreach (var (id, def) in data.Items) {
                if (def.FullOf is not string liquid) continue;
                if (have.Contains(id)) grew |= have.Add(liquid);
                if (have.Contains(data.VesselFor(liquid)!.Empty) && have.Contains(liquid)) grew |= have.Add(id);
            }
            foreach (var (id, b) in data.Buildings)
                if (b.Cost.Keys.All(have.Contains) && (b.Schematic is not string book || have.Contains(book))) grew |= built.Add(id);
            if (built.Contains(ThingKind.IndustrialCokeFurnace) && have.Contains(IndustrialCokeFurnace.SteelBar) && have.Contains(BeehiveCokeOven.Coke))
                foreach (var (item, mold) in data.Castings) {
                    grew |= (mold.HeavyPart == null ? have : heavyCastings).Add(item);
                    grew |= have.Add(IndustrialCokeFurnace.Waste);
                }
            // This checks the material chain once the settlement has read the progression book.
            if (built.Contains(ThingKind.Workshop)
                && data.WorkshopProjects[SteamEngines.Item].Steps.All(step => step.Materials.Keys.All(have.Contains)))
                grew |= have.Add(SteamEngines.Item);
            if (built.Contains(ThingKind.Pile) && have.Any(data.IsFood)) grew |= have.Add("fertilizer");
            // Seeds are bought with berry money to start the first plot.
            if (built.Contains(ThingKind.Farm)) {
                foreach (var crop in data.Farm.Crops.Values) {
                    if (!crop.Sow.Keys.All(have.Contains)) continue;
                    foreach (var item in crop.Yield.Keys) grew |= have.Add(item);
                }
                // Rain can soak the first crop, and a hired worker on Farm clears the remains.
                if (built.Contains(ThingKind.Signpost) && have.Contains("crate") && have.Contains("berries")) grew |= have.Add(Farms.OrganicWaste);
            }
            foreach (var r in data.Recipes.Values) {
                bool hasTool = r.Tool == "" || have.Any(id => r.MadeWith(data.Items[id]));
                bool byHand = r.Hand && hasTool;
                bool atStation = r.Station is ThingKind station && built.Contains(station)
                    && (data.FixedTool(station, r.Tool) is string item ? have.Contains(item) : data.Buildings[station].ToolSlots.Length == 0 || hasTool);
                bool where = byHand || atStation;
                if (where && r.Inputs.Keys.All(have.Contains)) grew |= have.Add(r.Output);
            }
        }
        var unreachable = data.Items.Keys.Where(id => id != Inventory.Coins && !data.Market.Buys.ContainsKey(id) && !have.Contains(id))
            .Concat(data.Buildings.Keys.Where(kind => !built.Contains(kind)).Select(kind => kind.Id()))
            .Concat(data.Castings.Where(mold => mold.Value.HeavyPart != null && !heavyCastings.Contains(mold.Key)).Select(mold => mold.Key)).ToList();
        Require(unreachable.Count == 0, $"everything should be reachable from a fresh start: {string.Join(", ", unreachable)}");
        // Town never takes the tools that make crates, so selling cannot strand the player.
        Require(!data.Market.Sells.Keys.Any(id => id is "stone_chisel" or "wood_hammer"), "bootstrap tools must not be sellable");
        // The starter tools are bought with berry money. Making the crates needs Wood and a Wooden mallet.
        Require(data.Market.Sells.ContainsKey("berries"), "berries must be sellable");
        Require(data.Market.Buys.ContainsKey("steel_axe"), "an axe must be buyable");
        Require(data.Market.Buys.ContainsKey("steel_pick"), "a pickaxe must be buyable");
        Require(fresh.LotPrice(HandheldSaw.Item) == 49 && 4 * CrateSells(data, "berries") >= 49, "four full berry crates at full price should fund a 49-coin handheld saw");
        Require(data.Market.Buys.ContainsKey("steel_hammer"), "a steel hammer must be buyable: the anvil needs one to make the steel parts it is made of");
        Require(fresh.LotPrice("steel_pick") <= 4 * CrateSells(data, "berries"), "four crates of berries should pay for the first pickaxe");
    }

    /// <summary>Plays from raw materials to a first hired worker: each stage hands the next what the player built with real recipes and trade delays.</summary>
    private static void CheckPlayerProgressesFromRawMaterialsToFirstAutomation(GameData data) {
        var world = EmptyWorld(data);
        float startTime = world.Time;
        Give(world, "steel_axe", 1);
        Give(world, "berries", 10);
        Give(world, "wood", 6);

        var tree = world.Add(ThingKind.Tree, Site(8, 8), 300);
        var stone = world.Add(ThingKind.Stone, Site(8, 14), 300);
        var bush = world.Add(ThingKind.Berries, Site(14, 8), 150);
        var iron = world.Add(ThingKind.Iron, Site(12, 14), 120);
        var coal = world.Add(ThingKind.Coal, Site(16, 8), 120);
        Require(world.GatherBlock(iron)?.Contains("pickaxe") == true && world.GatherBlock(coal)?.Contains("pickaxe") == true, "deposits should wait for a pickaxe the player does not start with");
        var bench = MakeCratesFromGatheredMaterials(world, tree, stone, bush);
        var sign = BuyFirstPickaxeWithBerryCrates(world, iron);
        BuySawWithBerryCrates(world, sign);
        BuySteelHammerWithBerryCrates(world, sign);
        MakeSteelToolsFromMinedOre(world, stone, iron, coal, bench);
        SellSteelToolsForTheFirstHire(world, sign);
        SupplyOpeningCampWithHiredWorker(world, sign, tree, stone);
        world.Tick(.01f, true);
        Require(world.Goals.Status(GoalId.Lantern) == GoalStatus.Hidden,
            "the cave lantern goal should stay hidden in surface progression");
        Require(world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Hidden,
            "settlement building within the starting claim should leave Private property hidden");
        Require(world.Goals.Status(GoalId.InsulatePipes) == GoalStatus.Hidden,
            "the insulation goal should stay hidden before autumn");
        Require(world.Goals.Status(GoalId.WinterFood) == GoalStatus.Hidden,
            "reaching first automation before autumn should leave the winter food goal hidden");
        Require(world.Goals.Status(GoalId.StairwayToHeaven) == GoalStatus.Hidden,
            "the route to first automation should leave the Stairway to heaven review fixture hidden");
        Require(world.Goals.Status(GoalId.AccommodateGeologist) == GoalStatus.Hidden,
            "the geologist's goal should stay hidden until the settlement pays for an optional survey");
        Require(world.Goals.Status(GoalId.Metalworking) == GoalStatus.Hidden &&
            world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Hidden,
            "Metalworking and Steel supports should wait for the mine's timber limit after the first automation.");
        // These goals have triggers outside the route to first automation.
        foreach (var goal in Goals.Entries)
            if (goal.Id is not (GoalId.Profit or GoalId.Mines or GoalId.Diary or GoalId.Lantern or GoalId.BuildTunnel or GoalId.PrivateProperty or GoalId.WinterFood or GoalId.InsulatePipes or GoalId.StairwayToHeaven or GoalId.AccommodateGeologist or GoalId.Metalworking or GoalId.SteelSupports))
                Require(world.Goals.Status(goal.Id) == GoalStatus.Completed, $"progression to first automation should complete {goal.Title}");
        GD.Print($"Progression simulation elapsed: {world.Time - startTime:0} seconds.");
    }
}
