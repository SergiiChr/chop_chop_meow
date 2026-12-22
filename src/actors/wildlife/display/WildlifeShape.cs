using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Coloured meshes for red deer and boars, with separate parts for their moving heads.</summary>
internal static class WildlifeShape {
    private readonly record struct Ring(Vector3 At, float Width, float Depth);
    private delegate Color Coat(int ring, float around, float above);

    private static readonly Color DeerBack = new("715440"), DeerFlank = new("aa7957"), DeerBelly = new("ac8b71"),
        DeerRump = new("c7ae8e"), DeerMask = new("594c46"), DeerMane = new("534235"), DeerChin = new("b09a84"),
        BoarBack = new("3e302b"), BoarFlank = new("765147"), BoarBelly = new("60504b"), BoarNose = new("776461"),
        Mane = new("2e2926"), Nose = new("2d2727"), DeerEar = new("9a7c72"), BoarEar = new("ad786e"), Eye = new("211b18"),
        Tusk = new("e1cfaa"), Antler = new("755746"), AntlerTip = new("dfc4a5");
    private static readonly StandardMaterial3D Hide = Vertex(Surface.Flat, .92f);
    private static ArrayMesh? deerBody, hindNeck, stagNeck, hindHead, stagHead, deerJaw, boarBody, boarHead;
    private static Skin? neckSkin;

    public static (Node3D Head, Node3D? Neck, Node3D? Jaw, Skeleton3D? NeckSkin) Build(Node3D torso, bool deer, bool antlers) {
        if (!deer) {
            Add(torso, boarBody ??= BoarBody(), Hide, Vector3.Zero);
            var boar = Pivot(torso, new Vector3(0, .586f, .478f));
            Add(boar, boarHead ??= BoarHead(), Hide, Vector3.Zero);
            return (boar, null, null, null);
        }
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

    private static void AntlerRack(SurfaceTool mesh, int side) {
        Vector3 At(float x, float y, float z) => new(side * x, y, z);
        var brow = At(.075f, .139f, -.003f);
        var bez = At(.152f, .216f, -.092f);
        var trez = At(.265f, .292f, -.15f);
        var crown = At(.371f, .396f, -.174f);
        var sweeping = At(.418f, .505f, -.174f);
        Taper(mesh, Antler, .034f, At(.052f, .064f, -.035f), brow, bez, trez, crown, sweeping,
            At(.431f, .609f, -.15f), At(.412f, .682f, -.124f));
        Taper(mesh, Antler, .023f, brow, At(.099f, .199f, .099f), At(.121f, .286f, .167f), At(.132f, .352f, .178f));
        Taper(mesh, Antler, .019f, bez, At(.193f, .28f, -.022f), At(.234f, .374f, .046f), At(.24f, .432f, .082f));
        Taper(mesh, Antler, .02f, trez, At(.288f, .382f, -.091f), At(.31f, .477f, -.035f), At(.303f, .546f, -.013f));
        Taper(mesh, Antler, .018f, crown, At(.378f, .469f, -.237f), At(.366f, .56f, -.27f), At(.353f, .616f, -.269f));
        Taper(mesh, Antler, .014f, sweeping, At(.455f, .553f, -.143f), At(.483f, .622f, -.099f), At(.473f, .678f, -.077f));
    }

    private static ArrayMesh BoarBody() {
        var mesh = Start();
        // The back slopes up to high shoulders. Its bristle crest is raised a little clear of the coat.
        Tube(mesh, [
            Section(-.601f, .525f, .044f, .077f), Section(-.536f, .518f, .141f, .149f),
            Section(-.366f, .535f, .199f, .219f), Section(-.095f, .556f, .216f, .241f),
            Section(.14f, .569f, .229f, .273f), Section(.301f, .59f, .189f, .253f),
            Section(.441f, .581f, .133f, .189f), Section(.538f, .555f, .101f, .133f)
        ], 14, static (_, _, up) => BoarCoat(up));
        Tube(mesh, [
            Section(-.44f, .72f, .007f, .008f), Section(-.26f, .776f, .019f, .026f),
            Section(-.075f, .817f, .026f, .049f), Section(.116f, .865f, .034f, .062f),
            Section(.246f, .871f, .032f, .061f), Section(.374f, .823f, .023f, .033f),
            Section(.452f, .76f, .008f, .009f)
        ], 8, static (_, _, up) => BoarBack.Lerp(Mane, Mathf.SmoothStep(-.22f, .75f, up)));
        Taper(mesh, BoarBack, .018f, new(0, .585f, -.553f), new(.031f, .536f, -.639f),
            new(.071f, .447f, -.675f), new(.07f, .385f, -.663f));
        return Finish(mesh);
    }

    private static Color BoarCoat(float up) => BoarFlank.Lerp(BoarBack, Mathf.SmoothStep(-.07f, .94f, up))
        .Lerp(BoarBelly, Mathf.SmoothStep(-.30f, -.99f, up));

    private static ArrayMesh BoarHead() {
        var mesh = Start();
        Tube(mesh, [
            Section(-.071f, .006f, .12f, .128f), Section(.016f, .016f, .125f, .144f),
            Section(.102f, -.017f, .097f, .115f), Section(.192f, -.058f, .063f, .068f),
            Section(.307f, -.111f, .052f, .044f), Section(.345f, -.115f, .055f, .043f),
            Section(.357f, -.115f, .047f, .035f)
        ], 12, static (ring, _, up) => ring >= 5 ? BoarNose : BoarCoat(up));
        Tube(mesh, [Section(.022f, -.081f, .088f, .045f), Section(.134f, -.111f, .064f, .047f),
            Section(.253f, -.141f, .042f, .023f), Section(.321f, -.144f, .022f, .01f)],
            10, static (_, _, up) => BoarBack.Lerp(BoarBelly, Mathf.SmoothStep(-.2f, -.8f, up)));
        for (int side = -1; side <= 1; side += 2) {
            Detail(mesh, new(side * .098f, .034f, .099f), .014f, .012f, .013f, Eye);
            Detail(mesh, new(side * .024f, -.107f, .357f), .01f, .007f, .004f, Nose);
            Tube(mesh, [
                new(new(side * .077f, .09f, -.026f), .045f, .027f),
                new(new(side * .112f, .151f, -.037f), .031f, .018f),
                new(new(side * .139f, .213f, -.054f), .002f, .002f)
            ], 8, static (_, _, up) => BoarBack.Lerp(BoarEar, Mathf.SmoothStep(.19f, 1, up) * .52f));
            Taper(mesh, Tusk, .021f, new(side * .061f, -.124f, .182f), new(side * .091f, -.116f, .217f),
                new(side * .107f, -.071f, .243f), new(side * .108f, -.042f, .25f));
        }
        return Finish(mesh);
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

    /// <summary>A gently tapering piece such as an antler tine or tusk along its axis.</summary>
    private static void Taper(SurfaceTool mesh, Color color, float width, params Vector3[] line) {
        var rings = new Ring[line.Length];
        for (int i = 0; i < line.Length; i++) {
            float size = Mathf.Lerp(width, .0015f, (float)i / (line.Length - 1));
            rings[i] = new(line[i], size, size);
        }
        Tube(mesh, rings, 7, (ring, _, _) => color == Antler
            ? color.Lerp(AntlerTip, Mathf.SmoothStep(.43f, 1, (float)ring / (rings.Length - 1))) : color);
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
