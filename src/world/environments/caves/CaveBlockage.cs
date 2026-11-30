using Godot;

namespace ChopChopMeow;

/// <summary>The stone deposit across the far exit, shared by everyone mining it.</summary>
public static class CaveBlockage {
    public const int Stone = 100;
    public const float Along = 1.8f;
    public const float HalfWidth = 1.75f, HalfDepth = .85f, Height = 3;
    public const float SkeletonAlong = 4.8f;
    public const float CollapseSeconds = 1.4f;
    public static Vector3 At => ValleyCaves.OnFloor(ValleyCaves.FarSide, ValleyCaves.FarSideBack, Along, 0, .75f);
    /// <summary>The seeded seat of a stone in the rock face, in the face's own frame.</summary>
    internal static Vector3 Seat(int piece) {
        int row = piece / 3, column = piece % 3;
        return new Vector3((column - 1) * .59f + (Thing.Variation(piece, 13) - .5f) * .14f,
            .4f + row * .36f + Thing.Variation(piece, 17) * .09f, (Thing.Variation(piece, 19) - .5f) * .22f);
    }

    /// <summary>Three upper openings left by the top-down mining order before the final 30% is mined,
    /// in the face's own frame.</summary>
    public static Vector3 Gap(int index) {
        var seat = Seat(12 + index);
        float ceiling = ValleyCaves.Map.Spot(ValleyCaves.Ground(At), At.Y, out var spot) ? spot.Ceiling : Height;
        return seat with { Y = System.Math.Min(seat.Y + .3f, ceiling - .15f) };
    }

    /// <summary>Turns the rock face's own frame so its front looks back into the passage.</summary>
    public static Basis Facing => new(Vector3.Up, Mathf.Atan2(ValleyCaves.FarSideBack.X, ValleyCaves.FarSideBack.Y));

    public static bool Is(Thing thing) => thing.Kind == ThingKind.Stone && thing.CaveFloor != null;
}
