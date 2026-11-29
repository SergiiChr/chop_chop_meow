using System;
using ChopChopMeow;
using Godot;

internal static class BoatSteps {
    /// <summary>Steer with exactly the same forward and turn commands as WASD, stopping when the bow reaches its destination.</summary>
    internal static void RowToward(World world, Thing boat, Vector2 goal) {
        for (int frame = 0; frame < 2400; frame++) {
            var delta = goal - boat.Pos;
            if (delta.Length() < .9f) break;
            float angle = Mathf.AngleDifference(boat.Boat!.Heading, delta.Angle());
            world.Boats.Row(Math.Abs(angle) < .32f ? 1 : 0, Math.Abs(angle) < .07f ? 0 : Math.Sign(angle));
            world.Tick(1 / 30f);
            if (SandIsland.Dry(goal) && delta.Length() <= 7) break;
        }
        world.Boats.Row(0, 0);
    }
}
