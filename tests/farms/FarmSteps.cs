using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

public static class FarmSteps {
    public static void StockNextSowing(World world, Thing farm) {
        Require(world.Transfer(world.Backpack, farm.Inventory, "wheat_seeds", 1) == 1 && world.Transfer(world.Backpack, farm.Inventory, "fertilizer", 1) == 1,
            "the plot should accept seeds and fertilizer for its next sowing");
    }

    /// <summary>Marks ripe wheat as spoiled before rain and overwatering are available in the game.</summary>
    public static void DamageRipeWheat(World world, Thing farm) {
        farm.FarmStage = FarmStage.Ripe;
        Require(world.Farms.Damage(farm, FarmStage.Spoiled), "ripe wheat should be able to spoil");
    }

    /// <summary>A compost pile on open ground with a farm plot built beside it, the player standing by with one sowing's seeds and fertilizer.</summary>
    public static (World World, Thing Compost, Thing Farm) FarmBesideCompost(GameData data) {
        var world = EmptyWorld(data);
        var origin = new Vector2(20, 20);
        world.Player = origin + new Vector2(1.5f, 2.5f);
        Give(world, data.Buildings[ThingKind.Pile].Cost);
        Give(world, "wood", 8); Give(world, "wheat_seeds", 1); Give(world, "fertilizer", 1);
        var compost = world.Construction.Build(ThingKind.Pile, origin);
        Require(compost != null, "a pile should build on open ground");
        world.SetCompost(compost!, true);
        var farm = world.Construction.Build(ThingKind.Farm, origin + new Vector2(4.7f, 1.65f));
        Require(farm != null, "a farm plot should build beside a pile");
        return (world, compost!, farm!);
    }

    /// <summary>A growing plot with a hauler, a barrel of water and a bucket: an empty one on the rack, or one holding water in the hauler's hand.</summary>
    public static (World World, Thing Farm, Thing Source, Worker Worker) FarmWithBucketHauler(GameData data, int liters) {
        var world = EmptyWorld(data);
        var farm = world.Add(ThingKind.Farm, new Vector2(20, 20));
        farm.FarmStage = FarmStage.Growing;
        var source = world.Add(ThingKind.Barrel, new Vector2(15, 18));
        source.Inventory.Add(Water.Liquid, 50);
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, new Vector2(14, 20)));
        var worker = AddWorker(world, new Vector2(15, 19));
        // A rack holds buckets only empty, so one already holding water starts in the hauler's tool slot.
        StockVessel(world, liters == 0 ? rack.Inventory : worker.ToolSlot, Bucket.Item, Water.Liquid, liters);
        world.SetDuty(worker, farm, JobKind.Haul, true);
        return (world, farm, source, worker);
    }
}
