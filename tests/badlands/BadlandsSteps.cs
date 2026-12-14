using ChopChopMeow;
using Godot;
using static Checks;

internal static class BadlandsSteps {
    internal static void ApproachBoar(World world, int index, float distance) {
        var at = world.BadlandsAnimalAt(index).Position;
        for (int direction = 0; direction < 8; direction++) {
            var way = Vector2.FromAngle(direction * Mathf.Pi / 4);
            var stand = at + way * distance;
            bool clear = true;
            for (float step = .25f; step <= distance; step += .25f) clear &= world.CanStandDry(at + way * step);
            if (!clear || !world.CanStandDry(stand)) continue;
            world.Player = stand;
            return;
        }
        Require(false, $"the boar at {at} needs a dry approach from {distance} metres away");
    }
}
