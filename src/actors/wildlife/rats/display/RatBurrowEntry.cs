using Godot;

namespace ChopChopMeow;

/// <summary>Brings the rat from the last stride to the center of the actual burrow opening, where the soil hides it from nose to tail.</summary>
internal readonly struct RatBurrowEntry(Vector3 start, Vector3 mouth, float startYaw) {
    public const float Seconds = .84f, CrouchFrom = .40f, NearMouth = .72f;

    public void Pose(RatModel rat, float elapsed, float dt) {
        float progress = Mathf.Clamp(elapsed / Seconds, 0, 1);
        float advance = Mathf.SmoothStep(0, .65f, progress);
        float pitch = 1.17f * Mathf.SmoothStep(.09f, .61f, progress);
        float climb = .04f * Mathf.SmoothStep(0, .22f, progress);
        float drop = .57f * Mathf.SmoothStep(.27f, 1, progress);
        var into = ((mouth - start) with { Y = 0 }).Normalized();
        var position = start.Lerp(mouth, advance) + into * (.065f * Mathf.SmoothStep(.45f, 1, progress)) + Vector3.Up * (climb - drop);
        var root = rat.Root;
        var delta = position - root.Position;
        float yaw = ActorAnimation.Yaw(new Vector2(into.X, into.Z), startYaw);
        root.Position = position;
        root.Rotation = new Vector3(pitch, Mathf.LerpAngle(startYaw, yaw, Mathf.SmoothStep(0, .22f, progress)), 0);
        rat.Enter(progress, pitch, new Vector2(delta.X, delta.Z).Length(), dt);
    }
}
