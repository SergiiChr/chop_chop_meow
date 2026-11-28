using System;
using System.Collections.Concurrent;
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
    /// <summary>
    /// The most the floor may rise or fall under one step: a higher edge is a wall, a deeper one a drop.
    /// The same both ways, so whoever stepped somewhere can step back.
    /// </summary>
    public const float StepUp = .45f, StepDown = .45f;
    /// <summary>
    /// Metres the drawn rock under someone may differ from their passage's own floor: as much as the rubble of two
    /// passages differs where they meet.
    /// More, and it is a shelf or a hollow in a wall, which nobody stands on.
    /// </summary>
    private const float OwnFloor = .16f;
    /// <summary>
    /// Metres over the floor at which a body's room between the walls is measured: at the thigh, high enough that an
    /// edge they can step onto is not taken for a wall, and at the shoulder, so a hollow under an overhang does not
    /// take them in. Under a low ceiling both are as high as it leaves room for.
    /// </summary>
    private const float Thigh = .62f, Shoulder = 1.35f, UnderCeiling = CaveMap.BodyRadius + .08f;
    /// <summary>Metres of rock kept round a square, more than the widest face that can cut into it.</summary>
    private const float Margin = .6f, Under = 2.6f, Over = 3.2f;

    private readonly ConcurrentDictionary<Vector2I, CaveRock?> squares = new();

    /// <summary>The cut rock round a point, or null where no passage is near.</summary>
    private CaveRock? RockAt(Vector2 at) =>
        Rock(new Vector2I(Mathf.FloorToInt(at.X / Square), Mathf.FloorToInt(at.Y / Square)));

    /// <summary>The cut rock of one square of ground. Safe to call from any thread.</summary>
    public CaveRock? Rock(Vector2I square) => squares.TryGetValue(square, out var rock) ? rock : squares.GetOrAdd(square, Cut);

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
    /// The height of the floor under a point for someone whose feet are at <paramref name="height"/>, or false where the
    /// floor is more than a step above or below them, there is none, or the rock there is not a passage's floor.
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
        // On the passage's own floor, with its rubble, and not on a shelf the flat faces left in a wall.
        var under = new Vector3(at.X, floor, at.Y);
        rock.Smooth(under, out var near);
        return Math.Abs(floor - CaveRock.Floor(under, near)) <= OwnFloor;
    }

    /// <summary>
    /// Metres from a point to the nearest wall for a body standing on a floor at a height under a ceiling, negative
    /// inside the rock.
    /// </summary>
    public float Room(Vector2 at, float floor, float ceiling) {
        if (RockAt(at) is not { } rock) return -CaveMap.Solid;
        float low = Math.Min(Thigh, ceiling - UnderCeiling), high = Math.Min(Shoulder, ceiling - UnderCeiling);
        float room = -rock.At(new Vector3(at.X, floor + low, at.Y));
        return high > low + .1f ? Math.Min(room, -rock.At(new Vector3(at.X, floor + high, at.Y))) : room;
    }
}
