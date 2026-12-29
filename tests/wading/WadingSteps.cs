using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Steps for checks of walking through water.</summary>
public static class WadingSteps {
    /// <summary>A spot on the mainland beach half a metre up from the low-tide edge, which high tide covers knee-deep.</summary>
    public static Vector2 LowTideEdge(float across) => Terrain.Point(Terrain.Waterline(across) - Terrain.LowTideShift - .5f, across);

    /// <summary>A world at high tide, as a new game starts under a full moon: the sea covers the mainland beach.</summary>
    public static World HighTideWorld(GameData data) {
        var world = FundedWorld(data);
        Require(world.Beach.NextTide is { High: false }, "a new world should start at high tide");
        return world;
    }

    /// <summary>A world at low tide, four days on, when the mainland beach lies dry to its edge.</summary>
    public static World LowTideWorld(GameData data) {
        var world = FundedWorld(data);
        world.Player = Terrain.Spawn;
        RunUntil(world, 4 * data.DaySeconds);
        Require(world.Beach.NextTide is { High: true }, "the tide should be at its lowest on the fourth dawn");
        return world;
    }

    /// <summary>
    /// How far a worker gets in <paramref name="seconds"/> along the low-tide edge of the beach, sent from one spot on
    /// it to craft at a bench further along it.
    /// </summary>
    public static float WorkerWalkAlongTheBeach(World world, float seconds) {
        var from = LowTideEdge(-4);
        var bench = WorkerSteps.Bench(world, LowTideEdge(8), "wood_parts", "stone_chisel");
        bench.Inventory.Add("wood", 4);
        var worker = AddWorker(world, from);
        world.SetDuty(worker, bench, JobKind.Produce, true);
        SafeTick(world, seconds);
        Require(worker.Pos.DistanceTo(bench.Pos) > 2, "the worker should still be on the way to the bench");
        return worker.Pos.DistanceTo(from);
    }
}
