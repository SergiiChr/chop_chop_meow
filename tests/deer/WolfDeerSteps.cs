using ChopChopMeow;
using Godot;
using static Checks;
using static DeerSteps;
using static SetupSteps;
using static WorldSteps;

internal static class WolfDeerSteps {
    public static readonly Vector2 Field = Terrain.Point(105, 0);

    internal static ValleyDeer PlayerDownedDeer(World world) {
        var (deer, _) = DeerOnOpenGround(world, Field, 24);
        world.Player = deer.Pos + Vector2.Right * 3.8f;
        var gun = ShotgunSteps.Arm(world);
        var (way, pitch) = world.Shotguns.AimAt(deer.Pos, world.WalkingHeight(deer.Pos) + DeerBody.ChestHeight);
        world.Shotguns.Shoot(way, pitch, gun);
        Require(deer.Activity == DeerActivity.Downed, "the player's shot should bring down the deer in the clearing");
        world.Player = WolfMealSteps.FarAway;
        SafeTick(world, 1);
        return deer;
    }

    // Keep the encounter in the clearing so the check does not wait for a den's wolf to wander into it.
    internal static Wolf WolfAtDeer(World world) => PatrolWolf(world, new Wolf { Pos = Field - Vector2.Right * 4 });
}
