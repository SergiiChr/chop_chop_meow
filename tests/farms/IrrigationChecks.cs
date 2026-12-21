using ChopChopMeow;
using Godot;
using static Checks;
using static FarmSteps;
using static PlumbingSteps;
using static RainSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class IrrigationChecks {
    public static void Run(GameData data) {
        Test(CheckLightRainWatersOnlyExposedSoil, data);
        Test(CheckInterruptedSoakingStartsOverAndSpoilageSurvivesSave, data);
        Test(CheckRainKillsWheatAndItsCompostFertilizesTheNextSowing, data);
        Test(CheckFarmWorkClosesAtFullAndOpensOnlyBelowHalf, data);
    }

    private static void CheckLightRainWatersOnlyExposedSoil(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        StockNextSowing(world, farm);
        var covered = world.Add(ThingKind.Farm, farm.Pos + Vector2.Right * 6);
        world.Add(ThingKind.Hut, covered.Pos);
        StartRain(world, Precipitation.Light);
        SafeTick(world, data.HourSeconds);
        Require(world.Farms.WaterLevel(farm) is > .55 and < .60 && world.Farms.Growth(farm) > 34 && !world.Farms.Soaked(farm),
            "an hour of exposed light rain should water growing wheat and leave the fraction it did not use");
        Require(world.Farms.Dry(covered), "the plot under the cabin roof should stay dry");
    }

    private static void CheckInterruptedSoakingStartsOverAndSpoilageSurvivesSave(GameData data) {
        var world = EmptyWorld(data);
        world.QuietNights = true; // Keep rats out while the ripe wheat waits overnight.
        var farm = world.Add(ThingKind.Farm, new Vector2(20, 20));
        farm.FarmStage = FarmStage.Ripe;
        farm.Inventory.Add(Water.Liquid, 13);
        SafeTick(world, data.DaySeconds * .4f);
        Require(!world.Farms.Soaked(farm) && farm.FarmStage == FarmStage.Ripe, "a short soaking should drain without spoiling ripe wheat");
        float dry = world.Time;
        float rainEnds = StartRain(world, Precipitation.Heavy);
        Work(world, rainEnds - world.Time - 1);
        Require(world.Farms.Soaked(farm) && farm.FarmStage == FarmStage.Ripe, "a new shower should start a new soaking");
        SetWeather(world, DrySeed, dry);
        Work(world, data.DaySeconds * .7f);
        Require(farm.FarmStage == FarmStage.Ripe, "two soakings together should not spoil the crop if neither lasted a day");
        InstallPlumbing(world, farm);
        world.Farms.SetValve(farm, closed: true);
        int id = farm.Id;
        string saved = world.Serialize();
        world.Deserialize(saved);
        farm = world.Find(id)!;
        Require(farm.FarmValveClosed && world.Farms.Soaked(farm), "loading should restore the closed valve and soaked reserve");
        Work(world, data.DaySeconds * .25f);
        Require(farm.FarmStage == FarmStage.Spoiled, "a continuously soaked ripe crop should spoil even if play resumed from a save");
    }

    private static void CheckRainKillsWheatAndItsCompostFertilizesTheNextSowing(GameData data) {
        var (world, compost, farm) = FarmBesideCompost(data);
        StockNextSowing(world, farm);
        string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 10);
        Require(world.Transfer(world.Backpack, farm.Inventory, bucket, 1) == 1, "the first sowing should start with a full watering");
        float rainEnds = StartRain(world, Precipitation.Heavy);
        Work(world, rainEnds - world.Time - 1);
        Require(world.Farms.Soaked(farm) && farm.FarmStage == FarmStage.Growing && world.Farms.Growth(farm) > 70,
            "heavy rain should soak the plot while wheat continues growing");
        SetWeather(world, DrySeed, 0);
        Work(world, data.DaySeconds, () => farm.FarmStage == FarmStage.Dead);
        Require(farm.FarmStage == FarmStage.Dead && farm.Output!.Count == 0, "an uninterrupted day soaked should leave dead crops on the plot");
        Give(world, Inventory.Coins, 60);
        Require(world.Transfer(world.Backpack, farm.Inventory, "wheat_seeds", Give(world, "wheat_seeds")) == 1, "seed for the next sowing should wait on the dead plot");
        var worker = AddWorker(world, farm.Pos);
        world.SetDuty(worker, farm, JobKind.Farm, true);
        Work(world, data.DaySeconds * 2, () => farm.Output![Farms.OrganicWaste] == 4);
        Require(farm.FarmStage == FarmStage.Fallow && world.Transfer(farm.Output!, compost.Inventory, Farms.OrganicWaste, 4) == 4,
            "cleanup should leave one batch of Organic waste for compost");
        Work(world, 2 * data.HourSeconds, () => compost.Inventory["fertilizer"] == 1);
        Require(world.Transfer(compost.Inventory, farm.Inventory, "fertilizer", 1) == 1, "the Organic waste should make fertilizer for the next crop");
        SafeTick(world, 1);
        Require(farm.FarmStage == FarmStage.Growing && farm.Rounds == 0, "the plot should sow again with the compost and no harvested wheat");
    }

    private static void CheckFarmWorkClosesAtFullAndOpensOnlyBelowHalf(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        InstallPlumbing(world, farm);
        Give(world, Inventory.Coins, 25);
        var worker = AddWorker(world, farm.Pos);
        world.SetDuty(worker, farm, JobKind.Farm, true);
        farm.Inventory.Add(Water.Liquid, 9);
        Work(world, 4);
        Require(!farm.FarmValveClosed, "the worker should leave the valve open below full");
        farm.Inventory.Add(Water.Liquid, 1);
        Work(world, 4, () => farm.FarmValveClosed);
        Require(farm.FarmValveClosed, "the worker should close the valve at full");
        farm.Inventory.Remove(Water.Liquid, 5);
        Work(world, 4);
        Require(farm.FarmValveClosed, "the worker should leave the valve closed at exactly half");
        farm.Inventory.Remove(Water.Liquid, 1);
        Work(world, 30, () => !farm.FarmValveClosed);
        Require(!farm.FarmValveClosed, $"the worker should walk back and open the valve below half. Worker status: {worker.Status}");
    }
}
