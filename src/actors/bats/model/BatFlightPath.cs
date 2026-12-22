using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>A bat's way from the ceiling to the valley, following the cave passages through their middle.</summary>
internal sealed class BatFlightPath {
    private const float DropEnd = .13f, AtMouth = .75f;
    private readonly Vector3[] passage;
    private readonly float[] distances;
    private readonly Vector3 mouth, outward, aside;
    private readonly Vector3[] seats;
    public Vector2 Mouth => ValleyCaves.Ground(mouth);
    public const float ForagingReach = 40;

    public BatFlightPath(BatRoost roost, int capacity) {
        var map = ValleyCaves.Map;
        var trail = TowardExit(map, roost.Exit);
        var points = new List<Vector3>();
        for (int at = roost.Chamber; at != roost.Exit;) {
            var tunnel = trail[at] ?? throw new InvalidOperationException("Bat roost has no route to its cave mouth.");
            bool forward = at == tunnel.From;
            for (int i = 0; i < tunnel.Bends.Length; i++) {
                var bend = tunnel.Bends[forward ? i : tunnel.Bends.Length - 1 - i];
                var point = bend.Floor + Vector3.Up * (bend.Ceiling * .53f);
                if (i == 0 && points.Count > 0) points[^1] = (points[^1] + point) / 2;
                else points.Add(point);
            }
            at = forward ? tunnel.To : tunnel.From;
        }
        passage = points.ToArray();
        distances = new float[passage.Length];
        for (int i = 1; i < distances.Length; i++) distances[i] = distances[i - 1] + passage[i - 1].DistanceTo(passage[i]);
        mouth = passage[^1];
        outward = (mouth - passage[^2]) with { Y = 0 };
        outward = outward.Normalized();
        aside = outward.Cross(Vector3.Up);
        seats = new Vector3[capacity];
        for (int i = 0; i < seats.Length; i++) seats[i] = Seat(map, map.Places[roost.Chamber], i);
    }

    /// <summary>First passage to take from each fork, searching out from the assigned cave mouth.</summary>
    private static CaveTunnel?[] TowardExit(CaveMap map, int exit) {
        var trail = new CaveTunnel?[map.Places.Length];
        var next = new Queue<int>();
        next.Enqueue(exit);
        while (next.TryDequeue(out int from))
            foreach (var tunnel in map.Tunnels) {
                int to = tunnel.From == from ? tunnel.To : tunnel.To == from ? tunnel.From : -1;
                if (to < 0 || to == exit || trail[to] != null) continue;
                trail[to] = tunnel;
                next.Enqueue(to);
            }
        return trail;
    }

    private static Vector3 Seat(CaveMap map, Vector3 chamber, int bat) {
        // Staggered ceiling perches leave a wing's breadth between resting bats.
        var at = ValleyCaves.Ground(chamber) + new Vector2((bat % 4 - 1.5f) * .35f, (bat / 4 - 1.5f) * .33f);
        if (!map.Spot(at, chamber.Y, out var spot) || !map.Ground.Floor(at, spot.Floor, out float floor))
            throw new InvalidOperationException("Bat roost has no chamber floor under a perch.");
        // The eye-level ceiling mirrors the cut floor in cave_rock.gdshader.
        return new Vector3(at.X, 2 * spot.Floor + spot.Ceiling - floor - .012f, at.Y);
    }

    public (Vector3 At, Vector3 Heading, bool Below, float Fold) Pose(int bat, BatActivity activity, float progress) {
        var seat = seats[bat];
        var hanging = Vector3.Back.Rotated(Vector3.Up, Thing.Variation(bat + 1, 7) * Mathf.Tau);
        if (activity == BatActivity.Roosting) return (seat, hanging, true, 1);
        if (activity == BatActivity.Foraging) {
            var position = Forage(bat, progress);
            return (position, Forage(bat, progress + .002f) - position, false, 0);
        }
        bool leaving = activity == BatActivity.Leaving;
        var at = Travel(bat, seat, progress);
        var heading = Travel(bat, seat, Math.Min(1, progress + .003f)) - Travel(bat, seat, Math.Max(0, progress - .003f));
        if (!leaving) heading = -heading;
        float rest = 1 - Mathf.SmoothStep(0, .07f, progress);
        return (at, heading.Normalized().Lerp(hanging, rest), progress <= AtMouth, rest);
    }

    private Vector3 Travel(int bat, Vector3 seat, float progress) {
        if (progress < DropEnd) return seat.Lerp(passage[0], Mathf.SmoothStep(0, DropEnd, progress));
        if (progress > AtMouth) {
            float share = (progress - AtMouth) / (1 - AtMouth);
            float spread = (Thing.Variation(bat + 1, 79) - .5f) * 8;
            return mouth + outward * (share * 22) + aside * (spread * share * share) + Vector3.Up * (share * (3 + share * 3));
        }
        float along = distances[^1] * ((progress - DropEnd) / (AtMouth - DropEnd));
        int exact = Array.BinarySearch(distances, along);
        if (exact >= 0) return passage[exact];
        int i = Math.Clamp(~exact - 1, 0, distances.Length - 2);
        var point = passage[i].Lerp(passage[i + 1], (along - distances[i]) / (distances[i + 1] - distances[i]));
        return point + Vector3.Up * (.06f * MathF.Sin(along + bat) * Mathf.SmoothStep(0, 1, along) * Mathf.SmoothStep(0, 1, distances[^1] - along));
    }

    private Vector3 Forage(int bat, float progress) {
        var outside = Travel(bat, seats[bat], 1);
        float turn = progress * Mathf.Pi * (9 + 2 * (bat % 3));
        float swing = MathF.Sin(turn);
        float loop = swing * (1 - MathF.Cos(turn));
        // The outside leg starts heading away from the mouth and finishes heading back to it.
        return outside + outward * (swing * (10 + bat % 5)) + aside * (loop * (bat % 2 == 0 ? -4 : 4))
            + Vector3.Up * (.9f * swing * swing + .4f * MathF.Sin(turn * 2));
    }
}
