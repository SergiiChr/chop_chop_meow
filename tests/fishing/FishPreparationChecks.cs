using ChopChopMeow;
using Godot;
using static Checks;
using static ChopChopMeow.FishPreparation;
using static SetupSteps;
using static WorldSteps;

internal static class FishPreparationChecks {
    public static void Run(GameData data) {
        Test(CheckUnapprovedFishRecipesAndTradeStayOutOfSettlementPlay, data);
        Test(CheckLakeAndSeaFishCookAndCanForThePersonalWinterSupply);
        Test(CheckACollectedCanReachesOnlyTheGuestsBackpackUpdate);
    }

    private static void CheckUnapprovedFishRecipesAndTradeStayOutOfSettlementPlay(GameData data) {
        Require(data.RecipeOf(CookedFish) == null && data.RecipeOf(CannedFish) == null,
            "a normal settlement should show no fish recipes before their balance is supplied");
        foreach (string fish in new[] { FishingRod.RawFish, CookedFish, CannedFish })
            Require(!data.Market.Goods.ContainsKey(fish), $"Town should list no price or trade for {fish}");
    }

    private static void CheckLakeAndSeaFishCookAndCanForThePersonalWinterSupply() {
        var data = GameData.Create(FishPreparationSteps.BalanceFixture);
        Require(data.MadeFrom(CookedFish) == FishingRod.RawFish && data.MadeFrom(CannedFish) == CookedFish,
            "the Recipe map should link Raw fish through Cooked fish to Canned fish");
        var world = FishingRodSteps.AtLakeBank(data, out var lakeSchool);
        FishingRodSteps.LoadWorms(world, 12);
        Give(world, FishingRod.NettleFishLine, 12);
        FishPreparationSteps.CatchOne(world, lakeSchool);
        world.Player = Terrain.Point(Terrain.Waterline(-12) - 1, -12);
        FishPreparationSteps.CatchOne(world, Terrain.Point(Terrain.Waterline(-12) + 5, -12));
        Require(world.Backpack[FishingRod.RawFish] == 2, "the lake and sea catch should stack as two Raw fish");

        SkipClock(world, 60 * data.DaySeconds);
        var table = world.Add(ThingKind.Cooktable, Terrain.Spawn);
        world.Player = table.Pos + Vector2.One;
        Give(world, "wood", 2);
        world.QueueBatch(table, CookedFish);
        SafeTick(world, 30, until: () => table.Inventory[CookedFish] == 2);
        world.Collect(table);
        Require(world.Backpack[CookedFish] == 2 && world.Backpack[FishingRod.RawFish] == 0,
            "one fixture cooking batch should turn both Raw fish into Cooked fish");
        Require(world.Goals.CannedFoodDays == 0, "Cooked fish should add no days until it is canned");

        var cannery = world.Add(ThingKind.Cannery, Terrain.Spawn + Vector2.Right * 4);
        world.Player = cannery.Pos + Vector2.One;
        Give(world, "tin_can", 2);
        world.QueueBatch(cannery, CannedFish);
        SafeTick(world, 30, until: () => cannery.Inventory[CannedFish] == 2);
        Require(cannery.Inventory[CannedFish] == 2 && cannery.Inventory.Count == 2 && cannery.Burner!.Count == 0
            && world.Backpack[CookedFish] == 0 && world.Backpack["tin_can"] == 0,
            "the fixture canning batch should consume the cooked fish, two tins and fuel and leave two cans");
        Require(world.Goals.CannedFoodDays == 0, "the cans at the Canning station should give no personal credit");
        world.Collect(cannery);
        Require(world.Backpack[CannedFish] == 2 && world.Goals.CannedFoodDays == 1.5,
            "two cans at 75 hunger each should cover 1.5 days once in the backpack");
        string save = world.Serialize();
        world.Consume(CannedFish);
        Require(world.Goals.CannedFoodDays == .75, "eating one can should take its 0.75 days out of the supply");
        world.Deserialize(save);
        Require(world.Backpack[CannedFish] == 2 && world.Goals.CannedFoodDays == 1.5,
            "loading should restore both cans and the personal supply they cover");
    }

    private static void CheckACollectedCanReachesOnlyTheGuestsBackpackUpdate() {
        var (world, guest, _) = Hosted(GameData.Create(FishPreparationSteps.BalanceFixture));
        var cannery = world.Add(ThingKind.Cannery, Terrain.Spawn);
        guest.Pos = cannery.Pos + Vector2.One;
        cannery.Inventory.Add(CannedFish, 1);
        var updates = new WorldUpdates();
        var before = updates.Capture(world);

        world.Run(guest, new Command(Verb.Collect, cannery.Id, 0, "", 0, Vector2.Zero));

        Require(world.Goals.CannedFoodDays == 0, "the host should get no winter credit for the guest's can");
        world.LocalId = guest.Id;
        Require(world.Goals.CannedFoodDays == .75, "the guest should get winter credit for the can they collect");
        var after = updates.Merge(before, updates.Delta(updates.Capture(world), before));
        RequirePlayerReadsBack(after, guest);
        Require(WorldUpdates.Read<Inventory>(after[new EntryKey(EntryKey.Backpack, guest.Id)])[CannedFish] == 1,
            "the guest backpack update should carry the collected Canned fish");
    }
}
