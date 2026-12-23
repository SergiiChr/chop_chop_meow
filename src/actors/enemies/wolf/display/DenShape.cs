using Godot;

namespace ChopChopMeow;

internal static class DenShape {
    /// <summary>A wolf den: a mine's rock outcrop and dark tunnel at half size, with no timber, rails or cart, so the mouth is about a wolf's height.</summary>
    internal static Node3D Build(Node3D parent, Den den) {
        // The outcrop is built around a cliff's mine spot; this cliff puts that spot at the den's.
        var rock = new Cliff(ThingKind.Stone, den.Spot - den.Face * Cliff.MineOut, den.Face, 0);
        var cave = ModelKit.Pivot(parent, new Vector3(den.Spot.X, 0, den.Spot.Y));
        cave.Rotation = MineModel.Yaw(den.Face);
        cave.Scale = Vector3.One * Den.Scale;
        ModelKit.Add(cave, MineRockShape.Mesh(rock, new[] { "5b5a52", "66645a", "4f4f48" }, Den.Scale), MineRockShape.Rock, Vector3.Zero);
        ModelKit.Add(ModelKit.Pivot(cave, new Vector3(0, 0, MineModel.PortalDepth)), MineShape.Tunnel, MineShape.Unlit, Vector3.Zero);
        return cave;
    }
}
