using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

/// <summary>Walking out into the steppe, the bird taking each player in turn, and their belongings after the fall.</summary>
public static class EagleEncounterChecks {
    public static void Run(GameData data) {
        Test(CheckTheSecondPlayerWaitsAndBothFallBesideTheCabin, data);
        Test(CheckLoadingInMidairCompletesTheSameFlight, data);
        Test(CheckDisconnectingDuringTheLiftLetsTheNextPlayerThrough, data);
        Test(CheckTheBirdCarriesThePlayerHomeAndDropsTheirBackpackAtSpawn, data);
    }

    internal static void CheckFlyingAboveTheSteppeAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        world.MoveTo(BadlandsTerrain.Point(0, 8));
        world.Tick(.01f);
        world.Tick(EagleEncounter.StartledSeconds + EagleEncounter.SwoopSeconds + .05f);
        Require(world.Me.EagleStage == EagleStage.Lift, "the eagle should be carrying the player");
        AllocationChecks.Check("tick: eagle carrying a player", () => world.Tick(.01f), warmup: 10, runs: 60);
    }

    private static void CheckTheBirdCarriesThePlayerHomeAndDropsTheirBackpackAtSpawn(GameData data) {
        var world = EmptyWorld(data);
        SetupSteps.Give(world, "steel_axe");
        var mouth = BadlandsTerrain.Mouth;
        world.Player = mouth + Vector2.Up * 5;
        world.MoveTo(mouth + Vector2.Up * 9);
        for (int frame = 0; frame < 480; frame++) world.Tick(1f / 60);
        Require(world.Dead, "the eagle should have dropped the player to their death after they ventured out onto the steppe");
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.Pos == Terrain.Spawn && box.Inventory["steel_axe"] == 1,
            "the player should find the axe they carried in the normal recovery box at spawn");
    }

    private static void CheckTheSecondPlayerWaitsAndBothFallBesideTheCabin(GameData data) {
        var world = EmptyWorld(data);
        var guest = world.Arrive("second", 7);
        SetupSteps.Give(world, "wood", 3);
        var home = world.Add(ThingKind.Hut, Terrain.Spawn + Vector2.Right * 5);
        var boundary = BadlandsTerrain.Point(0, 7);
        world.Player = BadlandsTerrain.Point(0, 5);
        world.MovePlayer(Vector2.Up * .5f);
        world.Tick(.1f);
        Require(!world.Occupied, "a player five metres from the mouth can turn back");
        world.MoveTo(BadlandsTerrain.Point(0, 8));
        world.Tick(.1f);
        world.As(guest, () => world.MoveTo(BadlandsTerrain.Point(0, 9)));
        Require(world.Me.EagleStage == EagleStage.Startled && guest.EagleStage == EagleStage.Waiting,
            "the second arrival should stop while the first looks for the bird");
        world.As(guest, () => world.MovePlayer(Vector2.Right));
        Require(guest.Pos.DistanceTo(boundary) < .01f, "a waiting player must stay at the seven metre boundary");
        for (int frame = 0; frame < 120 && guest.EagleStage != EagleStage.Swoop; frame++) world.Tick(.1f);
        Require(world.Dead && guest.EagleStage is EagleStage.Swoop or EagleStage.Lift,
            "the bird should have dropped the first player before swooping down for the second");
        for (int frame = 0; frame < 65; frame++) world.Tick(.1f);
        var boxes = world.ThingsOf(ThingKind.Grave);
        Require(boxes.Count == 2 && boxes.All(b => b.Pos.DistanceTo(home.Pos) < 3) && boxes.Sum(b => b.Inventory["wood"]) == 3,
            "each player should leave one recovery box within reach beside the cabin");
        world.Tick(data.RespawnSeconds);
        Require(!world.Dead && world.Me.Sheltered == home.Id, "the player should wake inside the cabin beside the box");
        world.Doorways.Leave();
        world.Tick(2);
        var own = boxes.Single(b => b.Inventory["wood"] == 3);
        world.Transfer(own.Inventory, world.Backpack, "wood", 3);
        Require(world.Backpack["wood"] == 3, "the recovered player can take back the same three wood");
    }

    private static void CheckDisconnectingDuringTheLiftLetsTheNextPlayerThrough(GameData data) {
        var world = EmptyWorld(data);
        var guest = world.Arrive("visitor", 7);
        world.As(guest, () => world.MoveTo(BadlandsTerrain.Point(0, 8)));
        world.Tick(.1f);
        world.Tick(EagleEncounter.StartledSeconds + EagleEncounter.SwoopSeconds + .2f);
        Require(guest.EagleStage == EagleStage.Lift, "the visitor should be airborne before leaving");
        world.Depart(guest.Id);
        world.MoveTo(BadlandsTerrain.Point(1, 8));
        world.Tick(4);
        world.Tick(.1f);
        Require(world.Me.EagleStage == EagleStage.Startled, "the next player should hear the eagle after the visitor lands");
        var back = world.Arrive("visitor", 8);
        Require(back.RespawnIn > 0 && back.Pos == Terrain.Spawn && world.ThingsOf(ThingKind.Grave).Count == 1,
            "the returning visitor should find the flight completed once at spawn");
    }

    private static void CheckLoadingInMidairCompletesTheSameFlight(GameData data) {
        var world = EmptyWorld(data);
        SetupSteps.Give(world, "berries", 5);
        world.MoveTo(BadlandsTerrain.Point(0, 8));
        world.Tick(.01f);
        world.Tick(EagleEncounter.StartledSeconds + EagleEncounter.SwoopSeconds + .2f);
        Require(world.Me.EagleStage == EagleStage.Lift, "the bird should have taken hold before saving");
        string save = world.Serialize();
        world.Tick(5);
        world.Deserialize(save);
        Require(!world.Dead && world.Me.EagleStage == EagleStage.Lift, "loading in flight should resume the carry");
        world.Tick(4);
        Require(world.Dead && world.ThingsOf(ThingKind.Grave).Single().Inventory["berries"] == 5,
            "the resumed flight should drop the player and leave their food in one recovery box");
    }
}
