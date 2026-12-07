using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WadingSteps;
using static WorldSteps;

/// <summary>Checks of wading: water slows whoever walks through it, more the deeper it is, down to half in knee-deep water.</summary>
public static class WadingChecks {
    public static void Run(GameData data) {
        Test(CheckThePlayerWalksAndSprintsAtHalfSpeedInKneeDeepSea, data);
        Test(CheckTheLakeShallowsSlowAPlayerALittleAndMoreFurtherIn, data);
        Test(CheckAWorkerWadesTheFloodedBeachAtAboutHalfTheirWalk, data);
        Test(CheckAPatrollingWolfTrotsSlowerThroughTheFloodedBeach, data);
        Test(CheckAWolfStillCatchesAPlayerSprintingThroughTheFloodedBeach, data);
    }

    private static void CheckThePlayerWalksAndSprintsAtHalfSpeedInKneeDeepSea(GameData data) {
        var dry = LowTideWorld(data);
        dry.Player = LowTideEdge(0);
        Require(dry.PlayerSpeed is > 4.19f and < 4.21f, $"a player should walk 4.2 tiles a second on the beach at low tide, not {dry.PlayerSpeed}");
        var flooded = HighTideWorld(data);
        flooded.Player = LowTideEdge(0);
        Require(flooded.PlayerSpeed is > 2.09f and < 2.11f, $"a player should wade 2.1 tiles a second through the knee-deep sea, not {flooded.PlayerSpeed}");
        flooded.Me.Sprinting = true;
        Require(flooded.PlayerSpeed is > 3.35f and < 3.37f, $"a player should sprint 3.36 tiles a second through the knee-deep sea, not {flooded.PlayerSpeed}");
    }

    private static void CheckTheLakeShallowsSlowAPlayerALittleAndMoreFurtherIn(GameData data) {
        var world = EmptyWorld(data);
        var way = Vector2.Right;
        float shore = Terrain.Shore(0);
        world.Player = Terrain.Lake + way * (shore + 1);
        Require(world.PlayerSpeed is > 4.19f and < 4.21f, $"a player should walk 4.2 tiles a second on the lake's bank, not {world.PlayerSpeed}");
        world.Player = Terrain.Lake + way * (shore - .6f);
        float edge = world.PlayerSpeed;
        world.Player = Terrain.Lake + way * (shore - Terrain.Wade + .1f);
        float deepest = world.PlayerSpeed;
        Require(deepest < edge && edge < 4.19f, $"the lake should slow a player more the further in they wade, not {edge} then {deepest}");
        // The shallows are ankle-deep at most, a third of the way to the knee.
        Require(deepest is > 3.3f and < 3.9f, $"the lake's ankle-deep shallows should slow a player only a little, not to {deepest}");
    }

    private static void CheckAWorkerWadesTheFloodedBeachAtAboutHalfTheirWalk(GameData data) {
        float walked = WorkerWalkAlongTheBeach(LowTideWorld(data), 3);
        float waded = WorkerWalkAlongTheBeach(HighTideWorld(data), 3);
        // A worker walks 2.25 tiles a second: 6.75 tiles of dry sand in three seconds.
        Require(walked is > 6.2f and <= 6.76f, $"a worker should walk about 6.75 tiles of dry beach in three seconds, not {walked}");
        Require(waded / walked is > .49f and < .62f, $"a worker should wade the flooded beach at about half their walk, not {waded / walked} of it");
    }

    private static void CheckAPatrollingWolfTrotsSlowerThroughTheFloodedBeach(GameData data) {
        float OnTheBeach(World world) {
            world.Player = Terrain.Spawn;
            var wolf = PatrolWolf(world, new Wolf { Pos = LowTideEdge(0), Heading = Terrain.Sideways.Angle() });
            var from = wolf.Pos;
            SafeTick(world, 1);
            return wolf.Pos.DistanceTo(from);
        }
        var ebb = LowTideWorld(data);
        RunUntilNight(ebb);
        ShutDens(ebb);
        float dry = OnTheBeach(ebb);
        var flood = NightWorld(data);
        float wet = OnTheBeach(flood);
        Require(dry > .5f, $"a patrolling wolf should trot along the dry beach, not {dry} m in a second");
        Require(wet / dry is > .45f and < .7f, $"a patrolling wolf should trot about half as fast through the flooded beach, not {wet / dry} of its pace");
    }

    /// <summary>Water slows a chasing wolf and its player alike, so a sprint through the same water does not shake the wolf off.</summary>
    private static void CheckAWolfStillCatchesAPlayerSprintingThroughTheFloodedBeach(GameData data) {
        var world = NightWorld(data);
        world.Player = LowTideEdge(0) - Terrain.Seaward * 2;
        Require(world.WaterDepth(world.Player) > .4f, $"the first night's tide should flood the beach knee-deep, not {world.WaterDepth(world.Player):0.00} m");
        PlaceWolf(world, new Wolf { Pos = world.Player - Terrain.Sideways * 4 });
        world.Me.Sprinting = true;
        float health = world.Health;
        for (int i = 0; i < 150 && world.Health == health && !world.Mauled; i++)
            WolfSteps.WalkThroughSnap(world, Terrain.Sideways, .02f);
        Require(world.Health < health || world.Mauled, "a wolf four metres behind should catch a player sprinting through the same knee-deep water within three seconds");
    }
}
