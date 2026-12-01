using Godot;

namespace ChopChopMeow;

/// <summary>Crosses a lip once for a fixed-rate recording, even when the window does not own keyboard focus.</summary>
internal sealed partial class SurfaceCrossingWalk : Node {
    internal World World = null!;
    internal Vector2 Edge, Direction;
    private float elapsed;

    public override void _Process(double delta) {
        float dt = Mathf.Min((float)delta, .1f);
        elapsed += dt;
        if (elapsed < .25f) return;
        if ((World.Player - Edge).Dot(Direction) > 1.85f) { SetProcess(false); return; }
        // The player controller finishes a committed crossing, even with no keys held.
        if (World.Me.SurfaceCrossing.Crossing == null) World.MovePlayer(Direction * World.PlayerSpeed * dt, dt);
    }
}
