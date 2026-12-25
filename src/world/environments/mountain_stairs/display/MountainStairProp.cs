using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The survey marker and the stairs it previews. The world sets their rotation and base elevation.</summary>
internal sealed class MountainStairProp : Prop {
    private static readonly Material Timber = Wood("70513b"), Paint = Mat("ca9656", .86f);
    private static readonly Material Masonry = Vertex(Surface.Stone, .96f), Posts = Stone("837865"), Iron = Mat("938365", .74f);
    private static readonly Material SurveyTint = PlacementTint(new Color(.67f, .85f, 1, .32f));
    private static readonly Color[] StoneColors = [new("bea987"), new("b5ad98"), new("b19e84"), new("c7b496"), new("a59983")];
    private readonly MountainStairSegment segment;
    private readonly Node3D marker;
    private Node3D? steps;
    private bool? solid;

    internal MountainStairProp(Thing site) {
        segment = MountainStairSegment.Of(site);
        marker = Pivot(Body, Vector3.Zero);
        Box(marker, new Vector3(.09f, .74f, .10f), new Vector3(.12f, .37f, 0), Timber);
        Box(marker, new Vector3(.28f, .07f, .64f), new Vector3(.09f, .74f, 0), Timber, new Vector3(0, 0, 10));
        Box(marker, new Vector3(.30f, .025f, .07f), new Vector3(.13f, .79f, 0), Paint);
        for (int side = -1; side <= 1; side += 2)
            Box(marker, new Vector3(.20f, .025f, .065f), new Vector3(.26f, .79f, side * .07f), Paint, new Vector3(0, side * 45, 0));
    }

    internal void Show(MountainStairStage stage) {
        bool built = stage == MountainStairStage.Built;
        if (solid == built) return;
        solid = built;
        marker.Visible = !built;
        steps ??= BuildSteps(Body, segment);
        SetPreview(steps, !built);
        SetOverride(steps, built ? null : SurveyTint);
    }

    internal static Node3D BuildSteps(Node3D root, MountainStairSegment segment) {
        var steps = Pivot(root, Vector3.Zero);
        BuildMasonry(steps, segment, MountainStairSegment.Treads);
        GuardRail(steps, segment);
        return steps;
    }

    internal static void SetPreview(Node3D steps, bool preview) {
        SetFade(steps, preview ? .7f : 0);
        var shadows = preview ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
        for (int i = 0; i < steps.GetChildCount(); i++) ((MeshInstance3D)steps.GetChild(i)).CastShadow = shadows;
    }

    private static void BuildMasonry(Node3D root, MountainStairSegment segment, int treads) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        const float width = MountainStairSegment.HalfWidth, depth = MountainStairSegment.TreadDepth, rise = MountainStairSegment.TreadRise;
        for (int i = 0; i < treads; i++) {
            float begin = i * depth, end = begin + depth, height = (i + 1) * rise;
            var left = Point(begin, -width, height);
            var right = Point(begin, width, height);
            var farLeft = Point(end, -width, height);
            var farRight = Point(end, width, height);
            var color = StoneColors[i % StoneColors.Length];
            Quad(left, right, farRight, farLeft, Vector3.Up, color.Darkened(.42f));
            Quad(left, left - Vector3.Up * rise, right - Vector3.Up * rise, right, (right - left).Cross(Vector3.Up), color.Darkened(.38f));
            // Stagger the joints in the cut stone and wear each leading edge a little differently.
            int row = Mathf.RoundToInt(segment.BaseHeight / rise) + i;
            int count = row % 3 == 0 ? 2 : 3;
            float start = -width;
            for (int block = 0; block < count; block++) {
                float finish = block == count - 1 ? width : width * (2f * (block + 1) / count - 1) + (Thing.Variation(row, block) - .5f) * .43f;
                Slab(start + .009f, finish - .009f, begin, end, height, row * 3 + block);
                start = finish;
            }
            RetainingFace(left, farLeft, Vector3.Forward, row);
            RetainingFace(right, farRight, Vector3.Back, row);
            if (i == treads - 1) Quad(farLeft, farRight, Foot(farRight), Foot(farLeft), Vector3.Right, color.Darkened(.10f));
        }
        Add(root, mesh.Commit(), Masonry, Vector3.Zero);

        Vector3 Point(float along, float across, float y) {
            var p = segment.LocalPoint(along, across);
            return new Vector3(p.X, y, p.Y);
        }

        void Slab(float low, float high, float from, float to, float y, int seed) {
            var tint = StoneColors[(int)(Thing.Variation(seed, 1) * StoneColors.Length)];
            float lip = .018f + Thing.Variation(seed, 2) * .026f;
            float top = y + .012f + Thing.Variation(seed, 3) * .01f;
            var a = Point(from + lip, low + .01f, top);
            var b = Point(from + lip * .5f, high - .01f, top);
            var c = Point(from - .006f, high, y - .035f);
            var d = Point(from - .006f, low, y - .035f);
            Quad(a, b, Point(to, high, top), Point(to, low, top), Vector3.Up, tint);
            Quad(d, c, b, a, Vector3.Up, tint.Lightened(.07f));
            Quad(d, Point(from - .006f, low, y - rise), Point(from - .006f, high, y - rise), c, Vector3.Left, tint.Darkened(.18f));
        }

        Vector3 Foot(Vector3 p) {
            var at = segment.Base + new Vector2(p.X, p.Z).Rotated(segment.Rotation);
            float rock = MountainShape.Surface(at);
            return p with { Y = Math.Min(p.Y - .25f, rock - segment.BaseHeight - .2f) };
        }

        void RetainingFace(Vector3 a, Vector3 b, Vector3 outward, int tread) {
            var footA = Foot(a);
            var footB = Foot(b);
            const float course = .33f, joint = .016f;
            float bottom = Math.Min(footA.Y, footB.Y);
            for (float top = a.Y; top > bottom; top -= course) {
                float low = top - course;
                var tint = StoneColors[(int)(Thing.Variation(tread, Mathf.RoundToInt(low / course)) * StoneColors.Length)];
                Face(top, low + joint, tint.Darkened(.08f));
                Face(low + joint, low, tint.Darkened(.32f));
            }

            void Face(float top, float low, Color color) {
                if (top <= bottom) return;
                Quad(a with { Y = Math.Max(top, footA.Y) }, b with { Y = Math.Max(top, footB.Y) },
                    b with { Y = Math.Max(low, footB.Y) }, a with { Y = Math.Max(low, footA.Y) }, outward, color);
            }
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color tint) {
            Triangle(a, b, c);
            Triangle(a, c, d);
            void Triangle(Vector3 p, Vector3 q, Vector3 r) {
                var face = (r - p).Cross(q - p);
                if (face.LengthSquared() < .000001f) return;
                var normal = face.Normalized();
                if (normal.Dot(outward) < 0) { (q, r) = (r, q); normal = -normal; }
                mesh.SetColor(tint);
                mesh.SetNormal(normal);
                mesh.AddVertex(p); mesh.AddVertex(q); mesh.AddVertex(r);
            }
        }
    }

    private static void GuardRail(Node3D root, MountainStairSegment segment) {
        const float edge = MountainStairSegment.HalfWidth - .07f, middle = MountainStairSegment.Length / 2, height = .86f;
        float side = MountainShape.Surface(segment.At(middle, edge)) < MountainShape.Surface(segment.At(middle, -edge)) ? edge : -edge;
        for (float along = .35f; along < MountainStairSegment.Length; along += 1.57f) {
            var p = AlongRail(along);
            float floor = ((int)(along / MountainStairSegment.TreadDepth) + 1) * MountainStairSegment.TreadRise;
            float post = p.Y - floor + .075f;
            Box(root, new Vector3(.115f, post, .115f), p with { Y = floor + post / 2 }, Posts);
            Box(root, new Vector3(.15f, .065f, .15f), p with { Y = floor + post }, Posts);
        }
        var from = AlongRail(0);
        foreach (float along in new[] { MountainStairSegment.BendLength, MountainStairSegment.Length }) {
            var to = AlongRail(along);
            var delta = to - from;
            var rail = Cylinder(root, .036f, .036f, delta.Length(), (from + to) / 2, Iron, sides: 8);
            rail.Quaternion = new Quaternion(Vector3.Up, delta.Normalized());
            from = to;
        }

        Vector3 AlongRail(float along) {
            var p = segment.LocalPoint(along, side);
            float y = along / MountainStairSegment.TreadDepth * MountainStairSegment.TreadRise + height;
            return new Vector3(p.X, y, p.Y);
        }
    }

    internal static bool PickSteps(Thing site, Vector3 origin, Vector3 direction, out float distance) {
        distance = float.PositiveInfinity;
        if (direction.Y >= -.001f) return false;
        var segment = MountainStairSegment.Of(site);
        for (int i = MountainStairSegment.Treads; i > 0; i--) {
            float height = segment.BaseHeight + i * MountainStairSegment.TreadRise;
            float hit = (height - origin.Y) / direction.Y;
            if (hit < 0) continue;
            var point = origin + direction * hit;
            if (segment.EdgeDistance(new Vector2(point.X, point.Z)) <= .001f && segment.TreadAt(new Vector2(point.X, point.Z)) == i - 1) {
                distance = hit;
                return true;
            }
        }
        return false;
    }

    internal static Node3D Icon() {
        var node = new Node3D { RotationDegrees = new Vector3(0, 73, 0) };
        var model = Pivot(node, new Vector3(-1.4f, 0, 0));
        BuildMasonry(model, new MountainStairSegment(Vector2.Zero, 0, 0), 8);
        return node;
    }
}
