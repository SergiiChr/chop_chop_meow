using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class BrickworkSteps {
    public static Thing BrickworkBench(World world, string chisel) {
        var bench = world.Add(ThingKind.Bench, Site(0, 4));
        world.Player = bench.Pos + new Vector2(1.05f, 0);
        Give(world, chisel);
        Require(world.SlotTool(bench, chisel), $"The {chisel} should fit the bench's chisel slot.");
        Give(world, "stone");
        world.QueueBatch(bench, "stone_brick");
        Require(bench.Batches == 1 && bench.Inventory["stone"] == 1, "The player should load and queue one stone.");
        return bench;
    }
}
