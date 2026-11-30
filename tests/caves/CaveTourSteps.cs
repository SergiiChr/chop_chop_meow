using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChopChopMeow;
using Godot;

/// <summary>
/// Walks a player along every passage of the caves as one steers with the keys, frame by frame, and notes every place
/// they stop or slow down without reason.
/// </summary>
internal static class CaveTourSteps {
    /// <summary>Seconds of one frame of a game drawn at 60 frames a second.</summary>
    public const float Frame = 1f / 60;
    /// <summary>Seconds a player may go without getting on before it counts as a stop.</summary>
    private const float StopSeconds = .3f;

    /// <summary>A place a walker stopped: the passage, the way and the lane they walked, where, and why.</summary>
    public readonly record struct Stop(int Tunnel, bool Backward, float Lane, bool Keys, Vector2 At, float Floor, string Why);


    /// <summary>The ground steps of the eight ways the movement keys give.</summary>
    private static readonly Vector2[] KeyWays = MakeKeyWays();
    private static Vector2[] MakeKeyWays() {
        var ways = new List<Vector2>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) ways.Add(PlayerControl.KeyDirection(x, y));
        return ways.ToArray();
    }

    /// <summary>
    /// Where a player steering toward a target ends a frame's step: with the keys, as a player does, the key way nearest
    /// the target, kept even where a wall is in its way; or straight at it when <paramref name="keys"/> is false.
    /// </summary>
    private static Vector2 Steer(Vector2 at, float floor, Vector2 target, float stride, bool keys, out CaveSpot landed) {
        var map = ValleyCaves.Map;
        var way = (target - at).Normalized();
        if (!keys) return map.Slide(at, floor, way * stride, out landed);
        return map.Slide(at, floor, KeyWays.MaxBy(key => key.Dot(way)) * stride, out landed);
    }

    /// <summary>Metres a second a player covers under a ceiling.</summary>
    private static float Speed(CaveStance stance, GameData data) => stance switch {
        CaveStance.Crawling => Caves.CrawlSpeed,
        CaveStance.Bent => Caves.BentSpeed,
        _ => data.WalkSpeed,
    };

    /// <summary>
    /// Walks one passage end to end, one way, keeping to a lane: 0 its middle, -1 and 1 as near each wall as a body may go.
    /// A frame in three, at no steady beat, is drawn slowly, up to <paramref name="slowest"/> seconds, when that is
    /// longer than a frame at 60 a second.
    /// Returns where the walker stopped, or null when they got through.
    /// </summary>
    public static Stop? Walk(int tunnel, bool backward, float lane, bool keys, GameData data, float slowest = Frame) {
        var map = ValleyCaves.Map;
        var bends = map.Tunnels[tunnel].Bends;
        var way = map.Lane(tunnel, backward, lane, ValleyCaves.Ground);
        // Start a metre in, where the passage is its own.
        int first = Math.Min(2, way.Count - 1);
        var at = way[first];
        float floor = bends[backward ? bends.Length - 1 - first : first].Floor.Y;
        if (!map.Stand(at, floor, out var start)) {
            var middle = ValleyCaves.Ground(bends[backward ? bends.Length - 1 - first : first].Floor);
            if (!map.Stand(middle, floor, out start)) return null;
            at = middle;
        }
        floor = start.Floor;
        int next = first;
        float since = 0, best = float.MaxValue;
        // A busy computer draws some frames slowly among the rest, at no steady beat.
        var busy = new Random(tunnel * 31 + (backward ? 7 : 0) + (int)MathF.Round(lane * 10));
        for (float time = 0, frame = Frame; time < 400; time += frame) {
            frame = slowest > Frame && busy.Next(3) == 0 ? Frame + (float)busy.NextDouble() * (slowest - Frame) : Frame;
            while (next < way.Count - 1 && at.DistanceTo(way[next]) < 1) next++;
            if (next == way.Count - 1 && at.DistanceTo(way[next]) < .6f) return null;
            var target = way[Math.Min(next + 1, way.Count - 1)];
            if (!map.Spot(at, floor, out var spot)) return new Stop(tunnel, backward, lane, keys, at, floor, "left the passages");
            var step = (target - at).Normalized() * (Speed(spot.Stance, data) * frame);
            var to = Steer(at, floor, target, Speed(spot.Stance, data) * frame, keys, out var landed);
            (at, floor) = (to, landed.Floor);
            // Getting on: nearer the next point of the way than ever before.
            float left = at.DistanceTo(target) + (way.Count - 1 - next) * 10;
            if (left < best - .02f) { best = left; since = 0; } else if ((since += frame) > StopSeconds) {
                return new Stop(tunnel, backward, lane, keys, at, floor, Why(at, floor, step));
            }
        }
        return new Stop(tunnel, backward, lane, keys, at, floor, "too slow");
    }

    /// <summary>What refuses a step from a spot: no passage, no floor of the passage's own, or rock in a body's way.</summary>
    private static string Why(Vector2 at, float floor, Vector2 step) {
        var map = ValleyCaves.Map;
        var to = at + step.Normalized() * .05f;
        if (!map.Spot(to, floor, out var spot)) return "no passage ahead";
        if (!map.Ground.Floor(to, spot.Floor, out float drawn)) return $"no floor of its own ahead (passage floor {spot.Floor:0.00})";
        float pokes = map.Ground.Pokes(to, drawn, spot.Ceiling, CaveMap.BodyRadius, out var wall);
        return $"rock in the way ahead: pokes {pokes:0.000} m in, toward {wall}";
    }

    /// <summary>
    /// Walks every passage both ways along every lane steering with the keys, and down its middle steering freely, on
    /// every processor, a step every frame, some of them as slow as <paramref name="slowest"/> seconds.
    /// </summary>
    public static List<Stop> WalkEverywhere(GameData data, float[] lanes, float slowest = Frame) {
        var stops = new ConcurrentBag<Stop>();
        var walks = new List<(int, bool, float, bool)>();
        for (int t = 0; t < ValleyCaves.Map.Tunnels.Length; t++)
            foreach (bool backward in (ReadOnlySpan<bool>)[false, true])
                foreach (float lane in lanes)
                    foreach (bool keys in (ReadOnlySpan<bool>)[true, false])
                        // Straight at the way ahead only down the middle: the keys, which slide along the walls more, take every lane.
                        if (keys || lane == 0) walks.Add((t, backward, lane, keys));
        Parallel.ForEach(walks, walk => {
            if (Walk(walk.Item1, walk.Item2, walk.Item3, walk.Item4, data, slowest) is { } stop) stops.Add(stop);
        });
        return new List<Stop>(stops);
    }
}
