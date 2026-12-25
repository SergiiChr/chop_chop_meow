using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>An owl facing local +Z, with two joints in each wing and feet that reach forward as it comes down.</summary>
internal sealed class OwlModel {
    private static readonly Material Back = Mat("856245"), Coverts = Mat("aa8056"), FlightFeathers = Mat("6f503b");
    private static readonly Material Breast = Mat("cbb392"), Face = Mat("e2cdb0"), Brow = Mat("9c7757");
    private static readonly Material Iris = Mat("ad7935"), Dark = Mat("27201b"), Foot = Mat("997451");
    private readonly Node3D[] wings = new Node3D[2], tips = new Node3D[2], feet = new Node3D[2];
    public Node3D Root { get; } = new();

    public OwlModel() {
        Sphere(Root, 1, new Vector3(0, 0, -.04f), Back, new(.145f, .145f, .235f), 12);
        Sphere(Root, 1, new Vector3(0, -.068f, .045f), Breast, new(.13f, .10f, .175f));
        Sphere(Root, 1, new Vector3(0, .077f, .134f), Back, new(.147f, .116f, .111f), 12);
        Cylinder(Root, .021f, .004f, .064f, new Vector3(0, .023f, .252f), Dark, new Vector3(-123, 0, 0), 8);

        for (int i = 0; i < 2; i++) {
            int side = i == 0 ? -1 : 1;
            Sphere(Root, 1, new Vector3(side * .063f, .068f, .207f), Brow, new(.081f, .087f, .045f));
            Sphere(Root, 1, new Vector3(side * .059f, .063f, .227f), Face, new(.072f, .074f, .035f));
            Sphere(Root, 1, new Vector3(side * .061f, .082f, .255f), Dark, new(.033f, .029f, .014f), 8);
            Sphere(Root, 1, new Vector3(side * .058f, .082f, .268f), Iris, new(.022f, .020f, .008f), 8);
            Sphere(Root, 1, new Vector3(side * .057f, .082f, .275f), Dark, new(.012f, .013f, .005f), 8);

            var wing = wings[i] = Pivot(Root, new Vector3(side * .105f, .039f, .061f));
            Sphere(wing, 1, new Vector3(side * .153f, 0, -.061f), Coverts, new(.203f, .034f, .132f));
            for (int j = 0; j < 4; j++)
                Feather(wing, new Vector3(side * (.048f + j * .069f), -.003f, -.048f),
                    new Vector3(side * (.067f + j * .064f), -.012f, -.237f + j * .009f), .047f, j % 2 == 0 ? Back : FlightFeathers);

            var tip = tips[i] = Pivot(wing, new Vector3(side * .285f, 0, .006f));
            Sphere(tip, 1, new Vector3(side * .126f, 0, -.023f), Back, new(.161f, .024f, .094f));
            for (int j = 0; j < 5; j++) {
                Feather(tip, new Vector3(side * (.012f + j * .03f), -.007f, -.082f + j * .049f),
                    new Vector3(side * (.104f + j * .060f), -.017f, -.245f + j * .053f), .043f, j % 2 == 0 ? FlightFeathers : Back);
            }

            var foot = feet[i] = Pivot(Root, new Vector3(side * .069f, -.101f, -.038f));
            Limb(foot, .019f, .13f, Vector3.Zero, Foot);
            for (int toe = -1; toe <= 1; toe++) {
                var baseAt = new Vector3(toe * .014f, -.113f, .023f);
                Feather(foot, baseAt, baseAt + new Vector3(toe * .016f, -.005f, .039f), .009f, Foot);
                Sphere(foot, 1, baseAt + new Vector3(toe * .016f, -.01f, .044f), Dark, new(.007f, .009f, .012f), 8);
            }
        }
        for (int i = -1; i <= 1; i++)
            Feather(Root, new Vector3(i * .021f, .016f, -.16f), new Vector3(i * .079f, -.012f, -.392f + Math.Abs(i) * .014f), .054f, FlightFeathers);
    }

    private static void Feather(Node3D parent, Vector3 from, Vector3 to, float width, Material color) {
        var span = to - from;
        var feather = Sphere(parent, 1, (from + to) / 2, color, new(width, .012f, span.Length() / 2 + .012f), 8);
        feather.Rotation = new Vector3(-MathF.Atan2(span.Y, new Vector2(span.X, span.Z).Length()), MathF.Atan2(span.X, span.Z), 0);
    }

    public void Pose(float age, float height, float climbing) {
        float reach = 1 - Mathf.SmoothStep(.35f, 1.1f, height);
        float flap = age * MathF.Tau * 4.6f;
        for (int i = 0; i < wings.Length; i++) {
            int side = i == 0 ? -1 : 1;
            wings[i].Rotation = new Vector3(0, side * (.37f * (1 - reach) * (1 - climbing)),
                side * (MathF.Sin(flap) * Mathf.Lerp(.045f, .62f, climbing) + .16f * reach));
            tips[i].Rotation = new Vector3(0, side * (.22f * (1 - reach) * (1 - climbing)),
                side * MathF.Sin(flap - .62f) * Mathf.Lerp(.04f, .36f, climbing));
            feet[i].Rotation = new Vector3(Mathf.Lerp(.94f, -.36f, reach), 0, 0);
        }
    }
}
