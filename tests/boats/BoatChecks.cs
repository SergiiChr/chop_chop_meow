using System;
using ChopChopMeow;
using Godot;
using static BoatSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class BoatChecks {
    internal static void Run(GameData data) {
        Test(CheckTwoPlayersRowOutAndLandOnTheIsland, data);
        Test(CheckPassengerStepsOffWhileRowerCastsOff, data);
        Test(CheckDockSpaceAndSharedBoatAfterRejoining, data);
        Test(CheckCoastalHeadlandStopsTheHull, data);
        Test(CheckRowingAndTurningAllocateNothing, data);
    }

    private static void CheckTwoPlayersRowOutAndLandOnTheIsland(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 2);
        var host = world.Me;
        world.Player = pier.ToWorld(new Vector2(-.15f, 8.9f));
        Require(!world.Sees(SandIsland.Centre) && world.Boats.Board(boat), "the island should be beyond sight of the dock where the rower boards");
        var passenger = world.Arrive("passenger", 2);
        passenger.Pos = pier.ToWorld(new Vector2(-.15f, 8.9f));
        Require(world.As(passenger, () => world.Boats.Board(boat)), "two players should fit on the same boat");
        world.As(passenger, () => world.Boats.Row(1, 1));
        Require(boat.Boat!.Thrust == 0 && boat.Boat.Helm == 0, "only the rower should steer the boat");
        var start = boat.Pos;
        world.Boats.Row(-1, 0); world.Tick(.15f);
        Require(boat.Pos.DistanceTo(start) > .005f, "backing water should reverse the boat");
        RowToward(world, boat, SandIsland.Centre);
        Require(world.Sees(SandIsland.Centre) && boat.Pos.DistanceTo(SandIsland.Centre) <= 8, "rowing should carry the boat across open water to the island");
        Require(host.Pos.IsEqualApprox(Boats.SeatPoint(boat, 0)) && passenger.Pos.IsEqualApprox(Boats.SeatPoint(boat, 1)), "both players must travel in their own seats");
        Require(world.Boats.Leave() && SandIsland.Dry(host.Pos) && passenger.BoatSeat == 0, "the rower should step onto the island and leave the passenger at the oars");
        Require(world.As(passenger, () => world.Boats.Leave()) && world.Boats.Board(boat), "both should be able to get out and reboard from the sand");
        RowToward(world, boat, world.Boats.DockPoint(pier, 2));
        Require(world.Boats.Leave() && world.Boats.Docked(pier, 2) == boat && world.CanStand(host.Pos), "the voyage should end with the boat moored and the player on the dock");
    }

    private static void CheckPassengerStepsOffWhileRowerCastsOff(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 2);
        var dock = pier.ToWorld(new Vector2(-.15f, 8.9f));
        world.Player = dock;
        Give(world, "stone", 2);
        Require(world.Craft("stone_chisel"), "a hand recipe must be queued before boarding");
        var passenger = world.Arrive("passenger", 2);
        passenger.Pos = dock;
        Require(world.Boats.Board(boat) && world.As(passenger, () => world.Boats.Board(boat)), "both players must start aboard");
        world.Boats.Row(1, 0);
        world.Tick(.15f);
        Require(world.As(passenger, () => world.Boats.Leave()) && world.Piers.Walkable(passenger.Pos),
            "a passenger can step back onto the Pier as the rower begins to pull away");
        var at = boat.Pos;
        world.Tick(.5f);
        Require(world.CraftTime == 0 && world.CraftRate == 0, "the rower must keep both hands free for the oars");
        Require(boat.Boat!.PierId == 0 && boat.Pos.DistanceTo(at) > .2f, "the rower's held stroke must keep carrying the boat away");
    }

    private static void CheckDockSpaceAndSharedBoatAfterRejoining(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 0);
        world.Boats.Launch(pier, 1); world.Boats.Launch(pier, 2);
        Require(world.Boats.OpenBerth(pier) < 0, "three docked boats should fill the Pier");
        world.Player = pier.ToWorld(new Vector2(1, 2.15f));
        Require(world.Boats.Board(boat), "a player on the dock should board");
        world.Boats.Row(1, 0); world.Tick(.2f);
        Require(world.Boats.OpenBerth(pier) < 0, "casting off should not free a berth while its hull still lies in it");
        world.Boats.Row(-1, 0);
        world.Tick(.2f);
        // The other two berths are full. Turn away from the dock and clear the first berth sideways.
        world.Boats.Row(0, -1); world.Tick(1.3f);
        world.Boats.Row(1, 0); world.Tick(2.5f);
        Require(world.Boats.OpenBerth(pier) == 0, "an empty berth should accept the next boat");
        var at = boat.Pos;
        string save = world.Serialize();
        world.Boats.Row(-1, 1); world.Tick(.3f);
        world.Deserialize(save);
        Require(world.Me.BoatId == boat.Id && world.Find(boat.Id)!.Pos.IsEqualApprox(at), "loading a voyage should restore the rower to the same boat and place");
        world.Vacate();
        var guest = world.Arrive("old-rower", 3);
        Require(guest.BoatId == boat.Id && guest.Pos.DistanceTo(at) < 1, "rejoining at sea should keep the traveller aboard");
    }

    private static void CheckCoastalHeadlandStopsTheHull(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 2);
        world.Player = pier.ToWorld(new Vector2(-.15f, 8.9f));
        Require(world.Boats.Board(boat), "the helmsman starts aboard");
        boat.Pos = Terrain.Point(264, 64);
        boat.Boat!.Heading = (-Terrain.Seaward).Angle();
        world.Boats.Row(1, 0);
        world.Boats.Tick(3);
        Require(Terrain.Along(boat.Pos) < 258, "the open water beyond the headland must remain navigable");
        world.Boats.Tick(12);
        Require(Terrain.Along(boat.Pos) > 238 && MountainShape.Surface(boat.Pos) < Terrain.FloorDepth(boat.Pos),
            "a hull rowing landward must stop where the headland emerges above the sea");
    }

    private static void CheckRowingAndTurningAllocateNothing(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 2);
        world.Player = pier.ToWorld(new Vector2(-.15f, 8.9f));
        Require(world.Boats.Board(boat), "the rower must be aboard for the allocation check");
        world.Boats.Row(1, 1);
        AllocationChecks.Check("boat: rowing and turning", () => world.Boats.Tick(1 / 60f));
    }
}
