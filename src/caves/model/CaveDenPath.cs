using Godot;

namespace ChopChopMeow;

/// <summary>The centre and width of the crooked crawl passage leading into the den.</summary>
internal static class CaveDenPath {
    public const float Chamber = 9.56f;
    public static float Center(float z) => .39f * Mathf.Sin(z * 1.03f - .75f) + .11f * Mathf.Sin(z * 2.02f + .6f);

    public static float Heading(float z) => Mathf.Atan2(Center(z + .24f) - Center(z - .24f), .48f);

    public static float HalfWidth(float z) => .85f - .445f * Mathf.SmoothStep(.80f, CaveDenEncounter.CrawlStart, z)
        + .62f * Mathf.SmoothStep(CaveDenEncounter.Mouth, Chamber, z)
        + .024f * Mathf.Sin(z * 3.2f) + .011f * Mathf.Cos(z * 6.4f);

    public static Vector3 Bend(Vector3 at) => at + Vector3.Right * Center(at.Z);
}
