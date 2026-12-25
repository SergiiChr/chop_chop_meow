using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static OwlSteps;
using static RatSteps;
using static WorldSteps;

internal static class OwlChecks {
    public static void Run(GameData data) {
        Test(CheckForestOwlsKeepFedRatsBelowTheClearingPopulation, data);
        Test(CheckAnOwlFinishesItsHuntAfterLoading, data);
    }

    private static void CheckForestOwlsKeepFedRatsBelowTheClearingPopulation(GameData data) {
        var (forest, forestPile, home) = FedOwlHabitat(data, forest: true);
        var (clearing, clearingPile, _) = FedOwlHabitat(data, forest: false);
        // The owl hunts even if the player is on the other side of the valley.
        forest.Player = clearing.Player = Terrain.Spawn + new Vector2(0, -65);
        for (int night = 1; night <= 4; night++) {
            StartRatNight(forest);
            StartRatNight(clearing);
            SafeTick(forest, 40, .1f);
            SafeTick(clearing, 40, .1f);
            Require(home.Rat == null, $"night {night}: the forest rat should be taken before dawn with food still in the open pile");
            EndRatNight(forest);
            EndRatNight(clearing);
            Require(forest.RatBurrows.Burrows.All(b => b.Rat == null) && forestPile.Inventory["berries"] > 0,
                $"night {night}: no residents should survive in the forest, and berries should still be available");
            Require(clearing.RatBurrows.Burrows.Count(b => b.Rat != null) >= 2 && clearingPile.Inventory["berries"] is > 0 and < 24,
                $"night {night}: fed clearing rats should survive to spread, with berries left in the pile");
        }
    }

    private static void CheckAnOwlFinishesItsHuntAfterLoading(GameData data) {
        var (world, pile, home) = FedOwlHabitat(data, forest: true);
        StartRatNight(world);
        var owl = WaitForOwlFlight(world, home);
        var loaded = new World(data, false) { QuietNights = true };
        loaded.Deserialize(world.Serialize());
        var resumed = loaded.Owls.Flights.Single();
        Require(resumed.Id == owl.Id && resumed.TargetBurrow == home.Id && resumed.Pos == owl.Pos && resumed.Height == owl.Height,
            "the owl should load at the same point in its flight after the same rat");
        SafeTick(world, 8);
        SafeTick(loaded, 8);
        Require(home.Rat == null && loaded.RatBurrows.Burrows.Single().Rat == null
            && loaded.Owls.Flights.Count == 0 && loaded.Find(pile.Id)?.Inventory["berries"] == pile.Inventory["berries"],
            "the loaded owl should finish the same hunt and leave the same food and empty burrow");
    }
}
