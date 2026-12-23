using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Coloured meshes for a slim deer and a heavier boar, each with its head attached at the neck.</summary>
internal static class BadlandsWildlifeShape {
    private readonly record struct Ring(Vector3 At, float Width, float Depth);
    private delegate Color Coat(int ring, float around, float above);

    private static readonly Color DeerBack = new("73523b"), DeerFlank = new("ad7849"), DeerBelly = new("e2bd87"),
        DeerRump = new("ebe0c7"), DeerMask = new("604636"), BoarBack = new("3e302b"), BoarFlank = new("765147"),
        BoarBelly = new("60504b"), BoarNose = new("776461"), Mane = new("2e2926"), Nose = new("2d2727"),
        Ear = new("ad786e"), Eye = new("211b18"), Tusk = new("e1cfaa"), Antler = new("bfa47b");
    private static readonly StandardMaterial3D Hide = Vertex(Surface.Flat, .92f);
    private static ArrayMesh? deerBody, doeHead, buckHead, boarBody, boarHead;
    internal static readonly Vector3 BoarSnout = new(0, -.145f, .35f);

    public static Node3D Build(Node3D torso, bool deer, bool antlers) {
        var body = deer ? deerBody ??= DeerBody() : boarBody ??= BoarBody();
        Add(torso, body, Hide, Vector3.Zero);
        var head = Pivot(torso, deer ? new Vector3(0, 1.319f, .536f) : new Vector3(0, .586f, .478f));
        var headMesh = deer ? antlers ? buckHead ??= DeerHead(true) : doeHead ??= DeerHead(false)
            : boarHead ??= BoarHead();
        Add(head, headMesh, Hide, Vector3.Zero);
        return head;
    }

    private static Ring Section(float z, float y, float width, float depth) => new(new Vector3(0, y, z), width, depth);

    private static ArrayMesh DeerBody() {
        var mesh = Start();
        // The neck lifts from the shoulder through the top of the last few sections.
        Tube(mesh, [
            Section(-.605f, .874f, .026f, .074f), Section(-.55f, .877f, .131f, .154f),
            Section(-.432f, .886f, .174f, .214f), Section(-.24f, .881f, .165f, .213f),
            Section(-.02f, .863f, .153f, .205f), Section(.211f, .884f, .17f, .224f),
            Section(.344f, .911f, .142f, .222f), Section(.457f, .975f, .108f, .169f),
            Section(.494f, 1.091f, .084f, .113f), Section(.511f, 1.212f, .066f, .089f),
            Section(.535f, 1.322f, .055f, .066f)
        ], 14, static (ring, across, up) => {
            float white = ring < 3 ? (1 - ring / 3f) * Mathf.SmoothStep(.48f, .9f, up) *
                Mathf.SmoothStep(1, .25f, MathF.Abs(across)) : 0;
            return DeerCoat(up).Lerp(DeerRump, white);
        });
        Tube(mesh, [
            Section(-.535f, .953f, .042f, .041f), Section(-.602f, .91f, .047f, .038f),
            Section(-.65f, .859f, .033f, .029f), Section(-.67f, .818f, .006f, .009f)
        ], 7, static (ring, _, up) => ring < 2 ? DeerRump.Lerp(DeerBack, Mathf.SmoothStep(-.2f, .7f, up)) : DeerMask);
        return Finish(mesh);
    }

    private static Color DeerCoat(float up) => DeerFlank.Lerp(DeerBack, Mathf.SmoothStep(.13f, .93f, up))
        .Lerp(DeerBelly, Mathf.SmoothStep(-.37f, -.95f, up));

    private static ArrayMesh DeerHead(bool antlers) {
        var mesh = Start();
        Tube(mesh, [
            Section(-.091f, .007f, .037f, .052f), Section(-.039f, .024f, .065f, .074f),
            Section(.032f, .021f, .067f, .067f), Section(.119f, -.017f, .048f, .049f),
            Section(.204f, -.049f, .031f, .032f), Section(.241f, -.045f, .029f, .019f)
        ], 12, static (ring, across, up) => ring == 5 ? Nose
            : DeerCoat(up).Lerp(DeerMask, Mathf.SmoothStep(.45f, .95f, up) *
                Mathf.SmoothStep(.8f, .12f, MathF.Abs(across))));
        for (int side = -1; side <= 1; side += 2) {
            var eye = new Vector3(side * .064f, .042f, .036f);
            Detail(mesh, eye, .014f, .011f, .012f, Eye);
            // Broad leaf-shaped ears, with the pink cup on the side the animal faces.
            Tube(mesh, [
                new(new(side * .043f, .055f, -.041f), .028f, .017f),
                new(new(side * .11f, .107f, -.064f), .041f, .019f),
                new(new(side * .167f, .166f, -.089f), .032f, .016f),
                new(new(side * .213f, .218f, -.101f), .002f, .002f)
            ], 8, static (_, _, up) => DeerBack.Lerp(Ear, Mathf.SmoothStep(.35f, 1, up)));
            if (!antlers) continue;
            var baseOfBeam = new Vector3(side * .043f, .08f, -.005f);
            var fork = new Vector3(side * .136f, .315f, -.098f);
            var outsideFork = new Vector3(side * .235f, .392f, -.137f);
            Taper(mesh, Antler, .019f, baseOfBeam, new(side * .079f, .199f, -.042f), fork, outsideFork,
                new(side * .301f, .534f, -.16f));
            Taper(mesh, Antler, .013f, fork, new(side * .154f, .425f, -.043f), new(side * .179f, .546f, -.003f));
            Taper(mesh, Antler, .009f, outsideFork, new(side * .258f, .47f, -.083f), new(side * .282f, .519f, -.038f));
            Taper(mesh, Antler, .01f, new(side * .081f, .201f, -.044f), new(side * .093f, .271f, .026f),
                new(side * .102f, .32f, .068f));
        }
        return Finish(mesh);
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
            ], 8, static (_, _, up) => BoarBack.Lerp(Ear, Mathf.SmoothStep(.19f, 1, up) * .52f));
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
        Tube(mesh, rings, 7, (_, _, _) => color);
    }

    private static void Detail(SurfaceTool mesh, Vector3 center, float width, float height, float length, Color color) =>
        Tube(mesh, [new(center - Vector3.Back * length, width * .12f, height * .12f), new(center, width, height),
            new(center + Vector3.Back * length, width * .12f, height * .12f)], 8, (_, _, _) => color);

    /// <summary>A closed skin through ellipses that follow a rising neck or tapering muzzle.</summary>
    private static void Tube(SurfaceTool mesh, Ring[] rings, int sides, Coat coat) {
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
        var vertices = new (Vector3 At, Vector3 Normal, Color Color)[rings.Length, sides];
        for (int r = 0; r < rings.Length; r++)
            for (int j = 0; j < sides; j++) {
                var point = points[r, j];
                var around = points[r, (j + 1) % sides] - points[r, (j + sides - 1) % sides];
                var along = points[Math.Min(r + 1, rings.Length - 1), j] - points[Math.Max(0, r - 1), j];
                var normal = around.Cross(along).Normalized();
                if (normal.Dot(point - rings[r].At) < 0) normal = -normal;
                float angle = j * MathF.Tau / sides;
                vertices[r, j] = (point, normal, coat(r, MathF.Cos(angle), MathF.Sin(angle)));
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
                Triangle((rings[r].At, normal, coat(r, 0, 0)), vertices[r, j], vertices[r, j2], rings[r].At - normal);
            }

        void Triangle((Vector3 At, Vector3 Normal, Color Color) a, (Vector3 At, Vector3 Normal, Color Color) b,
            (Vector3 At, Vector3 Normal, Color Color) c, Vector3 inside) {
            if ((b.At - a.At).Cross(c.At - a.At).Dot(a.At - inside) > 0) (b, c) = (c, b);
            Put(a); Put(b); Put(c);
        }

        void Put((Vector3 At, Vector3 Normal, Color Color) vertex) {
            mesh.SetNormal(vertex.Normal);
            mesh.SetColor(vertex.Color);
            mesh.AddVertex(vertex.At);
        }
    }
}
