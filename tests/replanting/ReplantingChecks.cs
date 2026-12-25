using System;
using System.Linq;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static PlayerSteps;
using static ReplantingSteps;
using static WorkerSteps;

public static class ReplantingChecks {
    public static void Run(GameData data) {
        Test(CheckAxeHitsDropAcornsLikePickaxeHitsDropChips, data);
        Test(CheckAShovelDigsAHoleBeforePlantingAnAcorn, data);
        Test(CheckReleasingTheShovelRestartsTheDig, data);
        Test(CheckEmptyHoleLastsUntilDawnAcrossASave, data);
        Test(CheckWateredTreeKeepsGrowingAfterBecomingAnAdult, data);
        Test(CheckLeafSpotGrowsWithTheTreeAndStopsRefillingAfterFelling, data);
        Test(CheckGrowingTrunkCrushesABuildingAndSavesItsContents, data);
        Test(CheckGrowingTrunkClearsAnOccupiedCabin, data);
        Test(CheckACartReturnsAfterItsPostIsCrushed, data);
        Test(CheckValleyTreesKeepGrowing, data);
        Test(CheckAHeldPourWatersASaplingIntoGrowth, data);
        Test(CheckDueTreesSpreadTheirGrowthAcrossUpdates, data);
        Test(CheckWoodcutterSkipsYoungTrees, data);
        Test(CheckGatheringLeavesGivesAcornsThatRefillOneAtATime, data);
        Test(CheckAGrowingTreeKeepsItsAgeOnLoadAndCanBeFelledEarly, data);
        Test(CheckSaveRefusesAnInvalidRememberedTreeStage, data);
    }

    private static void CheckAxeHitsDropAcornsLikePickaxeHitsDropChips(GameData data) {
        var woods = EmptyWorld(data);
        var quarry = EmptyWorld(data);
        var at = new Vector2(20, 20);
        var tree = woods.Add(ThingKind.Tree, at, World.TreeWood);
        var rock = quarry.Add(ThingKind.Stone, at, 1200);
        Give(woods, "steel_axe", 1);
        Give(quarry, "steel_pick", 1);
        woods.Player = quarry.Player = at + Vector2.Right;
        for (int hit = 0; hit < 300; hit++) {
            if (woods.Find(tree.Id) == null) tree = woods.Add(ThingKind.Tree, at, World.TreeWood);
            woods.Gather(tree, data.GatherSeconds);
            quarry.Gather(rock, data.GatherSeconds);
            Drop(quarry, "stone", quarry.Backpack["stone"]);
        }
        var acorns = woods.Things.Where(t => t.Kind == ThingKind.Acorn).ToArray();
        int chips = quarry.ThingsOf(ThingKind.LooseStone).Count;
        Require(chips > 0 && acorns.Length == chips, $"axe and pickaxe hits should drop pieces at the same rate: {acorns.Length} acorns, {chips} chips");
        Require(acorns.All(t => t.Pos.DistanceTo(at) <= 2 && woods.CanStand(t.Pos)), "acorns should land on open ground close to the tree");
        woods.Player = acorns[0].Pos;
        woods.Gather(acorns[0], 0);
        Require(woods.Backpack["acorn"] == 1, "one click should pick up one acorn");
    }

    private static void CheckAShovelDigsAHoleBeforePlantingAnAcorn(GameData data) {
        var world = EmptyWorld(data);
        world.Player = PlantingGround + Vector2.Right;
        Give(world, "acorn");
        Require(!world.Holes.Begin(PlantingGround, 1), "digging should require a selected shovel");
        Drop(world, "acorn");
        var hole = DigHole(world);
        var far = PlantingGround + Vector2.Right * 8;
        Require(world.Construction.PlacementBlock(ThingKind.Hole, far) == null && !world.Holes.Begin(far, 2),
            "distant open ground should be eligible, but shovel work should start only on arrival");
        Require(hole.Inventory.Count == 0 && world.ThingsOf(ThingKind.Tree).Count == 0,
            "digging without acorns should leave an empty hole");
        Give(world, "wood");
        Require(world.Transfer(world.Backpack, hole.Inventory, "wood", 1) == 0 && hole.Inventory.Count == 0,
            "a hole should refuse wood");
        Give(world, "acorn", 2);
        Require(world.Transfer(world.Backpack, hole.Inventory, "acorn", 2) == 1 && world.Backpack["acorn"] == 1,
            "the hole should accept exactly one acorn from a stack");
        var tree = world.ThingsOf(ThingKind.Tree).Single();
        Require(world.Find(hole.Id) == null && tree.Pos == PlantingGround && TreePlanting.NeedsWater(tree)
            && tree.Remaining == 0 && world.Backpack["steel_shovel"] == 1,
            "planting should replace the hole with an unwatered nub and leave the shovel in the backpack");
        Require(world.Transfer(world.Backpack, hole.Inventory, "acorn", 1) == 0 && world.Backpack["acorn"] == 1,
            "an old reference to the hole should not plant a second acorn");
    }

    private static void CheckReleasingTheShovelRestartsTheDig(GameData data) {
        var world = EmptyWorld(data);
        EquipShovel(world);
        Require(world.Holes.Begin(PlantingGround, 1), "the selected shovel should start digging");
        world.Tick(2);
        Require(!world.Holes.Finish(1), "two seconds should not be enough shovel work");
        world.Holes.Cancel(1);
        Require(!world.ThingsOf(ThingKind.Hole).Any(),
            "letting go should leave the ground as it was");
        Require(world.Holes.Begin(PlantingGround, 2), "another hold should start a fresh dig");
        world.Tick(2);
        Require(!world.Holes.Finish(2), "the second hold should start again from zero");
        world.Tick(4);
        Require(world.Holes.Ready(2) && world.ThingsOf(ThingKind.Hole).Count == 0,
            "a finished dig should wait for the player's confirmation before creating a hole");
        Require(!world.Holes.Finish(1) && world.Holes.Finish(2), "only the current hold can finish the hole");
    }

    private static void CheckEmptyHoleLastsUntilDawnAcrossASave(GameData data) {
        var world = EmptyWorld(data);
        var hole = DigHole(world);
        RunUntil(world, data.DaySeconds - 1);
        Require(world.Find(hole.Id) == hole, "an empty hole should still be there just before dawn");
        string saved = world.Serialize();
        RunUntilDawn(world);
        Require(world.Find(hole.Id) == null, "an unused hole should disappear at dawn");
        world.Deserialize(saved);
        Require(world.Find(hole.Id) is { Kind: ThingKind.Hole, Inventory.Count: 0 }, "the saved hole should load empty");
        RunUntilDawn(world);
        Require(world.Find(hole.Id) == null, "a loaded empty hole should disappear at dawn too");
    }

    private static void CheckWateredTreeKeepsGrowingAfterBecomingAnAdult(GameData data) {
        var world = EmptyWorld(data);
        var tree = PlantAnAcorn(world);
        PourIntoTree(world, tree, Water.Empty, Water.Capacity, 0);
        RunUntil(world, world.Time + data.DaySeconds * 12);
        Require(tree.Remaining == 0 && tree.Inventory[Water.Liquid] == 3, "three liters should leave the acorn dormant");
        PourIntoTree(world, tree, Bucket.Item, 6, 4);
        float watered = world.Time;
        RunUntil(world, watered + data.DaySeconds - 1);
        Require(tree.Remaining == 0, "the tree should have no wood until the first full day after watering");
        int[] wood = [4, 8, 12, 16, 21, 25, 29, 33, 37, 42, 46, 49];
        for (int day = 0; day < wood.Length; day++) {
            RunUntil(world, watered + data.DaySeconds * (day + 1));
            Require(tree.Remaining == wood[day], $"the tree should hold {wood[day]} wood after {day + 1} days, found {tree.Remaining}");
            if (day < 9) Require(world.ThingsOf(ThingKind.LeafSpot).Count == 0, "a young tree should have no leaf spot");
        }
        var patches = world.ThingsOf(ThingKind.LeafSpot);
        Require(patches.Count == 1 && patches[0].Pos.DistanceTo(tree.Pos) < 2 && patches[0].Remaining == 12,
            "an oak should make one leaf spot when it reaches adulthood");
        RunUntil(world, watered + 20 * data.DaySeconds);
        Require(tree.Remaining == 71, "after another ten days a tree should hold 71 wood");
        RunUntil(world, watered + 40 * data.DaySeconds);
        Require(tree.Remaining == 100, "doubling the age again should add the same 29 wood over twice as many days");
        var adult = new Thing { Kind = ThingKind.Tree, Id = tree.Id };
        float heightRatio = WorldModels.Hits(tree)[1].Top / WorldModels.Hits(adult)[1].Top;
        Require(Mathf.IsEqualApprox(heightRatio, 2.3862944f), "a forty-day tree should scale by the logarithmic growth curve");
    }

    private static void CheckValleyTreesKeepGrowing(GameData data) {
        var world = new World(data);
        float began = world.Time;
        var trees = world.ThingsOf(ThingKind.Tree);
        RunUntil(world, began + .5f * data.DaySeconds);
        int grown = trees.Count(tree => tree.Remaining > 42);
        Require(grown > 0 && grown < trees.Count, "some standing trees should grow before the others");
        RunUntil(world, began + 3 * data.DaySeconds);
        Require(trees.All(tree => tree.Remaining == 53), "each standing tree should gain eleven wood over three days");
        var spots = world.ThingsOf(ThingKind.LeafSpot);
        Require(spots.Count > 0 && spots.All(spot => world.Find(spot.OfTree) is { Kind: ThingKind.Tree } tree
            && spot.TreeStage == tree.TreeStage), "starting leaf spots should keep growing with their trees");
    }

    private static void CheckLeafSpotGrowsWithTheTreeAndStopsRefillingAfterFelling(GameData data) {
        var world = EmptyWorld(data);
        var tree = PlantAnAcorn(world);
        PourIntoTree(world, tree, Bucket.Item, 5, 0);
        RunUntil(world, world.Time + 10 * data.DaySeconds);
        var spot = world.ThingsOf(ThingKind.LeafSpot).Single();
        Require(spot.OfTree == tree.Id, "the leaf spot should belong to the new adult tree");
        float firstRadius = WorldModels.Hits(spot)[0].Radius;

        world.Deserialize(world.Serialize());
        tree = world.Find(tree.Id)!;
        spot = world.Find(spot.Id)!;
        RunUntil(world, world.Time + 10 * data.DaySeconds);
        float grownRadius = WorldModels.Hits(spot)[0].Radius;
        Require(grownRadius > firstRadius, "the saved leaf spot should keep growing with its tree");
        Give(world, "steel_axe");
        world.Player = tree.Pos + Vector2.Right;
        for (int strike = 0; strike < 32 && world.Find(tree.Id) != null; strike++) world.Gather(tree, data.GatherSeconds);
        Require(world.Find(tree.Id) == null && world.Find(spot.Id) == spot && WorldModels.Hits(spot)[0].Radius == grownRadius,
            "felling the tree should leave its grown leaf spot in place");

        Give(world, "rake", 1);
        world.Player = spot.Pos;
        world.Gather(spot, data.GatherSeconds);
        Require(spot.Remaining == 8, "the leaves already on the ground should still be gatherable after felling");
        RunUntilDawn(world);
        Require(spot.Remaining == 8, "a felled tree should add no new leaves at dawn");

        GatherUntil(world, spot, "leaves", 12);
        world.Deserialize(world.Serialize());
        spot = world.Find(spot.Id)!;
        Require(spot.Remaining == 0 && world.GatherBlock(spot) == "Raked clean.", "a cleared leaf spot from a felled tree should show it is empty without promising more leaves");
        RunUntilDawn(world);
        Require(spot.Remaining == 0, "a cleared leaf spot from a felled tree should stay empty after loading");
    }

    private static void CheckGrowingTrunkCrushesABuildingAndSavesItsContents(GameData data) {
        var (world, chest) = TreeReadyToGrowBeside(data, ThingKind.Chest);
        var far = world.Add(ThingKind.Chest, chest.Pos + 3 * Vector2.Right);
        chest.Inventory.Add("berries", 7);
        world.Tick(1, true);
        Require(world.Find(chest.Id) == chest, "the chest should stand until the trunk grows over it");
        world.Tick(1, true);
        var recovery = world.ThingsOf(ThingKind.Grave).Single();
        Require(world.Find(chest.Id) == null && world.Find(far.Id) == far && recovery.Pos == chest.Pos
            && recovery.Inventory["berries"] == 7 && recovery.Inventory["wood"] == 0,
            "growth should destroy the overlapping chest and leave its stored items in a recovery box");
    }

    private static void CheckGrowingTrunkClearsAnOccupiedCabin(GameData data) {
        var (world, cabin) = TreeReadyToGrowBeside(data, ThingKind.Hut);
        SetSheltered(world, cabin);
        world.Player = cabin.Pos;
        world.Tick(2, true);
        Require(world.Find(cabin.Id) == null && world.Sheltered == 0 && world.Door == Doorway.None
            && world.Player == Doorways.DoorPoint(cabin), "a crushed cabin should put its occupant outside immediately");
    }

    private static void CheckACartReturnsAfterItsPostIsCrushed(GameData data) {
        var (world, post) = TreeReadyToGrowBeside(data, ThingKind.Signpost);
        world.Player = post.Pos + Vector2.Right;
        SetCoins(world, 200);
        int axes = world.Backpack["steel_axe"];
        Require(world.Buy(post, "steel_axe", 1), "the post should have a cart out before it is crushed");
        world.Tick(2, true);
        Require(world.Find(post.Id) == null && world.Orders.Count == 1, "the trunk should destroy the post immediately");
        UntilCartsReturn(world);
        Require(world.Orders.Count == 0 && world.Backpack["steel_axe"] == axes + 1, "the cart should still deliver its order");
    }

    private static void CheckDueTreesSpreadTheirGrowthAcrossUpdates(GameData data) {
        var world = EmptyWorld(data);
        for (int i = 0; i < 64; i++) {
            var tree = world.Add(ThingKind.Tree, PlantingGround + new Vector2(i % 8, i / 8) * 3, 42);
            tree.NextTreeStageAt = world.Time + 1;
        }
        world.Deserialize(world.Serialize());
        var trees = world.ThingsOf(ThingKind.Tree);
        world.Tick(1, true);
        int grown = trees.Count(tree => tree.Remaining == 46);
        Require(grown > 0 && grown < trees.Count, "saved trees due together should grow across several updates");
        world.Tick(.1f, true);
        Require(trees.All(tree => tree.Remaining == 46), "later updates should finish the queued growth");
    }

    private static void CheckWoodcutterSkipsYoungTrees(GameData data) {
        var lot = Woodlot(data);
        var young = lot.World.Add(ThingKind.Tree, lot.Next.Pos + Vector2.Left * 4, 21);
        young.TreeStage = 6;
        lot.World.Look();
        Work(lot.World, 30, () => lot.Next.Progress > 0);
        Require(lot.World.Find(young.Id) == young && young.Remaining == 21 && lot.Next.Progress > 0,
            "the woodcutter should leave the nearer young tree untouched and chop the adult tree");

        lot.World.SetDuty(lot.Cutter, young, JobKind.Gather, true);
        lot.World.Assign(lot.Cutter, young);
        Require(!World.HasDuty(lot.Cutter, young.Id) && World.HasDuty(lot.Cutter, lot.Next.Id),
            "assigning a young tree should leave the woodcutter's existing duty in place");
    }

    private static void CheckGatheringLeavesGivesAcornsThatRefillOneAtATime(GameData data) {
        var world = EmptyWorld(data);
        var patch = world.Add(ThingKind.LeafSpot, PlantingGround, 12);
        patch.OfTree = world.Add(ThingKind.Tree, patch.Pos - World.LeafOffset, World.TreeWood).Id;
        world.Player = patch.Pos;
        Give(world, "rake", 1);
        world.Gather(patch, data.GatherSeconds);
        int first = world.Backpack["acorn"];
        Require(first is 1 or 2 && world.Backpack["leaves"] == 4, "gathering leaves should pick up the spot's one or two acorns too");
        float started = world.Time;
        RunUntil(world, started + data.DaySeconds * 10 - 1);
        world.Gather(patch, data.GatherSeconds);
        Require(world.Backpack["acorn"] == first, "acorns should take ten full days to refill");
        RunUntil(world, started + data.DaySeconds * 10);
        world.Gather(patch, data.GatherSeconds);
        Require(world.Backpack["acorn"] == first + 1, "one acorn should return after ten days");
        RunUntil(world, started + data.DaySeconds * 20);
        world.Gather(patch, data.GatherSeconds);
        Require(world.Backpack["acorn"] == first + 2, "the next acorn should take another ten days");

        var saved = JsonNode.Parse(world.Serialize())!;
        Require((string?)saved["Things"]?[0]?["Kind"] == "leaf_spot", "a leaf spot should save under its own id");
        world.Deserialize(saved.ToJsonString());
        Require(world.Find(patch.Id) is { Kind: ThingKind.LeafSpot }, "the saved leaf spot should load");
    }

    private static void CheckAGrowingTreeKeepsItsAgeOnLoadAndCanBeFelledEarly(GameData data) {
        var world = EmptyWorld(data);
        var tree = PlantAnAcorn(world);
        PourIntoTree(world, tree, Bucket.Item, 5, 0);
        float watered = world.Time;
        RunUntil(world, watered + data.DaySeconds * 2.5f);
        string saved = world.Serialize();
        RunUntil(world, watered + data.DaySeconds * 10);
        world.Deserialize(saved);
        var loaded = world.Find(tree.Id)!;
        Require(loaded.Remaining == 8, "loading should restore two completed days of growth");
        RunUntil(world, watered + data.DaySeconds * 3);
        Require(loaded.Remaining == 12, "the third stage should finish half a day after loading");
        Give(world, "steel_axe", 1);
        int wood = world.Backpack["wood"];
        for (int i = 0; i < 3; i++) world.Gather(loaded, data.GatherSeconds);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk).Single(t => t.OfTree == loaded.Id);
        Require(trunk.Remaining == 12 && world.Backpack["wood"] == wood && world.Find(loaded.Id) == null, "felling a young tree should leave its current Wood in the fallen trunk");
        GatheringSteps.HoldGather(world, trunk, 5);
        var log = world.ThingsOf(ThingKind.Log).Single(t => t.OfTree == loaded.Id);
        GatheringSteps.HoldGather(world, log, 5);
        Require(world.Backpack["wood"] == wood + 12 && world.Find(log.Id) == null, "splitting the grounded Log should give the young tree's Wood");
        RunUntil(world, watered + data.DaySeconds * 10);
        Require(world.ThingsOf(ThingKind.Tree).Count == 0 && world.ThingsOf(ThingKind.Stump).Count == 1,
            "a young tree felled for its wood should stay felled");
    }

    private static void CheckSaveRefusesAnInvalidRememberedTreeStage(GameData data) {
        var world = EmptyWorld(data);
        var tree = PlantAnAcorn(world);
        world.Look();
        world.Player = tree.Pos + Vector2.Right * (data.SightRadius + 2);
        world.Look();
        var saved = JsonNode.Parse(world.Serialize())!;
        var memory = saved["Remembered"]?[tree.Id.ToString()];
        Require(memory != null && (int?)memory["TreeStage"] == 1, "the save should keep the last seen tree as a nub");
        memory!["TreeStage"] = -1;
        bool refused = false;
        try { world.Deserialize(saved.ToJsonString()); } catch (InvalidOperationException error) { refused = error.Message.Contains("Unsupported"); }
        Require(refused, "the save should refuse an invalid remembered growth stage");
    }


    private static void CheckAHeldPourWatersASaplingIntoGrowth(GameData data) {
        var world = EmptyWorld(data);
        var sapling = PlantAnAcorn(world);
        string bucket = HoldBucket(world, Water.Liquid, 10);
        Require(world.BucketPours.Begin(sapling.Id, sapling.Pos, 1), "a bucket of water should start watering a planted acorn in reach");
        world.Tick(.5f * TreePlanting.WaterNeeded + .1f);
        Require(!TreePlanting.NeedsWater(sapling) && Vessels.LitersIn(world.Backpack, bucket) == 10 - TreePlanting.WaterNeeded,
            "five liters poured a half second apart should start the sapling growing and leave five in the bucket");
        world.Tick(1);
        Require(world.Me.PourAttempt == 0, "a sapling that needs no more water should end the pour");
    }
}
