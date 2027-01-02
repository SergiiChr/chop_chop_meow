using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class FallingTreeSteps {
    /// <summary>An open world with one tall tree, and the player out of its way.</summary>
    public static World Clearing(GameData data, out Thing tree, bool night = false) {
        var world = night ? NightWorld(data) : EmptyWorld(data);
        ShutDens(world);
        tree = PlantTree(world, Terrain.Spawn, tall: true);
        Warp(world, tree.Pos + new Vector2(-2, 6));
        return world;
    }

    /// <summary>A spot under the trunk of a tree that falls east, so far from its foot.</summary>
    public static Vector2 Under(Thing tree, float along) {
        var seat = WorldModels.Trunk(tree.Id, tree.TreeStage).Seat;
        return tree.Pos + new Vector2(seat.X + along, seat.Z);
    }

    /// <summary>A spot under the crown of a tree that falls east, well clear of its trunk.</summary>
    public static Vector2 InCrown(Thing tree) {
        var body = new FallingBody(tree, 0, 0);
        return Under(tree, body.Length * .62f) + Vector2.Down * (body.CrownRadius * .8f);
    }

    public static Thing? FellEast(World world, Thing tree) => FellAlong(world, tree, Vector2.Right);

    /// <summary>Fells it east with a yell that nobody heeds, so they stay under it.</summary>
    public static void FellUnheard(World world, Thing tree) {
        FellEast(world, tree);
        world.TreeFalls.Falling.Single().Warned = false;
    }

    public static Thing? FellAlong(World world, Thing tree, Vector2 way) => world.TreeFalls.Fell(tree, tree.Pos - way, axe: true);

    public static void UntilDown(World world) {
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) { if (!world.Dead) Nourished(world); world.Tick(Step); }
        Require(world.TreeFalls.Falling.Count == 0, "a felled tree should be down within eight seconds");
    }

    /// <summary>Holds an idle worker, who would walk back to the clearing, at a spot until the tree is down.</summary>
    public static void KeepAt(World world, Vector2 spot, Worker worker) {
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            worker.Pos = spot;
            SafeTick(world, Step);
        }
    }

    /// <summary>Fells a tree with a yell and requires whoever is under its crown to get away from its trunk before it lands.</summary>
    public static void Runs(World world, Thing tree, Func<Vector2> at, string who, bool animal = true) {
        float start = Math.Abs(at().Y - tree.Pos.Y), farthest = start;
        FellEast(world, tree);
        SafeTick(world, 4, until: () => {
            farthest = Math.Max(farthest, Math.Abs(at().Y - tree.Pos.Y));
            return world.TreeFalls.Falling.Count == 0;
        });
        if (animal) {
            var landed = at();
            SafeTick(world, 1);
            Require(at().DistanceTo(landed) > 1, $"{who} should keep running once the tree is down, not go only {at().DistanceTo(landed):0.00} m in a second");
        }
        Require(farthest > start + .6f, $"{who} should run from the yell, but got only {farthest - start:0.00} m further from the trunk");
    }

    /// <summary>Requires a value within <paramref name="room"/> of the one wanted.</summary>
    public static void Near(float value, float wanted, float room, string message) => Require(Math.Abs(value - wanted) <= room, $"{message}, but got {value} for {wanted}");

    /// <summary>About how long a tall tree takes to come down.</summary>
    public static float FallSeconds(World world) {
        var tree = PlantTree(world, Terrain.Spawn, tall: true);
        var motion = new FallingBody(tree, 0, 0).Motion;
        RemoveThings(world, thing => thing == tree);
        float seconds = 0;
        while (!motion.Landed) { motion.Advance(Step); seconds += Step; }
        return seconds;
    }
}
