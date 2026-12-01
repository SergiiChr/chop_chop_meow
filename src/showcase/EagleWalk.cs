using Godot;

namespace ChopChopMeow;

/// <summary>Walks out across the steppe boundary for a repeatable eagle encounter recording.</summary>
public sealed partial class EagleWalk : Node {
    public World World = null!;
    private bool entered;
    public override void _Process(double delta) {
        if (World.Me.EagleStage != EagleStage.None) { entered = true; return; }
        if (entered) return;
        var ahead = (BadlandsTerrain.Point(0, 6) - BadlandsTerrain.Point(0, 5)).Normalized();
        World.MovePlayer(ahead * World.PlayerSpeed * (float)delta);
    }
}
