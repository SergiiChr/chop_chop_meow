using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static BoatSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class BoatChecks {
    internal static void Run(GameData data) {
        Test(CheckTwoPlayersRowOutAndLandOnTheIsland, data);
        Test(CheckOffshoreSwellRollsTheBoatToBothSides);
        Test(CheckTheRowboatCanSailBeyondTheSandIslandRoute, data);
        Test(CheckBothRidersAreWarnedAndCanTurnBack, data);
        Test(CheckAnOverturnedBoatDriftsAndTwoPeopleCanBringBothBoatsHome, data);
        Test(CheckSavingDangerousWaterKeepsTheExposureAndTheAbsentPassengerDrowns, data);
        Test(CheckPassengerStepsOffWhileRowerCastsOff, data);
        Test(CheckPassengerPassesBesideTheRower, data);
        Test(CheckARiderStandsAsHighAsTheBoatFloor, data);
        Test(CheckARiderRidesTheWavesTheWindowDraws, data);
        Test(CheckADistantDeckKeepsTheRowerAboard, data);
        Test(CheckAngledBoatTiesUpWhereTheRowerStepsOff, data);
        Test(CheckLoadingWhileTheRowerStepsOffKeepsTheAngledBerth, data);
        Test(CheckInterruptedStepsResolveAtTheBoatOrShore, data);
        Test(CheckDockSpaceAndSharedBoatAfterRejoining, data);
        Test(CheckCoastalHeadlandStopsTheHull, data);
        Test(CheckHullCannotRowOrTurnThroughTheDeck, data);
        Test(CheckBoatClearsTheVisibleRailsAtRotatedPiers, data);
        Test(CheckRockingHullAndFittingsStayOutsideTheRails, data);
        Test(CheckAnOverlappingBoatCanRowBackOutOfTheDeck, data);
        Test(CheckAHullIsDrawnWhereTheGameHasIt, data);
        Test(CheckRowingAndTurningAllocateNothing, data);
    }

    private static void CheckOffshoreSwellRollsTheBoatToBothSides() {
        float heading = Terrain.Seaward.Angle();
        float lowestRail = 0, highestRail = 0;
        for (int sample = 0; sample <= 80; sample++) {
            float across = -20 + sample * .15f;
            var island = BoatModel.FloatingPose(Terrain.Point(285, across), heading, 0, still: true);
            Require(MathF.Abs(island.Basis.X.Y) < .09f, "a boat on the island route should barely roll");
            var offshore = BoatModel.FloatingPose(Terrain.Point(348, across), heading, 0, still: true);
            lowestRail = Math.Min(lowestRail, offshore.Basis.X.Y);
            highestRail = Math.Max(highestRail, offshore.Basis.X.Y);
        }
        Require(lowestRail < -.34f && highestRail > .34f,
            $"the offshore swell should roll a boat facing out to sea by more than 20 degrees to either side, with rail slopes {lowestRail:0.00} and {highestRail:0.00}");
    }

    private static void CheckTheRowboatCanSailBeyondTheSandIslandRoute(GameData data) {
        var world = EmptyWorld(data);
        var (_, boat, rower, _) = BoardBothAt(world, new Vector2(2.35f, 6.55f), Mathf.Pi / 2);
        using var acting = world.ActAs(rower);
        RowToward(world, boat, Terrain.Point(326, -19));
        Require(boat.Pos.DistanceTo(Terrain.Point(326, -19)) < 1.5f && !world.Dead,
            $"a boat should safely row beyond the island route, but only reached {Terrain.Along(boat.Pos):0.0} m offshore");
    }

    private static void CheckBothRidersAreWarnedAndCanTurnBack(GameData data) {
        var world = EmptyWorld(data);
        var (_, boat, rower, passenger) = OffshoreCrewAt(world, 331);
        int warningsToRower = 0, warningsToPassenger = 0;
        world.Relay = (to, message) => {
            if (message is not (Boats.RoughWaterWarning or Boats.DangerousWaterWarning)) return;
            if (to == rower) warningsToRower++;
            if (to == passenger) warningsToPassenger++;
        };
        using var acting = world.ActAs(rower);
        RowToward(world, boat, Terrain.Point(353, -20));
        Require(boat.Boat!.RoughSeconds > 0 && !boat.Boat.Overturned, "rough water must give the rower time to turn back");
        Require(warningsToRower == 2 && warningsToPassenger == 2, "both riders must get the warning for each stretch of water");
        world.Boats.Row(1, 1);
        for (int i = 0; i < 120 && boat.Boat.RoughSeconds > 0 && !boat.Boat.Overturned; i++) world.Tick(1 / 30f);
        Require(!world.Dead && passenger.RespawnIn == 0 && boat.Boat.RoughSeconds == 0, "turning back in time should save both riders");
    }

    /// <summary>Completes the whole rescue so it checks that both hulls can leave one another and moor separately.</summary>
    private static void CheckAnOverturnedBoatDriftsAndTwoPeopleCanBringBothBoatsHome(GameData data) {
        var world = EmptyWorld(data);
        var (pier, lost, rower, passenger) = OffshoreCrewAt(world, 353);
        var dock = pier.ToWorld(new Vector2(1, 10.95f));
        var second = world.Boats.PlaceDocked(pier, 2);
        using var acting = world.ActAs(rower);
        Give(world, "wood", 1);
        world.As(passenger, () => Give(world, "stone", 1));
        world.Tick(2);
        Require(!world.Dead && passenger.RespawnIn == 0, "crossing into dangerous water must leave time to react");
        world.Tick(3);
        Require(world.Dead && passenger.RespawnIn > 0 && rower.BoatId == 0 && passenger.BoatId == 0, "an overturn must drown and unseat both players");
        Require(rower.Drowned && passenger.Drowned, "both players must see the drowning cause during respawn");
        var boxes = world.ThingsOf(ThingKind.Grave);
        var boarding = pier.ToWorld(new Vector2(1, 6.55f));
        Require(boxes.Count == 2 && boxes.All(box => box.Pos.IsEqualApprox(boarding)), "both recovery boxes must be where the crew boarded");
        Require(lost.Boat!.Overturned, "the hull must remain in the sea upside down");
        var overturnedAt = lost.Pos;
        world.Tick(world.Data.RespawnSeconds + 2);
        Require(!world.Dead && passenger.RespawnIn == 0 && !rower.Drowned && !passenger.Drowned,
            "the crew must respawn and clear the drowning cause before recovering the boat");
        Require(lost.Pos.DistanceTo(overturnedAt) > 3 && Terrain.Along(lost.Pos) is > 345 and < 351, "the overturned hull must drift just inside the safe side");
        world.Player = passenger.Pos = dock;
        Require(world.Boats.Board(second) && world.As(passenger, () => world.Boats.Board(second)), "both players must be able to take a second boat from the Pier");
        world.Tick(Boats.StepSeconds + .01f);
        RowToward(world, second, lost.Pos + Terrain.Sideways * 1.65f - Terrain.Seaward * .8f);
        world.Tick(1.6f);
        Require(!world.Boats.Board(lost), "the rower cannot abandon the second boat to recover the first");
        Require(world.As(passenger, () => world.Boats.Board(lost)), $"the passenger must be able to recover the boat from {passenger.Pos.DistanceTo(lost.Pos):0.00} m away");
        Require(passenger.BoatStep == BoatStep.Recovering && !lost.Boat.Overturned, "the old hull should right as the passenger crosses");
        Require(Mathf.Abs(world.Boats.RiderFeet(passenger) - Beach.LevelAtTide(world.Beach.Tide)) < 1,
            "the crossing must start on the floating rescue boat, above the sea floor");
        world.Tick(Boats.StepSeconds + .01f);
        Require(rower.BoatId == second.Id && passenger.BoatId == lost.Id && passenger.BoatSeat == 0, "each boat must have a rower after the crossing");
        RowHome(world, rower, second, pier, 1);
        RowHome(world, passenger, lost, pier, 2);
    }

    private static void CheckSavingDangerousWaterKeepsTheExposureAndTheAbsentPassengerDrowns(GameData data) {
        var world = EmptyWorld(data);
        var (_, lost, _, passenger) = OffshoreCrewAt(world, 353);
        world.Tick(2.5f);
        world.Depart(passenger.Id);
        world.Deserialize(world.Serialize());
        world.Vacate();
        var loadedRower = world.Arrive("rower", 3);
        world.Tick(2);
        Require(loadedRower.RespawnIn > 0 && world.Find(lost.Id)?.Boat is { Overturned: true }, "reloading must keep the time already spent in dangerous water");
        world.Deserialize(world.Serialize());
        world.Vacate();
        var returned = world.Arrive("passenger", 5);
        Require(returned.RespawnIn > 0 && returned.BoatId == 0, "a passenger disconnected during the overturn must return in recovery");
        world.Tick(5);
        Require(world.Find(lost.Id) is { Boat.Overturned: true } hull && Terrain.Along(hull.Pos) is > 345 and < 351,
            "an overturned boat must continue its drift after loading");
    }

    private static void CheckTwoPlayersRowOutAndLandOnTheIsland(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        var host = world.Me;
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        Require(!world.Sees(SandIsland.Centre) && world.Boats.Board(boat), "the island should be beyond sight of the dock where the rower boards");
        var passenger = world.Arrive("passenger", 2);
        passenger.Pos = pier.ToWorld(new Vector2(1, 10.95f));
        Require(world.As(passenger, () => world.Boats.Board(boat)), "two players should fit on the same boat");
        world.As(passenger, () => world.Boats.Row(1, 1));
        Require(boat.Boat!.Thrust == 0 && boat.Boat.Helm == 0, "only the rower should steer the boat");
        var start = boat.Pos;
        world.Tick(Boats.StepSeconds + .01f);
        world.Boats.Row(-1, 0); world.Tick(.15f);
        Require(boat.Pos.DistanceTo(start) > .005f, "backing water should reverse the boat");
        RowToward(world, boat, SandIsland.Centre);
        Require(world.Sees(SandIsland.Centre) && boat.Pos.DistanceTo(SandIsland.Centre) <= 8, "rowing should carry the boat across open water to the island");
        Require(host.Pos.IsEqualApprox(Boats.SeatPoint(boat, 0)) && passenger.Pos.IsEqualApprox(Boats.SeatPoint(boat, 1)), "both players must travel in their own seats");
        Require(world.Boats.Leave(), "the rower should start stepping onto the island");
        world.Tick(Boats.StepSeconds + .01f);
        Require(SandIsland.Dry(host.Pos) && passenger.BoatSeat == 0, "the rower should reach the island and leave the passenger at the oars");
        Require(world.As(passenger, () => world.Boats.Leave()), "the second rider must be able to leave from the island");
        world.Tick(Boats.StepSeconds + .01f);
        Require(world.Boats.Board(boat), "the first player must be able to reboard from the sand");
        world.Tick(Boats.StepSeconds + .01f);
        RowToward(world, boat, world.Boats.DockPoint(pier, 2));
        Require(world.Boats.Leave(), "the returning rower must be able to step onto the dock");
        world.Tick(Boats.StepSeconds + .01f);
        Require(world.Boats.Docked(pier, 2) == boat && world.CanStand(host.Pos), "the voyage should end with the boat moored and the player on the dock");
    }

    private static void CheckPassengerStepsOffWhileRowerCastsOff(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        var dock = pier.ToWorld(new Vector2(1, 10.95f));
        world.Player = dock;
        Give(world, "stone", 2);
        Require(world.Craft("stone_chisel"), "a hand recipe must be queued before boarding");
        var passenger = world.Arrive("passenger", 2);
        passenger.Pos = dock;
        Require(world.Boats.Board(boat) && world.As(passenger, () => world.Boats.Board(boat)), "both players must start aboard");
        Require(world.Player == dock && world.Me.BoatSeat == 0 && passenger.BoatSeat == 1, "boarding must start from the player's feet and reserve the rower's seat");
        var seat = Boats.SeatPoint(boat, 0);
        world.Boats.Row(1, 1);
        Require(boat.Boat!.Thrust == 0 && boat.Boat.PierId == pier.Id, "the rower must reach the oars before casting off");
        world.Tick(Boats.StepSeconds / 2);
        Require(world.Player != dock && world.Player != seat && world.Player.DistanceTo(seat) < dock.DistanceTo(seat),
            "the player must cross the boat side before reaching the seat");
        world.Tick(Boats.StepSeconds / 2 + .01f);
        world.Boats.Row(1, 0);
        world.Tick(.15f);
        Require(world.As(passenger, () => world.Boats.Leave()) && passenger.BoatStep == BoatStep.Leaving,
            "a passenger can step back onto the Pier as the rower begins to pull away");
        var at = boat.Pos;
        var rising = passenger.Pos;
        world.Tick(.5f);
        Require(passenger.Pos != rising && passenger.BoatId == boat.Id, "a moving passenger must still be crossing before landing");
        world.Tick(Boats.StepSeconds);
        Require(passenger.BoatId == 0 && world.Piers.Walkable(passenger.Pos), "the passenger must finish on the dock");
        Require(world.CraftTime == 0 && world.CraftRate == 0, "the rower must keep both hands free for the oars");
        Require(boat.Boat!.PierId == 0 && boat.Pos.DistanceTo(at) > .2f, "the rower's held stroke must keep carrying the boat away");
    }

    private static void CheckARiderStandsAsHighAsTheBoatFloor(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        var dock = pier.ToWorld(new Vector2(1, 10.95f));
        world.Player = dock;
        float deck = world.Boats.ShoreHeight(dock);
        Require(world.Boats.Board(boat), "the player must step aboard from the Pier");
        float highest = float.NegativeInfinity;
        for (float t = 0; t < Boats.StepSeconds; t += .05f) {
            world.Tick(.05f);
            highest = Math.Max(highest, world.Footing.Of(world.Me));
        }
        world.Tick(.05f);
        float floor = world.Boats.FloorHeight(boat, world.Me.BoatSeat);
        Require(highest > Math.Max(deck, floor) + .15f, $"stepping over the side must lift the player's feet over the gunwale, rose to {highest:F2} m from a {deck:F2} m deck to a {floor:F2} m floor");
        Require(Mathf.Abs(world.Footing.Of(world.Me) - floor) < .001f && floor > world.WalkingHeight(world.Player) + .2f,
            $"a seated rider's feet must be on the boat's floor at {floor:F2} m, not the sea bed at {world.WalkingHeight(world.Player):F2} m: the game had them at {world.Footing.Of(world.Me):F2} m");
    }

    /// <summary>A seated rider rises and falls with the waves under the hull, as the window floats the hull at the game's time.</summary>
    private static void CheckARiderRidesTheWavesTheWindowDraws(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        Require(world.Boats.Board(boat), "the player must step aboard from the Pier");
        world.Tick(Boats.StepSeconds + .05f);
        float lowest = float.PositiveInfinity, highest = float.NegativeInfinity, worst = 0;
        for (int step = 0; step < 40; step++) {
            world.Tick(.1f);
            LakeAppearance.Advance(world.Time);
            var hull = BoatModel.FloatingPose(boat.Pos, boat.Boat!.Heading, Beach.LevelAtTide(world.Beach.Tide), false);
            float drawn = (hull * new Vector3(0, BoatShape.FloorTop, BoatShape.RowerZ)).Y, feet = world.Footing.Of(world.Me);
            worst = Math.Max(worst, Math.Abs(drawn - feet));
            (lowest, highest) = (Math.Min(lowest, feet), Math.Max(highest, feet));
        }
        Require(worst < .001f, $"the game must have the rider's feet on the floor the window draws, not {worst:0.000} m off it");
        Require(highest - lowest > .005f, $"the rider must rise and fall with the waves, moved {highest - lowest:0.000} m");
    }

    private static void CheckPassengerPassesBesideTheRower(GameData data) {
        var world = EmptyWorld(data);
        var boat = world.Add(ThingKind.Boat, SandIsland.Centre + Vector2.Down * 6.5f);
        boat.Boat!.Heading = MathF.PI / 2;
        var shore = world.Boats.LandingPoint(boat)!.Value;
        world.Player = shore;
        Require(world.Boats.Board(boat), "the rower must board from the sand");
        world.Tick(Boats.StepSeconds + .01f);
        var passenger = world.Arrive("passenger", 2);
        passenger.Pos = shore;
        using var playing = world.ActAs(passenger);
        Require(world.Boats.Board(boat) && passenger.BoatSeat == 1, "the passenger can board over the stern");
        void PassRower() {
            for (int i = 0; i < 75; i++) {
                world.Tick(1 / 60f);
                Require(passenger.Pos.DistanceTo(Boats.SeatPoint(boat, 0)) > .43f, "the crossing must pass beside the seated rower");
            }
        }
        PassRower();
        Require(world.Boats.Leave(), "the passenger can step back past the rower to shore");
        PassRower();
        Require(passenger.BoatId == 0 && world.CanStand(passenger.Pos), "the passenger must reach the sand");
    }

    private static void CheckADistantDeckKeepsTheRowerAboard(GameData data) {
        var world = EmptyWorld(data);
        var (pier, boat, _, _) = BoardBothAt(world, new Vector2(4.4f, 6.55f), Mathf.Pi / 2);
        Require(!world.Boats.Leave(), "a free berth within mooring distance must not bring a distant deck within stepping distance");
        Require(world.Boats.Docked(pier, 1) == null && boat.Boat!.PierId == 0, "a refused landing must leave the boat untied");
    }

    private static void CheckAngledBoatTiesUpWhereTheRowerStepsOff(GameData data) {
        var world = EmptyWorld(data);
        var (pier, boat, rower, passenger) = BoardBothAt(world, new Vector2(2.85f, 7.25f), 1.11f);
        var at = boat.Pos;
        float heading = boat.Boat!.Heading;
        var landing = world.Boats.LandingPoint(boat)!.Value;
        var bench = Boats.SeatPoint(boat, 1);
        var oars = Boats.SeatPoint(boat, 0);
        Require(world.Boats.Leave() && rower.BoatShore.IsEqualApprox(landing), "the rower must choose a landing beside the actual hull");
        var last = passenger.Pos;
        bool between = false;
        for (int frame = 0; frame < 75; frame++) {
            world.Tick(1 / 60f);
            Require(boat.Pos.IsEqualApprox(at) && boat.Boat.Heading == heading,
                $"tying up moved the hull on frame {frame}: {at} to {boat.Pos}, heading {heading:R} to {boat.Boat.Heading:R}");
            Require(passenger.Pos.DistanceTo(last) < .055f,
                $"the passenger jumped {last.DistanceTo(passenger.Pos):F3} m on handoff frame {frame}: {last} to {passenger.Pos}");
            between |= passenger.Pos.DistanceTo(bench) > .25f && passenger.Pos.DistanceTo(oars) > .25f;
            last = passenger.Pos;
        }
        Require(between && world.Boats.Docked(pier, 1) == boat && !world.Boats.BerthClear(pier, 1) && rower.Pos.IsEqualApprox(landing) &&
            passenger.BoatSeat == 0 && passenger.Pos.IsEqualApprox(oars), "the rower must reach the deck and the passenger must settle at the oars");
        world.As(passenger, () => world.Boats.Row(1, 0));
        Require(boat.Boat.Thrust == 1 && boat.Boat.PierId == 0, "the passenger must be able to cast off as soon as the rower has landed");
    }

    private static void CheckLoadingWhileTheRowerStepsOffKeepsTheAngledBerth(GameData data) {
        var world = EmptyWorld(data);
        var (pier, boat, _, _) = BoardBothAt(world, new Vector2(2.85f, 7.25f), 1.11f);
        var at = boat.Pos;
        float heading = boat.Boat!.Heading;
        var landing = world.Boats.LandingPoint(boat)!.Value;
        var oars = Boats.SeatPoint(boat, 0);
        Require(world.Boats.Leave(), "the rower must start stepping onto the deck");
        string saved = world.Serialize();
        foreach (bool passengerFirst in new[] { false, true }) {
            world.Deserialize(saved);
            world.Vacate();
            var first = world.Arrive(passengerFirst ? "passenger" : "rower", 7);
            var second = world.Arrive(passengerFirst ? "rower" : "passenger", 9);
            var aboard = passengerFirst ? first : second;
            var ashore = passengerFirst ? second : first;
            var tied = world.Find(boat.Id)!;
            Require(tied.Pos.IsEqualApprox(at) && tied.Boat!.Heading == heading && tied.Boat.PierId == pier.Id && tied.Boat.Berth == 1 &&
                aboard.BoatId == tied.Id && aboard.BoatSeat == 0 && aboard.Pos.IsEqualApprox(oars) && ashore.BoatId == 0 && ashore.Pos.IsEqualApprox(landing),
                "loading during the step must preserve the angled berth, landing, and helm whichever rider returns first");
        }
    }

    private static void CheckInterruptedStepsResolveAtTheBoatOrShore(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 0);
        world.Vacate();
        var rider = world.Arrive("rider", 3);
        world.Player = pier.ToWorld(new Vector2(1, 2.15f));
        Require(world.Boats.Board(boat), "the player must start boarding from the dock");
        world.Tick(.3f);
        world.Depart(rider.Id);
        rider = world.Arrive("rider", 5);
        Require(rider.BoatStep == BoatStep.None && rider.Pos.IsEqualApprox(Boats.SeatPoint(boat, 0)),
            "returning while boarding must put the rider safely in their reserved seat");
        world.Boats.Row(1, 0);
        world.Tick(.12f);
        Require(boat.Boat!.PierId == 0 && world.Boats.Leave(), "the rower must be able to step back to the dock after casting off");
        var shore = rider.BoatShore;
        world.Tick(.3f);
        world.Deserialize(world.Serialize());
        world.Vacate();
        rider = world.Arrive("rider", 7);
        Require(rider.BoatStep == BoatStep.None && rider.BoatId == 0 && rider.Pos.IsEqualApprox(shore) &&
            world.CanStand(rider.Pos) && world.Find(boat.Id)!.Boat!.PierId == pier.Id,
            "loading an interrupted landing must return the player to the chosen dock and moor the boat");
    }

    private static void CheckDockSpaceAndSharedBoatAfterRejoining(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 0);
        world.Boats.PlaceDocked(pier, 1); world.Boats.PlaceDocked(pier, 2);
        Require(world.Boats.OpenBerth(pier) < 0, "three docked boats should fill the Pier");
        world.Player = pier.ToWorld(new Vector2(1, 2.15f));
        Require(world.Boats.Board(boat), "a player on the dock should board");
        world.Tick(Boats.StepSeconds + .01f);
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

    private static void CheckHullCannotRowOrTurnThroughTheDeck(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 1);
        world.Player = pier.ToWorld(new Vector2(1, 6.55f));
        Require(world.Boats.Board(boat), "the rower must board from the side of the Pier");
        world.Tick(Boats.StepSeconds + .01f);
        boat.Pos = pier.ToWorld(new Vector2(4.1f, 5.85f));
        boat.Boat!.Heading = pier.Rotation + MathF.PI - .35f;
        world.Boats.Row(1, 0);
        world.Boats.Tick(3);
        var at = (boat.Pos - pier.Pos).Rotated(-pier.Rotation);
        Require(at.X > 2.75f, "the pointed bow must stop at the edge of the Pier before the deck crosses its planks");
        world.Boats.Row(-1, 0);
        world.Boats.Tick(.8f);
        Require((boat.Pos - pier.Pos).Rotated(-pier.Rotation).X > at.X + .4f, "the rower must be able to back away from the deck");

        boat.Pos = pier.ToWorld(new Vector2(2f, 6.5f));
        boat.Boat.Heading = pier.Rotation + MathF.PI / 2;
        boat.Boat.Speed = boat.Boat.TurnSpeed = 0;
        world.Boats.Row(0, 1);
        world.Boats.Tick(2);
        var side = Vector2.FromAngle(boat.Boat.Heading - pier.Rotation);
        var sternCorner = new Vector2(2, 6.5f) - side * 1.56f - new Vector2(side.Y, -side.X) * .445f;
        var bow = new Vector2(2, 6.5f) + side * 1.65f;
        Require(bow.X >= 1.2f && sternCorner.X >= 1.2f, "turning must keep the entire hull outside the dock");
    }

    private static void CheckBoatClearsTheVisibleRailsAtRotatedPiers(GameData data) {
        foreach (float shore in new[] { -23f, 15f }) {
            var world = EmptyWorld(data);
            var pier = PlaceFinishedPier(world, shore);
            var boat = world.Boats.PlaceDocked(pier, 1);
            world.Player = pier.ToWorld(new Vector2(1, 6.55f));
            Require(world.Boats.Board(boat), "the rower must board from the side of the Pier");
            world.Tick(Boats.StepSeconds + .01f);

            boat.Pos = pier.ToWorld(new Vector2(4.8f, 6.55f));
            boat.Boat!.Heading = pier.Rotation + MathF.PI;
            world.Boats.Row(1, 0);
            world.Boats.Tick(3);
            var side = (boat.Pos - pier.Pos).Rotated(-pier.Rotation);
            Require(side.X is >= 2.938f and < 3.10f,
                $"the bow should stop just outside the rub rail's 1.26-metre edge, hull center {side.X:F3}");

            boat.Pos = pier.ToWorld(new Vector2(-2.5f, 9.2f));
            boat.Boat.Heading = pier.Rotation - MathF.PI / 2;
            world.Boats.Tick(3);
            var front = (boat.Pos - pier.Pos).Rotated(-pier.Rotation);
            Require(front.Y is >= 7.52f and < 7.70f,
                $"a bow coming from open water should stop off the timber at the foot of the slip, hull center {front.Y:F3}");
            var timber = pier.ToWorld(new Vector2(-2.5f, 5.78f));
            Require(!world.Piers.Walkable(timber) && !world.Piers.CoversTile(timber),
                "the exposed slip timbers should not change the walking surface or the Pier footprint for sand.");
        }
    }

    private static void CheckRockingHullAndFittingsStayOutsideTheRails(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        Require(world.Boats.Board(boat), "the rower must board at the end of the Pier");
        world.Tick(Boats.StepSeconds + .01f);
        var hull = FinishedBoatVertices();

        foreach (var (start, angle, thrust, endRail) in new[] {
            (new Vector2(-.15f, 14.45f), MathF.PI / 2, -1, true),
            (new Vector2(3.1f, 4.5f), MathF.PI, 1, false),
            (new Vector2(2.1f, 3.3f), MathF.PI / 2 + .06f, 1, false),
            (new Vector2(2.1f, 3.3f), -MathF.PI / 2 + .06f, -1, false)
        }) {
            boat.Pos = pier.ToWorld(start);
            boat.Boat!.Heading = pier.Rotation + angle;
            boat.Boat.Speed = boat.Boat.TurnSpeed = 0;
            world.Boats.Row(thrust, 0);
            world.Boats.Tick(3);
            var center = (boat.Pos - pier.Pos).Rotated(-pier.Rotation);
            float rail = endRail ? PierSite.Finger.End.Y + .03f : 1.26f;
            float nearest = NearestHullPoint(hull, boat, pier, endRail);
            Require(center.DistanceTo(start) > .05f && nearest >= rail - .0001f && nearest < rail + .10f,
                $"rowing at {Mathf.RadToDeg(angle):F1} degrees should bring the rocking hull just clear of the rail at {rail:F3} m, nearest timber {nearest:F3} m");
        }
    }

    private static void CheckAnOverlappingBoatCanRowBackOutOfTheDeck(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 1);
        world.Player = pier.ToWorld(new Vector2(1, 6.55f));
        Require(world.Boats.Board(boat), "the rower must board from the side of the Pier");
        world.Tick(Boats.StepSeconds + .01f);

        // A hull saved across the edge by the old two-point check, with its bow pointed back toward open water.
        var clipped = pier.ToWorld(new Vector2(2.3f, 6.55f));
        boat.Pos = clipped;
        boat.Boat!.Heading = pier.Rotation;
        world.Boats.Row(-1, 0);
        world.Boats.Tick(.75f);
        Require(boat.Pos.DistanceTo(clipped) < .01f, "reverse rowing must not deepen the overlap with the Pier");
        world.Boats.Row(1, 0);
        world.Boats.Tick(.25f);
        Require(boat.Pos.DistanceTo(clipped) is > .01f and < .2f, "the hull must move out gradually, not warp");
        world.Boats.Tick(1);
        var clear = (boat.Pos - pier.Pos).Rotated(-pier.Rotation);
        Require(clear.X > 2.9f, "the stern can clear the Pier if the rower steers out to open water");
    }

    private static void CheckAHullIsDrawnWhereTheGameHasIt(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 1);
        boat.Boat!.PierId = 0;
        boat.Boat.Heading = pier.Rotation + MathF.PI;
        var prop = new BoatProp();
        try {
            boat.Pos = pier.ToWorld(new Vector2(3.4f, 6.55f));
            prop.Sync(boat, 1 / 60f, oarsOut: 1, seaLevel: 0, still: true);
            // An update moves the hull on: every frame until the next one draws it at the place that update gave.
            boat.Pos = pier.ToWorld(new Vector2(3.1f, 6.55f));
            for (int frame = 0; frame < 2; frame++) {
                prop.Sync(boat, 1 / 60f, oarsOut: 1, seaLevel: 0, still: true);
                var shown = new Vector2(prop.Root.Position.X, prop.Root.Position.Z);
                Require(shown.DistanceTo(boat.Pos) < .001f, $"the hull must be drawn at the game's place, frame {frame} drew it {shown.DistanceTo(boat.Pos):F3} m off");
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckCoastalHeadlandStopsTheHull(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        Require(world.Boats.Board(boat), "the helmsman starts aboard");
        world.Tick(Boats.StepSeconds + .01f);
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
        var boat = world.Boats.PlaceDocked(pier, 2);
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        Require(world.Boats.Board(boat), "the rower must be aboard for the allocation check");
        world.Tick(Boats.StepSeconds + .01f);
        world.Boats.Row(1, 1);
        AllocationChecks.Check("boat: rowing and turning", () => world.Boats.Tick(1 / 60f));
    }
}
