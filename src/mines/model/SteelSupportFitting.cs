using Godot;

namespace ChopChopMeow;

/// <summary>
/// The leading carrier steps to the right wall as the pair turn the beam across the roof.
/// The load stays recoverable at its last clear carrying position until both posts are fastened.
/// </summary>
internal readonly record struct SteelSupportFitting(MinePassage Passage, int Depth, float Seconds) {
    internal const float Seated = 1.45f, Upright = 2.02f, HammerCycle = .42f;
    internal const float PostAcross = 1.28f;
    internal static readonly HeavyLoad Load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
    internal static float StagingDepth(int depth) => depth - Load.CarrierDistance - .46f;
    internal Vector2 Post(int side) => Passage.At(Depth - MineSupports.SteelSetback, side * PostAcross);
    internal float Raise => Mathf.SmoothStep(.15f, Seated, Seconds);
    internal float Brace => Mathf.SmoothStep(Seated, Upright, Seconds);

    private float Turn => Mathf.Pi * .5f * Mathf.SmoothStep(0, Seated, Seconds);
    internal Vector2 Axis => Passage.Inward.Rotated(Turn);
    internal Vector2 Center => Passage.At(Mathf.Lerp(Depth - MineSupports.SteelSetback, StagingDepth(Depth), Mathf.Cos(Turn)));

    // Slide the grips inboard as the ends enter the rock. Step back from the seated beam to brace the posts.
    internal Vector2 Stand(int side) {
        float across = Mathf.Sin(Turn);
        float reach = Mathf.Lerp(Load.CarrierDistance, .93f, across * across);
        var behind = Axis.Orthogonal() * (-.23f * across);
        return Center + Axis * (side * reach) + behind - Passage.Inward * (.33f * Brace);
    }

    internal Vector2 Grip(int side) {
        float across = Mathf.Sin(Turn);
        float reach = Mathf.Lerp(Load.HalfLength - .035f, .93f, across * across);
        return Center + Axis * (side * reach);
    }

    internal float HammerTime(int side) => Seconds - Upright - (side > 0 ? .13f : 0);
    internal int Strikes(int side) => Mathf.Clamp(Mathf.FloorToInt(HammerTime(side) / HammerCycle + .5f), 0, 2);
}
