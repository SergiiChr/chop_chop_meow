using ChopChopMeow;
using Godot;

/// <summary>What a player does on the pass in the checks.</summary>
internal static class MountainPassSteps {
    private const float Pace = .07f;

    /// <summary>The open trail a step on the valley's side of a section's rock, where a player puts a charge down.</summary>
    public static Vector2 Face(int section) {
        float y = MountainPass.Span(section).Valley + .6f;
        return new Vector2(PassTerrain.Centre(y), y);
    }

    /// <summary>
    /// The player starts at one spot of the trail and walks along its middle toward another until they arrive or
    /// something stops them.
    /// </summary>
    public static void WalkTrail(World world, Vector2 from, Vector2 to) {
        world.Player = from;
        for (int steps = 0; steps < 2000 && world.Player.DistanceTo(to) > Pace; steps++) {
            var before = world.Player;
            // Aim a step ahead on the trail's middle line, which curves.
            float y = Mathf.MoveToward(before.Y, to.Y, .5f);
            var ahead = Mathf.IsEqualApprox(y, to.Y) ? to : new Vector2(PassTerrain.Centre(y), y);
            world.MovePlayer((ahead - before).Normalized() * Pace);
            if (world.Player.DistanceTo(before) < Pace / 4) return;
        }
    }
}
