using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static BatColonySteps;
using static WorldSteps;

public static class BatColonyChecks {
    public static void Run(GameData data) {
        Test(CheckLoggingShrinksTheColonyAcrossNightsAndLeavesBatsInBothRoosts, data);
        Test(CheckRecoveringForestGrowsTheColonyAcrossNights, data);
        Test(CheckBatsLeaveAtDuskAndAreBackByDawn, data);
        Test(CheckBatsHangAtTheChamberCeiling);
        Test(CheckSavingKeepsTheColonyBetweenNights, data);
        Test(CheckAnOlderSaveStartsTheColonyFromItsOwnForest, data);
    }

    private static void CheckLoggingShrinksTheColonyAcrossNightsAndLeavesBatsInBothRoosts(GameData data) {
        var forested = new World(data);
        var logged = new World(data);
        int original = logged.Bats.Population(BatHabitats.Valley);
        FellValleyTrees(logged);
        Require(logged.Bats.Population(BatHabitats.Valley) == original && original > 6,
            $"the intact valley should have a full colony that stays for the first night, got {original}");
        for (int night = 1; night <= 12; night++) {
            int before = logged.Bats.Population(BatHabitats.Valley);
            RunUntilDawn(logged);
            int after = logged.Bats.Population(BatHabitats.Valley);
            Require(after >= 4 && after <= before && (before == 4 || after < before) && before - after <= 3,
                $"logging should cut the colony gradually without emptying it, night {night}: {before} to {after}");
            if (night <= 3) {
                RunUntilDawn(forested);
                Require(forested.Bats.Population(BatHabitats.Valley) == original && after < original,
                    $"the intact forest should keep the full colony on night {night}");
            }
        }
        Require(logged.Bats.Population(BatHabitats.Valley) == 4 && logged.Bats.RoostPopulation(0) == 2 && logged.Bats.RoostPopulation(1) == 2,
            "a heavily logged valley should still have four bats across both roosts");
    }

    private static void CheckRecoveringForestGrowsTheColonyAcrossNights(GameData data) {
        var world = EmptyWorld(data);
        PlantYoungWood(world);
        RunUntilDawn(world);
        Require(world.Bats.Population(BatHabitats.Valley) == 4, "unwatered acorns and out-of-region trees should supply no habitat");
        GrowWood(world);
        RunUntilDawn(world);
        int first = world.Bats.Population(BatHabitats.Valley);
        RunUntilDawn(world);
        int second = world.Bats.Population(BatHabitats.Valley);
        Require(first is > 4 and <= 7 && second > first && second <= first + 3,
            $"recovering woods should add bats over several nights, got 4, {first}, {second}");
    }

    private static void CheckBatsLeaveAtDuskAndAreBackByDawn(GameData data) {
        var world = new World(data);
        for (int roost = 0; roost < 2; roost++)
            Require(world.Bats.Activity(roost, 0, world.Time) == BatActivity.Roosting, "bats should hang in both roosts by day");
        RunUntilPhase(world, data.DuskStarts + .016f);
        for (int roost = 0; roost < 2; roost++)
            Require(world.Bats.Activity(roost, 0, world.Time) == BatActivity.Leaving, "bats should fly out from both roosts at dusk");
        RunUntilNight(world);
        for (int roost = 0; roost < 2; roost++)
            Require(world.Bats.Activity(roost, 0, world.Time) == BatActivity.Foraging, "roosts should be empty at night");
        RunUntilPhase(world, .977f);
        for (int roost = 0; roost < 2; roost++)
            Require(world.Bats.Activity(roost, 0, world.Time) == BatActivity.Returning, "bats should fly back before dawn");
        RunUntilDawn(world);
        for (int roost = 0; roost < 2; roost++)
            Require(world.Bats.Activity(roost, 0, world.Time) == BatActivity.Roosting, "bats should be home by dawn");
    }

    private static void CheckSavingKeepsTheColonyBetweenNights(GameData data) {
        var world = new World(data);
        FellValleyTrees(world);
        RunUntilDawn(world);
        RunUntilNight(world);
        int population = world.Bats.Population(BatHabitats.Valley);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Bats.Population(BatHabitats.Valley) == population && loaded.Bats.Activity(0, 0, loaded.Time) == BatActivity.Foraging,
            "a loaded world should keep its saved population and the time in the nightly flight");
        RunUntilDawn(world);
        RunUntilDawn(loaded);
        Require(world.Bats.Population(BatHabitats.Valley) == loaded.Bats.Population(BatHabitats.Valley)
            && loaded.Bats.Population(BatHabitats.Valley) < population, "a loaded colony should keep changing with the same habitat");
    }

    private static void CheckBatsHangAtTheChamberCeiling() {
        for (int roost = 0; roost < 2; roost++) {
            var definition = ValleyCaves.BatRoosts[roost];
            int count = BatColonies.RoostCapacity(roost);
            var path = new BatFlightPath(definition, count);
            float ceiling = roost == 0 ? 4.6f : 4.1f;
            for (int bat = 0; bat < count; bat++) {
                var pose = path.Pose(bat, BatActivity.Roosting, 0);
                // The rendered ceiling follows the uneven floor, so its reflection should straddle the floor's rock.
                var reflected = pose.At with { Y = ceiling - pose.At.Y };
                var rock = ValleyCaves.Map.Ground;
                Require(pose.Below && rock.Depth(reflected + Vector3.Up * .05f) <= 0 && rock.Depth(reflected - Vector3.Up * .05f) > 0,
                    $"a hanging bat should touch the rendered ceiling of roost {roost + 1}, got {pose.At.Y:0.00} m");
            }
        }
    }

    private static void CheckAnOlderSaveStartsTheColonyFromItsOwnForest(GameData data) {
        var world = new World(data);
        FellValleyTrees(world);
        var save = JsonNode.Parse(world.Serialize())!.AsObject();
        Require(save.Remove("BatPopulations"), "a current save should carry the habitat population");
        world.Deserialize(save.ToJsonString());
        Require(world.Bats.Population(BatHabitats.Valley) == 4, "an older save from a logged valley should start with its small colony");
    }
}
