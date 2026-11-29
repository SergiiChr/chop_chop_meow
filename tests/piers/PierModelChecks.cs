using ChopChopMeow;
using static Checks;

internal static class PierModelChecks {
    internal static void Run(GameData data) {
        Test(CheckFinishedPierAndBoatStayLight, data);
    }

    private static void CheckFinishedPierAndBoatStayLight(GameData data) {
        var pier = WorldModels.IconModel("pier", true, data)!;
        var boat = WorldModels.Build(new Thing { Kind = ThingKind.Boat });
        try {
            int pierTriangles = ModelSteps.Triangles(pier, visibleOnly: true);
            Require(pierTriangles is > 0 and <= 2500, $"the finished Pier must stay within its model budget, got {pierTriangles}");
            int boatTriangles = ModelSteps.Triangles(boat.Root, visibleOnly: true);
            Require(boatTriangles is > 0 and <= 3000, $"the wooden boat must stay within its model budget, got {boatTriangles}");
        } finally {
            pier.Free(); boat.Root.Free();
        }
    }
}
