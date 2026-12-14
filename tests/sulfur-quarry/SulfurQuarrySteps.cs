using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static MountainStairsSteps;
using static SetupSteps;

internal static class SulfurQuarrySteps {
    internal static readonly Vector2 CraterFloor = new(55.5f, 157.5f);

    internal static void BuildCraterStairs(World world) {
        world.Player = new Vector2(79, 142);
        Give(world, "steel_pick");
        Vector2[] bases = [new(78, 142), new(71, 142), new(66.05f, 146.95f)];
        float[] headings = [Mathf.Pi, 3 * Mathf.Pi / 4, 3 * Mathf.Pi / 4];
        for (int i = 0; i < bases.Length; i++) {
            var stairs = Mark(world, bases[i], headings[i]);
            Carve(world, stairs);
            Require(world.MountainStairs.BuildSteps(stairs), "stone from the cut should build the stairs");
            WalkPlayerTo(world, i < bases.Length - 1 ? bases[i + 1] : new Vector2(61.10f, 151.90f));
        }
        WalkPlayerTo(world, CraterFloor + Vector2.Right * 2);
    }

    internal static Thing BuildQuarry(World world) {
        var quarry = world.Construction.Build(ThingKind.SulfurQuarry, CraterFloor);
        Require(quarry != null, $"the Sulfur quarry should build from the crater floor: {world.Construction.PlacementBlock(ThingKind.SulfurQuarry, CraterFloor)}");
        return quarry;
    }

    internal static void RunUntilSulfur(World world, Worker worker, Func<Worker, bool> done, int seconds, string expectation) {
        for (int i = 0; i < seconds * 10 && !done(worker); i++) {
            Nourished(world);
            world.Tick(.1f);
        }
        Require(done(worker), $"{expectation}, but {worker.Name} was at {worker.Pos} and said {worker.Status}");
    }
}
