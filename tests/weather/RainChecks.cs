using ChopChopMeow;
using Godot;
using static Checks;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks what rain can reach and what happens to an exposed campfire.</summary>
internal static class RainChecks {
    public static void Run(GameData data) {
        Test(CheckRoofAndCaveCoverOnlyWhatIsUnderThem, data);
        Test(CheckLightRainLeavesCampfiresBurning, data);
        Test(CheckHeavyRainPutsOutExposedCampfiresAndKeepsThemOut, data);
        Test(CheckLoadingKeepsHeavyRainAndTheCampfireExposureTime, data);
        Test(CheckHeavyRainTicksAllocateNothing, data);
    }

    private static void CheckRoofAndCaveCoverOnlyWhatIsUnderThem(GameData data) {
        var world = EmptyWorld(data);
        var cabin = world.Add(ThingKind.Hut, new Vector2(20, 20), rotation: Mathf.Pi / 2);
        Require(!world.Weather.IsExposed(cabin.Pos), "the middle of the cabin should be under its roof");
        Require(world.Weather.IsExposed(cabin.Pos + new Vector2(2, 0)), "a point beside the cabin should stay exposed");

        PutInCave(world, ValleyCaves.Campfire + new Vector3(0, 0, 1.2f));
        Give(world, data.Buildings[ThingKind.Campfire].Cost);
        world.Tick(.05f);
        var fire = world.Construction.Build(ThingKind.Campfire, ValleyCaves.Ground(ValleyCaves.Campfire) + new Vector2(2, 0));
        Require(fire is { CaveFloor: not null }, "the player should build a campfire in the cave");
        Require(!world.Weather.IsExposed(fire!), "the cave roof should cover the campfire");
        Require(world.Weather.IsExposed(fire!.Pos), "the surface above the cave should stay exposed");
    }

    private static void CheckLightRainLeavesCampfiresBurning(GameData data) {
        var world = EmptyWorld(data);
        StartRain(world, Precipitation.Light);
        var fire = BurningCampfire(world);
        SafeTick(world, 10);
        Require(world.Weather.RainAt(fire) == Precipitation.Light, "light rain should reach the exposed campfire");
        Require(fire.Burn > 0, "light rain should leave the campfire burning past 15 in-game minutes");
    }

    private static void CheckHeavyRainPutsOutExposedCampfiresAndKeepsThemOut(GameData data) {
        var world = FundedWorld(data);
        float rainEnds = StartRain(world, Precipitation.Heavy);
        var fire = BurningCampfire(world);
        fire.Inventory.Add("wood", 1);
        Give(world, "wood", 1);
        var worker = AddWorker(world, fire.Pos + Vector2.Right);
        var cave = world.Add(ThingKind.Campfire, ValleyCaves.Ground(ValleyCaves.Campfire));
        cave.CaveFloor = ValleyCaves.Campfire.Y;
        cave.Burn = fire.Burn;
        SafeTick(world, 8.5f);
        Require(world.Weather.RainAt(fire) == Precipitation.Heavy && fire.Burn > 0, "the exposed fire should burn through the first 14 in-game minutes of heavy rain");
        Require(worker.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching, "a worker should be sitting at the exposed fire");
        SafeTick(world, .5f);
        Require(fire.Burn == 0 && fire.Inventory["wood"] == 1, "heavy rain should put out the exposed fire after 15 in-game minutes and keep its stored wood untouched");
        Require(world.Weather.RainAt(cave) == Precipitation.None && cave.Burn > 0, "the campfire under the cave roof should stay lit");
        world.FuelFire(fire);
        Require(fire.Burn == 0 && world.Backpack["wood"] == 1, "feeding the soaked campfire should leave it out and keep the player's wood");
        SetWeather(world, HeavySeed, rainEnds);
        SafeTick(world, .25f);
        Require(world.Weather.RainAt(fire) != Precipitation.Heavy && fire.Burn > 0 && fire.Inventory["wood"] == 0, "after the heavy rain, the stored wood should light the campfire again");
    }

    private static void CheckLoadingKeepsHeavyRainAndTheCampfireExposureTime(GameData data) {
        var world = EmptyWorld(data);
        StartRain(world, Precipitation.Heavy);
        var fire = BurningCampfire(world);
        SafeTick(world, 5);
        var save = world.Serialize();
        SetWeather(world, DrySeed, world.Time);
        SafeTick(world, 1);
        Require(world.Weather.Rain == Precipitation.None, "the current world should be dry before reloading the rainy save");
        world.Deserialize(save);
        var loaded = world.Find(fire.Id)!;
        Require(world.Weather.RainAt(loaded) == Precipitation.Heavy && loaded.Burn > 0, "loading the settlement should restore the active heavy rain and the burning fire");
        SafeTick(world, 4);
        Require(loaded.Burn == 0, "the campfire should go out after nine seconds of combined pre-save and post-load exposure");
    }

    private static void CheckHeavyRainTicksAllocateNothing(GameData data) {
        var world = EmptyWorld(data);
        StartRain(world, Precipitation.Heavy);
        var fire = BurningCampfire(world);
        world.Add(ThingKind.Hut, fire.Pos + Vector2.Right * 4);
        AllocationChecks.Check("tick: exposed campfire in heavy rain", () => { world.Tick(1 / 60f); Fed(world); });
        Require(world.Weather.RainAt(fire) == Precipitation.Heavy && fire.Burn == 0, "the fire should have gone out during the measured heavy rain");
    }
}
