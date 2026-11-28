using Godot;

namespace ChopChopMeow;

/// <summary>
/// Developer review fixture for <c>--cave-walk</c>: walks the player on along the passage they stand in, at the pace its
/// ceiling allows, for a recording of how they move under it.
/// </summary>
public sealed partial class CaveWalk : Node {
    public World World = null!;

    public override void _Process(double delta) {
        if (World.Caves.Spot is not { } spot) return;
        World.Caves.Face(spot.Ahead);
        World.MovePlayer(spot.Ahead * (World.PlayerSpeed * (float)delta));
    }
}
