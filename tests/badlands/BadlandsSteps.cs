using System;
using ChopChopMeow;
using Godot;

internal static class BadlandsSteps {
    /// <summary>A dry place to stand within this distance of the boar with open ground between them.</summary>
    internal static Vector2 DryApproach(World world, int index, float distance) {
        var at = world.BadlandsAnimalAt(index).Position;
        for (int direction = 0; direction < 8; direction++) {
            var way = Vector2.FromAngle(direction * Mathf.Pi / 4);
            var stand = at + way * distance;
            bool clear = true;
            for (float step = .25f; step <= distance; step += .25f) clear &= world.CanStandDry(at + way * step);
            if (!clear || !world.CanStandDry(stand)) continue;
            return stand;
        }
        throw new InvalidOperationException($"The boar at {at} needs a dry approach from {distance} metres away.");
    }
}
