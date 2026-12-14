using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The same model lies on the ground and rises between the carriers' hands.</summary>
internal sealed class HeavyCarryProp : Prop {
    private const float HandHeight = .82f;
    private readonly HeavyLoad load;
    private readonly Aabb hitBox;
    private float lift;
    private bool placed, machineLift;
    private float machineHeight;
    internal float Lift => lift;
    internal Vector2 Center { get; private set; }
    internal float Angle { get; private set; }

    internal HeavyCarryProp(ThingKind kind) {
        load = HeavyLoad.Of(kind)!.Value;
        var size = new Vector3(load.Length, load.Height, load.Width);
        hitBox = new Aabb(size * -.5f, size).Grow(.08f);
        if (kind == ThingKind.Log) {
            var bark = Wood("6d4b33");
            var cut = Wood("c59360");
            var heartwood = Wood("a8784a");
            var turn = new Vector3(0, 0, 90);
            Cylinder(Body, load.Width / 2, load.Width * .46f, load.Length, Vector3.Zero, bark, turn, 9);
            foreach (int end in new[] { -1, 1 }) {
                float radius = load.Width * (end > 0 ? .46f : .5f);
                var edge = Vector3.Right * (end * load.HalfLength);
                Cylinder(Body, radius * .90f, radius * .90f, .006f, edge, cut, turn, 9);
                Cylinder(Body, radius * .59f, radius * .59f, .006f, edge + new Vector3(end * .004f, .012f, .008f), heartwood, turn, 9);
            }
        } else {
            var steel = Metal("77808a", .55f, .65f);
            const float flange = .039f, web = .036f;
            Box(Body, new Vector3(load.Length, load.Height - 2 * flange, web), Vector3.Zero, steel);
            for (int i = -1; i <= 1; i += 2)
                Box(Body, new Vector3(load.Length, flange, load.Width), Vector3.Up * (i * (load.Height - flange) * .5f), steel);
        }
        Body.Position = Vector3.Up * (load.Height * .5f);
    }

    internal void Place(World world, Thing thing, bool live, float dt) {
        float wanted = thing.HeavyCarried && live ? 1 : 0;
        bool smooth = world.Remote && placed && live && (wanted > 0 || lift > 0);
        Center = smooth ? Net.Glide(Center, thing.Pos, dt) : thing.Pos;
        Angle = smooth ? Mathf.LerpAngle(Angle, thing.Rotation, 1 - MathF.Exp(-dt * Net.GlideRate)) : thing.Rotation;
        var way = Vector2.FromAngle(Angle);
        var left = load.End(Center, Angle, false);
        var right = load.End(Center, Angle, true);
        lift = placed && live ? Mathf.MoveToward(lift, wanted, dt * 2.6f) : wanted;
        placed = true;
        float blend = Mathf.SmoothStep(0, 1, lift);
        float low = world.WalkingHeight(Center);
        float a = world.WalkingHeight(left), b = world.WalkingHeight(right);
        var automaton = wanted > 0 ? world.AutomatonHeavyCarry.CarrierOf(thing) : null;
        if (wanted > 0) machineLift = automaton != null;
        if (automaton != null) machineHeight = world.WalkingHeight(automaton.Pos) + AutomatonCarryRoute.GripHeight + load.Height * .5f;
        float held = machineLift ? machineHeight : (a + b) * .5f + HandHeight + load.Height * .22f;
        float center = Mathf.Lerp(low + load.Height * .5f, held, blend);
        // Raising the ends by different amounts keeps the same grip height above both sets of feet on a slope.
        var axis = new Vector3(way.X, (machineLift ? 0 : blend) * (b - a) / (2 * load.CarrierDistance), way.Y).Normalized();
        var across = new Vector3(-way.Y, 0, way.X);
        Root.Position = WorldView.To3(Center, center);
        Root.Basis = new Basis(axis, across.Cross(axis).Normalized(), across);
        Body.Position = Vector3.Zero;
    }

    internal bool Pick(Vector3 origin, Vector3 ray, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * ray, hitBox, out distance);
    }

    internal Vector3 AutomatonGrip(float side) =>
        Body.ToGlobal(new Vector3(side * AutomatonCarryRoute.GripSpacing, -load.Height * .5f, 0));

    internal Vector3 Grip(bool far, bool left) {
        float side = far ? 1 : -1;
        // The two palms support the underside of the end, with their fingers reaching around its two lower edges.
        float height = load.Height * (Kind == ThingKind.Log ? -.28f : -.5f);
        return Body.ToGlobal(new Vector3(side * (load.HalfLength - .035f), height, side * (left ? 1 : -1) * load.Width * .36f));
    }
}
