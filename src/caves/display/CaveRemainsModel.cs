using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The skeleton, loose bones or skull resting on a cave floor, each in one coloured mesh.</summary>
internal static class CaveRemainsModel {
    private static readonly Color Bone = new("c7b89a"), Joint = new("a99a7c"), Teeth = new("e1d1b2"), Hollow = new("342b23");
    private static readonly StandardMaterial3D Material = ModelKit.Vertex(Surface.Flat, .91f);
    private static readonly ArrayMesh?[] Meshes = new ArrayMesh[3];

    public static Node3D Build(CaveRemains remains) {
        var model = new Node3D { Name = remains.ToString() };
        ModelKit.Add(model, Meshes[(int)remains] ??= Make(remains), Material, Vector3.Zero);
        return model;
    }

    private static ArrayMesh Make(CaveRemains remains) {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        switch (remains) {
            case CaveRemains.Skeleton: Skeleton(mesh); break;
            case CaveRemains.Bones: Bones(mesh); break;
            case CaveRemains.Skull: Skull(mesh, new Transform3D(Basis.Identity, Vector3.Zero)); break;
        }
        return mesh.Commit();
    }

    private static void Skeleton(SurfaceTool mesh) {
        Skull(mesh, new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), new Vector3(.018f, .106f, -.56f)));
        for (int i = 0; i < 9; i++) {
            float z = .10f - i * .066f;
            Oval(mesh, new Vector3(.012f * Mathf.Sin(i * .45f), .045f + i * .005f, z),
                new Vector3(.033f, .026f, .038f), i % 2 == 0 ? Joint : Bone);
        }
        for (int i = 0; i < 3; i++)
            Oval(mesh, new Vector3(.012f, .074f, -.458f - i * .041f),
                new Vector3(.024f, .025f, .026f), i == 1 ? Bone : Joint);
        for (int side = -1; side <= 1; side += 2) {
            Oval(mesh, new Vector3(side * .077f, .063f, .127f), new Vector3(.077f, .059f, .074f), Bone);
            for (int i = 0; i < 6; i++) {
                float z = -.405f + .067f * i, spread = .118f + .010f * i;
                Tube(mesh,
                    [new(.02f * side, .08f, z), new(side * spread, .10f, z + .019f),
                    new(side * spread * .87f, .174f, z + .048f), new(.014f * side, .183f, z + .061f)],
                    [.015f, .012f, .011f, .009f], Bone);
            }
            var shoulder = new Vector3(side * .146f, .115f, -.355f);
            var elbow = new Vector3(side * .258f, .045f, -.105f + side * .035f);
            var wrist = new Vector3(side * .268f, .03f, .142f + side * .024f);
            Stem(mesh, shoulder, elbow, .028f);
            Stem(mesh, elbow, wrist, .017f);
            Stem(mesh, elbow + Vector3.Right * (side * .025f), wrist + Vector3.Right * (side * .021f), .014f);
            Oval(mesh, wrist + new Vector3(side * .008f, -.007f, .035f), new Vector3(.027f, .015f, .047f), Joint);
            var hip = new Vector3(side * .105f, .063f, .168f);
            var knee = new Vector3(side * .175f, .065f, .49f - side * .019f);
            var ankle = new Vector3(side * .223f, .035f, .827f - side * .027f);
            Stem(mesh, hip, knee, .039f);
            Stem(mesh, knee, ankle, .028f);
            Stem(mesh, knee + Vector3.Right * (side * .037f), ankle + Vector3.Right * (side * .025f), .015f);
            Oval(mesh, ankle + new Vector3(side * .005f, -.009f, .040f), new Vector3(.036f, .020f, .071f), Joint);
        }
        Stem(mesh, new Vector3(0, .183f, -.355f), new Vector3(0, .183f, -.08f), .015f);
    }

    private static void Bones(SurfaceTool mesh) {
        Stem(mesh, new Vector3(-.30f, .036f, -.073f), new Vector3(.10f, .035f, .078f), .032f);
        Stem(mesh, new Vector3(-.041f, .075f, -.170f), new Vector3(.275f, .028f, .102f), .025f);
        Stem(mesh, new Vector3(.142f, .028f, -.184f), new Vector3(.275f, .029f, -.073f), .022f);
        Stem(mesh, new Vector3(-.23f, .025f, .174f), new Vector3(-.075f, .025f, .216f), .018f);
        Oval(mesh, new Vector3(.131f, .026f, .187f), new Vector3(.037f, .022f, .029f), Joint);
    }

    private static void Skull(SurfaceTool mesh, Transform3D place) {
        void Part(Vector3 center, Vector3 radii, Color color, int sides = 8, int layers = 5) =>
            Oval(mesh, center, radii, color, sides, layers, place);
        Part(new Vector3(0, .109f, -.021f), new Vector3(.088f, .101f, .097f), Bone, 10);
        Part(new Vector3(0, .064f, .045f), new Vector3(.072f, .046f, .046f), Bone);
        for (int side = -1; side <= 1; side += 2) {
            Part(new Vector3(side * .042f, .112f, .065f), new Vector3(.034f, .027f, .024f), Joint);
            Part(new Vector3(side * .039f, .113f, .084f), new Vector3(.024f, .018f, .006f), Hollow);
            Stem(mesh, place * new Vector3(side * .067f, .072f, .022f),
                place * new Vector3(side * .049f, .034f, .071f), .018f);
        }
        Part(new Vector3(0, .078f, .088f), new Vector3(.013f, .016f, .005f), Hollow, 5, 3);
        Part(new Vector3(0, .028f, .066f), new Vector3(.055f, .020f, .034f), Joint);
        for (int tooth = -2; tooth <= 2; tooth++) {
            float arc = .104f - Mathf.Abs(tooth) * .003f;
            Part(new Vector3(tooth * .015f, .048f, arc), new Vector3(.006f, .012f, .005f), Teeth, 4, 3);
        }
    }

    /// <summary>A shaft swelling at its ends where it used to meet a joint.</summary>
    private static void Stem(SurfaceTool mesh, Vector3 start, Vector3 end, float radius) =>
        Tube(mesh, [start, start.Lerp(end, .12f), start.Lerp(end, .88f), end],
            [radius * .78f, radius, radius * .59f, radius * .86f], Bone);

    private static void Tube(SurfaceTool mesh, ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radii, Color color) {
        const int sides = 6;
        Span<Vector3> rings = stackalloc Vector3[path.Length * sides];
        for (int i = 0; i < path.Length; i++) {
            var axis = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(0, i - 1)]).Normalized();
            var across = (Mathf.Abs(axis.Y) > .9f ? Vector3.Right : Vector3.Up).Cross(axis).Normalized();
            var other = axis.Cross(across);
            for (int j = 0; j < sides; j++) {
                float angle = j * Mathf.Tau / sides;
                rings[i * sides + j] = path[i] + (across * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * radii[i];
            }
        }
        Bands(mesh, rings, path, sides, color);
        for (int j = 0; j < sides; j++) {
            int next = (j + 1) % sides, last = (path.Length - 1) * sides;
            Face(mesh, path[0], rings[j], rings[next], path[0] - path[1], color);
            Face(mesh, path[^1], rings[last + j], rings[last + next], path[^1] - path[^2], color);
        }
    }

    private static void Oval(SurfaceTool mesh, Vector3 center, Vector3 radii, Color color, int sides = 8, int layers = 4,
        Transform3D? transform = null) {
        var place = transform ?? Transform3D.Identity;
        Span<Vector3> rings = stackalloc Vector3[(layers + 1) * sides];
        Span<Vector3> centers = stackalloc Vector3[layers + 1];
        for (int i = 0; i <= layers; i++) {
            float pitch = i * Mathf.Pi / layers, y = Mathf.Cos(pitch) * radii.Y;
            float outline = i == 0 || i == layers ? 0 : Mathf.Sin(pitch);
            centers[i] = place * center;
            for (int j = 0; j < sides; j++) {
                float yaw = j * Mathf.Tau / sides;
                rings[i * sides + j] = place * (center + new Vector3(
                    outline * Mathf.Cos(yaw) * radii.X, y, outline * Mathf.Sin(yaw) * radii.Z));
            }
        }
        Bands(mesh, rings, centers, sides, color);
    }

    private static void Bands(SurfaceTool mesh, ReadOnlySpan<Vector3> rings, ReadOnlySpan<Vector3> centers, int sides, Color color) {
        for (int i = 1; i < centers.Length; i++) {
            int before = (i - 1) * sides, at = i * sides;
            for (int j = 0; j < sides; j++) {
                int next = (j + 1) % sides;
                var a = rings[before + j]; var b = rings[before + next]; var c = rings[at + next]; var d = rings[at + j];
                var outwards = (a + b + c + d) * .25f - (centers[i - 1] + centers[i]) * .5f;
                Color tint = (i + j) % 3 == 0 ? color.Darkened(.08f) : color;
                Face(mesh, a, b, c, outwards, tint);
                Face(mesh, a, c, d, outwards, tint);
            }
        }
    }

    private static void Face(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 outwards, Color color) {
        var normal = (c - a).Cross(b - a);
        if (normal.LengthSquared() < 1e-13f) return;
        if (normal.Dot(outwards) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetColor(color); mesh.SetNormal(normal.Normalized());
        mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
    }
}
