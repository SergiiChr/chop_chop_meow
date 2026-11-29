using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

/// <summary>What the far side of the caves lets a player walk through and around.</summary>
public static class BadlandsChecks {
    public static void Run(GameData data) {
        Test(CheckThePlayerCanWadeAcrossTheRiverAtTheFirstFord, data);
        Test(CheckDeepWaterAndSandstoneCliffsStopThePlayer, data);
        Test(CheckTheStreamsHaveWaterAndDryGroundBetweenThem, data);
        Test(CheckThePlayerReloadsOnTheFarBank, data);
        BadlandsWildlifeChecks.Run(data);
    }

    private static void CheckThePlayerCanWadeAcrossTheRiverAtTheFirstFord(GameData data) {
        var world = EmptyWorld(data);
        world.Player = BadlandsTerrain.Point(9, 35);
        Require(world.CanStandDry(world.Player), "the ford should start on dry ground");
        for (int i = 0; i < 140; i++) world.MovePlayer(Vector2.Up * .05f);
        Require(world.CanStand(world.Player) && !world.CanStandDry(world.Player),
            "the middle of the ford should be shallow enough to stand in but not dry");
        for (int i = 0; i < 160; i++) world.MovePlayer(Vector2.Up * .05f);
        Require(world.Player.DistanceTo(BadlandsTerrain.Point(9, 50)) < .2f && world.CanStandDry(world.Player),
            $"the ford should let the player walk onto the opposite dry bank, but they reached {world.Player}");
    }

    private static void CheckDeepWaterAndSandstoneCliffsStopThePlayer(GameData data) {
        var world = EmptyWorld(data);
        world.Player = BadlandsTerrain.Point(-20, 41);
        Require(world.CanStandDry(world.Player), "the river approach should start dry");
        for (int i = 0; i < 160; i++) world.MovePlayer(Vector2.Up * .05f);
        Require(world.Player.DistanceTo(BadlandsTerrain.Point(-20, 48)) > 1.5f,
            "the player must stop at the edge of deep water away from a ford");
        Require(!world.CanStand(BadlandsTerrain.Point(-76, 130)), "the tall mesa is solid rock");
    }

    private static void CheckTheStreamsHaveWaterAndDryGroundBetweenThem(GameData data) {
        var world = EmptyWorld(data);
        Require(!world.CanStandDry(BadlandsTerrain.Point(-147, 166)), "the western stream should carry water");
        Require(!world.CanStandDry(BadlandsTerrain.Point(153, 210)), "the eastern stream should carry water");
        Require(world.CanStandDry(BadlandsTerrain.Point(12, 137)), "the dry terraces between the streams should be walkable");
    }

    private static void CheckThePlayerReloadsOnTheFarBank(GameData data) {
        var world = EmptyWorld(data);
        var bank = BadlandsTerrain.Point(18, 61);
        Require(world.CanStandDry(bank), "the far bank should be dry");
        world.Player = bank;
        var saved = world.Serialize();
        world.Player = Terrain.Spawn;
        world.Deserialize(saved);
        Require(world.Player == bank && !world.Caves.Underground,
            $"loading should return the player to daylight on the far bank, but they stand at {world.Player}");
    }
}
