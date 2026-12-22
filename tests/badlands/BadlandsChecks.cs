using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>What the far side of the caves lets a player walk through and around.</summary>
public static class BadlandsChecks {
    public static void Run(GameData data) {
        Test(CheckNobodyCanWalkAcrossTheRiver, data);
        Test(CheckDeepWaterAndSandstoneCliffsStopThePlayer, data);
        Test(CheckTheStreamsHaveWaterAndDryGroundBetweenThem, data);
        Test(CheckThePlayerReloadsOnTheFarBank, data);
        Test(CheckANewWorldHasBadlandsBirchesRocksAndBushesOnDryGround, data);
        Test(CheckABadlandsBirchAndRockGiveWoodAndStone, data);
        BadlandsWildlifeChecks.Run(data);
    }

    private static void CheckNobodyCanWalkAcrossTheRiver(GameData data) {
        var world = EmptyWorld(data);
        // Walks every metre of ground that can be reached from the cave's far mouth.
        const int half = BadlandsTerrain.HalfWidth, length = BadlandsTerrain.Length;
        var reached = new bool[2 * half + 1, length + 1];
        var next = new System.Collections.Generic.Queue<Vector2I>();
        Visit(0, 2);
        while (next.Count > 0) {
            var at = next.Dequeue();
            Visit(at.X + 1, at.Y); Visit(at.X - 1, at.Y); Visit(at.X, at.Y + 1); Visit(at.X, at.Y - 1);
        }
        Require(reached[9 + half, 35], "the near bank should be reached on foot from the far mouth");
        for (int across = -half + 2; across <= half - 2; across++)
            Require(!reached[across + half, 110], $"the ground beyond the river should be out of reach on foot, but {across} m across was reached");
        world.Player = BadlandsTerrain.Point(9, 35);
        for (int i = 0; i < 300; i++) world.MovePlayer(Vector2.Up * .05f);
        Require(world.Player.DistanceTo(BadlandsTerrain.Point(9, 42)) > 1.5f,
            $"the player should stop at the edge of the deep water, but reached {world.Player}");

        void Visit(int across, int outwards) {
            if (Math.Abs(across) > half || outwards < 0 || outwards > length || reached[across + half, outwards]) return;
            if (!world.CanStand(BadlandsTerrain.Point(across, outwards))) return;
            reached[across + half, outwards] = true;
            next.Enqueue(new(across, outwards));
        }
    }

    private static void CheckDeepWaterAndSandstoneCliffsStopThePlayer(GameData data) {
        var world = EmptyWorld(data);
        world.Player = BadlandsTerrain.Point(-20, 41);
        Require(world.CanStandDry(world.Player), "the river approach should start dry");
        for (int i = 0; i < 160; i++) world.MovePlayer(Vector2.Up * .05f);
        Require(world.Player.DistanceTo(BadlandsTerrain.Point(-20, 48)) > 1.5f,
            "the player must stop at the edge of deep water");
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

    private static void CheckANewWorldHasBadlandsBirchesRocksAndBushesOnDryGround(GameData data) {
        var world = new World(data);
        world.NewGame();
        foreach (var kind in (ThingKind[])[ThingKind.Tree, ThingKind.Stone, ThingKind.Bush]) {
            var grown = world.ThingsOf(kind).Where(t => BadlandsTerrain.Contains(t.Pos)).ToList();
            Require(grown.Count > 20, $"the Badlands should have its {kind} spots as real ones, but has {grown.Count}");
            Require(grown.All(t => world.CanStandDry(t.Pos)), $"every Badlands {kind} should stand on dry ground");
        }
        var trees = world.ThingsOf(ThingKind.Tree).Where(t => BadlandsTerrain.Contains(t.Pos)).ToList();
        Require(trees.Count(t => WorldModels.TreeLook(t.Id).Species == BadlandsGrowth.Birch) > 20,
            "the Badlands should keep its riverside birches");
        var oaks = trees.Where(t => WorldModels.TreeLook(t.Id).Species == 0).ToList();
        Require(oaks.Count >= 6 && oaks.Any(oak => oaks.Count(other => other.Pos.DistanceTo(oak.Pos) < 7) >= 3),
            "a new Badlands should have groves of oaks");
        foreach (var oak in oaks)
            Require(world.ThingsOf(ThingKind.LeafSpot).Any(spot => spot.OfTree == oak.Id && world.CanStandDry(spot.Pos) && LeafSpots.Acorns(spot) > 0),
                $"the oak at {oak.Pos} should start with a leaf spot stocked with acorns");
        Require(!world.ThingsOf(ThingKind.Tree).Any(t => t.Pos.DistanceTo(BadlandsTerrain.Point(-21, 45)) < 3), "no birch should stand in the river by the far mouth");
        // Oaks planted where a dry birch stands: none of 64 oak ids has dry leaves.
        var dry = world.ThingsOf(ThingKind.Tree).FirstOrDefault(t => BadlandsTerrain.Contains(t.Pos) && BadlandsGrowth.Dry(t));
        Require(dry != null && !Enumerable.Range(0, 64).Any(i => BadlandsGrowth.Dry(new Thing { Id = World.TreeSpecies * i, Kind = ThingKind.Tree, Pos = dry.Pos })),
            "some Badlands birches should have dry leaves, but never an oak planted there");
    }

    private static void CheckABadlandsBirchAndRockGiveWoodAndStone(GameData data) {
        var world = new World(data);
        var birch = world.ThingsOf(ThingKind.Tree).First(t => BadlandsTerrain.Contains(t.Pos));
        var rock = world.ThingsOf(ThingKind.Stone).First(t => BadlandsTerrain.Contains(t.Pos));
        PlayerSteps.GatherUntil(world, birch, "wood", 1);
        Give(world, "steel_pick");
        PlayerSteps.GatherUntil(world, rock, "stone", 1);
    }
}
