using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Coloured meshes for red deer, with separate parts for their moving necks and jaws.</summary>
internal static class ValleyDeerShape {
    private readonly record struct Ring(Vector3 At, float Width, float Depth);
    private delegate Color Coat(int ring, float around, float above);

    private static readonly Color DeerBack = new("715440"), DeerFlank = new("aa7957"), DeerBelly = new("ac8b71"),
        DeerRump = new("c7ae8e"), DeerMask = new("594c46"), DeerMane = new("534235"), DeerChin = new("b09a84"),
        Nose = new("2d2727"), DeerEar = new("9a7c72"), Eye = new("211b18"),
        Antler = new("755746"), AntlerTip = new("dfc4a5");
    private static readonly StandardMaterial3D Hide = Vertex(Surface.Flat, .92f);
    private static ArrayMesh? deerBody, hindNeck, stagNeck, hindHead, stagHead, deerJaw;
    private static Skin? neckSkin;

    public static (Node3D Head, Node3D Neck, Node3D Jaw, Skeleton3D NeckSkin) Build(Node3D torso, bool antlers) {
        var body = Add(torso, deerBody ??= DeerBody(), Hide, Vector3.Zero);
        // Hind shoulders and neck are lighter, and the head carries no antlers.
        if (!antlers) body.Scale = new Vector3(.87f, .92f, .93f);
        var shoulder = Pivot(torso, new Vector3(0, antlers ? 1.014f : .944f, antlers ? .312f : .287f));
        var skin = new Skeleton3D();
        shoulder.AddChild(skin);
        skin.AddBone("shoulder");
        skin.AddBone("neck");
        skin.SetBoneRest(0, Transform3D.Identity);
        skin.SetBoneRest(1, Transform3D.Identity);
        skin.SetBoneParent(1, 0);
        skin.ResetBonePoses();
        skin.AddChild(new MeshInstance3D {
            Mesh = antlers ? stagNeck ??= DeerNeck(true) : hindNeck ??= DeerNeck(false),
            MaterialOverride = Hide,
            Skin = neckSkin ??= NeckSkin(),
            Skeleton = new NodePath(".."),
        });
        var neck = Pivot(shoulder, Vector3.Zero);
        var head = Pivot(neck, new Vector3(0, antlers ? .492f : .454f, antlers ? .168f : .161f));
        Add(head, antlers ? stagHead ??= DeerHead(true) : hindHead ??= DeerHead(false), Hide, Vector3.Zero);
        var jaw = Pivot(head, new Vector3(0, -.037f, -.037f));
        Add(jaw, deerJaw ??= DeerJaw(), Hide, Vector3.Zero);
        return (head, neck, jaw, skin);
    }

    private static Skin NeckSkin() {
        var skin = new Skin();
        skin.AddBind(0, Transform3D.Identity);
        skin.AddBind(1, Transform3D.Identity);
        return skin;
    }

    private static Ring Section(float z, float y, float width, float depth) => new(new Vector3(0, y, z), width, depth);

    private static ArrayMesh DeerBody() {
        var mesh = Start();
        Tube(mesh, [
            Section(-.705f, .965f, .036f, .104f), Section(-.62f, .957f, .152f, .219f),
            Section(-.46f, .957f, .215f, .28f), Section(-.24f, .968f, .219f, .272f),
            Section(.015f, .954f, .228f, .288f), Section(.255f, .957f, .212f, .325f),
            Section(.393f, .984f, .181f, .277f), Section(.497f, 1.001f, .104f, .184f),
            Section(.562f, 1.015f, .036f, .087f)
        ], 14, static (ring, across, up) => {
            float rump = ring < 3 ? (1 - ring / 3f) * Mathf.SmoothStep(-.4f, .7f, up) *
                Mathf.SmoothStep(.96f, .25f, MathF.Abs(across)) : 0;
            float chest = ring >= 5 ? (ring - 5) / 4f : 0;
            return DeerCoat(up).Lerp(DeerRump, rump).Lerp(DeerMane, chest);
        });
        Tube(mesh, [
            Section(-.612f, 1.014f, .045f, .041f), Section(-.691f, .961f, .039f, .037f),
            Section(-.726f, .895f, .028f, .024f), Section(-.739f, .855f, .004f, .006f)
        ], 7, static (ring, _, up) => ring < 2 ? DeerRump.Lerp(DeerBack, Mathf.SmoothStep(-.2f, .7f, up)) : DeerMask);
        return Finish(mesh);
    }

    private static ArrayMesh DeerNeck(bool stag) {
        var mesh = Start();
        float build = stag ? 1 : .77f;
        Tube(mesh, [
            Section(-.132f, -.185f, .111f * build, .121f * build),
            Section(-.05f, -.042f, .163f * build, .178f * build),
            Section(.011f, .076f, .155f * build, .186f * build),
            Section(.063f, .226f, .118f * build, .147f * build),
            Section(.107f, .359f, .091f * build, .111f * build),
            Section(stag ? .168f : .161f, stag ? .492f : .454f, .067f * build, .078f * build)
        ], 12, (ring, across, front) => {
            float under = Mathf.SmoothStep(.65f, -.32f, front);
            float ruff = stag ? Mathf.SmoothStep(.75f, .1f, MathF.Abs(across)) * (1 - ring * .12f) : .12f;
            return DeerBack.Lerp(DeerChin, under * .56f).Lerp(DeerMane, ruff);
        }, neckWeights: [0, .05f, .31f, .69f, 1, 1]);
        return Finish(mesh);
    }

    private static Color DeerCoat(float up) => DeerFlank.Lerp(DeerBack, Mathf.SmoothStep(.3f, .98f, up))
        .Lerp(DeerBelly, Mathf.SmoothStep(-.43f, -.97f, up));

    private static ArrayMesh DeerHead(bool antlers) {
        var mesh = Start();
        Tube(mesh, [
            Section(-.107f, .001f, .047f, .055f), Section(-.049f, .014f, .085f, .09f),
            Section(.025f, .014f, .078f, .078f), Section(.097f, -.009f, .063f, .057f),
            Section(.177f, -.034f, .048f, .042f), Section(.236f, -.047f, .047f, .03f),
            Section(.253f, -.047f, .041f, .024f)
        ], 12, static (ring, across, up) => ring == 6 ? Nose : ring == 5 ? DeerChin
            : DeerCoat(up).Lerp(DeerMask, Mathf.SmoothStep(.25f, .9f, up)).Lerp(DeerChin, Mathf.SmoothStep(-.15f, -.85f, up) * .65f));
        for (int side = -1; side <= 1; side += 2) {
            Detail(mesh, new(side * .074f, .036f, .037f), .014f, .013f, .015f, Eye);
            Detail(mesh, new(side * .032f, -.043f, .252f), .013f, .009f, .006f, Nose);
            Tube(mesh, [
                new(new(side * .071f, .058f, -.051f), .033f, .023f),
                new(new(side * .121f, .082f, -.063f), .049f, .019f),
                new(new(side * .186f, .121f, -.072f), .044f, .016f),
                new(new(side * .245f, .145f, -.089f), .026f, .009f),
                new(new(side * .276f, .159f, -.113f), .002f, .002f)
            ], 8, static (ring, _, cup) => DeerMask.Lerp(DeerEar, Mathf.SmoothStep(.17f, .99f, cup) * (ring >= 4 ? .25f : .96f)));
            if (antlers) AntlerRack(mesh, side);
        }
        return Finish(mesh);
    }

    private static ArrayMesh DeerJaw() {
        var mesh = Start();
        Tube(mesh, [
            Section(-.03f, -.027f, .035f, .026f), Section(.03f, -.034f, .063f, .039f),
            Section(.115f, -.046f, .052f, .034f), Section(.207f, -.052f, .036f, .018f),
            Section(.276f, -.031f, .024f, .011f)
        ], 10, static (_, _, up) => DeerMask.Lerp(DeerChin, Mathf.SmoothStep(.12f, -.85f, up) * .76f));
        return Finish(mesh);
    }

    internal static readonly Vector3 ImpaleTip = new(.24f, .432f, .082f);

    private static void AntlerRack(SurfaceTool mesh, int side) {
        Vector3 At(float x, float y, float z) => new(side * x, y, z);
        var brow = At(.075f, .139f, -.003f);
        var bez = At(.152f, .216f, -.092f);
        var trez = At(.265f, .292f, -.15f);
        var crown = At(.371f, .396f, -.174f);
        var sweeping = At(.418f, .505f, -.174f);
        Taper(mesh, .034f, At(.052f, .064f, -.035f), brow, bez, trez, crown, sweeping,
            At(.431f, .609f, -.15f), At(.412f, .682f, -.124f));
        Taper(mesh, .023f, brow, At(.099f, .199f, .099f), At(.121f, .286f, .167f), At(.132f, .352f, .178f));
        Taper(mesh, .019f, bez, At(.193f, .28f, -.022f), At(.234f, .374f, .046f), At(ImpaleTip.X, ImpaleTip.Y, ImpaleTip.Z));
        Taper(mesh, .02f, trez, At(.288f, .382f, -.091f), At(.31f, .477f, -.035f), At(.303f, .546f, -.013f));
        Taper(mesh, .018f, crown, At(.378f, .469f, -.237f), At(.366f, .56f, -.27f), At(.353f, .616f, -.269f));
        Taper(mesh, .014f, sweeping, At(.455f, .553f, -.143f), At(.483f, .622f, -.099f), At(.473f, .678f, -.077f));
    }

    private static SurfaceTool Start() {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        return mesh;
    }

    private static ArrayMesh Finish(SurfaceTool mesh) {
        mesh.Index();
        return mesh.Commit();
    }

    /// <summary>A tapering antler beam or tine with a pale tip.</summary>
    private static void Taper(SurfaceTool mesh, float width, params Vector3[] line) {
        var rings = new Ring[line.Length];
        for (int i = 0; i < line.Length; i++) {
            float size = Mathf.Lerp(width, .0015f, (float)i / (line.Length - 1));
            rings[i] = new(line[i], size, size);
        }
        Tube(mesh, rings, 7, (ring, _, _) => Antler.Lerp(AntlerTip, Mathf.SmoothStep(.43f, 1, (float)ring / (rings.Length - 1))));
    }

    private static void Detail(SurfaceTool mesh, Vector3 center, float width, float height, float length, Color color) =>
        Tube(mesh, [new(center - Vector3.Back * length, width * .12f, height * .12f), new(center, width, height),
            new(center + Vector3.Back * length, width * .12f, height * .12f)], 8, (_, _, _) => color);

    /// <summary>A closed skin through ellipses that follow a rising neck or tapering muzzle.</summary>
    private static void Tube(SurfaceTool mesh, Ring[] rings, int sides, Coat coat, float[]? neckWeights = null) {
        var points = new Vector3[rings.Length, sides];
        for (int r = 0; r < rings.Length; r++) {
            var ring = rings[r];
            var after = rings[Math.Min(r + 1, rings.Length - 1)].At;
            var before = rings[Math.Max(0, r - 1)].At;
            var along = (after - before).Normalized();
            var right = (Vector3.Right - along * along.X).Normalized();
            var up = along.Cross(right).Normalized();
            if (up.Y < -.15f || MathF.Abs(up.Y) <= .15f && up.Z > 0) { up = -up; right = -right; }
            for (int j = 0; j < sides; j++) {
                float angle = j * MathF.Tau / sides;
                points[r, j] = ring.At + right * (MathF.Cos(angle) * ring.Width) + up * (MathF.Sin(angle) * ring.Depth);
            }
        }
        var vertices = new (Vector3 At, Vector3 Normal, Color Color, int Ring)[rings.Length, sides];
        int[] bones = [0, 1, 0, 0];
        float[] weights = new float[4];
        for (int r = 0; r < rings.Length; r++)
            for (int j = 0; j < sides; j++) {
                var point = points[r, j];
                var around = points[r, (j + 1) % sides] - points[r, (j + sides - 1) % sides];
                var along = points[Math.Min(r + 1, rings.Length - 1), j] - points[Math.Max(0, r - 1), j];
                var normal = around.Cross(along).Normalized();
                if (normal.Dot(point - rings[r].At) < 0) normal = -normal;
                float angle = j * MathF.Tau / sides;
                vertices[r, j] = (point, normal, coat(r, MathF.Cos(angle), MathF.Sin(angle)), r);
            }
        for (int r = 0; r < rings.Length; r++)
            for (int j = 0; j < sides; j++) {
                int j2 = (j + 1) % sides;
                if (r + 1 < rings.Length) {
                    Triangle(vertices[r, j], vertices[r + 1, j], vertices[r, j2], rings[r].At);
                    Triangle(vertices[r, j2], vertices[r + 1, j], vertices[r + 1, j2], rings[r + 1].At);
                }
                if (r > 0 && r + 1 < rings.Length) continue;
                var normal = (rings[r].At - rings[r == 0 ? 1 : r - 1].At).Normalized();
                Triangle((rings[r].At, normal, coat(r, 0, 0), r), vertices[r, j], vertices[r, j2], rings[r].At - normal);
            }

        void Triangle((Vector3 At, Vector3 Normal, Color Color, int Ring) a, (Vector3 At, Vector3 Normal, Color Color, int Ring) b,
            (Vector3 At, Vector3 Normal, Color Color, int Ring) c, Vector3 inside) {
            if ((b.At - a.At).Cross(c.At - a.At).Dot(a.At - inside) > 0) (b, c) = (c, b);
            Put(a); Put(b); Put(c);
        }

        void Put((Vector3 At, Vector3 Normal, Color Color, int Ring) vertex) {
            mesh.SetNormal(vertex.Normal);
            mesh.SetColor(vertex.Color);
            if (neckWeights != null) {
                float weight = neckWeights[vertex.Ring];
                weights[0] = 1 - weight;
                weights[1] = weight;
                mesh.SetBones(bones);
                mesh.SetWeights(weights);
            }
            mesh.AddVertex(vertex.At);
        }
    }
}
