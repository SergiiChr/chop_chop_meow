using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The survey marker and the fitted stone courses. The world sets their rotation and base elevation.</summary>
internal sealed class MountainStairProp : Prop {
    private static readonly Material Timber = Wood("70513b"), Paint = Mat("ca9656", .86f);
    private static readonly Material[] Stones = [Stone("777969"), Stone("8c897b"), Stone("6e7267"), Stone("827e70")];
    private readonly Node3D marker;
    private Node3D? steps;

    internal MountainStairProp() {
        marker = Pivot(Body, Vector3.Zero);
        Box(marker, new Vector3(.09f, .74f, .10f), new Vector3(.12f, .37f, 0), Timber);
        Box(marker, new Vector3(.28f, .07f, .64f), new Vector3(.09f, .74f, 0), Timber, new Vector3(0, 0, 10));
        Box(marker, new Vector3(.30f, .025f, .07f), new Vector3(.13f, .79f, 0), Paint);
        for (int side = -1; side <= 1; side += 2)
            Box(marker, new Vector3(.20f, .025f, .065f), new Vector3(.26f, .79f, side * .07f), Paint, new Vector3(0, side * 45, 0));
    }

    internal void Show(MountainStairStage stage) {
        bool built = stage == MountainStairStage.Built;
        marker.Visible = !built;
        if (built && steps == null) {
            steps = Pivot(Body, Vector3.Zero);
            Courses(steps, MountainStairSegment.FirstTread, MountainStairSegment.Treads);
            var segment = new MountainStairSegment(Vector2.Zero, 0, 0);
            const float bed = .56f;
            float bridge = segment.Landing.X - MountainStairSegment.LastTreadEnd;
            Box(steps, new Vector3(bridge, bed, MountainStairSegment.HalfWidth * 2),
                new Vector3(MountainStairSegment.LastTreadEnd + bridge / 2, segment.LandingHeight - bed / 2 - .003f, 0), Stones[1]);
            Cylinder(steps, MountainStairSegment.LandingRadius, MountainStairSegment.LandingRadius, bed,
                new Vector3(segment.Landing.X, segment.LandingHeight - bed / 2, 0), Stones[1], sides: 32);
        }
        if (steps != null) steps.Visible = built;
    }

    private static void Courses(Node3D root, float start, int rows) {
        const float across = MountainStairSegment.HalfWidth, depth = MountainStairSegment.TreadDepth, height = .61f, joint = .009f;
        for (int tread = 0; tread < rows; tread++) {
            float x = start + (tread + .5f) * depth, y = (tread + 1) * MountainStairSegment.TreadRise;
            float seam = tread % 2 == 0 ? .14f : -.29f;
            Box(root, new Vector3(depth, height, across + seam - joint), new Vector3(x, y - height / 2, (seam - across) / 2), Stones[tread % Stones.Length]);
            Box(root, new Vector3(depth, height, across - seam - joint), new Vector3(x, y - height / 2, (seam + across) / 2), Stones[(tread + 1) % Stones.Length]);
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
            if (segment.EdgeDistance(new Vector2(point.X, point.Z), out float along) <= 0 && segment.TreadHeight(along) == height) {
                distance = hit;
                return true;
            }
        }
        return false;
    }

    internal static Node3D Icon() {
        var node = new Node3D { RotationDegrees = new Vector3(0, 73, 0) };
        Courses(node, -.9f, 5);
        return node;
    }
}
