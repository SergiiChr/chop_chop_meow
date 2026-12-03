using ChopChopMeow;
using static Checks;

internal static class BadlandsWildlifeChecks {
    public static void Run(GameData data) {
        Test(CheckDeerAndBoarsRoamOnDryGround, data);
        Test(CheckLoadingTheWorldRestoresWhereItsAnimalsWere, data);
    }

    private static void CheckDeerAndBoarsRoamOnDryGround(GameData data) {
        var world = WorldSteps.EmptyWorld(data);
        bool deer = false, boar = false;
        for (int i = 0; i < BadlandsWildlife.Count; i++) {
            var animal = world.BadlandsAnimalAt(i);
            deer |= animal.Kind == WildlifeKind.Deer;
            boar |= animal.Kind == WildlifeKind.Boar;
        }
        Require(deer && boar, "the Badlands should have both deer and boars");
        for (int t = 0; t < 380; t++) {
            for (int i = 0; i < BadlandsWildlife.Count; i++) {
                var animal = world.BadlandsAnimalAt(i);
                Require(BadlandsTerrain.Open(animal.Position) && !BadlandsTerrain.InWater(animal.Position),
                    $"{animal.Kind} {i} left dry open ground at {animal.Position} on world time {world.Time}");
            }
            world.Tick(.5f);
        }
    }

    private static void CheckLoadingTheWorldRestoresWhereItsAnimalsWere(GameData data) {
        var world = WorldSteps.EmptyWorld(data);
        var deer = world.BadlandsAnimalAt(0);
        var boar = world.BadlandsAnimalAt(2);
        var saved = world.Serialize();
        world.Tick(3);
        Require(deer.Position.DistanceTo(world.BadlandsAnimalAt(0).Position) > 1, "deer should walk as time passes");
        Require(boar.Position.DistanceTo(world.BadlandsAnimalAt(2).Position) > 1, "boars should walk as time passes");
        world.Deserialize(saved);
        Require(world.BadlandsAnimalAt(0) == deer && world.BadlandsAnimalAt(2) == boar,
            "loading should restore the deer and boar to where they were at the saved time");
    }
}
