using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The geologist wears a broad field hat and a canvas satchel with a rolled map and rock hammer.</summary>
internal static class GeologistShape {
    private const string Leather = "513324";
    private static readonly Color Felt = new("ead29a"), Band = new(Leather), Edge = new("ac7842");
    private static readonly StandardMaterial3D Canvas = Vertex(Surface.Cloth, .9f);

    internal static void Wear(Node3D head, Node3D torso, string hair) {
        Sphere(head, .119f, new(0, .143f, -.028f), Mat(hair), new(1, .78f, .9f), 12);
        Sphere(head, .098f, new(0, .059f, .037f), Mat(hair), new(1, .71f, .87f), 12);
        foreach (int side in new[] { -1, 1 }) {
            var moustache = Sphere(head, .029f, new(side * .023f, .09f, .115f), Mat(hair), new(1, .4f, .42f), 8);
            moustache.RotationDegrees = new(0, side * 10, -side * 14);
        }
        // The crown dips in the middle. The brim projects farther over the face than over the collar.
        var hat = ActorShape.Add(head, [
            new(.306f, .050f, .061f, Edge),
            new(.328f, .086f, .100f, Felt),
            new(.318f, .103f, .119f, Felt),
            new(.244f, .124f, .139f, Felt),
            new(.241f, .126f, .141f, Band),
            new(.205f, .134f, .147f, Band),
            new(.201f, .135f, .148f, Felt),
            new(.190f, .175f, .183f, Felt, .007f),
            new(.177f, .237f, .230f, Felt, .022f),
            new(.174f, .240f, .233f, Edge, .022f),
            new(.165f, .237f, .230f, Edge, .022f),
            new(.185f, .126f, .134f, Edge)
        ], material: Canvas);
        hat.RotationDegrees = new(-7, 0, 0);
        hat.Position = new(0, .005f, .024f);

        Satchel(torso);
    }

    private static void Satchel(Node3D torso) {
        // From the satchel over the right shoulder and back around the left hip.
        ActorShape.Strap(torso, [
            new(-.052f, .2f, .143f), new(-.083f, .36f, .10f), new(-.093f, .483f, .066f),
            new(-.094f, .517f, -.005f), new(-.09f, .474f, -.08f), new(0, .36f, -.112f),
            new(.125f, .26f, -.066f), new(.153f, .211f, .005f), new(.148f, .18f, .116f)
        ], Leather);
        var satchel = Pivot(torso, new(.042f, .145f, .133f), new(0, 15, -8));
        var cloth = new Color("316c70");
        ActorShape.Add(satchel, [
            new(.095f, .092f, .034f, cloth), new(.075f, .133f, .054f, cloth),
            new(-.075f, .131f, .055f, cloth), new(-.1f, .107f, .04f, cloth)
        ], material: Canvas);
        Box(satchel, new(.203f, .067f, .025f), new(0, .048f, .043f), Cloth("549597"));
        var paper = Mat("fff0bf");
        Cylinder(satchel, .034f, .034f, .312f, new(0, .101f, .023f), paper, new(0, 0, 90));
        foreach (int side in new[] { -1, 1 }) {
            Cylinder(satchel, .015f, .015f, .003f, new(side * .156f, .101f, .023f), Mat("97724b"), new(0, 0, 90), 8);
            Cylinder(satchel, .037f, .037f, .023f, new(side * .075f, .101f, .023f), Mat(Leather), new(0, 0, 90));
            Box(satchel, new(.023f, .16f, .022f), new(side * .075f, .018f, .053f), Mat(Leather));
            Box(satchel, new(.03f, .021f, .014f), new(side * .075f, .025f, .072f), Metal("e9b562", .45f, .4f));
        }
        RockHammer(satchel);
    }

    private static void RockHammer(Node3D satchel) {
        var hammer = Pivot(satchel, new(0, -.046f, .074f), new(0, 0, 80));
        var steel = Metal("b8c7cc", .42f, .45f);
        Cylinder(hammer, .016f, .014f, .30f, Vector3.Zero, Wood("b9783d"), sides: 8);
        Box(hammer, new(.043f, .049f, .04f), new(.024f, .133f, 0), steel);
        Cylinder(hammer, .024f, .003f, .125f, new(-.057f, .142f, 0), steel, new(0, 0, 82), 6);
        foreach (int side in new[] { -1, 1 })
            Cylinder(hammer, .022f, .022f, .028f, new(0, side * .072f, 0), Mat(Leather), sides: 8);
    }
}
