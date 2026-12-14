using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class FishSchoolChecks {
    internal static void Run(GameData data) {
        Test(CheckLakeBankTargetsSchoolAndOpenWater, data);
        Test(CheckSeaShoreAndPierTargetOpenWater, data);
        Test(CheckSeatedRidersCanTargetSeaSchools, data);
        Test(CheckCoastalTargetFollowsTheTide, data);
        Test(CheckRockAboveTheSeaIsDry, data);
        Test(CheckSavedGameKeepsTheSameSchools, data);
    }

    private static void CheckLakeBankTargetsSchoolAndOpenWater(GameData data) {
        var world = EmptyWorld(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
        var school = bank - Terrain.Seaward * 4;
        world.Player = bank;
        Require(world.FishSchools.Target(school, 6) is { Access: FishingAccess.LakeBank, Water: FishingWater.Lake, School: not null },
            "the bank should reach a school near the south edge of the lake");
        Require(world.FishSchools.Target(bank - Terrain.Seaward, 6) is { School: null },
            "water beside the school should be a valid target with no school");
        Require(world.FishSchools.Target(school, 2) == null, "a school beyond casting reach should be refused");
        Require(world.FishSchools.Target(bank + Terrain.Seaward, 6) == null, "dry ground beside the bank should be refused");
    }

    private static void CheckSeaShoreAndPierTargetOpenWater(GameData data) {
        var world = EmptyWorld(data);
        var shore = Terrain.Point(Terrain.Waterline(-12) - 1, -12);
        var school = Terrain.Point(Terrain.Waterline(-12) + 5, -12);
        world.Player = shore;
        Require(world.FishSchools.Target(school, 7) is { Access: FishingAccess.SeaShore, Water: FishingWater.Sea, School: not null },
            "the sea shore should reach a nearby school");
        Require(world.FishSchools.Target(Terrain.Point(Terrain.Waterline(-12) + 1, -12), 7) is { School: null },
            "the shallows between shore and school should be a valid target with no school");

        var pier = PlaceFinishedPier(world);
        world.Player = pier.ToWorld(new Vector2(0, 6.55f));
        Require(world.FishSchools.Target(pier.ToWorld(new Vector2(2.5f, 6.55f)), 4) is { Access: FishingAccess.Pier, Water: FishingWater.Sea },
            "the Pier deck should reach sea water off its side");
        Require(world.FishSchools.Target(pier.ToWorld(new Vector2(0, 7)), 4) == null,
            "another point on the deck should be refused even when there is sea below");
    }

    private static void CheckSeatedRidersCanTargetSeaSchools(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        var cast = pier.ToWorld(new Vector2(4, 11));
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        var guest = world.Arrive("guest", 2);
        guest.Pos = world.Player;
        Require(world.FishSchools.Target(cast, 6) is { Access: FishingAccess.Pier },
            "the same cast should be reachable while the player is still on the Pier");
        Require(world.Boats.Board(boat) && world.As(guest, () => world.Boats.Board(boat)), "both players should begin boarding");
        Require(world.FishSchools.Target(cast, 6) == null, "a player crossing the gunwale should have no fishing access");
        world.Tick(Boats.StepSeconds + .01f);
        var school = Terrain.Point(269, 11);
        var approach = school - Terrain.Seaward * 2;
        BoatSteps.RowToward(world, boat, approach);
        Require(boat.Pos.DistanceTo(approach) < 1.5f, $"the rowboat should reach the offshore approach, but stopped {boat.Pos.DistanceTo(approach):0.0} m away");
        Require(world.FishSchools.Target(school, 5) is { Access: FishingAccess.Rowboat, Water: FishingWater.Sea, School: not null },
            "the rower should be able to reach an offshore school");
        Require(world.As(guest, () => world.FishSchools.Target(school, 5)) is { Access: FishingAccess.Rowboat, School: not null },
            "the passenger should reach the same school from their own seat");
        Require(world.FishSchools.Target(school + Terrain.Sideways * 3, 5) is { Access: FishingAccess.Rowboat, School: null },
            "a reachable point alongside the school should stay open water for the rower");
    }

    private static void CheckCoastalTargetFollowsTheTide(GameData data) {
        var world = EmptyWorld(data);
        float shore = Terrain.Waterline(-12);
        var sand = Terrain.Point(shore - 2, -12);
        world.Player = Terrain.Point(shore - 4, -12);

        HoldTide(world, 0);
        Require(world.FishSchools.Target(sand, 4) == null, "the exposed sand should be dry at low tide");
        HoldTide(world, 1);
        Require(world.FishSchools.Target(sand, 4) is { Access: FishingAccess.SeaShore, School: null },
            "the same reachable spot should be open sea water once the high tide covers it");
    }

    private static void CheckRockAboveTheSeaIsDry(GameData data) {
        var world = EmptyWorld(data);
        const float across = 80;
        float coast = Terrain.Coast(across);
        Require(world.FishSchools.WaterAt(Terrain.Point(coast + 3, across)) == null,
            "the exposed rock on a coastal headland should be dry");
        Require(world.FishSchools.WaterAt(Terrain.Point(coast + 20, across)) == FishingWater.Sea,
            "open water beyond the headland should be sea");
    }

    private static void CheckSavedGameKeepsTheSameSchools(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
        var at = world.Player - Terrain.Seaward * 4;
        var before = world.FishSchools.Target(at, 6);
        Require(before is { School: not null }, "there should be a school within reach before saving");

        var saved = world.Serialize();
        world.Player = Terrain.Spawn;
        Require(world.FishSchools.Target(at, 6) == null, "the lake school should be out of reach after leaving the bank");
        world.Deserialize(saved);
        Require(world.FishSchools.Target(at, 6) == before, "loading at the bank should recover the same target and school");
    }
}
