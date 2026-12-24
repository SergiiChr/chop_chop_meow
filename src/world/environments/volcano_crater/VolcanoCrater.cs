using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The rock above the valley's west face, with an opening in its crater rim at the top of the stairs.</summary>
internal sealed class VolcanoCrater : IWalkingSurface {
    internal static readonly Vector2 Center = new(56.5f, 161), StairFoot = new(78, 142);
    internal static readonly Vector2 TowardValley = Terrain.Sideways;
    internal const float CenterHeight = 6.12f;
    private const float EntranceHeight = 3 * MountainStairSegment.Rise, HeightReach = 54;
    private const float FloorRadius = 5.25f;
    private const float FloorWaveHeight = .16f, FloorRippleHeight = .08f;
    private static readonly MountainStairSegment[] approach = BuildApproach();
    internal static ReadOnlySpan<MountainStairSegment> Approach => approach;
    private static readonly Vector2[] deposits = [OnCrater(3.74f, 3.37f), OnCrater(2, -4.6f)];

    private static MountainStairSegment[] BuildApproach() {
        var first = new MountainStairSegment(StairFoot, 10 * MountainStairSegment.Turn, 0);
        var second = new MountainStairSegment(first.Landing, 9 * MountainStairSegment.Turn, first.LandingHeight);
        return [first, second, new MountainStairSegment(second.Landing, second.Rotation, second.LandingHeight)];
    }

    internal static void PlaceDeposits(World world) {
        foreach (var at in deposits) world.Add(ThingKind.SulfurDeposit, at, SulfurDeposit.Stock);
    }

    /// <summary>Moves the original floor deposits to the rim in settlements saved before the walls were dressed.</summary>
    internal static void MoveDepositToWall(Thing deposit) {
        if (deposit.Pos == new Vector2(55, 158.5f)) deposit.Pos = deposits[0];
        else if (deposit.Pos == new Vector2(58, 164)) deposit.Pos = deposits[1];
    }

    /// <summary>Leaves a clear apron where the first Mountain stairs plan meets the rock.</summary>
    internal static bool StairApproach(Vector2 at) => at.DistanceSquaredTo(StairFoot + Vector2.Right) < 3.5f * 3.5f;

    /// <summary>Includes the stairs and their approaches when framing the exposed crater.</summary>
    internal static float OverheadViewShare(Vector2 at) {
        if (at.X is < 44 or > 86 || at.Y is < 133 or > 174) return 0;
        float distance = Math.Max(0, at.DistanceTo(Center) - FloorRadius);
        foreach (var segment in approach)
            distance = Math.Min(distance, at.DistanceTo(segment.Base + segment.Up * AlongTread(at, segment)));
        return 1 - Mathf.SmoothStep(2, 6, distance);
    }

    private static float AlongTread(Vector2 at, MountainStairSegment segment) =>
        Math.Clamp((at - segment.Base).Dot(segment.Up), 0, MountainStairSegment.Length);

    private static Vector2 Offset(Vector2 at) {
        var offset = at - Center;
        return new Vector2(offset.Dot(TowardValley), offset.Dot(TowardValley.Orthogonal()));
    }

    private static Vector2 OnCrater(float along, float across) => Center + TowardValley * along + TowardValley.Orthogonal() * across;

    private static float Floor(Vector2 offset) {
        float shape = FloorWaveHeight * MathF.Sin(offset.X * .6f + offset.Y * .4f) + FloorRippleHeight * MathF.Sin(offset.Y * 1.3f - offset.X * .26f);
        return Mathf.Lerp(CenterHeight + shape, EntranceHeight, Mathf.SmoothStep(2.2f, 5.3f, offset.X));
    }

    /// <summary>The tread-height notch and the dry interior are walkable. The steep, fractured rim is solid rock.</summary>
    internal static float? FloorAt(Vector2 at) {
        var offset = Offset(at);
        if (offset.LengthSquared() <= FloorRadius * FloorRadius || offset.X is >= 0 and <= 8.15f && MathF.Abs(offset.Y) <= 1.55f)
            return Floor(offset);
        return null;
    }

    /// <summary>Finds where a downward overhead ray meets the crater's walkable floor.</summary>
    internal static bool RayFloor(Vector3 origin, Vector3 direction, out Vector2 at) {
        at = default;
        if (direction.Y >= -1e-5f || origin.Y < EntranceHeight) return false;
        float near = (EntranceHeight - origin.Y) / direction.Y;
        float far = (CenterHeight - FloorWaveHeight - FloorRippleHeight - origin.Y) / direction.Y;
        // Solve against the continuous floor before checking its edge, so a ray can enter the walkable area partway down.
        for (int i = 0; i < 8; i++) {
            float middle = (near + far) * .5f;
            var point = origin + direction * middle;
            if (point.Y > Floor(Offset(new Vector2(point.X, point.Z)))) near = middle;
            else far = middle;
        }
        var hit = origin + direction * ((near + far) * .5f);
        at = new Vector2(hit.X, hit.Z);
        return FloorAt(at).HasValue;
    }

    float? IWalkingSurface.HeightAt(Vector2 at, out bool nearby) {
        var floor = FloorAt(at);
        nearby = floor.HasValue;
        return floor;
    }

    /// <summary>Fits an uneven rim and a saddle into the old range, tapering back into the undisturbed mountains.</summary>
    internal static float Shape(Vector2 at, float mountain) {
        float crater = ShapeCrater(at, mountain);
        if (at.X is < 56 or > 84 || at.Y is < 136 or > 161) return crater;

        // Follow the grade of the three segments. Leave the contour beside the path for the stair cut and masonry to meet.
        float distance = float.PositiveInfinity, height = crater, bank = 0;
        foreach (var segment in approach) {
            float along = AlongTread(at, segment);
            var offset = at - (segment.Base + segment.Up * along);
            float edge = offset.Length();
            if (edge >= distance) continue;
            distance = edge;
            height = segment.BaseHeight + along * MountainStairSegment.Rise / MountainStairSegment.Length;
            // The bank above the middle of the route rises over a broader slope.
            float run = segment.BaseHeight / MountainStairSegment.Rise * MountainStairSegment.Length + along;
            float uphill = -offset.Dot(segment.Up.Orthogonal());
            bank = Mathf.SmoothStep(5, 8, run) * (1 - Mathf.SmoothStep(14, 17.5f, run)) * Mathf.SmoothStep(1, 2.2f, uphill);
        }
        return Mathf.Lerp(height, crater, Mathf.SmoothStep(Mathf.Lerp(2.25f, 1.8f, bank), Mathf.Lerp(5, 6.6f, bank), distance));
    }

    private static float ShapeCrater(Vector2 at, float mountain) {
        var offset = Offset(at);
        if (offset.LengthSquared() >= HeightReach * HeightReach || offset.X >= 20) return mountain;
        float radius = offset.Length(), angle = offset.Angle();
        float fractures = MathF.Sin(5 * angle + .3f) * .62f + MathF.Sin(11 * angle + 1.3f) * .38f;
        float wall = Math.Max(0, radius - FloorRadius);
        float crest = 4.45f + .58f * MathF.Cos(2 * angle - .1f) + .38f * fractures;
        float gullies = MathF.Sin(17 * angle + wall * .7f) * Mathf.SmoothStep(.5f, 2.8f, wall);
        float rise = Mathf.SmoothStep(0, crest, wall + .45f * gullies);
        float outerSlope = 1 - Mathf.SmoothStep(crest, crest + 8, wall);
        float rimHeight = 6.7f + 1.7f * MathF.Sin(angle - .8f) + .74f * fractures;
        float rock = Floor(offset) + rise * outerSlope * (rimHeight + .43f * gullies);
        float saddle = Mathf.SmoothStep(4.9f, 6.4f, offset.X) * (1 - Mathf.SmoothStep(1.55f, 3.6f, MathF.Abs(offset.Y)));
        rock = Mathf.Lerp(rock, EntranceHeight, saddle);
        // Grade the rear shoulder over a longer distance so the range leaves the basin open to the midday sun.
        float reach = Mathf.Lerp(24, HeightReach, Mathf.SmoothStep(0, .8f, -MathF.Cos(angle)));
        float shoulder = (1 - Mathf.SmoothStep(17, reach, radius)) * (1 - Mathf.SmoothStep(12, 20, offset.X));
        return Mathf.Lerp(mountain, rock, shoulder);
    }
}
