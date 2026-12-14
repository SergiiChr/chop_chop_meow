using ChopChopMeow;
using Godot;
using static Checks;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks construction and the rain that reaches positions and equipment under a tent.</summary>
internal static class TentChecks {
    public static void Run(GameData data) {
        Test(CheckTentCoversExistingAndNewStations, data);
        Test(CheckRemovingTentExposesTheCampfireAgain, data);
        Test(CheckTentPostsStayClearOfEquipment, data);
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
}
