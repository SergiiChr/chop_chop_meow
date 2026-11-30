using ChopChopMeow;
using Godot;
using static Checks;
using static SandSteps;
using static SetupSteps;
using static WorldSteps;

public static class SandChecks {
    public static void Run(GameData data) {
        Test(CheckStandingAcrossTheIslandSlopePlacesTheBootsAtDifferentHeights, data);
        Test(CheckShovelDigsTenSandFromOneSquare, data);
        Test(CheckSandUnderAGravelPathCanBeDugAfterRemoval, data);
        Test(CheckIslandSandCanBeDugSavedAndDugAgainAfterHighTide, data);
        Test(CheckSandStaysStrippedUntilTheNextHighTideEvenAcrossASave, data);
        Test(CheckTideCountdownAlternatesAtTheMoonExtremes, data);
        Test(CheckSandAtTheInlandEdgeIsDugAndRefilled, data);
        Test(CheckTheWholeSandYieldMustFit, data);
        Test(CheckWalkReachesTheSandExposedAtLowTide, data);
        Test(CheckStrippedSandStaysWithinTickBudget, data);
    }

    private static void CheckStandingAcrossTheIslandSlopePlacesTheBootsAtDifferentHeights(GameData data) {
        var world = EmptyWorld(data);
        world.Player = SandIsland.Centre + Vector2.Right * 3.75f;
        Require(world.CanStand(world.Player), "the island shoulder must be reachable on foot");
        var surface = new SurfaceStep();
        var rig = new ActorRig(ActorSkin.Player);
        try {
            for (int frame = 0; frame < 30; frame++)
                rig.Show(surface.Stand(world, new Pose(), world.Player, 0, 1 / 60f), null, false);
            var uphill = rig.BootSole(false).Toe;
            var downhill = rig.BootSole(true).Toe;
            float upper = SandIsland.Height(world.Player + new Vector2(uphill.X, uphill.Z));
            float lower = SandIsland.Height(world.Player + new Vector2(downhill.X, downhill.Z));
            Require(upper > lower + .04f && Mathf.Abs(surface.Height + uphill.Y - upper) < .035f &&
                Mathf.Abs(surface.Height + downhill.Y - lower) < .035f,
                $"the uphill boot must be planted above the downhill boot on the dune: expected {upper:F3}/{lower:F3}, got {surface.Height + uphill.Y:F3}/{surface.Height + downhill.Y:F3}");
        } finally { rig.Root.Free(); }
    }

    private static void CheckShovelDigsTenSandFromOneSquare(GameData data) {
        var world = EmptyWorld(data);
        world.Player = SandSquare + Vector2.Left;
        RunUntil(world, 4 * data.DaySeconds);
        Require(!world.Holes.Begin(SandSquare, 1), "digging a dry sand square should require a selected shovel");
        EquipBeachShovel(world);

        DigSand(world, 2);
        Require(world.Backpack["sand"] == 10 && world.ThingsOf(ThingKind.Hole).Count == 0,
            "a sand square should give ten sand without leaving a planting hole");
        string? message = null;
        world.Notify = text => message = text;
        Require(!world.Holes.Begin(SandSquare, 3), "a stripped square should give no more sand");
        Require(message == "No more sand left.", $"a stripped square should say there is no sand left, not: {message}");
        Require(world.Holes.Begin(SandSquare + Vector2.Left, 4), "digging one square should leave its neighbour intact");
    }

    /// <summary>On the mainland beach and the island shelf, taking up gravel exposes the sand the tide has left.</summary>
    private static void CheckSandUnderAGravelPathCanBeDugAfterRemoval(GameData data) {
        foreach (var tile in new Vector2I[] { new(166, 172), new(201, 198) }) {
            var world = EmptyWorld(data);
            EquipBeachShovel(world);
            Give(world, "gravel", 4);
            world.Player = tile + Vector2.Down;
            RunUntil(world, 4 * data.DaySeconds);

            world.Construction.Build(ThingKind.GravelPath, tile);
            Require(world.GravelPaths.Laid(tile) && world.Backpack["gravel"] == 0, $"four gravel must lay a path on exposed sand at {tile}");
            Require(!world.Holes.Begin(tile, 1) && world.Backpack["sand"] == 0, $"the shovel must stop at the gravel on {tile}");
            Require(world.Construction.Remove(world.Construction.RemovalAt(null, tile)) && world.Backpack["gravel"] == 4,
                $"the remove selector must return the gravel from {tile}");
            DigSand(world, tile, 2);
            Require(world.Backpack["sand"] == 10, $"taking up the path must expose ten sand at {tile}");

            world.Construction.Build(ThingKind.GravelPath, tile);
            Require(world.Construction.Remove(world.Construction.RemovalAt(null, tile)) && !world.Holes.Begin(tile, 3),
                $"taking a path up from stripped sand must leave {tile} stripped");
            world.Construction.Build(ThingKind.GravelPath, tile);
            RunUntil(world, 8 * data.DaySeconds);
            Require(world.GravelPaths.Laid(tile) && !world.Beach.Stripped(tile), $"high tide must refill the sand beneath the gravel at {tile}");
            Require(world.Construction.Remove(world.Construction.RemovalAt(null, tile)) && !world.Holes.Begin(tile, 4),
                $"the shovel must wait for the tide after taking up the path on flooded sand at {tile}");
            RunUntil(world, 12 * data.DaySeconds);
            DigSand(world, tile, 5);
            Require(world.Backpack["sand"] == 20, $"the next low tide must expose ten more sand at {tile}");
        }
    }

    private static void CheckIslandSandCanBeDugSavedAndDugAgainAfterHighTide(GameData data) {
        var world = EmptyWorld(data);
        var square = new Vector2(201, 198);
        var tile = Terrain.TileAt(square);
        EquipBeachShovel(world);
        world.Player = square + Vector2.Down;
        Require(world.CanStand(world.Player), "the player must be able to reach the island's sand from shore");
        Require(!world.Holes.Begin(square, 1), "the tide must cover the island's outer sand at full moon");
        RunUntil(world, 4 * data.DaySeconds);
        DigSand(world, square, 2);
        Require(world.Beach.Stripped(tile) && world.Backpack["sand"] == 10 && world.ThingsOf(ThingKind.Hole).Count == 0,
            "the island should yield ten sand and show a stripped square, not a planting hole");
        string save = world.Serialize();

        RunUntil(world, 8 * data.DaySeconds);
        Require(!world.Beach.Stripped(tile), "the island's stripped sand must refill at high tide");
        Require(!world.Holes.Begin(square, 3), "the refilled square must remain undiggable while underwater");
        world.Deserialize(save);
        Require(world.Beach.Stripped(tile), "loading must restore the island's stripped sand");
        RunUntil(world, 12 * data.DaySeconds);
        DigSand(world, square, 4);
        Require(world.Backpack["sand"] == 20, "the island must yield a second ten sand once the tide goes back out");
    }

    private static void CheckSandStaysStrippedUntilTheNextHighTideEvenAcrossASave(GameData data) {
        var world = EmptyWorld(data);
        EquipBeachShovel(world);
        RunUntil(world, 4 * data.DaySeconds);
        DigSand(world, 1);
        var tile = Terrain.TileAt(SandSquare);
        string saved = world.Serialize();

        RunUntil(world, 5 * data.DaySeconds);
        Require(world.Beach.Stripped(tile), "dawn alone should leave the sand stripped");
        RunUntil(world, 8 * data.DaySeconds);
        Require(!world.Beach.Stripped(tile) && world.Backpack["sand"] == 10,
            "the full-moon tide should refill the square and leave the sand the player gathered");
        Require(!world.Holes.Begin(SandSquare, 2), "a refilled square should remain out of reach of the shovel under water");

        world.Deserialize(saved);
        Require(world.Beach.Stripped(tile), "loading should bring back the saved stripped square");
        RunUntil(world, 12 * data.DaySeconds);
        DigSand(world, 3);
        Require(world.Backpack["sand"] == 20, "the shovel should gather the refilled sand when the tide recedes");

        world.Deserialize(saved);
        world.Tick(8 * data.DaySeconds, true);
        Require(!world.Beach.Stripped(tile), "advancing past high tide should still refill the square");
    }

    private static void CheckSandAtTheInlandEdgeIsDugAndRefilled(GameData data) {
        var world = EmptyWorld(data);
        var edge = new Vector2(198, 133);
        EquipBeachShovel(world);
        world.Player = edge + Vector2.Left;
        Require(!world.Holes.Begin(edge, 1), "the tide should prevent digging sand while the square is flooded");
        RunUntil(world, 4 * data.DaySeconds);

        DigSand(world, edge, 2);
        var tile = Terrain.TileAt(edge);
        Require(world.Beach.Stripped(tile) && world.ThingsOf(ThingKind.Hole).Count == 0,
            "digging at the inland end of the beach should still strip sand");
        RunUntil(world, 8 * data.DaySeconds);
        Require(!world.Beach.Stripped(tile), "high tide should reach and refill the inland end of the beach");
    }

    private static void CheckTideCountdownAlternatesAtTheMoonExtremes(GameData data) {
        var world = EmptyWorld(data);
        foreach (var (elapsed, remaining, high) in new[] {
            (2f, 2f, false), (3.75f, .25f, false), (4f, 4f, true), (7.25f, .75f, true), (8f, 4f, false)
        }) {
            RunUntil(world, elapsed * data.DaySeconds);
            var next = world.Beach.NextTide;
            Require(next.High == high && Mathf.IsEqualApprox(next.Days, remaining),
                $"at day {elapsed}, the next extreme should be {(high ? "high" : "low")} tide in {remaining} days, got {next}");
        }
    }

    private static void CheckTheWholeSandYieldMustFit(GameData data) {
        var world = EmptyWorld(data);
        EquipBeachShovel(world);
        RunUntil(world, 4 * data.DaySeconds);
        SetBackpackSlots(world, 2);
        Give(world, "sand", world.Backpack.StackOf("sand") - 9);

        int before = world.Backpack["sand"];
        Require(!world.Holes.Begin(SandSquare, 1), "the shovel should stop when the full yield cannot fit");
        Require(!world.Beach.Stripped(Terrain.TileAt(SandSquare)) && world.Backpack["sand"] == before,
            "a dig that cannot fit should leave the backpack and square unchanged");
    }

    private static void CheckWalkReachesTheSandExposedAtLowTide(GameData data) {
        var world = EmptyWorld(data);
        var exposed = Terrain.Point(Terrain.Waterline(0) + .6f, 0);
        var pastSand = exposed + Terrain.Seaward;
        var oldEdge = Terrain.Point(Terrain.Coast(-40.8f) - 1.005f, -40.8f);
        Require(world.CanStand(oldEdge), "the new low-tide line should keep the original beach walkable at its bends");
        Require(world.CanStand(exposed), "the exposed beach should stay walkable while the sea is high");
        RunUntil(world, 4 * data.DaySeconds);
        world.Player = exposed - Terrain.Seaward;
        world.MovePlayer(Terrain.Seaward);
        Require(world.Player.IsEqualApprox(exposed), "walking should reach the sand uncovered past the old coast");
        Require(!world.CanStand(pastSand), "walking should stop where the shallow beach ends");
    }

    private static void CheckStrippedSandStaysWithinTickBudget(GameData data) {
        var world = EmptyWorld(data);
        EquipBeachShovel(world);
        RunUntil(world, 4 * data.DaySeconds);
        DigSand(world, 1);
        AllocationChecks.Check("tick: stripped beach", () => world.Tick(1 / 60f));
    }
}
