using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static PlayerSteps;
using static RatSteps;
using static SetupSteps;
using static WorldSteps;

internal static class RatChecks {
    public static void Run(GameData data) {
        Test(CheckTwoBurrowsAppearAtNightfall, data);
        Test(CheckRatsEatLooseFoodInOpenStorageAndStationSlots, data);
        Test(CheckRatsEatCompostScrapsAndStandingRipeCrops, data);
        Test(CheckChestCrateBarrelAndCansKeepFoodSafe, data);
        Test(CheckFedRatsSpreadUntilTheirNeighborhoodFillsAndEmptyBurrowsShrink, data);
        Test(CheckAFedRatOutsideAtDawnWalksBackToItsBurrow, data);
        Test(CheckDawnKeepsTheRatsCompletedReturn, data);
        Test(CheckARatCannotEmergeThroughAChestBuiltOverItsBurrow, data);
        Test(CheckAFedRatAbandonsItsBurrowIfItIsCoveredWhileOutside, data);
        Test(CheckRoamingRatUpdatesMoveTheSameGuestRatInPlace, data);
        Test(CheckAFedRatTakenAboveGroundLeavesNoOffspring, data);
        Test(CheckABurrowAndItsMealSurviveAMidnightSave, data);
    }

    private static void CheckTwoBurrowsAppearAtNightfall(GameData data) {
        var world = EmptyWorld(data);
        Require(world.RatBurrows.Burrows.Count == 0, "a new morning should have no burrows");
        StartRatNight(world);
        Require(world.RatBurrows.Burrows.Count == 2 && world.RatBurrows.Burrows.All(b => b.Rat is { AboveGround: true }),
            "two burrows should appear and their rats should come out as night falls");
        var positions = world.RatBurrows.Burrows.Select(b => b.Pos).ToArray();
        EndRatNight(world);
        StartRatNight(world);
        Require(world.RatBurrows.Burrows.Count(b => b.Rat is { AboveGround: true } && !positions.Contains(b.Pos)) == 2,
            "the next night should bring two other occupied burrows");
    }

    private static void CheckRatsEatLooseFoodInOpenStorageAndStationSlots(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 1);
        var stove = world.Add(ThingKind.Cooktable, Terrain.Spawn + new Vector2(1.5f, -2.5f));
        stove.Inventory.Add("raw_meat", 1);
        stove.Output = new Inventory();
        stove.Output.Add("meat_stew", 1);
        StartRatNight(world);
        WaitForRatMeal(world, home);
        Require(pile.Inventory["berries"] == 0, "a rat should take a berry from the open pile");
        EndRatNight(world);
        StartRatNight(world);
        SafeTick(world, 40, until: () => stove.Inventory["raw_meat"] == 0 && stove.Output["meat_stew"] == 0);
        Require(stove.Inventory["raw_meat"] == 0 && stove.Output["meat_stew"] == 0, "rats should take both the input and the output food from a station");
    }

    private static void CheckRatsEatCompostScrapsAndStandingRipeCrops(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var plot = world.Add(ThingKind.Farm, Terrain.Spawn + new Vector2(0, -1));
        var compost = world.Add(ThingKind.Pile, Terrain.Spawn + new Vector2(3.5f, 3));
        compost.Compost = true;
        compost.Inventory.Add("berries", 1);
        compost.Inventory.Add("leaves", 1);
        plot.FarmStage = FarmStage.Growing;
        StartRatNight(world);
        WaitForRatMeal(world, home);
        Require(compost.Inventory["berries"] == 0 && compost.Inventory["leaves"] == 1 && plot.FarmStage == FarmStage.Growing,
            "a rat should eat the compost's food scraps and leave leaves and unripe wheat alone");
        EndRatNight(world);

        plot.FarmStage = FarmStage.Ripe;
        plot.Output!.Add("grass", 1);
        plot.Inventory.Add(Water.Liquid, 20);
        SafeTick(world, .25f);
        StartRatNight(world);
        SafeTick(world, 30, until: () => plot.FarmStage == FarmStage.Fallow);
        Require(plot.FarmStage == FarmStage.Fallow && plot.Output["wheat"] == 0 && plot.Output["grass"] == 1,
            "rats should eat the standing ripe crop, leaving the plot fallow and its stored grass intact");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Find(plot.Id) is { FarmStage: FarmStage.Fallow } eaten && loaded.Farms.Soaked(eaten),
            "a fallow plot whose soaked wheat was eaten should reload with its reserve still soaked");
    }

    private static void CheckChestCrateBarrelAndCansKeepFoodSafe(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var chest = world.Add(ThingKind.Chest, Terrain.Spawn + new Vector2(1, 2.5f));
        var crate = world.Add(ThingKind.Crate, Terrain.Spawn + new Vector2(-1, 2.5f));
        var barrel = world.Add(ThingKind.Barrel, Terrain.Spawn + new Vector2(2, 2.5f));
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        chest.Inventory.Add("berries", 1);
        crate.Inventory.Add("berries", 1);
        barrel.Inventory.Add(BerryJam.Liquid, 1);
        pile.Inventory.Add("canned_jam", 1);
        StartRatNight(world);
        SafeTick(world, 40);
        EndRatNight(world);
        Require(home.Rat == null && world.RatBurrows.Burrows.Count == 1, "a rat with no accessible food should leave no offspring");
        Require(chest.Inventory["berries"] == 1 && crate.Inventory["berries"] == 1 &&
            barrel.Inventory[BerryJam.Liquid] == 1 && pile.Inventory["canned_jam"] == 1, "covered and sealed food should stay intact");
    }

    private static void CheckFedRatsSpreadUntilTheirNeighborhoodFillsAndEmptyBurrowsShrink(GameData data) {
        var world = RatClearing(data);
        BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 20);
        int[] fedEachNight = [1, 2, 4, 4];
        int[] burrowsEachDawn = [2, 4, 4, 4];
        for (int i = 0; i < fedEachNight.Length; i++) {
            StartRatNight(world);
            SafeTick(world, 50);
            Require(pile.Inventory["berries"] == 20 - fedEachNight.Take(i + 1).Sum(),
                $"exactly {fedEachNight[i]} rats should take a meal on night {i + 1}, one from each occupied burrow");
            EndRatNight(world);
            Require(world.RatBurrows.Burrows.Count == burrowsEachDawn[i] && world.RatBurrows.Burrows.All(b => b.Rat is { AboveGround: false }),
                $"fed rats should return at dawn and fill at most four burrows near each other over these nights, with newborn rats underground until dark");
        }
        pile.Inventory.Remove("berries", 99);
        StartRatNight(world);
        EndRatNight(world);
        Require(world.RatBurrows.Burrows.All(b => b.Rat == null), "burrows should be empty the morning after all the food was removed");
        var empty = world.RatBurrows.Burrows[0];
        RunUntilDawn(world);
        Require(world.RatBurrows.SizeOf(empty) is > .49f and < .51f, "an empty burrow should be about half size a day later");
        RunUntilDawn(world);
        SafeTick(world, .25f);
        Require(world.RatBurrows.Burrows.Count == 0, "empty burrows should have filled in two days later");
    }

    private static void CheckAFedRatOutsideAtDawnWalksBackToItsBurrow(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 1);
        StartRatNight(world);
        WaitForRatMeal(world, home);
        EndRatNight(world);
        Require(home.Rat is { AboveGround: true } rat && rat.Pos.DistanceTo(home.Pos) > 1,
            "a fed rat still away from its burrow at dawn should be above ground");
        SafeTick(world, 20, until: () => home.Rat is { AboveGround: false });
        Require(home.Rat is { Activity: RatActivity.FedAtHome } returned && returned.Pos == home.Pos,
            "a fed rat should finish walking home after dawn");
    }

    private static void CheckDawnKeepsTheRatsCompletedReturn(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 1);
        StartRatNight(world);
        SafeTick(world, 20, until: () => home.Rat is { Activity: RatActivity.FedAtHome });
        Require(home.Rat is { Activity: RatActivity.FedAtHome }, "the fed rat should reach its burrow before dawn");
        EndRatNight(world);
        Require(home.Rat is { Activity: RatActivity.FedAtHome }, "dawn should leave the completed arrival available to finish drawing the entry");
    }

    private static void CheckARatCannotEmergeThroughAChestBuiltOverItsBurrow(GameData data) {
        var world = RatClearing(data);
        var home = world.RatBurrows.Establish(Terrain.Spawn + new Vector2(0, 4));
        Give(world, data.Buildings[ThingKind.Chest].Cost);
        BuildAt(world, ThingKind.Chest, home.Pos);
        StartRatNight(world);
        SafeTick(world, 2);
        Require(home.Rat is { AboveGround: false } && !world.RatBurrows.TryHunt(home.Id),
            "a rat under a chest should stay sheltered and out of reach");
    }

    private static void CheckAFedRatAbandonsItsBurrowIfItIsCoveredWhileOutside(GameData data) {
        var world = RatClearing(data);
        var home = world.RatBurrows.Establish(Terrain.Spawn + new Vector2(0, 4));
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 1);
        StartRatNight(world);
        WaitForRatMeal(world, home);
        Give(world, data.Buildings[ThingKind.Chest].Cost);
        BuildAt(world, ThingKind.Chest, home.Pos);
        EndRatNight(world);
        Require(home.Rat == null, "a fed rat outside a sealed burrow should abandon it at dawn");
    }

    private static void CheckRoamingRatUpdatesMoveTheSameGuestRatInPlace(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 1);
        StartRatNight(world);
        SafeTick(world, 2, until: () => home.Rat!.Pos != home.Pos);
        var updates = new WorldUpdates();
        var key = new EntryKey(EntryKey.RatBurrow, home.Id);
        var before = updates.Capture(world)[key];
        var guestHome = WorldUpdates.Read<RatBurrow>(before);
        var guestRat = guestHome.Rat!;
        SafeTick(world, .3f);
        var after = updates.Capture(world)[key];
        var rat = home.Rat!;
        Require(rat.Activity == RatActivity.Searching && rat.Pos != guestRat.Pos,
            "the rat should have moved toward food between snapshots");
        Require(updates.SetNumbers(guestHome, before, after) && guestHome.Rat == guestRat && guestRat.Pos == rat.Pos,
            "a roaming update should move the same rat on the guest");
        AllocationChecks.Check("update: roaming rat", () => updates.SetNumbers(guestHome, before, after));
    }

    private static void CheckAFedRatTakenAboveGroundLeavesNoOffspring(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 1);
        Require(!world.RatBurrows.TryHunt(home.Id), "a rat sheltered in a burrow should be out of reach");
        StartRatNight(world);
        WaitForRatMeal(world, home);
        Require(world.RatBurrows.TryHunt(home.Id) && !world.RatBurrows.TryHunt(home.Id), "a rat above ground can be taken once");
        EndRatNight(world);
        Require(world.RatBurrows.Burrows.Count == 1 && home.Rat == null, "a rat taken after eating cannot start a new burrow");
    }

    private static void CheckABurrowAndItsMealSurviveAMidnightSave(GameData data) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 2);
        StartRatNight(world);
        WaitForRatMeal(world, home);
        var loaded = new World(data, false) { QuietNights = true };
        loaded.Deserialize(world.Serialize());
        Require(loaded.RatBurrows.Burrows.Single().Rat is { Activity: RatActivity.Eating }, "the resident should still be eating after loading");
        SafeTick(loaded, 20);
        EndRatNight(loaded);
        Require(loaded.Find(pile.Id)?.Inventory["berries"] == 1 && loaded.RatBurrows.Burrows.Count == 2,
            "reloading should neither eat a second meal nor prevent a fed survivor from starting a new burrow");
    }
}
