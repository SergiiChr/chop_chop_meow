using System;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>A low crown over a crooked trunk and exposed roots that arch down into the shore.</summary>
internal static class MangroveShape {
    private const string Folder = "res://assets/models/tree3d/";
    public const float TrunkRadius = .23f;
    public const float CutHeight = 1.07f;
    private const float CutRadius = .205f;
    private const int Sides = 8;

    private static readonly (float Width, float Height, float Lean)[] Silhouettes = [
        (1, 1, .23f), (.86f, 1.08f, -.29f), (1.12f, .92f, .43f),
    ];
    private static readonly (float Yaw, float Height, float Reach, float Rise)[] Boughs = [
        (.19f, .83f, 1.42f, .71f), (1.25f, .58f, 1.26f, .53f), (2.24f, .77f, 1.21f, .67f),
        (3.39f, .55f, 1.46f, .65f), (4.48f, .86f, 1.24f, .53f), (5.55f, .65f, 1.35f, .66f),
    ];
    private sealed record Shape(Mesh Trunk, Mesh Leaves, Mesh Roots, Mesh Cut, Vector3[] Wood, Vector3[] RootFaces, float Top);
    private static readonly Shape?[] shapes = new Shape?[NatureShape.Variants];
    private static StandardMaterial3D? bark;
    private static ShaderMaterial? foliage;
    internal static StandardMaterial3D Bark => bark ??= new StandardMaterial3D {
        AlbedoTexture = GD.Load<Texture2D>(Folder + "bark.svg"),
        AlbedoColor = new Color("dae0d8"),
        Roughness = .95f,
    };

    public static Mesh Add(Node3D parent, int variant) {
        var shape = For(variant);
        if (foliage == null) {
            foliage = new ShaderMaterial { Shader = Tree3DShape.Foliage };
            foliage.SetShaderParameter("albedo_texture", GD.Load<Texture2D>(Folder + "broadleaf.svg"));
            foliage.SetShaderParameter("albedo", new Color("d5eace"));
        }
        ModelKit.Add(parent, shape.Trunk, Bark, Vector3.Zero);
        ModelKit.Add(parent, shape.Leaves, foliage, Vector3.Zero);
        ModelKit.Add(parent, shape.Cut, ModelKit.Wood("b59264", .95f), Vector3.Up * (2 * CutHeight), new Vector3(180, 0, 0));
        return shape.Leaves;
    }

    /// <summary>Roots spread as the tree grows, while their height keeps the cut within reach of an axe.</summary>
    public static Vector3 RootsScale(float scale) => new(scale, Math.Min(scale, 1), scale);

    public static MeshInstance3D AddRoots(Node3D parent, int variant, float scale = 1) =>
        ModelKit.Add(parent, For(variant).Roots, Bark, Vector3.Zero, scale: RootsScale(scale));

    public static MeshInstance3D AddStump(Node3D parent, int variant, float scale) {
        var roots = AddRoots(parent, variant, scale);
        ModelKit.Add(parent, For(variant).Cut, ModelKit.Wood("b59264", .95f), Vector3.Zero, scale: roots.Scale);
        return roots;
    }

    /// <summary>The foot of the upper trunk where it meets the roots, in the tree model's frame.</summary>
    public static (Vector2 Center, float Radius) Foot => (Vector2.Zero, CutRadius);

    /// <summary>The lowest <paramref name="length"/> of the upper trunk as it lies cut, in the tree model's size.</summary>
    internal static Task<TrunkShape> Trunk(int variant, float length) => TrunkShape.Cut(For(variant).Trunk, Foot, CutHeight, CutHeight, length);

    /// <summary>The wood that comes down with the crown, and the height of the top of its leaves.</summary>
    public static (Vector3[] Wood, float Top) Outline(int variant) => (For(variant).Wood, For(variant).Top);

    /// <summary>Distance along the pointer's ray to the first root it touches.</summary>
    public static float? PickRoots(int variant, Transform3D place, Vector3 origin, Vector3 ray) {
        var into = place.AffineInverse();
        origin = into * origin;
        ray = into.Basis * ray;
        var shape = For(variant);
        if (!WorldView.RayBox(origin, ray, shape.Roots.GetAabb(), out _)) return null;
        float first = float.MaxValue;
        var faces = shape.RootFaces;
        for (int vertex = 0; vertex < faces.Length; vertex += 3)
            if (NatureShape.Hit(origin, ray, faces[vertex], faces[vertex + 1], faces[vertex + 2]) is float hit && hit < first) first = hit;
        return first < float.MaxValue ? first : null;
    }

    private static Shape For(int variant) => shapes[variant] ??= Build(variant);

    private static Shape Build(int variant) {
        using var trunk = new SurfaceTool(); trunk.Begin(Mesh.PrimitiveType.Triangles);
        using var leaves = new SurfaceTool(); leaves.Begin(Mesh.PrimitiveType.Triangles);
        using var rootedBase = new SurfaceTool(); rootedBase.Begin(Mesh.PrimitiveType.Triangles);
        using var cut = new SurfaceTool(); cut.Begin(Mesh.PrimitiveType.Triangles);
        var (width, height, lean) = Silhouettes[variant];
        var rng = new Random(9137 + variant);
        var waist = new Vector3(-lean * .18f, .46f, .025f);
        var cutAt = new Vector3(0, CutHeight, 0);
        var shoulder = new Vector3(lean * .63f, 1.81f * height, -.10f);
        var fork = new Vector3(lean, 2.56f * height, -.13f);
        var tip = new Vector3(lean * .78f, 3.53f * height, .11f);
        Tube(trunk, [cutAt, cutAt + Vector3.Up * .16f, shoulder, fork, tip], [CutRadius, .202f, .175f, .121f, .027f]);
        Tube(rootedBase, [Vector3.Zero, waist, cutAt - Vector3.Up * .16f, cutAt], [TrunkRadius, .22f, .21f, CutRadius]);
        Cap(cut, cutAt, Vector3.Up, CutRadius);

        for (int i = 0; i < 7; i++) Root(rootedBase, rng, i, waist, cutAt);
        foreach (var (yaw, branchHeight, reach, rise) in Boughs) {
            var direction = Across(yaw + (rng.NextSingle() - .5f) * .27f);
            var start = cutAt.Lerp(fork, branchHeight);
            var elbow = start + direction * (reach * width * .52f) + Vector3.Up * (rise * .38f);
            var end = start + direction * (reach * width) + Vector3.Up * rise;
            var twig = elbow.Lerp(end, .65f) + direction.Cross(Vector3.Up) * .36f + Vector3.Up * .24f;
            Tube(trunk, [start, elbow, end], [.117f, .075f, .018f]);
            Tube(trunk, [elbow, elbow.Lerp(twig, .56f), twig], [.053f, .037f, .012f]);
            Crown(leaves, rng, end + Vector3.Up * .15f, new Vector3(.72f, .56f, .65f), 52);
            Crown(leaves, rng, twig + Vector3.Up * .16f, new Vector3(.40f, .34f, .39f), 14);
        }
        Crown(leaves, rng, tip, new Vector3(.77f, .58f, .69f), 65);

        var trunkMesh = trunk.Commit();
        var leafMesh = leaves.Commit();
        var wood = trunkMesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var rootsMesh = rootedBase.Commit();
        var rootFaces = rootsMesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        return new Shape(trunkMesh, leafMesh, rootsMesh, cut.Commit(), wood, rootFaces, leafMesh.GetAabb().End.Y);
    }

    /// <summary>One crooked arch with a tapered foot buried to meet the ground on either side of a sloping shore.</summary>
    private static void Root(SurfaceTool mesh, Random rng, int i, Vector3 waist, Vector3 cutAt) {
        float angle = i * Mathf.Tau / 7 + (rng.NextSingle() - .5f) * .48f;
        var outward = Across(angle);
        var crooked = outward.Cross(Vector3.Up) * ((rng.NextSingle() - .5f) * .33f);
        float reach = Mathf.Lerp(.86f, 1.49f, rng.NextSingle());
        float radius = Mathf.Lerp(.095f, .146f, rng.NextSingle());
        var start = waist.Lerp(cutAt, .36f + rng.NextSingle() * .6f);
        var shoulder = start + outward * (reach * .38f) + crooked * .75f - Vector3.Up * .075f;
        var elbow = outward * (reach * .65f) + crooked + Vector3.Up * (start.Y * .66f);
        var shin = outward * (reach * .85f) + crooked * .6f + Vector3.Up * .18f;
        var foot = outward * reach + crooked * .4f - Vector3.Up * .32f;
        Tube(mesh, [start, shoulder, elbow, shin, foot], [radius, radius * .9f, radius * .72f, radius * .54f, radius * .48f]);
        if (i % 3 == 0) {
            var side = Across(angle + .32f) * (reach * .91f);
            Tube(mesh, [elbow, side + Vector3.Up * .18f, side + outward * .17f - Vector3.Up * .29f], [.065f, .049f, .034f]);
        }
    }

    private static void Crown(SurfaceTool mesh, Random rng, Vector3 middle, Vector3 radii, int cards) {
        for (int i = 0; i < cards;) {
            var offset = new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1);
            if (offset.LengthSquared() > 1) continue;
            var center = middle + offset * radii;
            float size = Mathf.Lerp(.25f, .43f, rng.NextSingle());
            var axis = Across(rng.NextSingle() * Mathf.Tau);
            var up = Vector3.Up.Rotated(axis, (rng.NextSingle() - .5f) * 2.6f);
            var normal = axis.Cross(up);
            var across = axis * size;
            up *= size;
            var a = center - across + up;
            var b = center + across + up;
            var c = center + across - up;
            var d = center - across - up;
            Vertex(mesh, a, normal, 0, 0); Vertex(mesh, b, normal, 1, 0); Vertex(mesh, c, normal, 1, 1);
            Vertex(mesh, a, normal, 0, 0); Vertex(mesh, c, normal, 1, 1); Vertex(mesh, d, normal, 0, 1);
            i++;
        }
    }

    /// <summary>Joins rings along a branch, keeping the grain aligned with its length.</summary>
    private static void Tube(SurfaceTool mesh, ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radii) {
        Span<Vector3> normals = stackalloc Vector3[path.Length * Sides];
        for (int i = 0; i < path.Length; i++) {
            var axis = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(0, i - 1)]).Normalized();
            for (int side = 0; side < Sides; side++) normals[i * Sides + side] = RingNormal(axis, side);
        }
        float before = 0;
        for (int i = 1; i < path.Length; i++) {
            float length = before + path[i].DistanceTo(path[i - 1]);
            for (int side = 0; side < Sides; side++) {
                int next = (side + 1) % Sides;
                float fromU = side / (float)Sides, toU = (side + 1) / (float)Sides;
                var a = normals[(i - 1) * Sides + side]; var b = normals[(i - 1) * Sides + next];
                var c = normals[i * Sides + next]; var d = normals[i * Sides + side];
                Vertex(mesh, path[i - 1] + a * radii[i - 1], a, fromU, before);
                Vertex(mesh, path[i] + c * radii[i], c, toU, length);
                Vertex(mesh, path[i - 1] + b * radii[i - 1], b, toU, before);
                Vertex(mesh, path[i - 1] + a * radii[i - 1], a, fromU, before);
                Vertex(mesh, path[i] + d * radii[i], d, fromU, length);
                Vertex(mesh, path[i] + c * radii[i], c, toU, length);
            }
            before = length;
        }
    }

    private static void Cap(SurfaceTool mesh, Vector3 center, Vector3 axis, float radius) {
        for (int side = 0; side < Sides; side++) {
            var a = RingNormal(axis, side);
            var b = RingNormal(axis, side + 1);
            Vertex(mesh, center, axis, .5f, .5f);
            Vertex(mesh, center + b * radius, axis, .5f + b.X * .5f, .5f + b.Z * .5f);
            Vertex(mesh, center + a * radius, axis, .5f + a.X * .5f, .5f + a.Z * .5f);
        }
    }

    private static Vector3 RingNormal(Vector3 axis, int side) {
        var across = Vector3.Right.Cross(axis).Normalized();
        float yaw = side * Mathf.Tau / Sides;
        return across * Mathf.Cos(yaw) + axis.Cross(across) * Mathf.Sin(yaw);
    }

    private static Vector3 Across(float yaw) => new(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));

    private static void Vertex(SurfaceTool mesh, Vector3 at, Vector3 normal, float u, float v) {
        mesh.SetNormal(normal);
        mesh.SetUV(new Vector2(u, v));
        mesh.AddVertex(at);
    }
}
