using Godot;

namespace ChopChopMeow;

/// <summary>The charge's push, followed by a recovery step or a fall and getting back to one's feet.</summary>
public readonly record struct BoarHit(float X, float Y, float Direction, float Travel, bool Left, bool Knockdown, float Age = 0) {
    internal const float HitPause = World.HitStopSeconds, StumbleSeconds = .66f, KnockdownSeconds = 1.5f, MaxTravel = .68f;
    internal const float Trip = .21f, Land = .54f, GetUp = .89f;

    internal float Duration => Knockdown ? KnockdownSeconds : StumbleSeconds;
    internal Vector2 Away => Vector2.FromAngle(Direction);
    internal Vector2 Start => new(X, Y);
    internal bool Valid => Start.IsFinite() && BadlandsTerrain.Contains(Start) && float.IsFinite(Direction)
        && Travel is >= 0 and <= MaxTravel && Age >= 0 && Age < Duration;

    internal Vector2 At(float age) {
        float shove = .73f * Mathf.SmoothStep(HitPause, .23f, age);
        float follow = .27f * Mathf.SmoothStep(.23f, Knockdown ? Land : .48f, age);
        return Start + Away * (Travel * (shove + follow));
    }
}
