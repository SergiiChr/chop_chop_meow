using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

internal static class SaltpeterSteps {
    internal static Thing[] Active(World world) =>
        world.ThingsOf(ThingKind.Saltpeter).Where(deposit => deposit.Remaining > 0).ToArray();

    /// <summary>Skips to just before dawn so one check can exercise many nights of renewal.</summary>
    internal static Thing[] AtNextDawn(World world) {
        var before = Active(world);
        int day = world.Day;
        SkipClock(world, day * world.Data.DaySeconds - world.Time - .25f);
        world.Tick(.5f, sleeping: true);
        Require(world.Day == day + 1, "the clock must cross dawn");
        return Active(world).Where(deposit => before.All(old => old.Id != deposit.Id)).ToArray();
    }

    internal static Vector3 Front(Thing deposit) {
        var front = deposit.Pos - Vector2.FromAngle(deposit.Rotation) * Saltpeter.StandOff;
        return new Vector3(front.X, deposit.CaveFloor!.Value, front.Y);
    }

    /// <summary>Places a charge up the passage from the player's feet, still close enough to shatter the deposit.</summary>
    internal static Thing ChargeBeside(World world, Thing deposit) {
        var front = Front(deposit);
        var ground = ValleyCaves.Ground(front);
        Require(ValleyCaves.Map.Stand(ground, front.Y, out var stand), "the player must have floor by the deposit");
        foreach (float along in new[] { 1.5f, -1.5f, 2f, -2f }) {
            var at = ground + stand.Ahead * along;
            if (at.DistanceTo(deposit.Pos) < Explosives.BlastRadius
                && world.Construction.PlacementBlock(ThingKind.ExplosiveCharge, at) == null)
                return ExplosiveSteps.PutDownCharge(world, at);
        }
        throw new System.InvalidOperationException("the deposit must have open floor nearby for the charge");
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
