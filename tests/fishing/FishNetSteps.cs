using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

internal static class FishNetSteps {
    internal static readonly Vector2 School = Terrain.Point(277, -15);
    internal static readonly Vector2 AlongsideSchool = Terrain.Point(274.5f, -15);

    internal static Thing DockBoat(World world, Thing pier) {
        var boat = world.Boats.PlaceDocked(pier, 2);
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        return boat;
    }

    internal static void Board(World world, Thing boat) {
        Require(world.Boats.Board(boat), "the player should board from the Pier");
        world.Tick(Boats.StepSeconds + .01f);
        Require(world.Me.BoatId == boat.Id && world.Me.BoatStep == BoatStep.None,
            "the player should have settled into the boat");
    }

    internal static void RowToSchool(World world, Thing boat, Thing pier) {
        var clear = PastFinger(pier);
        // If the boat returned bow-first, back straight out before turning clear of the deck.
        bool reverse = Vector2.FromAngle(boat.Boat!.Heading).Dot(clear - boat.Pos) < 0;
        RowSafely(world, boat, clear, reverse);
        RowSafely(world, boat, AlongsideSchool);
    }

    internal static void RowToPier(World world, Thing boat, Thing pier) {
        RowSafely(world, boat, PastFinger(pier));
        RowSafely(world, boat, world.Boats.DockPoint(pier, 2));
        Require(world.Boats.Leave(), "the player should be able to get off the returned boat");
        world.Tick(Boats.StepSeconds + .01f);
        Require(world.Me.BoatId == 0 && world.Boats.Docked(pier, 2)?.Id == boat.Id,
            "the player should step onto the Pier and moor the boat");
    }

    private static Vector2 PastFinger(Thing pier) => pier.ToWorld(new Vector2(2.35f, PierSite.Finger.End.Y + 4));

    private static void RowSafely(World world, Thing boat, Vector2 goal, bool reverse = false) {
        CheckSafeWater(boat.Pos);
        BoatSteps.RowToward(world, boat, goal, CheckSafeWater, reverse);
        Require(boat.Pos.DistanceTo(goal) < .9f, $"the boat should reach {goal}, reached {boat.Pos}");
    }

    private static void CheckSafeWater(Vector2 at) =>
        Require(!OffshoreWater.IsDangerous(at, BoatHullPlan.RoughWaterLimit), "the entire net trip should stay in the hull's safe range");

    /// <summary>Moves a seated player alongside the school for a check that exercises handling rather than rowing.</summary>
    internal static void SkipVoyage(World world, Thing boat, Vector2? alongside = null) {
        world.Boats.Row(1, 0);
        world.Boats.Row(0, 0);
        boat.Pos = alongside ?? AlongsideSchool;
        world.Tick(.01f);
    }
}
