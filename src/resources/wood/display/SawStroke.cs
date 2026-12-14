using Godot;

namespace ChopChopMeow;

/// <summary>A staggered crouch with a braced Log and a saw pushed and drawn along its grain.</summary>
internal static class SawStroke {
    internal const float Seconds = .72f, PushEnds = .43f;
    internal const float CutFromEnd = .27f;
    private const float Pitch = 8 * Mathf.Pi / 180;
    private static readonly Vector3 Inward = new(0, -Mathf.Sin(Pitch), Mathf.Cos(Pitch));
    private static readonly Basis DownToLog = new(Vector3.Right, Inward.Cross(Vector3.Right), Inward);

    internal static float Push(float phase) => phase <= PushEnds
        ? Mathf.SmoothStep(0, PushEnds, phase) : 1 - Mathf.SmoothStep(PushEnds, 1, phase);

    internal static Pose Pose(float phase) {
        float push = Push(phase);
        return new Pose(Lean: 61 + 4 * push, Twist: 3 - 5 * push, Head: 22, Hips: .50f - .012f * push, Sway: 16) {
            HipShift = .10f + .055f * push
        };
    }

    internal static (Vector3 Left, Vector3 Right, Basis Blade) Grips(Transform3D root, Vector3 cut, Vector2 along, float phase) {
        Basis blade = new Basis(Vector3.Up, ActorAnimation.Yaw(along, 0)) * DownToLog;
        var left = cut + blade.X * .12f;
        var right = cut - blade * new Vector3(0, HandheldSawShape.ToothLine, Mathf.Lerp(.4f, .17f, Push(phase)));
        var toRig = root.AffineInverse();
        return (toRig * left, toRig * right, toRig.Basis * blade);
    }
}
