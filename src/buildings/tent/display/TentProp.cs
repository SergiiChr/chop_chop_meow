using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Lashed timbers and a pitched roof of overlapping leaf shingles.</summary>
internal sealed class TentProp : Prop {
    private static readonly StandardMaterial3D Timber = Wood("75533a");
    private static readonly StandardMaterial3D Lash = Mat("aa9871");
    private static readonly StandardMaterial3D Leaves = Vertex(Surface.Flat, .94f);
    private static readonly ArrayMesh LeafRoof = MakeLeaves();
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
        for (int half = -1; half <= 1; half += 2) {
            float slope = half * (Tent.Ridge - Tent.Eave) / Tent.HalfSize;
            var plane = new Plane(new Vector3(slope, 1, 0).Normalized(), new Vector3(0, Tent.Ridge, 0));
            if (plane.IntersectsRay(origin, direction) is not Vector3 hit || half * hit.X < 0 || !Tent.InsideRoof(new(hit.X, hit.Z))) continue;
            distance = Mathf.Min(distance, (hit - origin).Length());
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
        Color[] colors = [new("697541"), new("727f45"), new("7c8047"), new("5a6638"), new("818149"), new("8a7845")];
        const int rows = 7, leaves = 12;
        float step = Tent.HalfSize / rows, width = Tent.Size / leaves;
        for (int half = -1; half <= 1; half += 2) {
            // The continuous layer blocks light between the doubled edges of the individual leaves.
            var a = OnSlope(0, -Tent.HalfSize, 0);
            var b = OnSlope(0, Tent.HalfSize, 0);
            var c = OnSlope(Tent.HalfSize, Tent.HalfSize, 0);
            var d = OnSlope(Tent.HalfSize, -Tent.HalfSize, 0);
            Triangle(a, b, c, colors[3]); Triangle(a, c, d, colors[3]);
            for (int row = 0; row < rows; row++) {
                for (int leaf = 0; leaf < leaves; leaf++) {
                    float start = leaf * width - Tent.HalfSize;
                    float shift = Mathf.Sin((row * leaves + leaf) * 2.49f) * .035f;
                    float baseX = row * step;
                    float tipX = Mathf.Min(Tent.HalfSize, baseX + step * 1.48f);
                    var head = OnSlope(baseX, start + width * .5f, .026f);
                    var left = OnSlope(baseX + step * .52f, start, .025f);
                    var right = OnSlope(baseX + step * .52f, start + width, .028f);
                    var vein = OnSlope(baseX + step * .73f, start + width * .5f + shift, .067f);
                    var tip = OnSlope(tipX, start + width * .5f + shift * 2, .035f);
                    var color = colors[(leaf * 5 + row * 7 + half + 1) % colors.Length];
                    Triangle(head, right, vein, color); Triangle(vein, right, tip, color);
                    Triangle(head, vein, left, color.Darkened(.12f)); Triangle(vein, tip, left, color.Darkened(.12f));
                }
            }

            Vector3 OnSlope(float x, float z, float lift) => new(half * x, Mathf.Lerp(Tent.Ridge, Tent.Eave, x / Tent.HalfSize) + lift, z);

            void Triangle(Vector3 p, Vector3 q, Vector3 r, Color color) {
                mesh.SetColor(color);
                mesh.AddVertex(p);
                mesh.AddVertex(half > 0 ? r : q);
                mesh.AddVertex(half > 0 ? q : r);
            }
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }
}
