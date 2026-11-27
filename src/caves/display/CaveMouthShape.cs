using System;
using Godot;

namespace ChopChopMeow;

/// <summary>One lopsided rock face with a hollow opening that bends into the cliff.</summary>
internal static class CaveMouthShape {
    private static readonly StandardMaterial3D Material = ModelKit.Vertex(Surface.Stone, .96f);
    private static readonly Color Face = new("676459"), Inside = new("534b3e"), Deep = new("211d19");
    // The headroom is highest just left of centre, with a ledge that comes forward on the right.
    private static readonly Vector3[] Opening = [
        new(-.92f, -.07f, -.28f), new(-.92f, .22f, -.20f), new(-.84f, .46f, -.05f),
        new(-.76f, .66f, .06f), new(-.65f, .90f, .02f), new(-.51f, 1.14f, .03f),
        new(-.30f, 1.24f, -.08f), new(-.04f, 1.28f, -.14f), new(.18f, 1.23f, -.22f),
        new(.37f, 1.19f, -.31f), new(.52f, 1.09f, -.30f), new(.65f, .91f, -.21f),
        new(.79f, .67f, -.08f), new(.83f, .43f, -.17f), new(.86f, .22f, -.26f), new(.95f, -.07f, -.35f),
    ];
    private static readonly Vector3[] Shoulder = [
        new(-2.37f, -.13f, 1.02f), new(-2.18f, .27f, .62f), new(-2.08f, .52f, .31f),
        new(-1.87f, .81f, .15f), new(-1.73f, 1.14f, .19f), new(-1.47f, 1.40f, .10f),
        new(-1.09f, 1.66f, .06f), new(-.62f, 1.76f, .27f), new(-.19f, 1.95f, .53f),
        new(.35f, 1.91f, .68f), new(.73f, 1.72f, .73f), new(1.14f, 1.61f, .52f),
        new(1.53f, 1.33f, .45f), new(1.87f, .96f, .56f), new(2.12f, .43f, .64f), new(2.35f, -.13f, 1.29f),
    ];
    private static ArrayMesh? surface, section;

    public static Mesh Mesh(bool cutaway) => cutaway ? section ??= Build(true) : surface ??= Build(false);
    public static void AddTo(Node3D root, bool cutaway) => ModelKit.Add(root, Mesh(cutaway), Material, Vector3.Zero);

    /// <summary>The bare path through the surface mouth, where the staged valley view leaves out grass.</summary>
    public static bool FloorAt(Vector2 spot) {
        var from = spot - ValleyCaves.Entrance;
        return Mathf.Abs(from.Dot(Terrain.Seaward)) < .88f && from.Dot(-Terrain.Sideways) is > -.41f and < 2.8f;
    }

    private static ArrayMesh Build(bool cutaway) {
        var mesh = new SurfaceTool();
        mesh.Begin(Godot.Mesh.PrimitiveType.Triangles);
        int last = cutaway ? 10 : Opening.Length - 1;
        for (int i = 0; i < last; i++) {
            int next = i + 1;
            var a = Opening[i]; var b = Opening[next];
            var c = Brow(i); var d = Brow(next);
            var edge = Shoulder[i]; var edgeNext = Shoulder[next];
            Quad(mesh, a, b, d, c, Vector3.Forward, Face, .08f);
            Quad(mesh, c, d, edgeNext, edge, Vector3.Forward, Face, 0);

            var throat = ToDepth(a, .58f, .96f, -.045f);
            var throatNext = ToDepth(b, .58f, .96f, -.045f);
            var intoCave = new Vector3(-(a.X + b.X) * .5f, .52f - (a.Y + b.Y) * .5f, 0);
            Quad(mesh, a, throat, throatNext, b, intoCave, Inside, .04f);

            if (cutaway) {
                var cut = new Vector3(edge.X, edge.Y * .95f, .73f);
                var cutNext = new Vector3(edgeNext.X, edgeNext.Y * .95f, .73f);
                Quad(mesh, edge, edgeNext, cutNext, cut, Vector3.Up + intoCave * -.6f, Face, .09f);
                continue;
            }

            var middle = ToDepth(a, 1.42f, .92f, -.12f);
            var middleNext = ToDepth(b, 1.42f, .92f, -.12f);
            var end = ToDepth(a, 2.76f, .82f, -.37f);
            var endNext = ToDepth(b, 2.76f, .82f, -.37f);
            Quad(mesh, throat, middle, middleNext, throatNext, intoCave, Inside, .23f);
            Quad(mesh, middle, end, endNext, middleNext, intoCave, Inside, .55f);
            Triangle(mesh, end, endNext, new Vector3(-.41f, .50f, 3.24f), Vector3.Forward, Deep, 0);

            var side = new Vector3(Shoulder[i].X + Shoulder[next].X, 1.6f, 0);
            var flank = Flank(i); var flankNext = Flank(next);
            Quad(mesh, edge, edgeNext, flankNext, flank, side, Face, .05f);
            Quad(mesh, flank, flankNext, Buried(flankNext), Buried(flank), side, Face, .18f);
        }
        if (!cutaway) {
            Quad(mesh, new Vector3(-.88f, .014f, -.20f), new Vector3(.90f, .014f, -.23f),
                new Vector3(.61f, .026f, 1.37f), new Vector3(-.98f, .025f, 1.37f), Vector3.Up, Inside, .24f);
            Quad(mesh, new Vector3(-.98f, .025f, 1.37f), new Vector3(.61f, .026f, 1.37f),
                new Vector3(.40f, .067f, 2.77f), new Vector3(-1.07f, .068f, 2.77f), Vector3.Up, Deep, .08f);
        }
        return mesh.Commit();
    }

    private static Vector3 Brow(int i) {
        var at = Opening[i].Lerp(Shoulder[i], .62f);
        float ledge = .17f + .16f * Mathf.Sin(i * 1.83f + .65f);
        return at with { Z = at.Z - ledge };
    }

    private static Vector3 Flank(int i) {
        var edge = Shoulder[i];
        return new Vector3(edge.X * 1.13f - .11f, edge.Y <= 0 ? -.10f : edge.Y * 1.10f + .10f * Mathf.Sin(i * 1.67f),
            2.17f + .23f * Mathf.Cos(i * .86f));
    }

    private static Vector3 Buried(Vector3 flank) {
        const float root = 5.35f;
        float x = flank.X * 1.09f;
        var ground = ValleyCaves.Entrance + Terrain.Seaward * x - Terrain.Sideways * root;
        return new Vector3(x, Math.Min(flank.Y * 1.06f, MountainShape.Surface(ground) - .42f), root);
    }

    private static Vector3 ToDepth(Vector3 at, float z, float scale, float bend) => new(at.X * scale + bend, at.Y * scale, z);

    private static void Quad(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Color tint, float shade) {
        Triangle(mesh, a, b, c, outwards, tint, shade);
        Triangle(mesh, a, c, d, outwards, tint, shade);
    }

    private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 outwards, Color tint, float shade) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outwards) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetNormal(normal);
        Add(a); Add(b); Add(c);
        void Add(Vector3 at) {
            float grain = .08f * Mathf.Sin(at.X * 11 + at.Y * 17 + at.Z * 9);
            mesh.SetColor(tint.Darkened(shade).Lerp(shade > .20f ? Deep : new Color("8b806e"), .12f + grain));
            mesh.AddVertex(at);
        }
    }
}
