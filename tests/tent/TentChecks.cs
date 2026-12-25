using ChopChopMeow;
using Godot;
using static Checks;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks the Tent's model, placement and rain protection.</summary>
internal static class TentChecks {
    public static void Run(GameData data) {
        Test(CheckTentFitsTheBuildingTriangleCeiling);
        Test(CheckTentCoversExistingAndNewStations, data);
        Test(CheckRemovingTentExposesTheCampfireAgain, data);
        Test(CheckTentPostsStayClearOfEquipment, data);
        Test(CheckTentPlacementClearsAnOlderTreeTrunk, data);
    }

    private static void CheckTentFitsTheBuildingTriangleCeiling() {
        var prop = WorldModels.Build(new Thing { Kind = ThingKind.Tent });
        int triangles = ModelSteps.Triangles(prop.Root);
        prop.Root.Free();
        Require(triangles is > 0 and <= 2500, $"The Tent must fit the building's 2,500-triangle ceiling, got {triangles}.");
    }

    private static void CheckTentCoversExistingAndNewStations(GameData data) {
        var world = EmptyWorld(data);
        var center = new Vector2(22, 20);
        world.Player = center + new Vector2(0, 3);
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        Give(world, data.Buildings[ThingKind.Bench].Cost);
        Give(world, data.Buildings[ThingKind.Anvil].Cost);
        var bench = world.Construction.Build(ThingKind.Bench, center + new Vector2(-1, 0));
        var tent = world.Construction.Build(ThingKind.Tent, center, Mathf.Pi / 2);
        var anvil = world.Construction.Build(ThingKind.Anvil, center + new Vector2(1, 0));
        Require(bench != null && tent != null && anvil != null, "the tent should fit over one station and leave room to build another");
        StartRain(world, Precipitation.Heavy);
        Require(world.Weather.RainAt(bench!) == Precipitation.None && world.Weather.RainAt(anvil!) == Precipitation.None,
            "both stations should stay dry in heavy rain");
        Require(!world.Weather.IsExposed(center + new Vector2(1.99f, -1.99f)) && world.Weather.IsExposed(center + new Vector2(2.01f, -1.99f)),
            "the corner should be dry up to the 4 m roof edge");
        Require(world.CanStand(center) && !world.CanStand(center + new Vector2(1.84f, 1.84f)), "the tent should leave its center walkable and block its posts");
    }

    private static void CheckRemovingTentExposesTheCampfireAgain(GameData data) {
        var world = EmptyWorld(data);
        var center = new Vector2(22, 20);
        world.Player = center + new Vector2(0, 2.5f);
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        Give(world, data.Buildings[ThingKind.Campfire].Cost);
        var tent = world.Construction.Build(ThingKind.Tent, center);
        var fire = world.Construction.Build(ThingKind.Campfire, center + Vector2.Down * .5f);
        Require(tent != null && fire != null, "the player should put up a tent and build a campfire beneath it");
        var open = world.Add(ThingKind.Campfire, center + Vector2.Right * 3);
        open.Burn = fire!.Burn;
        StartRain(world, Precipitation.Heavy);
        world.Deserialize(world.Serialize());
        SafeTick(world, 10);
        Require(world.Find(fire.Id) is { Burn: > 0 } && world.Find(open.Id) is { Burn: 0 },
            "after loading and fifteen in-game minutes of heavy rain, only the campfire under the tent should remain lit");
        Require(world.Construction.Dismantle(world.Find(tent!.Id)!), "the player should be able to take down the tent");
        Require(world.Weather.RainAt(world.Find(fire.Id)!) == Precipitation.Heavy, "taking the tent down should expose the fire immediately");
        SafeTick(world, 10);
        Require(world.Find(fire.Id) is { Burn: 0 }, "the newly exposed campfire should go out after fifteen in-game minutes");
    }

    private static void CheckTentPostsStayClearOfEquipment(GameData data) {
        var world = EmptyWorld(data);
        var center = new Vector2(22, 20);
        var corner = center + new Vector2(1.84f, 1.84f);
        world.Player = center + new Vector2(0, 3);
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        Give(world, data.Buildings[ThingKind.Anvil].Cost);
        var anvil = world.Construction.Build(ThingKind.Anvil, corner);
        Require(anvil != null && world.Construction.Build(ThingKind.Tent, center) == null,
            "an existing anvil must keep a tent post from being placed through it");
        Require(world.Construction.Dismantle(anvil) && world.Construction.Build(ThingKind.Tent, center) != null,
            "after taking the anvil down, the tent should fit");
        Require(world.Construction.Build(ThingKind.Anvil, corner) == null,
            "a tent post must keep an anvil from being placed through it");
    }

    private static void CheckTentPlacementClearsAnOlderTreeTrunk(GameData data) {
        var world = EmptyWorld(data);
        var center = new Vector2(22, 20);
        world.Player = center + Vector2.Down * 3;
        var tree = world.Add(ThingKind.Tree, center + Vector2.Right * 2.85f, 42);
        tree.TreeStage = 201;
        tree.NextTreeStageAt = world.Time + 1;
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        world.Deserialize(world.Serialize());

        string? overlap = world.Construction.PlacementBlock(ThingKind.Tent, center);
        var tooNear = world.Construction.Build(ThingKind.Tent, center);
        var clear = tooNear == null ? world.Construction.Build(ThingKind.Tent, center + Vector2.Left * 2) : null;
        world.Tick(1, true);
        Require(overlap != null && tooNear == null,
            $"Placement must refuse a Tent whose roof overlaps an existing trunk. It was built: {tooNear != null}. It was crushed after growth: {tooNear != null && world.Find(tooNear.Id) == null}.");
        Require(world.Find(tree.Id)?.TreeStage == 202 && clear != null && world.Find(clear.Id) == clear,
            "A Tent that clears the trunk should go up nearby and stay standing through the tree's next growth.");
    }
}
