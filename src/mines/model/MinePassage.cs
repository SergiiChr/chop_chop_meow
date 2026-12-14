using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Ground coordinates of a mine, with depth measured inward from its mouth in metres.</summary>
public readonly record struct MinePassage(Cliff Cliff, float OpenLength) {
    public const float MouthOffset = 2.28f;
    public const float MouthHalfWidth = .72f;
    public const float HalfWidth = 1.43f;
    public const float ThroatLength = 1.25f;
    public const float Ceiling = 2.25f;
    public const float StarterLength = 3f;
    public const float AdvancePerStone = .25f;
    public const int ExcavationLimit = 108;
    internal const float SearchRadius = MouthOffset + StarterLength + AdvancePerStone * ExcavationLimit + HalfWidth;
    internal const float DoorDepth = -.88f;
    internal const float StandBack = .82f;

    public MinePassage(Thing mine) : this(Cliff.Nearest(mine.Pos), Length(mine)) { }

    internal static float ExcavatedLength(Thing mine) => StarterLength + mine.MineExcavated * AdvancePerStone;
    internal static float Length(Thing mine) => ExcavatedLength(mine) - mine.MineRubble * AdvancePerStone;

    public Vector2 Mouth => Cliff.MineSpot - Cliff.Face * MouthOffset;
    public Vector2 Inward => -Cliff.Face;
    public Vector2 Right => -Cliff.Along;
    public Vector2 Face => At(OpenLength);
    public Vector2 Door => At(DoorDepth);
    public Vector2 At(float depth, float across = 0) => Mouth + Inward * depth + Right * across;
    public float Depth(Vector2 point) => (point - Mouth).Dot(Inward);
    public float Across(Vector2 point) => (point - Mouth).Dot(Right);
    public static float WidthAt(float depth) => Mathf.Lerp(MouthHalfWidth, HalfWidth, Math.Clamp(depth / ThroatLength, 0, 1));

    public bool Contains(Vector2 point) {
        float depth = Depth(point);
        return depth >= -.01f && depth < OpenLength && Math.Abs(Across(point)) < WidthAt(depth);
    }

    public bool AtFace(Vector2 point) => Contains(point) && OpenLength - Depth(point) is >= .4f and <= 1.25f;
    internal Vector2 StrikeFrom(Vector2 point) => At(OpenLength, Math.Clamp(Across(point), -HalfWidth + .15f, HalfWidth - .15f));
    internal Vector2 PlayerStand(Vector2 point) => Depth(point) < 0 && point.DistanceSquaredTo(Door) > .18f
        && Math.Abs(Across(point)) > .35f ? Door : At(OpenLength - StandBack, Math.Clamp(Across(point), -.27f, .27f));

    internal Vector2 DepositStand(Vector2 deposit, Vector2 from) =>
        !Contains(from) && Math.Abs(Across(from)) > .35f ? Door : At(Depth(deposit));
}
