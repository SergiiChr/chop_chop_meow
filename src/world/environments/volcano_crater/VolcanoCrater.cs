using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The rock above the valley's west face, with an opening in its crater rim at the top of the stairs.</summary>
internal sealed class VolcanoCrater(SulfurQuarry quarry) : IWalkingSurface {
    internal static readonly Vector2 StairFoot = new(78, 142);
    private static readonly MountainStairSegment[] approach = BuildApproach();
    internal static ReadOnlySpan<MountainStairSegment> Approach => approach;
    internal static readonly Vector2 TowardValley = -approach[^1].Up;
    internal static readonly Vector2 Center = approach[^1].Landing - TowardValley * 7.75f;
    private static readonly float EntranceHeight = approach[^1].LandingHeight;
    private static readonly float CenterHeight = EntranceHeight - .48f;
    private const float FloorRadius = 5.25f, HeightReach = 92;
    private const float FloorWaveHeight = .16f, FloorRippleHeight = .08f;
    private static readonly Vector2[] deposits = [OnCrater(3.74f, 3.37f), OnCrater(2, -4.6f)];

    /// <summary>The survey headings in 15-degree turns, up the valley face to the break in the rim.</summary>
    private static MountainStairSegment[] BuildApproach() {
        ReadOnlySpan<int> headings =
        [
            10, 9, 9, 12, 15, 15, 15, 15, 12, 9,
            6, 3, 3, 3, 3, 3, 3, 3, 6, 9,
            12, 15, 15, 15, 12, 9
        ];
        var route = new MountainStairSegment[headings.Length];
        var at = StairFoot;
        float height = 0;
        for (int i = 0; i < route.Length; i++) {
            route[i] = new MountainStairSegment(at, headings[i] * MountainStairSegment.Turn, height);
            at = route[i].Landing;
            height = route[i].LandingHeight;
        }
        return route;
    }

    internal static void PlaceDeposits(World world) {
        foreach (var at in deposits) world.Add(ThingKind.SulfurDeposit, at, SulfurDeposit.Stock);
    }

    /// <summary>Leaves a clear apron where the first Mountain stairs plan meets the rock.</summary>
    internal static bool StairApproach(Vector2 at) => at.DistanceSquaredTo(StairFoot + Vector2.Right) < 3.5f * 3.5f;

    /// <summary>Includes the stairs and their approaches when framing the exposed crater.</summary>
    internal static float OverheadViewShare(Vector2 at) {
        if (at.DistanceSquaredTo(Center) > HeightReach * HeightReach) return 0;
        float distance = Math.Max(0, at.DistanceTo(Center) - FloorRadius);
        if (distance > 2) {
            foreach (var segment in approach) {
                var delta = at - segment.Base;
                if (delta.LengthSquared() > 13 * 13) continue;
                var up = segment.Up;
                float along = Math.Clamp(delta.Dot(up), 0, MountainStairSegment.Length);
                distance = Math.Min(distance, (delta - up * along).Length());
            }
        }
        return 1 - Mathf.SmoothStep(2, 6, distance);
    }

    /// <summary>The exposed rock above the foothills can take a deeper cut than the lower banks.</summary>
    internal static bool OnFace(Vector2 at) {
        var offset = Offset(at);
        return offset.X is >= 5 and <= 74 && MathF.Abs(offset.Y) < 32;
    }

    private static Vector2 Offset(Vector2 at) {
        var offset = at - Center;
        return new Vector2(offset.Dot(TowardValley), offset.Dot(TowardValley.Orthogonal()));
    }

    private static Vector2 OnCrater(float along, float across) => Center + TowardValley * along + TowardValley.Orthogonal() * across;

    private static float Floor(Vector2 offset) {
        float shape = FloorWaveHeight * MathF.Sin(offset.X * .6f + offset.Y * .4f) + FloorRippleHeight * MathF.Sin(offset.Y * 1.3f - offset.X * .26f);
        return Mathf.Lerp(CenterHeight + shape, EntranceHeight, Mathf.SmoothStep(2.2f, 5.3f, offset.X));
    }

    internal static bool InBowl(Vector2 at, float margin = 0) => at.DistanceSquaredTo(Center) <= (FloorRadius - margin) * (FloorRadius - margin);

    /// <summary>The tread-height notch and the dry interior are walkable. The steep, fractured rim is solid rock.</summary>
    internal static float? FloorAt(Vector2 at) {
        var offset = Offset(at);
        if (offset.LengthSquared() <= FloorRadius * FloorRadius || offset.X is >= 0 and <= 8.15f && MathF.Abs(offset.Y) <= 1.55f)
            return Floor(offset);
        return null;
    }

    /// <summary>Finds where a downward overhead ray meets the crater's walkable floor.</summary>
    internal static bool RayFloor(Vector3 origin, Vector3 direction, Vector2? cut, out Vector2 at) {
        at = default;
        if (direction.Y >= -1e-5f || origin.Y < EntranceHeight) return false;
        float near = (EntranceHeight - origin.Y) / direction.Y;
        float far = (CenterHeight - FloorWaveHeight - FloorRippleHeight - SulfurQuarry.Depth - origin.Y) / direction.Y;
        // Solve against the continuous floor before checking its edge, so a ray can enter the walkable area partway down.
        for (int i = 0; i < 8; i++) {
            float middle = (near + far) * .5f;
            var point = origin + direction * middle;
            var sample = new Vector2(point.X, point.Z);
            if (point.Y > Ground(sample, cut, Floor(Offset(sample)))) near = middle;
            else far = middle;
        }
        var hit = origin + direction * ((near + far) * .5f);
        at = new Vector2(hit.X, hit.Z);
        return FloorAt(at).HasValue;
    }

    private static float Ground(Vector2 at, Vector2? cut, float original) =>
        cut is Vector2 center ? SulfurQuarry.CutHeight(at, center, original) : original;

    float? IWalkingSurface.HeightAt(Vector2 at, out bool nearby) {
        var floor = FloorAt(at);
        nearby = floor.HasValue;
        return floor.HasValue ? Ground(at, quarry.Center, floor.Value) : null;
    }

    /// <summary>The natural rock surface. Only the player's carved segments cut treads into it.</summary>
    internal static float Shape(Vector2 at, float mountain) {
        var offset = Offset(at);
        if (offset.LengthSquared() >= HeightReach * HeightReach) return mountain;
        float radius = offset.Length();
        float angle = offset.Angle();
        float fractures = MathF.Sin(5 * angle + .3f) * .62f + MathF.Sin(11 * angle + 1.3f) * .38f;
        float wall = Math.Max(0, radius - FloorRadius);
        float crest = 5.25f + .68f * MathF.Cos(2 * angle - .1f) + .65f * fractures;
        float gullies = MathF.Sin(17 * angle + wall * .7f) * Mathf.SmoothStep(.5f, 2.8f, wall);
        float rise = Mathf.SmoothStep(0, crest, wall + .45f * gullies);
        float rimHeight = 7.5f + 1.7f * MathF.Sin(angle - .8f) + 1.25f * fractures;
        float summit = Floor(offset) + rise * (rimHeight + .43f * gullies);
        float saddle = Mathf.SmoothStep(4.9f, 6.4f, offset.X) * (1 - Mathf.SmoothStep(1.55f, 3.6f, MathF.Abs(offset.Y)));
        summit = Mathf.Lerp(summit, EntranceHeight, saddle);

        // The long valley face has two broad spurs separated by eroded gullies.
        float outward = offset.X, side = -offset.Y;
        float slope = 69.8f - .96f * new Vector2(outward, side * .62f).Length();
        slope += 10 * Knoll(34, 31, 14, 18) + 4 * Knoll(55, -25, 15, 14);
        slope -= 9 * Knoll(51, 8, 9, 19) + 7.2f * Knoll(36, -25, 11, 19);
        float crags = .12f * (mountain - 34) + .85f * MathF.Sin(side * .44f + outward * .19f) + fractures;
        float scree = Math.Min(mountain, Math.Max(0, 80 - outward) * .39f);
        float face = Math.Max(scree, slope + crags - 1.3f + 2 * Knoll(18, 5, 7, 11));
        float front = Mathf.SmoothStep(80, 87, outward);
        face += Math.Min(4, mountain * .4f) * Knoll(73, 4, 6, 4);
        // Keep the western foothills that shade the valley beside the lower approach.
        front = Math.Max(front, Mathf.SmoothStep(66, 75, outward) * (1 - Mathf.SmoothStep(-23, -9, side)));
        // A deer ledge crosses the range nearer the coast.
        front = Math.Max(front, Mathf.SmoothStep(42, 56, outward) * Mathf.SmoothStep(14, 35, side));
        float flank = Mathf.SmoothStep(32, 55, MathF.Abs(side));
        float range = Math.Max(Math.Max(front, flank), Mathf.SmoothStep(14, 47, -outward));
        float shoulder = Mathf.Lerp(face, mountain, Math.Max(range, Mathf.SmoothStep(86, HeightReach, radius)));
        return Mathf.Lerp(summit, shoulder, Mathf.SmoothStep(crest, crest + 7, wall));

        float Knoll(float x, float y, float width, float length) =>
            MathF.Exp(-new Vector2((outward - x) / width, (side - y) / length).LengthSquared());
    }
}
