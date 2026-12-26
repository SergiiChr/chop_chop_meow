using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static MountainStairsSteps;
using static SetupSteps;

internal static class SulfurQuarrySteps {
    internal static Vector2 CraterFloor => VolcanoCrater.Center.Round();

    internal static void BuildCraterStairs(World world) {
        world.Player = VolcanoCrater.StairFoot + Vector2.Right;
        Give(world, "steel_pick");
        Give(world, "wood_hammer");
        foreach (var segment in VolcanoCrater.Approach) {
            var stairs = Mark(world, segment.Base, segment.Rotation);
            Carve(world, stairs);
            SupplyAndFit(world, stairs);
            WalkPlayerTo(world, segment.Landing);
        }
        WalkPlayerTo(world, CraterFloor + VolcanoCrater.TowardValley * 3.25f);
    }

    internal static Thing BuildQuarry(World world, float rotation = 0) {
        var quarry = world.Construction.Build(ThingKind.SulfurQuarry, CraterFloor, rotation);
        Require(quarry != null, $"the Sulfur quarry should build from the crater floor: {world.Construction.PlacementBlock(ThingKind.SulfurQuarry, CraterFloor, rotation: rotation)}");
        return quarry;
    }

    internal static void RunUntilSulfur(World world, Worker worker, Func<Worker, bool> done, int seconds, string expectation) {
        for (int i = 0; i < seconds * 10 && !done(worker); i++) {
            Nourished(world);
            world.Tick(.1f, sleeping: true);
        }
        Require(done(worker), $"{expectation}, but {worker.Name} was at {worker.Pos} and said {worker.Status}");
    }
}
