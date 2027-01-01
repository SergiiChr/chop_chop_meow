using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Cached tilled rows, standing crops and the remains of damaged crops.</summary>
internal static class FarmShape {
    private const float Bed = Farms.HalfSize - .15f, RowEnd = Bed - .05f;
    private const float FirstHoofprint = 2.73f, HoofprintHeel = .122f;
    internal const float HoofprintTrailLength = FirstHoofprint + HoofprintHeel;
    private const int Rows = 10, PlantsPerRow = 8;
    private static float RowZ(int row) => (row - (Rows - 1) / 2f) * .54f;

    private static ArrayMesh? soil, churnedSoil, hoofprints;
    private static readonly ArrayMesh?[,] fields = new ArrayMesh?[Farms.RipeCotton - 1, 3];
    public static Mesh Soil => soil ??= BuildSoil();
    public static Mesh ChurnedSoil => churnedSoil ??= BuildChurnedSoil();
    public static Mesh Hoofprints => hoofprints ??= BuildHoofprints();
    public static Mesh Field(int look, int variant) => fields[look - 2, variant] ??= look switch {
        >= Farms.CottonShoot => CottonField(look, variant),
        >= Farms.FirstRemainsLook => BuildRemains((FarmStage)((int)FarmStage.Dead + look - Farms.FirstRemainsLook), variant),
        _ => BuildField(look - 2, variant)
    };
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

    /// <summary>Broad leaves on branching stems, with pale cotton bolls above the leaves at harvest.</summary>
    private static ArrayMesh CottonField(int look, int variant) {
        var s = Begin();
        bool young = look == Farms.CottonShoot, ripe = look == Farms.RipeCotton;
        for (int row = 0; row < Rows; row += 2)
            for (int i = 0; i < 6; i++) {
                int n = row * 6 + i;
                float turn = variant + n * 2.4f, height = young ? .13f : (ripe ? .68f : .43f) + .07f * Thing.Variation(variant, n);
                var root = new Vector3((i - 2.5f) * .9f, .078f, RowZ(row + i % 2));
                var tip = root + Vector3.Up * height + Direction(turn) * (height * .1f);
                Stem(s, root, tip, ripe ? "956237" : "799747");
                for (int k = 0; k < (young ? 3 : 7); k++) {
                    var at = root.Lerp(tip, .26f + k * .1f);
                    Leaf(s, at, Direction(turn + k * 2.4f), young ? .055f : .12f, young ? .14f : .34f,
                        young ? .065f : .155f, k % 2 == 0 ? "639342" : "397748");
                }
                if (!ripe) continue;
                CottonBoll(s, tip, turn);
                for (int side = 0; side < 2; side++) {
                    var branch = Direction(turn + side * 2.8f);
                    var end = root.Lerp(tip, .64f + side * .15f) + branch * .235f;
                    Stem(s, root.Lerp(tip, .4f + side * .15f), end, "956237");
                    CottonBoll(s, end, turn + side);
                }
            }
        return s.Commit();
    }

    private static void CottonBoll(SurfaceTool s, Vector3 at, float turn) {
        var center = at + Vector3.Up * .074f;
        const int sides = 6;
        for (int i = 0; i < sides; i++) {
            var a = Direction(turn + i * Mathf.Tau / sides);
            var b = Direction(turn + (i + 1) * Mathf.Tau / sides);
            var first = center + a * .115f;
            var next = center + b * .115f;
            Triangle(s, at, first, next, a + b + Vector3.Down, "d4bf9e");
            Triangle(s, first, next, center + Vector3.Up * .095f, a + b + Vector3.Up, i % 2 == 0 ? "fff9e5" : "ecebe0");
        }
    }

    private static ArrayMesh BuildChurnedSoil() {
        var s = Begin();
        const float ground = .037f;
        Quad(s, new(-Bed, ground, -Bed), new(Bed, ground, -Bed), new(Bed, ground, Bed), new(-Bed, ground, Bed), Vector3.Up, "a8947d");
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < PlantsPerRow; column++) {
                int n = row * PlantsPerRow + column;
                float across = Thing.Variation(0, n), along = Thing.Variation(1, n);
                var center = new Vector3((column - (PlantsPerRow - 1) / 2f) * .68f + (across - .5f) * .33f, ground, RowZ(row) + (along - .5f) * .4f);
                Clod(s, center, Direction(n * 2.4f), .15f + across * .18f, .035f + along * .11f, "dfc7a9", "a8947d");
            }
        s.GenerateTangents();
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
                    var tip = at + stalk * (.26f + jitter * .21f) + Vector3.Up * .11f;
                    Stem(s, at, tip, "af8d57");
                    Leaf(s, at, -stalk, .045f, .19f, .034f, "cfb07b");
                    Leaf(s, at.Lerp(tip, .45f), Direction(turn + 1.2f), .078f, .27f, .063f, "8d8b45");
                    Leaf(s, tip, stalk, .025f, .19f, .049f, "b59a5d");
                }
            }
        return s.Commit();
    }

    private static Vector3 Direction(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));

    private static void Clod(SurfaceTool s, Vector3 at, Vector3 direction, float width, float height, string lip, string shade) {
        var across = direction.Cross(Vector3.Up) * width * .6f;
        var front = at + direction * width;
        var peak = at + Vector3.Up * height;
        Triangle(s, at + across, front, peak, Vector3.Up, lip);
        Triangle(s, front, at - across, peak, Vector3.Up, shade);
        Triangle(s, at - across, at - direction * width, peak, Vector3.Up, lip);
        Triangle(s, at - direction * width, at + across, peak, Vector3.Up, shade);
    }

    private static ArrayMesh BuildHoofprints() {
        var s = Begin();
        var forward = Vector3.Right;
        var across = Vector3.Back;
        for (int step = 0; step < 7; step++) {
            var at = new Vector3(-FirstHoofprint + step * .44f, .052f, (step % 2 == 0 ? -.20f : .20f) + Thing.Variation(2, step) * .07f);
            for (int toe = -1; toe <= 1; toe += 2) {
                var center = at + across * (toe * .068f);
                var heel = center - forward * HoofprintHeel;
                var left = center - across * .056f + forward * .042f;
                var right = center + across * .056f + forward * .042f;
                var tip = center + forward * .148f;
                Quad(s, heel, left, tip, right, Vector3.Up, "b28d63");
                var inset = Vector3.Up * .002f;
                Quad(s, heel.Lerp(center, .20f) + inset, left.Lerp(center, .32f) + inset,
                    tip.Lerp(center, .20f) + inset, right.Lerp(center, .32f) + inset, Vector3.Up, "3c271c");
            }
        }
        return s.Commit();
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
