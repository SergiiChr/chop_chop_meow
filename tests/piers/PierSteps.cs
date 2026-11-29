using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

public static class PierSteps {
    public static Thing MarkPier(World world, float across = 0) {
        var shore = PierSite.Snap(Terrain.Point(0, across));
        world.Player = shore - Terrain.Seaward * 3;
        var block = world.Construction.PlacementBlock(ThingKind.Pier, world.Player);
        Require(block == null, $"the open sea shore across {across} should take a Pier: {block}");
        var pier = world.Construction.Build(ThingKind.Pier, world.Player)!;
        Require(pier != null && pier.Pos.DistanceTo(shore) < .001f, "marking must anchor the Pier at the sea shore");
        return pier!;
    }

    public static void SupplyHull(World world, Thing pier) {
        world.Player = PierSite.Approach(pier);
        Give(world, world.Data.BoatMaterials);
        foreach (var (item, count) in world.Data.BoatMaterials) Require(world.Piers.Supply(pier, item, count) == count, $"the dry dock must take {count} {item}");
        world.Tick(.05f);
    }
}
