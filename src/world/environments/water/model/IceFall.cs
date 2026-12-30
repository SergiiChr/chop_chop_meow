using Godot;

namespace ChopChopMeow;

/// <summary>Where the player's boots were when the ice gave way, and when the struggle began.</summary>
public readonly record struct IceFall(float X, float Y, float StartedAt) {
    internal const float FirstSlip = 1.4f, SecondSlip = 2.65f, Seconds = 4;
    internal Vector2 Start => new(X, Y);
    internal Vector2 At(Vector2 hole, float time) => Start.Lerp(hole, Mathf.SmoothStep(0, .49f, time - StartedAt));
}
