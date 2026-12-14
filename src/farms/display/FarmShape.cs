using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Cached tilled rows, standing crops and the remains of damaged crops.</summary>
internal static class FarmShape {
    private const float Bed = Farms.HalfSize - .15f, RowEnd = Bed - .05f;
    private const int Rows = 10, PlantsPerRow = 8;
    private static float RowZ(int row) => (row - (Rows - 1) / 2f) * .54f;

    private static ArrayMesh? soil;
    private static readonly ArrayMesh?[,] crops = new ArrayMesh?[3, 3];
    private static readonly ArrayMesh?[,] remains = new ArrayMesh?[3, 3];
    public static Mesh Soil => soil ??= BuildSoil();
    public static Mesh Crop(int stage, int variant) => crops[stage, variant] ??= BuildField(stage, variant);
    public static Mesh Remains(int damage, int variant) => remains[damage, variant] ??= BuildRemains((FarmStage)((int)FarmStage.Dead + damage), variant);
    public static readonly StandardMaterial3D Earth = ModelKit.Scanned(Scan.Soil, 1);
    // Thin plant leaves are deliberately two-sided; solid stems and grain heads share the same cached material.
    public static readonly StandardMaterial3D Foliage = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static SurfaceTool Begin() { var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); return s; }

    /// <summary>Tilled soil drawn as the soil scan is: the ridges are drawn lighter than the furrows and the flat ground around them.</summary>
    private static ArrayMesh BuildSoil() {
        const string ground = "e6e6e6", ridge = "ffffff";
        var s = Begin();
        Quad(s, new(-Bed, .03f, -Bed), new(Bed, .03f, -Bed), new(Bed, .03f, Bed), new(-Bed, .03f, Bed), Vector3.Up, ground);
        foreach (float side in new[] { -Bed, Bed }) {
            Quad(s, new(side, .01f, -Bed), new(side, .03f, -Bed), new(side, .03f, Bed), new(side, .01f, Bed), new(side, 0, 0), ground);
            Quad(s, new(-Bed, .01f, side), new(-Bed, .03f, side), new(Bed, .03f, side), new(Bed, .01f, side), new(0, 0, side), ground);
        }
        for (int row = 0; row < Rows; row++) {
            float z = RowZ(row);
            Vector3[] profile = { new(0, .03f, z - .11f), new(0, .08f, z - .065f), new(0, .08f, z + .065f), new(0, .03f, z + .11f) };
            Vector3 Left(int i) => profile[i] + Vector3.Left * RowEnd;
            Vector3 Right(int i) => profile[i] + Vector3.Right * RowEnd;
            for (int i = 0; i < 3; i++)
                Quad(s, Left(i), Right(i), Right(i + 1), Left(i + 1), Vector3.Up, i == 1 ? ridge : ground);
            Quad(s, Left(0), Left(1), Left(2), Left(3), Vector3.Left, ground);
            Quad(s, Right(0), Right(1), Right(2), Right(3), Vector3.Right, ground);
        }
        s.GenerateTangents();
        return s.Commit();
    }

    private static ArrayMesh BuildField(int stage, int variant) {
        var s = Begin();
        for (int row = 0; row < Rows; row++)
            for (int i = 0; i < PlantsPerRow; i++) {
                int n = row * PlantsPerRow + i;
                var at = new Vector3((i - (PlantsPerRow - 1) / 2f) * .68f + (Thing.Variation(variant, n) - .5f) * .1f, .078f, RowZ(row));
                float turn = n * 2.4f + variant;
                if (stage < 2) {
                    int count = stage == 0 ? 2 : 3;
                    for (int k = 0; k < count; k++) {
                        var direction = Direction(turn + k * 2.3f);
                        float height = stage == 0 ? .15f : .43f + Thing.Variation(variant, n + 70) * .09f;
                        Leaf(s, at, direction, height, stage == 0 ? .04f : .15f, stage == 0 ? .018f : .035f,
                            stage == 0 ? "7fae45" : k == 0 ? "669b38" : "4f8a34");
                    }
                } else {
                    for (int k = 0; k < 2; k++) {
                        float height = .59f + Thing.Variation(variant, n + k * 50) * .1f - k * .045f;
                        var baseAt = at + Direction(turn + k * 3) * .045f;
                        var tip = baseAt + Vector3.Up * height + Direction(turn) * .04f;
                        Stem(s, baseAt, tip);
                        Ear(s, tip, k == 0 ? "e2c25b" : "ceb057");
                        if (k == 0) Leaf(s, baseAt.Lerp(tip, .4f), Direction(turn + 1), .23f, .13f, .022f, "b8a15b");
                    }
                }
            }
        return s.Commit();
    }

    private static ArrayMesh BuildRemains(FarmStage damage, int variant) {
        var s = Begin();
        for (int row = 0; row < Rows; row++)
            for (int i = 0; i < PlantsPerRow; i++) {
                int n = row * PlantsPerRow + i;
                float jitter = Thing.Variation(variant, n);
                float x = (i - (PlantsPerRow - 1) / 2f) * .68f;
                float z = RowZ(row);
                var at = new Vector3(x + (jitter - .5f) * .26f, .085f, z);
                float turn = n * 2.4f + variant;
                var stalk = Direction(turn);
                if (damage == FarmStage.Dead) {
                    Leaf(s, at, stalk, .27f + jitter * .10f, .22f, .043f, "a48357");
                    Leaf(s, at + Vector3.Up * .1f, Direction(turn + 2), .035f, .27f, .033f, "755239");
                } else if (damage == FarmStage.Spoiled) {
                    var tip = at + stalk * (.32f + jitter * .16f) + Vector3.Up * (.20f + jitter * .07f);
                    Stem(s, at, tip, "a38958");
                    Leaf(s, at.Lerp(tip, .55f), Direction(turn + 1), .05f, .20f, .045f, "9b8255");
                    Leaf(s, tip, stalk, .015f, .21f, .058f, "583641");
                } else if (n % 4 != 0) {
                    // Torn plants lie sideways at the loose lips of the churned soil.
                    at.Z += (jitter - .5f) * .45f;
                    at.Y = .12f;
                    Clod(s, at, stalk, .19f + jitter * .11f, .11f);
                    var tip = at + stalk * (.26f + jitter * .21f) + Vector3.Up * .11f;
                    Stem(s, at, tip, "af8d57");
                    Leaf(s, at, -stalk, .045f, .19f, .034f, "cfb07b");
                    Leaf(s, at.Lerp(tip, .45f), Direction(turn + 1.2f), .078f, .27f, .063f, "8d8b45");
                    Leaf(s, tip, stalk, .025f, .19f, .049f, "b59a5d");
                }
            }
        if (damage == FarmStage.Uprooted) Hoofprints(s);
        return s.Commit();
    }

    private static Vector3 Direction(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));

    private static void Clod(SurfaceTool s, Vector3 at, Vector3 direction, float width, float height) {
        var across = direction.Cross(Vector3.Up) * width * .6f;
        var front = at + direction * width;
        var peak = at + Vector3.Up * height;
        Triangle(s, at + across, front, peak, Vector3.Up, "876245");
        Triangle(s, front, at - across, peak, Vector3.Up, "664733");
        Triangle(s, at - across, at - direction * width, peak, Vector3.Up, "987456");
        Triangle(s, at - direction * width, at + across, peak, Vector3.Up, "775238");
    }

    private static void Hoofprints(SurfaceTool s) {
        var forward = new Vector3(.7f, 0, -.71f);
        var across = forward.Cross(Vector3.Up);
        for (int step = 0; step < 10; step++) {
            var at = new Vector3(-2.35f, .092f, 2.35f) + forward * (step * .64f) + across * (step % 2 == 0 ? -.17f : .17f);
            for (int toe = -1; toe <= 1; toe += 2) {
                var center = at + across * (toe * .057f);
                var heel = center - forward * .115f;
                var left = center - across * .044f + forward * .055f;
                var right = center + across * .044f + forward * .055f;
                Quad(s, heel, left, center + forward * .13f, right, Vector3.Up, "3b291e");
                Triangle(s, left, center + forward * .13f + across * .034f, center + forward * .13f, Vector3.Up, "a27a53");
            }
        }
    }

    private static void Leaf(SurfaceTool s, Vector3 at, Vector3 direction, float height, float reach, float width, string tint) {
        var middle = at + Vector3.Up * (height * .65f) + direction * (reach * .3f);
        var tip = at + Vector3.Up * height + direction * reach;
        var across = direction.Cross(Vector3.Up) * width;
        Quad(s, at, middle + across, tip, middle - across, Vector3.Up, tint);
    }

    private static void Stem(SurfaceTool s, Vector3 bottom, Vector3 top, string tint = "d6b354") {
        const float radius = .009f;
        for (int i = 0; i < 3; i++) {
            float a = i * Mathf.Tau / 3, b = (i + 1) * Mathf.Tau / 3;
            var first = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * radius;
            var next = new Vector3(MathF.Cos(b), 0, MathF.Sin(b)) * radius;
            Quad(s, bottom + first, bottom + next, top + next * .6f, top + first * .6f, first + next, tint);
        }
    }

    private static void Ear(SurfaceTool s, Vector3 bottom, string tint) {
        var middle = bottom + Vector3.Up * .075f; var tip = bottom + Vector3.Up * .18f;
        const int sides = 3;
        for (int i = 0; i < sides; i++) {
            float a = i * Mathf.Tau / sides, b = (i + 1) * Mathf.Tau / sides;
            var first = middle + new Vector3(MathF.Cos(a) * .035f, 0, MathF.Sin(a) * .035f);
            var next = middle + new Vector3(MathF.Cos(b) * .035f, 0, MathF.Sin(b) * .035f);
            Triangle(s, bottom, next, first, (first + next) / 2 - middle - Vector3.Up * .02f, tint);
            Triangle(s, first, next, tip, (first + next) / 2 - middle + Vector3.Up * .02f, tint);
        }
    }

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint) {
        Triangle(s, a, b, c, outward, tint); Triangle(s, a, c, d, outward, tint);
    }

    /// <summary>One flat triangle facing <paramref name="outward"/>, with a scan laid flat across the side it faces most.</summary>
    private static void Triangle(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        Vector2 Laid(Vector3 p) => MathF.Abs(normal.Y) > .5f ? new(p.X, p.Z) : MathF.Abs(normal.X) > MathF.Abs(normal.Z) ? new(p.Z, -p.Y) : new(p.X, -p.Y);
        s.SetColor(new Color(tint)); s.SetNormal(normal);
        foreach (var corner in new[] { a, b, c }) { s.SetUV(Laid(corner)); s.AddVertex(corner); }
    }
}
