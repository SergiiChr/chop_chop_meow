using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Turns the cave's rock into triangle meshes, one for each square of ground.
/// It samples the rock on a grid and puts one corner in every grid box the rock's surface passes through, so the
/// squares meet without gaps.
/// </summary>
internal static class CaveMesher {
    /// <summary>Grid boxes along one side of a square of ground.</summary>
    private const int Side = 54;
    /// <summary>Metres along one side of a square of ground.</summary>
    public const float Square = 8;
    private const float Box = Square / Side;
    /// <summary>Metres of rock sampled under the lowest floor and over the highest wall of a square.</summary>
    private const float Below = .8f, Above = .6f;
    /// <summary>Metres the broken top edge of the walls rises and falls.</summary>
    private const float Ragged = .35f;
    /// <summary>Height of a wall cut low at a fork, how far it stays low and where it reaches its full height again.</summary>
    private const float ForkRim = .42f, ForkRadius = 3, ForkEnd = 6;
    /// <summary>Metres round X1 that the rock of the cave's mouth is drawn in.</summary>
    private const float MouthRock = 4;
    /// <summary>Metres to either side of a point that the smooth rock's facing is measured over.</summary>
    private const float Probe = .12f;

    /// <summary>
    /// One square's mesh: corners and the triangles between them.
    /// Each corner has what the shader decides by which rock shows: the way the smooth rock faces there, how far it is
    /// over the broken top edge of the walls and over its passage's floor, and the height of that floor and its ceiling
    /// height where the rock has a facing, inside the cave, or 0 outside.
    /// </summary>
    public sealed record Piece(Vector2I Square, Vector3[] Corners, Vector3[] Facing, Vector2[] Over, Vector2[] Level, Color[] FloorWear, int[] Triangles);

    /// <summary>
    /// The way the smooth rock faces at a point of its surface, before it was cut into faces: toward the open side.
    /// Zero outside, round the cave's mouth, where the rock is seen from the valley and shown as any other model is.
    /// </summary>
    private static Vector3 Facing(CaveRock rock, Vector3 point, CaveBend near) {
        var ground = ValleyCaves.Ground(point);
        if (near.HalfWidth <= 0 || Outside(ground - ValleyCaves.Entrance, ValleyCaves.Inward)
                || Outside(ground - BadlandsTerrain.Mouth, BadlandsTerrain.Inward)) return Vector3.Zero;
        // The open side is where the rock thins out fastest.
        var thins = new Vector3(
            rock.Smooth(point - Vector3.Right * Probe, out _) - rock.Smooth(point + Vector3.Right * Probe, out _),
            rock.Smooth(point - Vector3.Up * Probe, out _) - rock.Smooth(point + Vector3.Up * Probe, out _),
            rock.Smooth(point - Vector3.Back * Probe, out _) - rock.Smooth(point + Vector3.Back * Probe, out _));
        return thins.LengthSquared() > 1e-8f ? thins.Normalized() : Vector3.Zero;

        static bool Outside(Vector2 offset, Vector2 inward) => offset.LengthSquared() < MouthRock * MouthRock && offset.Dot(inward) < 0;
    }

    /// <summary>Whether a point of the rock lies out in the valley, in front of the mountain's face.</summary>
    private static bool InValley(Vector3 point) => Terrain.FromMountains(new Vector2(point.X, point.Z)) > .05f;

    /// <summary>The forks where the walls are cut low and how worn the middle of the floor is along each passage.</summary>
    public static (Vector3[] Forks, float[][] Wear) TracePassages(CaveMap map) {
        var exits = new List<CaveTunnel>[map.Places.Length];
        for (int i = 0; i < exits.Length; i++) exits[i] = new();
        foreach (var tunnel in map.Tunnels) { exits[tunnel.From].Add(tunnel); exits[tunnel.To].Add(tunnel); }
        var forks = new List<Vector3>();
        for (int i = 0; i < exits.Length; i++)
            if (exits[i].Count >= 3) forks.Add(map.Places[i]);

        // Look along the floor in both directions. The wear fades as a fork or passage end falls behind
        // and shows again where the passage turns enough to hide the way ahead.
        const float reach = 8;
        var wear = new float[map.Tunnels.Length][];
        for (int t = 0; t < wear.Length; t++) {
            var tunnel = map.Tunnels[t];
            wear[t] = new float[tunnel.Bends.Length];
            for (int i = 0; i < tunnel.Bends.Length; i++) {
                float metres = i * tunnel.Step;
                var middle = ValleyCaves.Ground(tunnel.Bends[i].Floor);
                var before = Look(tunnel, metres - reach, out float beforeEnd);
                var after = Look(tunnel, metres + reach, out float afterEnd);
                float nearEnd = 1 - Mathf.SmoothStep(2, reach, Math.Min(beforeEnd, afterEnd));
                float turn = 1 - (middle - before).Normalized().Dot((after - middle).Normalized());
                // Gentle wandering in an otherwise straight tunnel leaves just a trace of wear.
                float bend = Mathf.SmoothStep(.025f, .25f, turn);
                wear[t][i] = Mathf.Lerp(.04f, .78f, Math.Max(nearEnd, bend));
            }
        }
        return (forks.ToArray(), wear);

        Vector2 Look(CaveTunnel tunnel, float metres, out float distanceToEnd) {
            // A change of ceiling may divide one straight passage into several tunnels.
            while (metres < 0 || metres > tunnel.Length) {
                int end = metres < 0 ? tunnel.From : tunnel.To;
                float beyond = metres < 0 ? -metres : metres - tunnel.Length;
                var meeting = exits[end];
                if (meeting.Count != 2) {
                    distanceToEnd = reach - beyond;
                    return ValleyCaves.Ground(map.Places[end]);
                }
                tunnel = meeting[0] == tunnel ? meeting[1] : meeting[0];
                metres = tunnel.From == end ? beyond : tunnel.Length - beyond;
            }
            distanceToEnd = reach;
            return ValleyCaves.Ground(tunnel.At(metres));
        }
    }

    /// <summary>The squares of ground that have cave under them.</summary>
    public static List<Vector2I> Squares(CaveMap map) {
        var squares = new HashSet<Vector2I>();
        foreach (var tunnel in map.Tunnels)
            foreach (var bend in tunnel.Bends) {
                float reach = bend.HalfWidth / .853f + 1;
                for (int z = Mathf.FloorToInt((bend.Floor.Z - reach) / Square); z <= Mathf.FloorToInt((bend.Floor.Z + reach) / Square); z++)
                    for (int x = Mathf.FloorToInt((bend.Floor.X - reach) / Square); x <= Mathf.FloorToInt((bend.Floor.X + reach) / Square); x++)
                        squares.Add(new Vector2I(x, z));
            }
        // The rock round the cave's mouth, inside the mountain's face.
        var mouth = ValleyCaves.Entrance;
        for (int z = Mathf.FloorToInt((mouth.Y - MouthRock) / Square); z <= Mathf.FloorToInt((mouth.Y + MouthRock) / Square); z++)
            for (int x = Mathf.FloorToInt((mouth.X - MouthRock) / Square); x <= Mathf.FloorToInt((mouth.X + MouthRock) / Square); x++)
                squares.Add(new Vector2I(x, z));
        return new List<Vector2I>(squares);
    }

    /// <summary>The mesh of one square of ground, or null when no rock surface crosses it. Safe to run on any thread.</summary>
    public static Piece? Build(CaveMap map, Vector2I square, ReadOnlySpan<Vector3> forks, float[][] floorWearAlong) {
        float low = float.MaxValue, high = float.MinValue;
        var corner = new Vector2(square.X, square.Y) * Square;
        foreach (var tunnel in map.Tunnels)
            foreach (var bend in tunnel.Bends) {
                float reach = bend.HalfWidth / .853f + 1.5f;
                if (bend.Floor.X < corner.X - reach || bend.Floor.X > corner.X + Square + reach
                    || bend.Floor.Z < corner.Y - reach || bend.Floor.Z > corner.Y + Square + reach) continue;
                low = Math.Min(low, bend.Floor.Y - Below);
                high = Math.Max(high, bend.Floor.Y + Mathf.Lerp(CaveMap.WallHeight(bend.Ceiling), CaveMap.OutsideHeight, bend.Roof) + Ragged + Above);
            }
        var middle = corner + Vector2.One * (Square / 2);
        if (middle.DistanceTo(ValleyCaves.Entrance) < MouthRock + Square) {
            low = Math.Min(low, -Below);
            high = Math.Max(high, CaveMap.OutsideHeight + Ragged + Above);
        }
        if (low > high) return null;
        // Grid lines sit on whole multiples of a box, so neighbouring squares sample the same points.
        int fromY = Mathf.FloorToInt(low / Box), tall = Mathf.CeilToInt(high / Box) - fromY + 1;
        int fromX = square.X * Side - 1, fromZ = square.Y * Side - 1;
        const int wide = Side + 2;
        var from = new Vector3(fromX, fromY, fromZ) * Box;
        var rock = new CaveRock(map, new Aabb(from, new Vector3(wide, tall, wide) * Box));
        var samples = new float[wide * tall * wide];
        for (int z = 0; z < wide; z++)
            for (int y = 0; y < tall; y++)
                for (int x = 0; x < wide; x++)
                    samples[(z * tall + y) * wide + x] = rock.At(from + new Vector3(x, y, z) * Box);

        // One corner in every box that has rock at some of its corners and open space at others.
        var corners = new List<Vector3>();
        var facing = new List<Vector3>();
        // The walls are drawn up to a broken edge above the passage and left open there.
        var over = new List<Vector2>();
        var level = new List<Vector2>();
        var aboveWall = new List<bool>();
        var floorWear = new List<Color>();
        var cornerOf = new int[(wide - 1) * (tall - 1) * (wide - 1)];
        Span<float> at = stackalloc float[8];
        for (int z = 0; z < wide - 1; z++)
            for (int y = 0; y < tall - 1; y++)
                for (int x = 0; x < wide - 1; x++) {
                    int solid = 0;
                    for (int i = 0; i < 8; i++) {
                        at[i] = samples[((z + (i >> 2 & 1)) * tall + y + (i >> 1 & 1)) * wide + x + (i & 1)];
                        if (at[i] > 0) solid++;
                    }
                    int box = (z * (tall - 1) + y) * (wide - 1) + x;
                    if (solid is 0 or 8) { cornerOf[box] = -1; continue; }
                    // The corner is the middle of the points where the surface crosses the box's twelve edges.
                    var sum = Vector3.Zero;
                    int crossings = 0;
                    for (int i = 0; i < 8; i++)
                        for (int axis = 0; axis < 3; axis++) {
                            if ((i >> axis & 1) != 0) continue;
                            int j = i | 1 << axis;
                            if (at[i] > 0 == at[j] > 0) continue;
                            float t = at[i] / (at[i] - at[j]);
                            var a = new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1);
                            var b = new Vector3(j & 1, j >> 1 & 1, j >> 2 & 1);
                            sum += a.Lerp(b, t);
                            crossings++;
                        }
                    cornerOf[box] = corners.Count;
                    var point = from + (new Vector3(x, y, z) + sum / crossings) * Box;
                    corners.Add(point);
                    rock.Smooth(point, out var near);
                    float floor = CaveRock.Floor(point, near);
                    float overFloor = point.Y - (float.IsFinite(floor) ? floor : near.Floor.Y);
                    var faces = Facing(rock, point, near);
                    // A floor faces up whatever the rock beside it does, so it is never taken for a wall seen from behind.
                    if (faces != Vector3.Zero) faces = Vector3.Up.Lerp(faces, Mathf.SmoothStep(.05f, .25f, overFloor)).Normalized();
                    // A mesh cannot hold a facing of no length, so whether there is one goes beside the floor's height.
                    facing.Add(faces == Vector3.Zero ? Vector3.Up : faces);
                    float wall = near.HalfWidth <= 0 ? CaveMap.OutsideHeight : Mathf.Lerp(CaveMap.WallHeight(near.Ceiling), CaveMap.OutsideHeight, near.Roof);
                    float edge = near.Floor.Y + Ragged * CaveNoise.Ground(point.X * .9f, point.Z * .9f, 41);
                    aboveWall.Add(point.Y > edge + wall);
                    // At a fork an upright wall between two branches can cover the opening behind it.
                    // Only the overhead view uses this cut. Keep the whole rock for its shadow and the eye-level view.
                    float nearest = ForkEnd * ForkEnd;
                    var foot = new Vector3(point.X, near.Floor.Y, point.Z);
                    foreach (var fork in forks) nearest = Math.Min(nearest, foot.DistanceSquaredTo(fork));
                    float forkHeight = Mathf.Lerp(ForkRim, wall, Mathf.SmoothStep(ForkRadius * ForkRadius, ForkEnd * ForkEnd, nearest));
                    over.Add(new Vector2(point.Y - (edge + forkHeight), overFloor));
                    float wear = 0;
                    var ground = ValleyCaves.Ground(point);
                    if (overFloor < .2f && map.Spot(ground, near.Floor.Y, out var spot)) {
                        var tunnel = map.Tunnels[spot.Tunnel];
                        float side = ground.DistanceTo(ValleyCaves.Ground(tunnel.At(spot.Metres)));
                        var along = floorWearAlong[spot.Tunnel];
                        float atBend = Math.Clamp(spot.Metres / tunnel.Step, 0, along.Length - 1);
                        int bend = Math.Min((int)atBend, along.Length - 2);
                        wear = Mathf.Lerp(along[bend], along[bend + 1], atBend - bend) * (1 - Mathf.SmoothStep(.22f, .72f, side));
                    }
                    floorWear.Add(new Color(wear, 0, 0));
                    level.Add(new Vector2(near.Floor.Y, faces == Vector3.Zero ? 0 : near.Ceiling));
                }
        if (corners.Count == 0) return null;

        // Each grid edge the surface crosses gets a square between the four boxes round it, facing the open side.
        var triangles = new List<int>();
        for (int z = 1; z < wide - 1; z++)
            for (int y = 1; y < tall - 1; y++)
                for (int x = 1; x < wide - 1; x++) {
                    float here = samples[(z * tall + y) * wide + x];
                    if (here > 0 != samples[(z * tall + y) * wide + x + 1] > 0)
                        Quad(BoxAt(x, y - 1, z - 1), BoxAt(x, y, z - 1), BoxAt(x, y, z), BoxAt(x, y - 1, z), here > 0);
                    if (here > 0 != samples[(z * tall + y + 1) * wide + x] > 0)
                        Quad(BoxAt(x - 1, y, z - 1), BoxAt(x - 1, y, z), BoxAt(x, y, z), BoxAt(x, y, z - 1), here > 0);
                    if (here > 0 != samples[((z + 1) * tall + y) * wide + x] > 0)
                        Quad(BoxAt(x - 1, y - 1, z), BoxAt(x, y - 1, z), BoxAt(x, y, z), BoxAt(x - 1, y, z), here > 0);
                }
        return triangles.Count == 0 ? null : new Piece(square, corners.ToArray(), facing.ToArray(), over.ToArray(), level.ToArray(), floorWear.ToArray(), triangles.ToArray());

        int BoxAt(int x, int y, int z) => cornerOf[(z * (tall - 1) + y) * (wide - 1) + x];

        void Quad(int a, int b, int c, int d, bool rockFirst) {
            if (aboveWall[a] && aboveWall[b] && aboveWall[c] && aboveWall[d]) return;
            // Where the passage's floor runs out onto the valley's, the terrain draws the ground.
            if (InValley(corners[a]) && InValley(corners[b]) && InValley(corners[c]) && InValley(corners[d])) return;
            // Godot draws the side whose corners run clockwise.
            if (rockFirst) (b, d) = (d, b);
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
    }
}
