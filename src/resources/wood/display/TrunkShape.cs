using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The trunk of a felled tree, cut out of that tree's own model, so the wood that lies there is the wood that came down.
/// The crown's twigs are left off and its branches are broken short.
/// Sizes and points are in the tree's model, before it is scaled.
/// </summary>
internal sealed class TrunkShape {
    /// <summary>How far past the bark a broken branch still reaches.</summary>
    private const float StubReach = .11f;
    private const float SliceStep = .12f;
    /// <summary>How near the bark wood has to come to belong to the trunk.</summary>
    private const float OnBark = .015f;

    /// <summary>The middle of the trunk and its radius at one height.</summary>
    internal readonly record struct Ring(Vector3 Middle, float Radius);

    /// <summary>The middle line of the trunk, from the cut up to where its crown broke off.</summary>
    internal readonly Ring[] Line;
    private readonly List<Corner> barkCorners = new(), endCorners = new();
    private Mesh? bark, ends;
    internal Mesh Bark => bark ??= Built(barkCorners);
    internal Mesh Ends => ends ??= Built(endCorners);
    internal float Length => Line[^1].Middle.Y - Line[0].Middle.Y;

    private readonly struct Corner(Vector3 at, Vector3 normal, Vector2 uv) {
        internal readonly Vector3 At = at, Normal = normal;
        internal readonly Vector2 Uv = uv;
        internal Corner Toward(Corner other, float share) =>
            new(At.Lerp(other.At, share), Normal.Lerp(other.Normal, share).Normalized(), Uv.Lerp(other.Uv, share));
    }

    /// <summary>Reads the tree's model and cuts the trunk out of it in the background, which takes longer than a frame has.</summary>
    /// <param name="wood">The mesh of the tree's trunk and branches.</param>
    /// <param name="foot">The middle and radius of the trunk at the cut, which is <paramref name="cut"/> high.</param>
    /// <param name="from">The height at which the mesh starts: on some trees a stem carries it down to the ground.</param>
    /// <param name="length">How much of the trunk is kept, or all of it where it is shorter.</param>
    internal static Task<TrunkShape> Cut(Mesh wood, (Vector2 Center, float Radius) foot, float cut, float from, float length) {
        // Reading a mesh has to wait for the renderer, so only the sums are left to the background.
        var surfaces = new (Vector3[] At, Vector3[] Normal, Vector2[] Uv, int[] Order)[wood.GetSurfaceCount()];
        for (int surface = 0; surface < surfaces.Length; surface++) {
            var arrays = wood.SurfaceGetArrays(surface);
            surfaces[surface] = (arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(),
                arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array(), arrays[(int)Mesh.ArrayType.Index].AsInt32Array());
        }
        float top = Math.Min(cut + length, wood.GetAabb().End.Y * .94f);
        return Task.Run(() => new TrunkShape(Corners(surfaces), foot, cut, from, top));
    }

    private TrunkShape(Corner[] corners, (Vector2 Center, float Radius) foot, float cut, float from, float top) {
        Line = Follow(corners, new Ring(new Vector3(foot.Center.X, cut, foot.Center.Y), foot.Radius), Math.Max(cut, from), top);
        top = Line[^1].Middle.Y;

        var broken = new List<(Vector3, Vector3)>();
        var sawn = new List<(Vector3, Vector3)>();
        var pieces = new List<Corner>();
        var piece = new List<Corner>(); var kept = new List<Corner>();
        for (int i = 0; i < corners.Length; i += 3) {
            var (a, b, c) = (corners[i].At, corners[i + 1].At, corners[i + 2].At);
            if (a.Y >= top && b.Y >= top && c.Y >= top || OffBark(a) > StubReach && OffBark(b) > StubReach && OffBark(c) > StubReach) continue;
            piece.Clear(); piece.Add(corners[i]); piece.Add(corners[i + 1]); piece.Add(corners[i + 2]);
            Clip(piece, kept, broken, at => StubReach - OffBark(at));
            Clip(kept, piece, sawn, at => top - at.Y);
            for (int corner = 2; corner < piece.Count; corner++) { pieces.Add(piece[0]); pieces.Add(piece[corner - 1]); pieces.Add(piece[corner]); }
        }
        // A twig that only passes close by is not part of the trunk, and neither is its broken end.
        var parts = new Joints();
        var points = pieces.ConvertAll(corner => parts.Point(corner.At));
        for (int i = 0; i < pieces.Count; i += 3) { parts.Join(points[i], points[i + 1]); parts.Join(points[i], points[i + 2]); }
        var trunk = new HashSet<int>();
        for (int i = 0; i < pieces.Count; i++) if (OffBark(pieces[i].At) < OnBark) trunk.Add(parts.Of(points[i]));
        for (int i = 0; i < pieces.Count; i++) if (trunk.Contains(parts.Of(points[i]))) barkCorners.Add(pieces[i]);
        broken.RemoveAll(edge => !trunk.Contains(parts.Of(parts.Point(edge.Item1))));
        broken.RemoveAll(edge => edge.Item1.Y > top || edge.Item2.Y > top);
        foreach (var loop in Loops(broken)) Close(endCorners, loop);
        foreach (var loop in Loops(sawn)) Close(endCorners, loop);
        var butt = new List<(Vector3, Vector3)>();
        const int sides = 12;
        for (int side = 0; side < sides; side++) butt.Add((Rim(side), Rim(side + 1)));
        Close(endCorners, butt);

        Vector3 Rim(int side) => Line[0].Middle + Vector3.Right.Rotated(Vector3.Up, side * Mathf.Tau / sides) * Line[0].Radius;
    }

    private static Corner[] Corners((Vector3[] At, Vector3[] Normal, Vector2[] Uv, int[] Order)[] surfaces) {
        var corners = new List<Corner>();
        foreach (var (at, normal, uv, order) in surfaces) {
            int count = order.Length > 0 ? order.Length : at.Length;
            for (int i = 0; i < count; i++) {
                int point = order.Length > 0 ? order[i] : i;
                corners.Add(new(at[point], normal[point], uv[point]));
            }
        }
        return corners.ToArray();
    }

    /// <summary>
    /// Follows the trunk up from its foot, at each fork along the thickest limb that carries it on to the <paramref name="top"/>,
    /// or as high as any limb goes.
    /// </summary>
    private static Ring[] Follow(Corner[] corners, Ring foot, float from, float top) {
        var heights = new List<float>();
        for (float y = from + .03f; ; y = Math.Min(y + SliceStep, top)) {
            heights.Add(y);
            if (y >= top) break;
        }
        var edges = heights.ConvertAll(_ => new List<(Vector3, Vector3)>());
        for (int i = 0; i < corners.Length; i += 3) {
            var (a, b, c) = (corners[i].At, corners[i + 1].At, corners[i + 2].At);
            float low = Math.Min(a.Y, Math.Min(b.Y, c.Y)), high = Math.Max(a.Y, Math.Max(b.Y, c.Y));
            for (int slice = Math.Max(0, (int)((low - heights[0]) / SliceStep) - 1); slice < heights.Count && heights[slice] <= high; slice++)
                Slice(a, b, c, heights[slice], edges[slice]);
        }
        var slices = edges.ConvertAll(slice => Loops(slice).ConvertAll(Round));
        var line = new List<Ring> { foot };
        Ring[] longest = [foot];
        var shut = new HashSet<(int, int)>();
        Climb(0);
        // Where branches leave it the cut through the trunk is wider than the trunk.
        for (int i = 1; i < longest.Length; i++) longest[i] = longest[i] with { Radius = Math.Min(longest[i].Radius, longest[i - 1].Radius) };
        return longest;

        bool Climb(int height) {
            if (line.Count > longest.Length) longest = line.ToArray();
            if (height == slices.Count) return true;
            var below = line[^1];
            var limbs = new List<(float Carries, int Limb)>();
            for (int limb = 0; limb < slices[height].Count; limb++) {
                var ring = slices[height][limb];
                float off = ring.Middle.DistanceTo(below.Middle with { Y = ring.Middle.Y });
                // A thick limb a little to the side carries the trunk on rather than a twig straight above.
                if (off <= (height == 0 ? foot.Radius + ring.Radius : SliceStep * 1.3f) + .05f) limbs.Add((ring.Radius * 3 - off, limb));
            }
            limbs.Sort((a, b) => b.Carries.CompareTo(a.Carries));
            foreach (var (_, limb) in limbs) {
                if (shut.Contains((height, limb))) continue;
                line.Add(slices[height][limb]);
                if (Climb(height + 1)) return true;
                line.RemoveAt(line.Count - 1);
                shut.Add((height, limb));
            }
            return false;
        }
    }

    private static Ring Round(List<(Vector3 A, Vector3 B)> loop) {
        var middle = Vector3.Zero; float around = 0;
        foreach (var (a, b) in loop) { float length = a.DistanceTo(b); middle += (a + b) * .5f * length; around += length; }
        middle /= Math.Max(around, .0001f);
        return new(middle, around / Mathf.Tau);
    }

    private static void Slice(Vector3 a, Vector3 b, Vector3 c, float y, List<(Vector3, Vector3)> edges) {
        Vector3? first = null;
        Cross(a, b); Cross(b, c); Cross(c, a);

        void Cross(Vector3 from, Vector3 to) {
            if (from.Y < y == to.Y < y) return;
            var at = from.Lerp(to, (y - from.Y) / (to.Y - from.Y));
            if (first is { } other) edges.Add((other, at)); else first = at;
        }
    }

    /// <summary>How far outside the bark of the trunk a point lies.</summary>
    private float OffBark(Vector3 at) {
        int above = 1;
        while (above < Line.Length - 1 && Line[above].Middle.Y < at.Y) above++;
        var (low, high) = (Line[above - 1], Line[above]);
        float share = Mathf.Clamp((at.Y - low.Middle.Y) / Math.Max(high.Middle.Y - low.Middle.Y, .0001f), 0, 1);
        var middle = low.Middle.Lerp(high.Middle, share);
        return new Vector2(at.X - middle.X, at.Z - middle.Z).Length() - Mathf.Lerp(low.Radius, high.Radius, share);
    }

    /// <summary>Keeps the part of a flat piece where <paramref name="inside"/> is above zero, and notes the edge it was cut along.</summary>
    private static void Clip(List<Corner> piece, List<Corner> kept, List<(Vector3, Vector3)> cuts, Func<Vector3, float> inside) {
        kept.Clear();
        Vector3? first = null;
        for (int i = 0; i < piece.Count; i++) {
            var (from, to) = (piece[i], piece[(i + 1) % piece.Count]);
            float a = inside(from.At), b = inside(to.At);
            if (a >= 0) kept.Add(from);
            if (a >= 0 == b >= 0) continue;
            var edge = from.Toward(to, a / (a - b));
            kept.Add(edge);
            if (first is { } other) cuts.Add((other, edge.At)); else first = edge.At;
        }
    }

    /// <summary>Sorts edges into the separate outlines they make.</summary>
    private static List<List<(Vector3 A, Vector3 B)>> Loops(List<(Vector3 A, Vector3 B)> edges) {
        var joints = new Joints();
        foreach (var (a, b) in edges) joints.Join(joints.Point(a), joints.Point(b));
        var loops = new Dictionary<int, List<(Vector3, Vector3)>>();
        foreach (var edge in edges) {
            int root = joints.Of(joints.Point(edge.A));
            if (!loops.TryGetValue(root, out var loop)) loops[root] = loop = new();
            loop.Add(edge);
        }
        return new(loops.Values);
    }

    /// <summary>Tells which points hang together, two that lie within half a millimetre counting as one.</summary>
    private sealed class Joints {
        private readonly Dictionary<Vector3I, int> points = new();
        private readonly List<int> parent = new();

        internal void Join(int a, int b) => parent[Of(a)] = Of(b);

        internal int Point(Vector3 at) {
            var key = new Vector3I(Mathf.RoundToInt(at.X * 2000), Mathf.RoundToInt(at.Y * 2000), Mathf.RoundToInt(at.Z * 2000));
            if (!points.TryGetValue(key, out int id)) {
                parent.Add(parent.Count);
                points[key] = id = parent.Count - 1;
            }
            return id;
        }

        /// <summary>The same number for all points that hang together.</summary>
        internal int Of(int id) {
            while (parent[id] != id) id = parent[id] = parent[parent[id]];
            return id;
        }
    }

    /// <summary>Covers an open end with bare wood, seen from both sides.</summary>
    private static void Close(List<Corner> mesh, List<(Vector3 A, Vector3 B)> loop) {
        var middle = Round(loop).Middle;
        foreach (var (a, b) in loop) {
            var normal = (b - middle).Cross(a - middle).Normalized();
            if (normal == Vector3.Zero) continue;
            Face(middle, a, b, normal); Face(middle, b, a, -normal);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 normal) {
            foreach (var at in (ReadOnlySpan<Vector3>)[a, b, c]) mesh.Add(new(at, normal, new(at.X, at.Z)));
        }
    }

    private static ArrayMesh Built(List<Corner> corners) {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners.ConvertAll(corner => corner.At).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = corners.ConvertAll(corner => corner.Normal).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = corners.ConvertAll(corner => corner.Uv).ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
