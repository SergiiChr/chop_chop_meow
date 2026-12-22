using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Actions a player uses to fish from a bank or boat in simulation checks.</summary>
internal static class FishingRodSteps {
    internal static World AtLakeBank(GameData data, out Vector2 school) {
        var world = EmptyWorld(data);
        world.Player = Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
        school = world.Player - Terrain.Seaward * 4;
        world.SelectInHand(GiveFishingRod(world));
        return world;
    }

    internal static void EquipWithWorm(World world) {
        var rod = GiveFishingRod(world);
        world.SelectInHand(rod);
        Require(world.InHand == rod, "the player should equip their rod");
        LoadWorms(world, 1);
    }

    internal static void LoadWorms(World world, int count) {
        Give(world, FishingRod.Worm, count);
        Require(world.FishingRod.MoveLure(world.InHand, FishingRod.Worm, count, true) == count, "the worms should load into the equipped rod");
    }

    internal static void CastAndWaitForBite(World world, Vector2 school) {
        Require(world.FishingRod.CastAt(school), "the rod should cast its lure into the school");
        WaitForBite(world);
    }

    internal static void WaitForBite(World world) {
        SafeTick(world, 6, until: () => world.FishingRod.Cast is { Stage: FishingStage.Bite });
        Require(world.FishingRod.Cast is { Stage: FishingStage.Bite }, "a cast in a school should get a timed bite");
    }

    internal static void ReelUntilLineSnaps(World world, Vector2 school) {
        for (int i = 0; i < 20; i++) {
            CastAndWaitForBite(world, school);
            Require(world.FishingRod.Reel(), "the player should reel during a bite");
            if (world.FishingRod.Cast is not { Stage: FishingStage.Fighting }) continue;
            SafeTick(world, 3, until: () => world.FishingRod.Cast == null);
            Require(world.FishingRod.Cast == null && world.FishingRod.LineSnapped(world.InHand), "the larger fish should fight and snap the rod's line");
            return;
        }
        Require(false, "a larger fish should take one of the casts in this school");
    }
}
