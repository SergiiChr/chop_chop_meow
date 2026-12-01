using Godot;

namespace ChopChopMeow;

/// <summary>The stone deposit across the far exit, shared by everyone mining it.</summary>
public static class CaveBlockage {
    public const int Stone = 100;
    public const float Along = 1.8f;
    public const float HalfWidth = 1.75f, HalfDepth = .85f, Height = 3;
    public const float SkeletonAlong = 4.8f;
    public const float CollapseSeconds = 1.4f;
    public static Vector3 At { get; } = ValleyCaves.OnFloor(ValleyCaves.FarSide, ValleyCaves.FarSideBack, Along, 0, .75f);
    internal readonly record struct Piece(Vector3 Seat, float Radius, Vector2 Landing);

    // Metres in the face's own frame. Positive Z is back into the cave, toward the skeleton.
    // The first eight stones hold up the face. Smaller stones nest between the larger ones.
    internal static readonly Piece[] Pieces = [
        new(new(-.76f, .49f, -.05f), .60f, new(-1.32f, -.12f)),
        new(new(.03f, .37f, .22f), .46f, new(.95f, .15f)),
        new(new(.80f, .49f, -.10f), .60f, new(1.02f, -1.22f)),
        new(new(-.49f, .72f, .30f), .35f, new(-1.05f, 1.74f)),
        new(new(-.10f, .75f, .33f), .14f, new(.24f, 1.91f)),
        new(new(.65f, .92f, .07f), .31f, new(.12f, 1.08f)),
        new(new(-.86f, 1.11f, -.03f), .44f, new(-1.22f, -1.43f)),
        new(new(-.02f, 1.03f, -.16f), .48f, new(-1.36f, .83f)),
        new(new(.36f, 1.34f, .27f), .15f, new(.32f, -.46f)),
        new(new(-.56f, 1.46f, .08f), .39f, new(-.87f, -2.30f)),
        new(new(.08f, 1.55f, -.12f), .41f, new(1.47f, -.40f)),
        new(new(.88f, 1.44f, -.06f), .31f, new(1.35f, 1.25f)),
        new(new(-.78f, 1.92f, -.10f), .30f, new(.04f, -.93f)),
        new(new(-.11f, 1.95f, .03f), .17f, new(-.17f, 2.57f)),
        new(new(.63f, 1.89f, .06f), .48f, new(.72f, 2.55f)),
        new(new(-.55f, 2.28f, .02f), .30f, new(-1.44f, 2.14f)),
        new(new(.03f, 2.24f, .19f), .15f, new(-.53f, -1.63f)),
        new(new(.33f, 2.39f, -.10f), .35f, new(.56f, -2.25f)),
    ];

    /// <summary>Three upper openings left by the top-down mining order before the final 30% is mined,
    /// in the face's own frame.</summary>
    public static Vector3 Gap(int index) {
        var seat = Pieces[12 + index].Seat;
        float ceiling = ValleyCaves.Map.Spot(ValleyCaves.Ground(At), At.Y, out var spot) ? spot.Ceiling : Height;
        return seat with { Y = System.Math.Min(seat.Y + .3f, ceiling - .15f) };
    }

    /// <summary>Turns the rock face's own frame so its front looks back into the passage.</summary>
    public static Basis Facing => new(Vector3.Up, Mathf.Atan2(ValleyCaves.FarSideBack.X, ValleyCaves.FarSideBack.Y));

    public static bool Is(Thing thing) => thing.Kind == ThingKind.Stone && thing.CaveFloor != null;
}
