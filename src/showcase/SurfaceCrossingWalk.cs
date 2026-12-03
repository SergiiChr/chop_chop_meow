using Godot;

namespace ChopChopMeow;

/// <summary>Crosses a lip once for a fixed-rate recording, even when the window does not own keyboard focus.</summary>
internal sealed partial class SurfaceCrossingWalk : Node {
    private const float LeadIn = .25f, Runout = 1.85f, HandLandingRunout = 2.50f;
    internal World World = null!;
    internal WorldView View = null!;
    internal Vector2 Edge, Direction;
    internal bool StopOnCommit;
    private float elapsed;
    private bool stopping, handLanding;

    public override void _Process(double delta) {
        float dt = Mathf.Min((float)delta, .1f);
        elapsed += dt;
        if (elapsed < LeadIn) return;
        var crossing = World.Me.SurfaceCrossing.Crossing;
        handLanding |= crossing?.Tier == SurfaceCrossingTier.HandLanding;
        float runout = handLanding ? HandLandingRunout : Runout;
        stopping |= (World.Player - Edge).Dot(Direction) > runout || StopOnCommit && crossing.HasValue;
        View.ReviewMovement = !stopping ? Direction : crossing.HasValue ? Vector2.Zero : null;
        if (stopping && !crossing.HasValue) SetProcess(false);
    }
}
