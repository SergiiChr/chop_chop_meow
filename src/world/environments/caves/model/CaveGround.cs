using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The floor of a cave as its rock is drawn: how high it is under a point, and how much room a body has there between
/// the walls.
/// It reads the same cut rock the meshes are made from, so whatever shows as open floor can be walked on.
/// The cut rock of each square of ground is worked out the first time someone needs it, and kept.
/// </summary>
internal sealed class CaveGround(CaveMap map) {
    /// <summary>Metres along one side of a square of ground.</summary>
    public const float Square = 8;
    /// <summary>Metres above and below a passage's own floor that its drawn floor is looked for in.</summary>
    private const float StepUp = .45f, StepDown = .45f;
    /// <summary>
    /// Metres the drawn floor may lie under and over the passage's own: as far as its rubble rises along the walls, and as
    /// far as two bends of a steep, tight passage differ. More, and it is a shelf in a wall, which nobody stands on.
    /// </summary>
    private const float OwnFloorBelow = .3f, OwnFloorAbove = .3f;
    /// <summary>
    /// Metres over a passage's own floor at which a body is tested against the rock: at the knee, over the passage's
    /// rubble but under a heap of it at the foot of a wall, and at the shoulder, so a hollow under an overhang does not
    /// take them in. Under a low ceiling both are as high as it leaves headroom for.
    /// </summary>
    private const float Knee = .25f, Shoulder = 1.35f, Headroom = .3f;
    /// <summary>Points on the ring round a body that are tested against the rock.</summary>
    private const int Ring = 12;
    /// <summary>Metres of rock kept round a square, more than the widest face that can cut into it.</summary>
    private const float Margin = .6f, Under = 2.6f, Over = 3.2f;

    private readonly ConcurrentDictionary<Vector2I, CaveRock?> squares = new();

    /// <summary>The cut rock round a point, or null where no passage is near.</summary>
    private CaveRock? RockAt(Vector2 at) =>
        Rock(new Vector2I(Mathf.FloorToInt(at.X / Square), Mathf.FloorToInt(at.Y / Square)));

    /// <summary>Metres of drawn rock at a point, negative in the open, and solid where no passage is near.</summary>
    public float Depth(Vector3 p) => RockAt(new Vector2(p.X, p.Z))?.At(p) ?? CaveMap.Solid;

    /// <summary>The cut rock of one square of ground. Safe to call from any thread.</summary>
    public CaveRock? Rock(Vector2I square) => squares.TryGetValue(square, out var rock) ? rock : squares.GetOrAdd(square, Cut);

    /// <summary>Cuts the rock of every square a passage runs through, so nobody walking there waits for it.</summary>
    public void CutAll(ParallelOptions options) {
        var all = new HashSet<Vector2I>();
        foreach (var tunnel in map.Tunnels)
            foreach (var bend in tunnel.Bends) {
                float reach = CaveMap.Widest(bend.HalfWidth) + 2;
                for (int z = Mathf.FloorToInt((bend.Floor.Z - reach) / Square); z <= Mathf.FloorToInt((bend.Floor.Z + reach) / Square); z++)
                    for (int x = Mathf.FloorToInt((bend.Floor.X - reach) / Square); x <= Mathf.FloorToInt((bend.Floor.X + reach) / Square); x++)
                        all.Add(new Vector2I(x, z));
            }
        Parallel.ForEach(all, options, square => Rock(square));
    }

    private CaveRock? Cut(Vector2I square) {
        var corner = new Vector2(square.X, square.Y) * Square;
        float low = float.MaxValue, high = float.MinValue;
        foreach (var tunnel in map.Tunnels)
            foreach (var bend in tunnel.Bends) {
                float reach = CaveMap.Widest(bend.HalfWidth) + 2;
                if (bend.Floor.X < corner.X - reach || bend.Floor.X > corner.X + Square + reach
                    || bend.Floor.Z < corner.Y - reach || bend.Floor.Z > corner.Y + Square + reach) continue;
                low = Math.Min(low, bend.Floor.Y);
                high = Math.Max(high, bend.Floor.Y);
            }
        if (low > high) return null;
        var from = new Vector3(corner.X - Margin, low - Under, corner.Y - Margin);
        return new CaveRock(map, new Aabb(from, new Vector3(Square + 2 * Margin, high - low + Under + Over, Square + 2 * Margin)));
    }

    /// <summary>
    /// The height of the drawn floor under a point of a passage whose own floor is at <paramref name="height"/>, or false
    /// where there is none, or the rock there is a shelf in a wall rather than the passage's floor.
    /// </summary>
    public bool Floor(Vector2 at, float height, out float floor) {
        floor = height;
        if (RockAt(at) is not { } rock) return false;
        float open = height + StepUp, solid = height - StepDown;
        if (rock.At(new Vector3(at.X, open, at.Y)) > 0 || rock.At(new Vector3(at.X, solid, at.Y)) <= 0) return false;
        for (int i = 0; i < 7; i++) {
            float middle = (open + solid) / 2;
            if (rock.At(new Vector3(at.X, middle, at.Y)) > 0) solid = middle; else open = middle;
        }
        floor = (open + solid) / 2;
        // On the passage's own floor, with the rubble along its walls, and not on a shelf the flat faces left in a wall.
        return floor - height is >= -OwnFloorBelow and <= OwnFloorAbove;
    }

    /// <summary>
    /// How far a body standing on a floor at a point pokes into the drawn rock: over the points on a ring round it,
    /// <paramref name="radius"/> metres out, and at its middle, at its knee and its shoulder, the metres each lies inside
    /// the rock, added up. Next to nothing, and the body fits there.
    /// It grows smoothly as a body moves into a wall, so a step along a wall is told from a step into it.
    /// <paramref name="wall"/> is the way toward the rock it pokes into, from the middle, or zero.
    /// </summary>
    public float Pokes(Vector2 at, float floor, float ceiling, float radius, out Vector2 wall) {
        wall = Vector2.Zero;
        if (RockAt(at) is not { } rock) return CaveMap.Solid;
        float low = Math.Min(Knee, ceiling - Headroom), high = Math.Min(Shoulder, ceiling - Headroom);
        float poked = 0;
        foreach (float up in (ReadOnlySpan<float>)[low, high]) {
            poked += Math.Max(0, rock.At(new Vector3(at.X, floor + up, at.Y)));
            for (int i = 0; i < Ring; i++) {
                var way = Ways[i];
                var p = at + way * radius;
                float into = rock.At(new Vector3(p.X, floor + up, p.Y));
                if (into <= 0) continue;
                poked += into;
                wall += way * into;
            }
            if (high <= low + .1f) break;
        }
        if (wall.LengthSquared() > 1e-8f) wall = wall.Normalized();
        return poked;
    }

    /// <summary>The ways out from a body's middle to the points of its ring.</summary>
    private static readonly Vector2[] Ways = MakeWays();
    private static Vector2[] MakeWays() {
        var ways = new Vector2[Ring];
        for (int i = 0; i < Ring; i++) ways[i] = Vector2.FromAngle(i * Mathf.Tau / Ring);
        return ways;
    }
}
