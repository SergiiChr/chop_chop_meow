using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

internal static class SaltpeterSteps {
    internal static Thing[] Active(World world) =>
        world.ThingsOf(ThingKind.Saltpeter).Where(deposit => deposit.Remaining > 0).ToArray();

    internal static Vector3 Front(Thing deposit) {
        var front = deposit.Pos - Vector2.FromAngle(deposit.Rotation) * Saltpeter.StandOff;
        return new Vector3(front.X, deposit.CaveFloor!.Value, front.Y);
    }

    internal static bool DifferentWall(Thing a, Thing b) =>
        a.Pos.DistanceTo(b.Pos) > 1 || System.Math.Abs(a.CaveFloor!.Value - b.CaveFloor!.Value) >= CaveMap.StepHeight;

    /// <summary>Walks up to the wall with a pickaxe and takes all the saltpeter from it.</summary>
    internal static void MineOut(World world, Thing deposit) {
        PutInCave(world, Front(deposit));
        if (world.Backpack["steel_pick"] == 0) Give(world, "steel_pick");
        for (int hit = 0; hit <= Saltpeter.Most && deposit.Remaining > 0; hit++) world.Gather(deposit, world.Data.GatherSeconds);
        Require(deposit.Remaining == 0, "the player must mine the deposit out before testing its replacement");
    }
}
