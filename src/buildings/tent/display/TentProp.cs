using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Lashed timbers under a pitched roof of overlapping leaf bunches.</summary>
internal sealed class TentProp : Prop {
    private static readonly StandardMaterial3D Timber = Wood("75533a");
    private static readonly StandardMaterial3D Lash = Mat("aa9871");
    private static readonly StandardMaterial3D Leaves = Vertex(Surface.Flat, .94f);
    private static readonly ArrayMesh LeafRoof = MakeLeaves();
    // In slope coordinates the rafters are at y = 0 and the tallest curled leaves rise by half a metre.
    private static readonly Aabb RoofPick = new(new Vector3(0, 0, -Tent.HalfSize), new Vector3(Tent.HalfSize, .50f, Tent.Size));
    private readonly Node3D roof;
    private bool open;

    public TentProp() {
        Leaves.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        roof = new Node3D();
        Body.AddChild(roof);
        foreach (var post in Tent.PostOffsets) {
            Post(Body, .105f, .082f, Tent.Eave + .04f, new(post.X, 0, post.Y), Timber, 6);
            Cylinder(Body, .114f, .106f, .09f, new(post.X, Tent.Eave - .08f, post.Y), Lash, sides: 6);
            Beam(Body, new(post.X, Tent.Eave - .48f, post.Y), new(post.X, Tent.Eave - .04f, post.Y * .73f), .063f);
        }
        float postAt = Tent.PostOffsets[3].X;
        foreach (float x in new[] { -postAt, postAt }) {
            Beam(Body, new(x, Tent.Eave, -postAt), new(x, Tent.Eave, postAt), .14f);
            for (int z = -1; z <= 1; z++)
                Beam(roof, new(x, Tent.Eave, z * postAt), new(0, Tent.Ridge, z * postAt), .09f);
        }
        Beam(roof, new(0, Tent.Ridge, -Tent.HalfSize), new(0, Tent.Ridge, Tent.HalfSize), .12f);
        Add(roof, LeafRoof, Leaves, Vector3.Zero);
    }

    /// <summary>Lift the roof from the overhead view while someone is looking under it.</summary>
    internal void OpenRoof(bool showInside) {
        if (open == showInside) return;
        open = showInside;
        var shadows = showInside ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.On;
        for (int i = 0; i < roof.GetChildCount(); i++)
            ((MeshInstance3D)roof.GetChild(i)).CastShadow = shadows;
    }

    internal bool Pick(Vector3 origin, Vector3 direction, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        origin = into * origin;
        direction = into.Basis * direction;
        distance = float.MaxValue;
        foreach (var post in Tent.PostOffsets) {
            var bounds = new Aabb(new Vector3(post.X - .14f, 0, post.Y - .14f), new Vector3(.28f, Tent.Eave, .28f));
            if (WorldView.RayBox(origin, direction, bounds, out float hit)) distance = Mathf.Min(distance, hit);
        }
        if (open) return distance < float.MaxValue;
        float slope = (Tent.Ridge - Tent.Eave) / Tent.HalfSize;
        for (int side = -1; side <= 1; side += 2) {
            float x = side * origin.X, dx = side * direction.X;
            var aboveRafters = new Vector3(x, origin.Y - Tent.Ridge + slope * x, origin.Z);
            var alongSlope = new Vector3(dx, direction.Y + slope * dx, direction.Z);
            if (WorldView.RayBox(aboveRafters, alongSlope, RoofPick, out float hit)) distance = Mathf.Min(distance, hit);
        }
        return distance < float.MaxValue;
    }

    private static void Beam(Node3D parent, Vector3 from, Vector3 to, float width) {
        var along = to - from;
        var beam = Box(parent, new Vector3(width, width, along.Length()), (from + to) / 2, Timber);
        beam.Basis = Basis.LookingAt(along);
    }

    private static ArrayMesh MakeLeaves() {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(5813);
        Color[] colors = [new("61783a"), new("708746"), new("7e9148"), new("536638"), new("76904b"), new("8a8247")];
        var packedLeaves = new Color("596a38");
        const int rows = 5, bunches = 8;
        float rowWidth = Tent.HalfSize / rows, bunchWidth = Tent.Size / bunches;
        for (int side = -1; side <= 1; side += 2) {
            AddBacking(side);
            for (int row = 0; row < rows; row++) for (int bunch = 0; bunch < bunches; bunch++) {
                var at = new Vector2((row + Range(.15f, .85f)) * rowWidth, (bunch + Range(.15f, .85f)) * bunchWidth - Tent.HalfSize);
                float yaw = Range(0, Mathf.Tau);
                var color = colors[random.Next(colors.Length)];
                AddLeaf(side, at, yaw, Range(.69f, .94f), Range(.31f, .48f), Range(.065f, .135f), color);
                var offshoot = at + new Vector2(Range(-.16f, .16f), Range(-.20f, .20f));
                AddLeaf(side, offshoot, yaw + Range(1.3f, 3.9f), Range(.45f, .73f), Range(.24f, .39f), Range(.085f, .17f), color.Lightened(.08f));
            }
        }
        mesh.GenerateNormals();
        return mesh.Commit();

        float Range(float low, float high) => Mathf.Lerp(low, high, random.NextSingle());

        void AddBacking(int side) {
            // A closed backing casts a continuous shadow through the loose edges above it.
            const int slopeSteps = 6, eaveSteps = 10;
            Vector2 Grid(int x, int z) => new(x * Tent.HalfSize / slopeSteps, z * Tent.Size / eaveSteps - Tent.HalfSize);
            Vector3 Low(Vector2 p) => OnSlope(side, p, 0);
            Vector3 High(Vector2 p) => OnSlope(side, p, Loft(p));
            Quad(Low(Grid(0, eaveSteps)), Low(Grid(slopeSteps, eaveSteps)), Low(Grid(slopeSteps, 0)), Low(Grid(0, 0)), side, packedLeaves.Darkened(.16f));
            for (int x = 0; x < slopeSteps; x++) for (int z = 0; z < eaveSteps; z++) {
                var a = Grid(x, z); var b = Grid(x + 1, z); var c = Grid(x + 1, z + 1); var d = Grid(x, z + 1);
                Quad(High(a), High(b), High(c), High(d), side, packedLeaves);
                if (z == 0) Edge(a, b);
                if (x == slopeSteps - 1) Edge(b, c);
                if (z == eaveSteps - 1) Edge(c, d);
            }
            void Edge(Vector2 a, Vector2 b) => Quad(High(b), High(a), Low(a), Low(b), side, packedLeaves);
        }

        void AddLeaf(int side, Vector2 at, float yaw, float length, float width, float curl, Color color) {
            ReadOnlySpan<Vector2> outline = [new(-.52f, 0), new(-.34f, -.32f), new(-.06f, -.51f), new(.21f, -.31f),
                new(.60f, .06f), new(.24f, .28f), new(-.047f, .49f), new(-.33f, .35f)];
            var along = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw)) * length;
            var across = new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw)) * width;
            Vector3 Point(Vector2 p, float lift) {
                var pos = (at + along * p.X + across * p.Y).Clamp(new Vector2(0, -Tent.HalfSize), new Vector2(Tent.HalfSize, Tent.HalfSize));
                return OnSlope(side, pos, Loft(pos) + lift);
            }
            var vein = Point(new Vector2(-.12f, 0), curl);
            var edge = color.Darkened(.07f);
            for (int rim = 0; rim < outline.Length; rim++) {
                var a = outline[rim]; var b = outline[(rim + 1) % outline.Length];
                Triangle(vein, Point(a, EdgeLift(a)), Point(b, EdgeLift(b)), side, color, edge);
            }
            var left = Point(new Vector2(-.12f, -.038f), curl + .003f);
            var right = Point(new Vector2(-.12f, .038f), curl + .003f);
            var ribColor = color.Lightened(.27f);
            Triangle(Point(outline[0], EdgeLift(outline[0]) + .003f), left, right, side, color, ribColor);
            Triangle(Point(outline[4], EdgeLift(outline[4]) + .003f), right, left, side, color, ribColor);

            static float EdgeLift(Vector2 point) => .024f - point.X * .13f;
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int side, Color color) {
            Triangle(a, b, c, side, color, color);
            Triangle(a, c, d, side, color, color);
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, int side, Color center, Color rim) {
            if ((b - a).Cross(c - a).LengthSquared() < .000001f) return;
            mesh.SetColor(center); mesh.AddVertex(a);
            mesh.SetColor(rim); mesh.AddVertex(side > 0 ? b : c); mesh.AddVertex(side > 0 ? c : b);
        }
    }

    private static float Loft(Vector2 at) => .054f + .18f * Mathf.Sin(Mathf.Pi * at.X / Tent.HalfSize)
        + .085f * (.5f + .5f * Mathf.Sin(at.Y * 4.9f + at.X * 5.8f) * Mathf.Cos(at.Y * 7.4f - at.X * 3.6f));

    private static Vector3 OnSlope(int side, Vector2 at, float lift) => new(side * at.X, Mathf.Lerp(Tent.Ridge, Tent.Eave, at.X / Tent.HalfSize) + lift, at.Y);
}
