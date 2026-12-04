using ChopChopMeow;
using Godot;

internal static class TunnelRubbleSteps {
    /// <summary>Looks straight into the front of the fallen rock and finds the first surface in the way.</summary>
    internal static float SurfaceDepth(Vector3[] faces, float across, float height) {
        var eye = new Vector3(across, height, -2);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < faces.Length; i += 3)
            if (NatureShape.Hit(eye, Vector3.Back, faces[i], faces[i + 1], faces[i + 2]) is float distance)
                nearest = Mathf.Min(nearest, eye.Z + distance);
        return nearest;
    }

    /// <summary>Takes short surface steps without opening the original cave when testing the two neighboring routes.</summary>
    internal static float WalkGround(World world, Vector2 from, Vector2 direction) {
        for (int i = 0; i < 45; i++) from = world.Slide(from, direction * .11f);
        return TunnelTerrain.Along(from);
    }
}
