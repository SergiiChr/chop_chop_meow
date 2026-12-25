using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The tent's square roof and the four supports that touch the ground.</summary>
public static class Tent {
    public const float Size = 4;
    internal const float HalfSize = Size / 2, Eave = 2.18f, Ridge = 2.94f;
    internal const float PostRadius = .15f;
    private const float PostInset = 1.84f;
    private static readonly Vector2[] Posts = [new(-PostInset, -PostInset), new(-PostInset, PostInset), new(PostInset, -PostInset), new(PostInset, PostInset)];
    internal static ReadOnlySpan<Vector2> PostOffsets => Posts;

    /// <summary>Whether a point on the surface lies under the roof, all the way to the eaves.</summary>
    public static bool Covers(Thing tent, Vector2 at) => tent.CaveFloor == null && InsideRoof(at - tent.Pos);

    internal static Rect2 RoofAt(Vector2 center) => new(center - Vector2.One * HalfSize, Vector2.One * Size);

    internal static bool InsideRoof(Vector2 offset, float room = 0) =>
        Math.Abs(offset.X) <= HalfSize + room && Math.Abs(offset.Y) <= HalfSize + room;

    internal static bool NearPost(Vector2 offset, float room = 0, bool square = false) {
        float reach = PostRadius + (square ? 0 : room);
        foreach (var post in PostOffsets) {
            var delta = offset - post;
            if (square) delta = (delta.Abs() - Vector2.One * room).Max(Vector2.Zero);
            if (delta.LengthSquared() < reach * reach) return true;
        }
        return false;
    }
}
