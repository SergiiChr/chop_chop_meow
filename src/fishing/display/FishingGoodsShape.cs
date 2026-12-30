using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The fish, worm and coiled replacement line for item icons and piles.</summary>
internal static class FishingGoodsShape {
    internal static readonly Vector3 FishMouth = new(-.305f, 0, 0);

    internal static Node3D Fish(bool cooked = false) {
        var root = new Node3D();
        var scales = cooked ? Mat(FishPreparation.CookedColor, .75f) : Mat("738e86", .4f, .15f);
        var fin = Mat(cooked ? "794e36" : "839780", .6f);
        Sphere(root, .14f, Vector3.Zero, scales, new(2.2f, .8f, .55f), segments: 12);
        Cylinder(root, .05f, .022f, .17f, new(.26f, .005f, 0), scales, Vector3.Back * -90, 8);
        Box(root, new(.13f, .081f, .026f), new(.368f, .041f, 0), fin, Vector3.Back * 31);
        Box(root, new(.13f, .081f, .026f), new(.368f, -.041f, 0), fin, Vector3.Back * -31);
        Box(root, new(.17f, .08f, .028f), new(.03f, .101f, 0), fin, Vector3.Back * -14);
        foreach (int side in new[] { -1, 1 }) {
            Sphere(root, .022f, new(-.213f, .019f, side * .057f), Mat("eac86c"), segments: 6);
            Sphere(root, .011f, new(-.216f, .021f, side * .073f), Mat("252b27"), segments: 6);
            Box(root, new(.12f, .055f, .021f), new(-.038f, -.032f, side * .073f), fin, Vector3.Back * -30);
        }
        return root;
    }

    internal static Node3D Worm(bool detailed = true) {
        var root = new Node3D();
        var body = Mat("a86762", .45f);
        var band = Mat("c68d77", .5f);
        const int segments = 12;
        const float radius = .026f;
        static Vector3 Point(int i) {
            float x = i * .031f - .186f;
            return new(x, radius, .062f * MathF.Sin(x * 20));
        }
        var from = Point(0);
        Sphere(root, radius, from, body, segments: 6);
        int stride = detailed ? 1 : 3;
        for (int i = stride; i <= segments; i += stride) {
            var to = Point(i);
            var between = to - from;
            var material = i is 4 or 5 ? band : body;
            var section = Cylinder(root, radius, radius, between.Length(), (from + to) / 2, material, sides: 6);
            section.Quaternion = new Quaternion(Vector3.Up, between.Normalized());
            Sphere(root, radius, to, material, segments: 6);
            from = to;
        }
        return root;
    }

    internal static Node3D Line(bool detailed = true) {
        var root = new Node3D();
        var hemp = Mat("b8ba87", .8f);
        Torus(root, .084f, .121f, new(0, .028f, 0), hemp);
        if (detailed) Torus(root, .052f, .087f, new(.002f, .024f, 0), hemp);
        Cylinder(root, .012f, .011f, .19f, new(.098f, .02f, .084f), hemp, new(90, 30, 0), 6);
        return root;
    }
}
