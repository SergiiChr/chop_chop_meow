using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;
using static SetupSteps;
using static CaveSteps;

/// <summary>Walking between the cave's cleared far mouth and the ground outside it.</summary>
public static class BadlandsEntranceChecks {
    public static void Run(GameData data) {
        Test(CheckThePlayerCanBackAwayFromTheBlockingStone, data);
        Test(CheckTheClearedMouthCanBeCrossedInBothDirections, data);
        Test(CheckTheEntranceApronHasSolidGroundAcrossItsWalkingArea, data);
    }

    private static void CheckThePlayerCanBackAwayFromTheBlockingStone(GameData data) {
        var world = new World(data);
        var back = ValleyCaves.FarSideBack;
        PutInCave(world, CaveBlockage.At + new Vector3(back.X, 0, back.Y) * .1f);
        var before = world.Player;
        world.MovePlayer(back * .05f);
        Require((world.Player - before).Dot(back) > .04f,
            "a player close to the stone must be able to back away from it");
    }

    private static void CheckTheClearedMouthCanBeCrossedInBothDirections(GameData data) {
        var world = EmptyWorld(data);
        world.Player = BadlandsTerrain.Point(0, 1);
        Walk(world, BadlandsTerrain.Inward, 1.2f);
        Require(world.Caves.Underground, "walking into the far cave mouth must reach the cave floor");
        Walk(world, -BadlandsTerrain.Inward, 2);
        Require(!world.Caves.Underground && world.CanStand(world.Player), "walking back out must reach solid steppe ground");
        string saved = world.Serialize();
        world.Player = Terrain.Spawn;
        world.Deserialize(saved);
        Require(!world.Caves.Underground && world.Player.DistanceTo(BadlandsTerrain.Mouth) < 3,
            "a saved position outside the far mouth must load on the steppe");
    }

    private static void CheckTheEntranceApronHasSolidGroundAcrossItsWalkingArea(GameData data) {
        var world = EmptyWorld(data);
        foreach (var local in new Vector2[] { new(0, .5f), new(0, 6.9f), new(-3, 5), new(3, 5) }) {
            var at = BadlandsTerrain.Point(local.X, local.Y);
            Require(world.CanStand(at), $"the entrance apron must have walkable ground at {local}");
            Require(world.WalkingHeight(at) is > -.1f and < .4f, "the entrance apron must stay level enough to walk");
        }
    }
}
