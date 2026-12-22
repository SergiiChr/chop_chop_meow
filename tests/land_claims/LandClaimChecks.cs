using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

public static class LandClaimChecks {
    public static void Run(GameData data) {
        Test(CheckTheMapRemembersExploredBadlandsAcrossSaves, data);
        Test(CheckTheValleyStartsOwnedAndStateClaimsCoverTheBadlands, data);
        Test(CheckOnlyABuildAttemptStartsPrivateProperty, data);
    }

    private static void CheckTheValleyStartsOwnedAndStateClaimsCoverTheBadlands(GameData data) {
        var world = EmptyWorld(data);
        Require(LandClaims.At(Terrain.Spawn) is { Price: 0 } valley && world.LandClaims.Owns(valley),
            "the clearing must be on the settlement's free starting claim");
        Require(LandClaims.At(BadlandsTerrain.Point(-184, -1)) is { Id: 1, Price: 5000 } west && !world.LandClaims.Owns(west)
            && LandClaims.At(BadlandsTerrain.Point(184, -1)) is { Id: 2, Price: 5000 } east && !world.LandClaims.Owns(east)
            && LandClaims.At(BadlandsTerrain.Point(184, 320)) is { Id: 3, Price: 5000 } north && !world.LandClaims.Owns(north),
            "edge locations on all three Badlands claims should start as State property at 5,000 coins each");
        Require(world.LandClaims.OwnsFootprint(new Rect2(-.5f, 100, 2, 2)) && !world.LandClaims.OwnsFootprint(new Rect2(-1, 100, 2, 2)),
            "a footprint may touch the edge of the starting claim but cannot cross it");
        Require(world.Construction.PlacementBlock(ThingKind.Farm, new Vector2(1, 100)) == LandClaims.OutsideOwnedLand,
            "a farm whose centre is on the starting claim must still be refused when its footprint extends outside");
    }

    private static void CheckOnlyABuildAttemptStartsPrivateProperty(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "wood", 16);
        world.Player = Terrain.Spawn;
        Require(world.Construction.Build(ThingKind.Chest, Terrain.Spawn + new Vector2(2, 2)) != null,
            "a chest should still go up in the Valley");
        world.Player = BadlandsTerrain.Point(9, 35);
        world.MovePlayer(Vector2.Right * .25f);
        Require(world.Player.X > BadlandsTerrain.Point(9, 35).X, "State property should still be open for exploring");
        int berries = world.Backpack["berries"];
        var bush = world.Add(ThingKind.Berries, world.Player, 4);
        PlayerSteps.GatherUntil(world, bush, "berries", berries + 1);
        Give(world, "crate");
        var at = BadlandsTerrain.Point(10, 33).Round();
        Require(world.PlaceCrate("crate", at) != null, "setting a portable crate down should still be allowed on State property");
        Require(world.Construction.PlacementBlock(ThingKind.Chest, at) == LandClaims.OutsideOwnedLand
            && !world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Hidden,
            "seeing or previewing a build on State property should reveal neither the map nor the goal");

        var chestCount = world.ThingsOf(ThingKind.Chest).Count;
        int wood = world.Backpack["wood"];
        Require(world.Construction.Build(ThingKind.Chest, at) == null && world.ThingsOf(ThingKind.Chest).Count == chestCount && world.Backpack["wood"] == wood,
            "a build that is refused on State property should not create anything or spend materials");
        Require(world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "the rejected Badlands build should reveal Land ownership and start Private property");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.LandClaims.MapRevealed && loaded.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "Land ownership and Private property should remain revealed when the game reloads");
    }

    private static void CheckTheMapRemembersExploredBadlandsAcrossSaves(GameData data) {
        var world = EmptyWorld(data);
        var approach = BadlandsTerrain.Point(9, 35);
        var nearBank = BadlandsTerrain.Point(10, 33);
        var beyondSight = BadlandsTerrain.Point(18, 61);
        Require(!world.Explored(nearBank), "the Badlands should start unexplored");

        world.Player = approach;
        world.Look();
        Require(world.Explored(nearBank) && !world.Explored(beyondSight),
            "the Badlands should uncover ground in sight and keep farther ground hidden");

        world.Player = Terrain.Spawn;
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Explored(nearBank) && !loaded.Explored(beyondSight),
            "reloading in the Valley should keep only the Badlands ground the player saw earlier");
    }
}
