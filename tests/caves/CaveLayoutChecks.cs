using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveLayoutChecks {
    public static void Run() {
        Test(CheckCrossingAtDifferentDepthsDoesNotConnectPassages);
        Test(CheckJunctionConnectsPassagesAtTheSameNode);
        Test(CheckPlayerCanWalkAcrossAndAlongTheFloor);
        Test(CheckPlayerCanTurnThroughTheOpenSideOfAJunction);
        Test(CheckCrawlWallsLeaveLessRoomToMove);
        Test(CheckHostKeepsAGuestsSidewaysPositionButRejectsRock);
        Test(CheckDensMeasureWarningAndChaseDistancesAlongTheTunnel);
    }

    private static void CheckCrossingAtDifferentDepthsDoesNotConnectPassages() {
        var cave = new CaveLayout(
            [new(-5, -2, 0), new(5, -2, 0), new(0, -5, -5), new(0, -5, 5)],
            [new(0, 1, CaveHeight.BentOver), new(2, 3, CaveHeight.Crawling)]);
        var under = new CaveLocation(1, 5);
        var over = new CaveLocation(0, 5);
        Require(cave.Position(under) == new Vector3(0, -5, 0) && cave.Position(over) == new Vector3(0, -2, 0),
            "the passages should cross on the map while remaining at different floor heights");
        Require(float.IsPositiveInfinity(cave.Distance(over, 3)),
            "the passage above the den's tunnel should have no route to the den");
        Require(cave.Height(over) == CaveHeight.BentOver && cave.Height(under) == CaveHeight.Crawling,
            "passing above another tunnel should keep the current passage's own headroom");
        var across = cave.Walk(over, new Vector2(0, 4));
        Require(across.Passage == over.Passage && cave.Position(across).Z < .82f,
            "walking across the upper tunnel should stop at its wall rather than enter the tunnel below it");
    }

    private static void CheckJunctionConnectsPassagesAtTheSameNode() {
        var cave = new CaveLayout(
            [new(0, -2, 0), new(5, -2, 0), new(5, -2, 8), new(10, -2, 0)],
            [new(0, 1, CaveHeight.BentOver), new(1, 2, CaveHeight.FullHeight), new(1, 3, CaveHeight.Crawling)]);
        Require(cave.Distance(new CaveLocation(0, 4), 2) == 9,
            "a player a metre short of a junction should be able to turn into the eight-metre passage");
        Require(cave.Distance(new CaveLocation(1, 2), 3) == 7,
            "a player two metres past a junction should be able to turn back and take the five-metre passage");
    }

    private static void CheckPlayerCanWalkAcrossAndAlongTheFloor() {
        var cave = new CaveLayout([new(0, -2, 0), new(10, -2, 0)], [new(0, 1, CaveHeight.FullHeight)]);
        var start = new CaveLocation(0, 5);
        var sidestep = cave.Walk(start, new Vector2(0, .4f));
        Require(cave.Position(sidestep).DistanceTo(new(5, -2, .4f)) < .001f,
            "a sideways step should move across the open floor without progressing down the tunnel");
        var diagonal = cave.Walk(sidestep, new Vector2(1, 1));
        var at = cave.Position(diagonal);
        Require(at.X > 5.95f && at.Z is > .5f and < .98f,
            "a diagonal step into the wall should slide along it without crossing the rock");
    }

    private static void CheckPlayerCanTurnThroughTheOpenSideOfAJunction() {
        var cave = new CaveLayout(
            [new(-5, -2, 0), new(0, -2, 0), new(0, -2, 5), new(5, -2, 0)],
            [new(0, 1, CaveHeight.FullHeight), new(1, 2, CaveHeight.FullHeight), new(1, 3, CaveHeight.FullHeight)]);
        var turned = cave.Walk(new CaveLocation(0, 4.65f), new Vector2(0, 1.7f));
        var at = cave.Position(turned);
        Require(turned.Passage == 1 && at.DistanceTo(new(-.35f, -2, 1.7f)) < .001f && cave.Contains(turned),
            "turning toward an open branch should enter it without snapping onto either passage centre");
    }

    private static void CheckCrawlWallsLeaveLessRoomToMove() {
        var cave = new CaveLayout([new(0, -2, 0), new(10, -2, 0)], [new(0, 1, CaveHeight.Crawling)]);
        var at = cave.Position(cave.Walk(new CaveLocation(0, 5), new Vector2(0, 2)));
        Require(Mathf.Abs(at.X - 5) < .5f && at.Z is >= 0 and < .34f,
            $"the crawl passage should stop sideways motion close to its centre, found {at}");
    }

    private static void CheckHostKeepsAGuestsSidewaysPositionButRejectsRock() {
        var world = CaveValleySteps.Enter();
        var layout = ValleyCaves.Layout;
        var start = world.CaveLocation!.Value;
        var rock = start with { Lateral = 2 };
        world.MoveCaveGuest(ValleyCaves.Ground(layout.Position(rock)), rock, .8f);
        Require(world.CaveLocation == start, "the host should reject a position inside the rock even near the guest");
        var inside = start with { Lateral = .27f };
        var ground = ValleyCaves.Ground(layout.Position(inside));
        world.MoveCaveGuest(ground, inside, .8f);
        Require(world.CaveLocation == inside && world.Player == ground
            && world.CaveHeading.DistanceTo(Vector2.FromAngle(.8f)) < .001f,
            "the host should keep the guest's position off the centre of the path and their separate facing");
    }

    private static void CheckDensMeasureWarningAndChaseDistancesAlongTheTunnel() {
        var cave = new CaveLayout(
            [new(0, -2, 0), new(8, -2, 0), new(8, -2, 3), new(5, -2, 3)],
            [new(0, 1, CaveHeight.Crawling), new(1, 2, CaveHeight.Crawling), new(2, 3, CaveHeight.Crawling)]);
        Require(cave.Range(new CaveLocation(0, 7), 3) == CaveDenRange.Outside,
            "a nearby den across the rock should stay silent if the player has seven metres of tunnel left");
        Require(cave.Range(new CaveLocation(1, 0), 3) == CaveDenRange.Growling,
            "a den should growl at six metres along its tunnel");
        Require(cave.Range(new CaveLocation(1, 1.99f), 3) == CaveDenRange.Growling
            && cave.Range(new CaveLocation(1, 2), 3) == CaveDenRange.Chase,
            "a den should start the chase exactly two metres further in");
    }
}
