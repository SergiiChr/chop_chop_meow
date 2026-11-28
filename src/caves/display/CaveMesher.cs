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

    /// <summary>One square's mesh: corners and the triangles between them.</summary>
    public sealed record Piece(Vector2I Square, Vector3[] Corners, int[] Triangles);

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
        // The rock wall round the bay at the cave's mouth stands outside every passage.
        float bay = Terrain.CaveBayRadius + 3.4f;
        for (int z = Mathf.FloorToInt((Terrain.CaveBay.Y - bay) / Square); z <= Mathf.FloorToInt((Terrain.CaveBay.Y + bay) / Square); z++)
            for (int x = Mathf.FloorToInt((Terrain.CaveBay.X - bay) / Square); x <= Mathf.FloorToInt((Terrain.CaveBay.X + bay) / Square); x++)
                squares.Add(new Vector2I(x, z));
        return new List<Vector2I>(squares);
    }

    /// <summary>The mesh of one square of ground, or null when no rock surface crosses it. Safe to run on any thread.</summary>
    public static Piece? Build(CaveMap map, Vector2I square) {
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
        if (middle.DistanceTo(Terrain.CaveBay) < Terrain.CaveBayRadius + 3.4f + Square) {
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
        // The walls are drawn up to a broken edge above the passage and left open there.
        var overTop = new List<bool>();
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
                    map.Rock(point, out var near);
                    float wall = near.HalfWidth <= 0 ? CaveMap.OutsideHeight : Mathf.Lerp(CaveMap.WallHeight(near.Ceiling), CaveMap.OutsideHeight, near.Roof);
                    float top = near.Floor.Y + wall + Ragged * CaveNoise.Ground(point.X * .9f, point.Z * .9f, 41);
                    overTop.Add(point.Y > top);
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
        return triangles.Count == 0 ? null : new Piece(square, corners.ToArray(), triangles.ToArray());

        int BoxAt(int x, int y, int z) => cornerOf[(z * (tall - 1) + y) * (wide - 1) + x];

        void Quad(int a, int b, int c, int d, bool rockFirst) {
            if (overTop[a] || overTop[b] || overTop[c] || overTop[d]) return;
            // Godot draws the side whose corners run clockwise.
            if (rockFirst) (b, d) = (d, b);
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
    }
}
