using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>Checks of the ferry's model: its cost, and that its deck and ramp are where its plan puts its passengers.</summary>
public static class FerryModelChecks {
    public static void Run() {
        Test(CheckTheFerryStaysLight);
        Test(CheckPassengersStandOnTheDeckAndTheLoweredRampReachesTheLanding);
    }

    private static void CheckTheFerryStaysLight() {
        var ferry = new FerryModel();
        try {
            int triangles = ModelSteps.Triangles(ferry.Root, visibleOnly: true);
            Require(triangles is > 0 and <= 2500, $"the ferry must stay within a building's model budget, got {triangles}");
        } finally {
            ferry.Root.Free();
        }
    }

    private static void CheckPassengersStandOnTheDeckAndTheLoweredRampReachesTheLanding() {
        var ferry = new FerryModel();
        try {
            var at = new Vector2(40, 60);
            var bow = new Vector2(.6f, .8f);
            // A Pier's deck stands 0.67 m over the valley floor, and the sea at low tide just above it.
            ferry.Float(at, bow, .02f, true, 1, PierSite.DeckHeight);
            foreach (var spot in FerryPlan.DeckSpots) {
                var stand = ferry.OnDeck(spot);
                var expected = FerryPlan.ToWorld(at, bow, spot);
                Require(new Vector2(stand.X, stand.Z).DistanceTo(expected) < .05f, $"a passenger at {spot} should be drawn over their place on the plan, not {stand}");
                Require(stand.Y is > .3f and < .6f, $"the deck should ride about {FerryPlan.Freeboard} m over the water, not {stand.Y:0.00}");
            }
            var tip = ferry.OnRamp(FerryPlan.RampTip(FerryPlan.WalkLane));
            var reach = FerryPlan.ToWorld(at, bow, FerryPlan.RampTip(FerryPlan.WalkLane));
            Require(Mathf.Abs(tip.Y - PierSite.DeckHeight) < .03f, $"the lowered ramp's tip should rest on the Pier's deck, not at {tip.Y:0.00} m");
            Require(new Vector2(tip.X, tip.Z).DistanceTo(reach) < .08f, "the lowered ramp should reach as far past the bow as the plan says");
            ferry.Float(at, bow, .02f, true, 0, PierSite.DeckHeight);
            Require(ferry.OnRamp(FerryPlan.RampTip(FerryPlan.WalkLane)).Y > 1.5f, "a sailing ferry should carry its ramp raised");
        } finally {
            ferry.Root.Free();
        }
    }
}
