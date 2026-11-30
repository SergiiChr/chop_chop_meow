using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A plank-built boat with a narrow bow and a flat transom. Its builder works on the same ribs the hull uses.</summary>
internal static class BoatShape {
    internal const float Stern = BoatHullPlan.Stern, Bow = BoatHullPlan.Bow, SeatTop = .375f, FloorTop = .027f;
    internal const float RowerZ = -.25f, PassengerZ = .75f;
    internal const float Freeboard = .063f;
    internal const float GunwaleX = BoatHullPlan.Gunwale, OarlockZ = BoatHullPlan.OarlockZ, OarlockY = .49f;
    internal static float[] Stations => BoatHullPlan.Stations;
    private const int Strakes = 4;
    private static ArrayMesh[]? strakes, frames;
    private static Material Timber => Wood("bd8d54");
    private static Material DarkTimber => Wood("754d2d");
    private static Material HullWood => hullWood ??= Vertex(Surface.Wood, .85f);
    private static Material Hardware => Metal("52606a", .62f, .55f);
    private static ArrayMesh? trim, waterMask;
    private static ShaderMaterial? waterMaskMaterial;
    private static Material? hullWood;

    internal static void AddFrame(Node3D root, int index) {
        if (frames == null) {
            frames = new ArrayMesh[Stations.Length];
            for (int i = 0; i < frames.Length; i++) frames[i] = Frame(i);
        }
        Add(root, frames[index], Timber, Vector3.Zero);
    }

    internal static void AddKeel(Node3D root) {
        Box(root, new(.115f, .14f, 2.9f), new(0, -.14f, -.105f), DarkTimber);
        BeamBetween(root, new(0, -.12f, 1.32f), new(0, .57f, Bow), BoatHullPlan.StemWidth, DarkTimber);
        BeamBetween(root, new(0, -.12f, Stern), new(0, .38f, Stern), BoatHullPlan.SternpostWidth, DarkTimber);
    }

    internal static int RibCount => BoatRibs.Stations.Length;
    internal const int PlankRows = Strakes + 1;

    internal static void AddPlankRow(Node3D root, int row) {
        strakes ??= [Floor(), Strake(0), Strake(1), Strake(2), Strake(3)];
        Add(root, strakes[row], HullWood, Vector3.Zero);
    }

    internal static void AddFittings(Node3D root) {
        Add(root, trim ??= Rails(), DarkTimber, Vector3.Zero);
        waterMaskMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/lake/boat_water_mask.gdshader") };
        Add(root, waterMask ??= WaterMask(), waterMaskMaterial, Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Box(root, new(1.12f, .067f, .28f), new(0, SeatTop - .0335f, RowerZ), Timber);
        Box(root, new(.99f, .067f, .27f), new(0, SeatTop - .0335f, PassengerZ), Timber);
        foreach (float side in new[] { -1f, 1f }) {
            Box(root, BoatHullPlan.OarlockBlock, new(side * GunwaleX, OarlockY - .025f, OarlockZ), DarkTimber);
            foreach (float beside in new[] { -.028f, .028f })
                Box(root, new(.023f, .085f, .081f), new(side * GunwaleX, OarlockY + .034f, OarlockZ + beside), Hardware);
        }
    }

    internal static void AddOar(Node3D oar) {
        // The pin sits at local zero, the handle points toward -X and the flattened blade toward +X.
        Box(oar, new(1.51f, .038f, .042f), new(.10f, 0, 0), Timber);
        Box(oar, new(.14f, .045f, .047f), new(-.57f, 0, 0), DarkTimber);
        Box(oar, new(.095f, .052f, .054f), Vector3.Zero, Hardware);
        Add(oar, Blade, Timber, new(.79f, 0, 0));
    }

    private static ArrayMesh? blade;
    private static Mesh Blade => blade ??= BuildBlade();

    private static ArrayMesh BuildBlade() {
        var mesh = Begin();
        static Vector3 V(float x, float z, float y) => new(x, y, z);
        float[] x = [0, .12f, .38f, .45f], half = [.019f, .097f, .109f, .066f];
        const float edge = .013f;
        for (int i = 0; i < x.Length - 1; i++) {
            float a = x[i], b = x[i + 1], w = half[i], n = half[i + 1];
            Face(mesh, V(a, -w, edge), V(b, -n, edge), V(b, n, edge), V(a, w, edge), Vector3.Up, "ffffff");
            Face(mesh, V(a, -w, -edge), V(b, -n, -edge), V(b, n, -edge), V(a, w, -edge), Vector3.Down, "ffffff");
            foreach (float side in new[] { -1f, 1f })
                Face(mesh, V(a, side * w, -edge), V(b, side * n, -edge), V(b, side * n, edge), V(a, side * w, edge),
                    Vector3.Back * side, "ffffff");
        }
        Face(mesh, V(.45f, -.066f, -edge), V(.45f, .066f, -edge), V(.45f, .066f, edge), V(.45f, -.066f, edge),
            Vector3.Right, "ffffff");
        return mesh.Commit();
    }

    private static float Lift(int i) => Mathf.Abs(Stations[i] + .08f) / 1.73f;
    internal static Vector3 PlankEdge(int station, int row, float side) {
        float t = (float)row / Strakes;
        return new Vector3(side * BoatHullPlan.Beam[station] * (.57f + .43f * Mathf.Sin(t * Mathf.Pi / 2)),
            Mathf.Lerp(-.12f + .38f * Mathf.Pow(Lift(station), 4) * (station < 1 ? .42f : 1), .45f + .095f * Lift(station), t),
            Stations[station]);
    }

    internal static (Vector3 Left, Vector3 Right) RibGrips(int rib) {
        var (heel, knee, tip) = RibSide(rib + 1, -1);
        var near = knee.Lerp(tip, .31f) - Vector3.Back * .027f;
        var low = heel.Lerp(knee, .68f) + Vector3.Back * .027f;
        return (near, low);
    }

    private static (Vector3 Heel, Vector3 Knee, Vector3 Tip) RibSide(int station, float side) => (
        PlankEdge(station, 0, side) * new Vector3(.86f, 1, 1) + Vector3.Up * .036f,
        PlankEdge(station, 2, side) * new Vector3(.86f, 1, 1),
        PlankEdge(station, Strakes, side) * new Vector3(.90f, 1, 1));

    private static ArrayMesh Frame(int i) {
        var mesh = Begin();
        var (leftHeel, leftKnee, leftTip) = RibSide(i, -1);
        var (rightHeel, rightKnee, rightTip) = RibSide(i, 1);
        SolidBeam(mesh, leftHeel, rightHeel, .058f);
        SolidBeam(mesh, leftHeel, leftKnee, .058f);
        SolidBeam(mesh, leftKnee, leftTip, .058f);
        SolidBeam(mesh, rightHeel, rightKnee, .058f);
        SolidBeam(mesh, rightKnee, rightTip, .058f);
        return mesh.Commit();
    }

    private static ArrayMesh Floor() {
        var mesh = Begin();
        for (int i = 0; i < Stations.Length - 1; i++) {
            var a = PlankEdge(i, 0, -1);
            var b = PlankEdge(i, 0, 1);
            var c = PlankEdge(i + 1, 0, 1);
            var d = PlankEdge(i + 1, 0, -1);
            Face(mesh, a, b, c, d, Vector3.Down, "9b653d");
            Face(mesh, a + Vector3.Up * .025f, b + Vector3.Up * .025f, c + Vector3.Up * .025f, d + Vector3.Up * .025f,
                Vector3.Up, "ca9963");
        }
        return mesh.Commit();
    }

    private static ArrayMesh Strake(int row) {
        string[] outside = ["6c4631", "93603b", "ad794d", "c18b59"], inside = ["926945", "a47851", "b5845a", "c09266"];
        var mesh = Begin();
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < Stations.Length - 1; i++) {
                var a = PlankEdge(i, row, side);
                var b = PlankEdge(i + 1, row, side);
                var c = PlankEdge(i + 1, row + 1, side);
                var d = PlankEdge(i, row + 1, side);
                var axis = Vector3.Right * side;
                var drawn = axis * .009f + Vector3.Down * .016f;
                var inward = -axis * .031f;
                Face(mesh, a + drawn, b + drawn, c, d, axis, outside[row]);
                Face(mesh, a + inward, b + inward, c + inward, d + inward, -axis, inside[row]);
                Face(mesh, c, d, d + inward, c + inward, Vector3.Up, outside[row]);
            }
        foreach (int end in new[] { 0, Stations.Length - 1 }) {
            var a = PlankEdge(end, row, -1);
            var b = PlankEdge(end, row, 1);
            var c = PlankEdge(end, row + 1, 1);
            var d = PlankEdge(end, row + 1, -1);
            var cap = end == 0 ? Vector3.Forward : Vector3.Back;
            Face(mesh, a, b, c, d, cap, outside[row]);
            Face(mesh, a - cap * .03f, b - cap * .03f, c - cap * .03f, d - cap * .03f, -cap, inside[row]);
        }
        return mesh.Commit();
    }

    /// <summary>The opening follows the top plank from stern to bow and moves with the hull.</summary>
    private static ArrayMesh WaterMask() {
        var mesh = Begin();
        for (int i = 0; i < Stations.Length - 1; i++)
            Face(mesh, PlankEdge(i, Strakes, -1), PlankEdge(i, Strakes, 1),
                PlankEdge(i + 1, Strakes, 1), PlankEdge(i + 1, Strakes, -1), Vector3.Up, "ffffff");
        return mesh.Commit();
    }

    private static ArrayMesh Rails() {
        var mesh = Begin();
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < Stations.Length - 1; i++)
                SolidBeam(mesh, PlankEdge(i, Strakes, side), PlankEdge(i + 1, Strakes, side), BoatHullPlan.SideRail);
        SolidBeam(mesh, PlankEdge(0, Strakes, -1), PlankEdge(0, Strakes, 1), BoatHullPlan.TransomRail);
        for (int i = -1; i < 2; i++)
            SolidBeam(mesh, new(i * .137f, FloorTop - .021f, -1.18f), new(i * .137f, FloorTop - .021f, 1.09f), .042f);
        return mesh.Commit();
    }

    internal static void BeamBetween(Node3D root, Vector3 a, Vector3 b, float width, Material material) {
        var run = b - a;
        var part = Box(root, new(width, width, run.Length()), (a + b) * .5f, material);
        part.Basis = Basis.LookingAt(-run, Mathf.Abs(run.Normalized().Y) < .95f ? Vector3.Up : Vector3.Right);
    }

    private static void SolidBeam(SurfaceTool mesh, Vector3 a, Vector3 b, float width) {
        var run = (b - a).Normalized();
        var u = run.Cross(Mathf.Abs(run.Y) < .95f ? Vector3.Up : Vector3.Right);
        var v = run.Cross(u);
        u *= width / 2;
        v *= width / 2;
        const string tint = "ffffff";
        Face(mesh, a + u + v, b + u + v, b + u - v, a + u - v, u, tint);
        Face(mesh, a - u + v, b - u + v, b - u - v, a - u - v, -u, tint);
        Face(mesh, a + u + v, b + u + v, b - u + v, a - u + v, v, tint);
        Face(mesh, a + u - v, b + u - v, b - u - v, a - u - v, -v, tint);
    }

    private static SurfaceTool Begin() {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        return mesh;
    }

    private static void Face(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, string tint) {
        Triangle(mesh, a, b, c, outward, tint);
        Triangle(mesh, a, c, d, outward, tint);
    }

    private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, string tint) {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetColor(new Color(tint));
        mesh.SetNormal(normal);
        mesh.AddVertex(a);
        mesh.AddVertex(b);
        mesh.AddVertex(c);
    }
}
