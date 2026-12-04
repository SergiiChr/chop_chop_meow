using ChopChopMeow;
using Godot;

internal static class TunnelRubbleSteps {
    /// <summary>Takes short surface steps without opening the original cave when testing the two neighboring routes.</summary>
    internal static float WalkGround(World world, Vector2 from, Vector2 direction) {
        for (int i = 0; i < 45; i++) from = world.Slide(from, direction * .11f);
        return TunnelTerrain.Along(from);
    }
}
