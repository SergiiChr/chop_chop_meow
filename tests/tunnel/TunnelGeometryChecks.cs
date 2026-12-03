using ChopChopMeow;
using Godot;
using static Checks;

internal static class TunnelGeometryChecks {
    internal static void Run(GameData data) {
        Test(CheckTheUtilityTunnelCanBeWalkedBothWays, data);
        Test(CheckTheWidenedTunnelKeepsTheCaveMouth, data);
    }

    private static void CheckTheUtilityTunnelCanBeWalkedBothWays(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var middle = TunnelTerrain.At(TunnelTerrain.Length * .5f);
        Require(!world.CanStand(middle), "unexcavated rock must stop a walker");
        site.TunnelStage = TunnelStage.RigExplosives;
        Require(world.CanStand(TunnelTerrain.At(18, -.58f)) && world.CanStand(TunnelTerrain.At(18, .58f)),
            "two people can stand abreast in the utility tunnel");
        Require(!world.CanStand(TunnelTerrain.At(18, 1.3f)), "the short way still has a narrow wall");
        var valley = TunnelTerrain.At(-4);
        var badlands = TunnelTerrain.At(TunnelTerrain.Length + 3);
        Cross(world, valley, badlands);
        Cross(world, badlands, valley);
    }

    private static void CheckTheWidenedTunnelKeepsTheCaveMouth(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.Complete;
        Require(world.CanStand(TunnelTerrain.At(18, 1.55f)), "the cleared tunnel gives walkers more space");
        var valley = TunnelTerrain.At(-4);
        var badlands = TunnelTerrain.At(TunnelTerrain.Length + 3);
        Cross(world, valley, badlands);
        Cross(world, badlands, valley);

        world.Player = BadlandsTerrain.Point(0, 1.1f);
        for (int i = 0; i < 13 && !world.Caves.Underground; i++) world.MovePlayer(BadlandsTerrain.Inward * .1f);
        Require(world.Caves.Underground, "walking toward the original cave from its Badlands approach still goes into that cave");
    }

    private static void Cross(World world, Vector2 from, Vector2 to) {
        world.Player = from;
        for (int i = 0; i < 640 && world.Player.DistanceTo(to) > .12f; i++)
            world.MovePlayer((to - world.Player).LimitLength(.12f));
        Require(!world.Caves.Underground && world.Player.DistanceTo(to) <= .14f,
            $"the tunnel should carry a walker from {from} to {to} without entering the cave, reached {world.Player}");
    }
}
