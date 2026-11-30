using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The posed skeletons, loose bones and skull resting on a cave floor, each in one coloured mesh.</summary>
internal static class CaveRemainsModel {
    private static readonly Color Bone = new("c7b89a"), Joint = new("a99a7c"), Teeth = new("e1d1b2"), Hollow = new("342b23");
    private static readonly StandardMaterial3D Material = ModelKit.Vertex(Surface.Flat, .91f);
    private static readonly ArrayMesh?[] Meshes = new ArrayMesh[4];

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
            case CaveRemains.CurledSkeleton: CurledSkeleton(mesh); break;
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

    private static void CurledSkeleton(SurfaceTool mesh) {
        Vector3[] spine = [
            new(.006f, .103f, .265f), new(-.06f, .109f, .233f), new(-.119f, .119f, .19f),
            new(-.173f, .129f, .136f), new(-.207f, .137f, .076f), new(-.219f, .139f, .009f),
            new(-.211f, .139f, -.057f), new(-.188f, .137f, -.117f), new(-.148f, .134f, -.171f),
            new(-.093f, .124f, -.217f), new(-.043f, .112f, -.256f),
        ];
        for (int i = 0; i < spine.Length; i++)
            Oval(mesh, spine[i], new Vector3(.031f, .027f, .038f), i % 2 == 0 ? Joint : Bone);
        var skull = new Basis(Vector3.Up, .92f) * new Basis(Vector3.Back, Mathf.Pi / 2);
        Skull(mesh, new Transform3D(skull, new Vector3(.114f, .089f, -.399f)));
        Stem(mesh, spine[^1], new Vector3(.012f, .103f, -.298f), .022f);

        // In a side-lying body the breastbone stays above the floor while the lower ribs take weight.
        for (int i = 0; i < 6; i++) {
            var back = spine[i + 3];
            float width = .19f + .025f * Mathf.Sin(i * Mathf.Pi / 5);
            for (int side = -1; side <= 1; side += 2) {
                Tube(mesh, [back, back + new Vector3(width * .31f, side * .099f, .011f),
                    back + new Vector3(width * .76f, side * .087f, .028f), back + new Vector3(width, 0, .045f)],
                    [.015f, .013f, .011f, .008f], Bone);
            }
        }
        Stem(mesh, new Vector3(.025f, .134f, -.135f), new Vector3(.034f, .138f, .039f), .016f);

        Oval(mesh, new Vector3(-.007f, .067f, .264f), new Vector3(.080f, .056f, .072f), Bone);
        Oval(mesh, new Vector3(.023f, .155f, .251f), new Vector3(.078f, .044f, .064f), Joint);
        // The higher leg and arm are offset from the lower ones so both folded outlines are visible.
        FoldLeg(new Vector3(.023f, .065f, .272f), new Vector3(.278f, .044f, .015f), new Vector3(.215f, .036f, .341f));
        FoldLeg(new Vector3(.050f, .162f, .259f), new Vector3(.319f, .127f, -.016f), new Vector3(.271f, .124f, .299f));
        FoldArm(new Vector3(-.094f, .092f, -.163f), new Vector3(.131f, .040f, .012f), new Vector3(.176f, .043f, -.223f));
        FoldArm(new Vector3(-.090f, .214f, -.167f), new Vector3(.133f, .202f, .012f), new Vector3(.199f, .138f, -.216f));

        void FoldLeg(Vector3 hip, Vector3 knee, Vector3 ankle) {
            Stem(mesh, hip, knee, .037f);
            Oval(mesh, knee, new Vector3(.035f, .039f, .031f), Joint);
            Stem(mesh, knee, ankle, .026f);
            Stem(mesh, knee - Vector3.Right * .031f, ankle - Vector3.Right * .024f, .014f);
            Oval(mesh, ankle + new Vector3(-.049f, 0, .019f), new Vector3(.068f, .020f, .029f), Joint);
        }
        void FoldArm(Vector3 shoulder, Vector3 elbow, Vector3 wrist) {
            Stem(mesh, shoulder, elbow, .025f);
            Stem(mesh, elbow, wrist, .017f);
            Stem(mesh, elbow + Vector3.Right * .023f, wrist + Vector3.Right * .017f, .013f);
            Oval(mesh, wrist + new Vector3(-.011f, 0, -.035f), new Vector3(.029f, .014f, .047f), Joint);
        }
    }

    private static void Bones(SurfaceTool mesh) {
        LongBone(new Vector3(-.30f, .035f, -.073f), new Vector3(.13f, .032f, .087f), .018f, .023f, large: true);
        LongBone(new Vector3(-.19f, .029f, .112f), new Vector3(.26f, .029f, .188f), .014f, -.012f, large: false);
        // The bowed upper shaft crosses the two wider bones lying on the ground.
        LongBone(new Vector3(-.016f, .070f, -.164f), new Vector3(.061f, .048f, .235f), .012f, .014f, large: false);
        Tube(mesh, [new(.142f, .022f, -.188f), new(.164f, .024f, -.150f),
            new(.223f, .022f, -.114f), new(.267f, .021f, -.091f)], [.016f, .014f, .012f, .012f], Bone);
        Oval(mesh, new Vector3(-.196f, .025f, -.168f), new Vector3(.032f, .023f, .026f), Joint, 7, 4);

        void LongBone(Vector3 from, Vector3 to, float shaft, float bend, bool large) {
            var axis = (to - from).Normalized();
            var across = Vector3.Up.Cross(axis).Normalized();
            var upright = axis.Cross(across);
            var basis = new Basis(across, upright, axis);
            float thickness = large ? .031f : shaft * 1.55f;
            Tube(mesh, [from, Line(.13f), Line(.28f), Line(.52f), Line(.77f), Line(.90f), to],
                [thickness * .82f, shaft * 1.21f, shaft, shaft * .89f, shaft, shaft * 1.28f, thickness * .83f], Bone);
            if (large) {
                // The rounded hip joint sits off the line of the shaft, opposite the shoulder of the bone.
                JointAt(from + across * .027f + axis * -.010f, new Vector3(.026f, .029f, .025f), Joint);
                JointAt(from - across * .013f + axis * .021f, new Vector3(.023f, .027f, .033f), Bone);
                JointAt(to - across * .016f, new Vector3(.020f, .026f, .029f), Joint);
                JointAt(to + across * .016f + axis * -.008f, new Vector3(.018f, .025f, .023f), Bone);
            } else {
                JointAt(from - across * .006f - axis * .003f, new Vector3(thickness, thickness * .93f, thickness * .88f), Joint);
                JointAt(to + across * .009f, new Vector3(thickness * .79f, thickness * .84f, thickness * 1.09f), Bone);
            }

            Vector3 Line(float t) => from.Lerp(to, t) + across * (bend * Mathf.Sin(t * Mathf.Pi));
            void JointAt(Vector3 centre, Vector3 radii, Color tint) =>
                Oval(mesh, Vector3.Zero, radii, tint, 8, 4, new Transform3D(basis, centre));
        }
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
