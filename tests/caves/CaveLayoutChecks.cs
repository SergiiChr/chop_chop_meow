using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveLayoutChecks {
    public static void Run() {
        Test(CheckCrossingAtDifferentDepthsDoesNotConnectPassages);
        Test(CheckJunctionConnectsPassagesAtTheSameNode);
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
