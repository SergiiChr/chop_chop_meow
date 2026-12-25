using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The folded Nettle fish net with its knotted mesh and the float that stays above water.</summary>
internal static class FishNetShape {
    private static TorusMesh? plainLoop;

    internal static Node3D Folded(bool detailed = true) {
        var root = new Node3D();
        var twine = Mat("b9a165", .9f);
        var knots = Mat("d3bc7f", .95f);
        // The net is doubled over its hanging loop. Crossed strands show the mesh even in the hotbar.
        var loop = new Vector3(0, -.047f, 0);
        if (detailed) Torus(root, .049f, .074f, loop, knots).RotationDegrees = Vector3.Right * 90;
        else Add(root, plainLoop ??= new TorusMesh { InnerRadius = .049f, OuterRadius = .074f, Rings = 10, RingSegments = 4 }, knots, loop, Vector3.Right * 90);
        int layers = detailed ? 2 : 1;
        int outerStrand = detailed ? 2 : 1;
        float spacing = detailed ? .047f : .087f;
        for (int layer = 0; layer < layers; layer++) {
            float z = .05f - layer * .10f;
            for (int strand = -outerStrand; strand <= outerStrand; strand++) {
                float x = strand * spacing;
                Tie(root, new(x * .52f, -.10f, z * .35f), new(x + .055f, -.43f, z), twine, .011f);
                Tie(root, new(x * .52f, -.10f, z * .35f), new(x - .055f, -.43f, z), knots, .009f);
            }
        }
        Tie(root, new(-.16f, -.43f, .01f), new(.16f, -.43f, .01f), twine, .023f);
        Cylinder(root, .058f, .058f, .12f, new(.075f, -.22f, .086f), Mat("c5643f", .75f), new(0, 0, -24), 8);
        Box(root, new(.123f, .033f, .025f), new(0, -.178f, .065f), knots, new(0, 0, 7));
        return root;
    }

    private static void Tie(Node3D root, Vector3 from, Vector3 to, Material material, float radius) {
        var strand = Cylinder(root, radius, radius, from.DistanceTo(to), (from + to) / 2, material, sides: 5);
        strand.Quaternion = new Quaternion(Vector3.Up, (to - from).Normalized());
    }

    internal static Node3D Spread() {
        var root = new Node3D();
        var twine = Mat("cfb785", .9f);
        var hem = Mat("b49b64", .9f);
        const int spokes = 10;
        Vector3 Knot(int spoke, int row) {
            float angle = (spoke + (row % 2 == 0 ? 0 : .5f)) * Mathf.Tau / spokes;
            return new Vector3(.24f * row * Mathf.Cos(angle), -.06f * row * row, .24f * row * Mathf.Sin(angle));
        }
        void Strand(Vector3 from, Vector3 to, Material material, float width) {
            var span = to - from;
            var strand = Box(root, new(width, span.Length(), width), (from + to) / 2, material);
            strand.Quaternion = new Quaternion(Vector3.Up, span.Normalized());
        }
        for (int spoke = 0; spoke < spokes; spoke++) {
            var middle = Knot(spoke, 1);
            var edge = Knot(spoke, 2);
            Strand(Vector3.Zero, middle, twine, .018f);
            Strand(middle, edge, twine, .018f);
            Strand(middle, Knot(spoke + 1, 2), twine, .018f);
            Strand(middle, Knot(spoke + 1, 1), twine, .018f);
            Strand(edge, Knot(spoke + 1, 2), hem, .036f);
        }
        return root;
    }

    internal static MeshInstance3D Float(Node3D root) {
        Cylinder(root, .18f, .12f, .31f, new(0, .095f, 0), Mat("e6ddc1"), sides: 10);
        return Cylinder(root, .105f, .18f, .17f, new(0, .335f, 0), Filling, sides: 10);
    }

    internal static Material Filling => Mat("df6837", glow: .18f);
    internal static Material Ready => Mat("74bc5c", glow: .22f);
}
