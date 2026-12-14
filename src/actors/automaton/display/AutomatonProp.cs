using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

internal sealed class AutomatonProp : Prop {
    private readonly AutomatonShape shape;
    private readonly GripArm left, right;
    private float flywheel, reach, strokeTime;
    private HeavyCarryProp? lastLoad;
    internal Vector3 LeftPalm => left.Palm;
    internal Vector3 RightPalm => right.Palm;

    internal AutomatonProp() {
        shape = new AutomatonShape(Body);
        left = new GripArm(Body, -1);
        right = new GripArm(Body, 1);
    }

    internal void Sync(Thing actor, float dt, bool live) {
        if (!live) return;
        Root.Rotation = new Vector3(0, -actor.Rotation, 0);
        if (actor.Automaton is { Move: not null } or { CarryLoad: > 0 } or { Service.Parking: AutomatonParking.Apron or AutomatonParking.Bay }
            or { Excavation.Stage: ExcavationStage.Approach or ExcavationStage.Advance or ExcavationStage.Working })
            shape.TurnFlywheel(flywheel = (flywheel + dt * 9) % Mathf.Tau);
    }

    /// <summary>Alternates the hydraulic arms against the face and reports each contact for sound and rock chips.</summary>
    internal Vector3? Excavate(Vector3? face, float dt) {
        if (face is not Vector3 point) {
            if (strokeTime == 0) return null;
            strokeTime = 0;
            left.Stow();
            right.Stow();
            return null;
        }
        const float interval = .38f, contact = .17f;
        float previous = strokeTime;
        float next = previous + dt;
        strokeTime = next % (interval * 2);
        bool leftStroke = strokeTime < interval;
        float phase = strokeTime % interval;
        float extension = phase < contact ? Mathf.Pow(phase / contact, 2) : 1 - Mathf.SmoothStep(contact, interval, phase);
        var local = Body.ToLocal(point);
        var target = new Vector3((leftStroke ? -1 : 1) * AutomatonCarryRoute.GripSpacing, .66f, local.Z);
        (leftStroke ? left : right).Reach(target - Vector3.Back * (AutomatonCarryRoute.GripDepth / 2), extension);
        (leftStroke ? right : left).Stow();
        return Mathf.Floor((next - contact) / interval) > Mathf.Floor((previous - contact) / interval)
            ? Body.ToGlobal(target) : null;
    }

    internal void Hold(HeavyCarryProp? load, float dt) {
        if (load == null && lastLoad == null) return;
        // The grounded model stays the target until the hands have finished lowering it.
        if (load != null) lastLoad = load;
        bool holding = load is { Shown: true, Lift: > 0 };
        if (!holding && load is { Shown: true }) {
            var local = Body.ToLocal(load.Root.GlobalPosition);
            holding = Mathf.Abs(local.X) < .07f && Mathf.Abs(local.Z - AutomatonCarryRoute.GripOffset) < .07f
                && Mathf.Abs(load.Root.GlobalBasis.X.Dot(Body.GlobalBasis.X)) > .99f;
        }
        reach = Mathf.MoveToward(reach, holding ? 1 : 0, dt * 4);
        if (reach <= 0 || lastLoad is not { Shown: true } model) {
            left.Stow();
            right.Stow();
            lastLoad = null;
            return;
        }
        bool flipped = model.Root.GlobalBasis.X.Dot(Body.GlobalBasis.X) < 0;
        left.Reach(Body.ToLocal(model.AutomatonGrip(flipped ? 1 : -1)), reach);
        right.Reach(Body.ToLocal(model.AutomatonGrip(flipped ? -1 : 1)), reach);
    }

    private sealed class GripArm {
        private static readonly Material steel = Metal("53635e", .67f, .36f);
        private static readonly Material rod = Metal("b5bdb6", .58f, .42f);
        private static readonly Material brass = Metal("be925d", .62f, .39f);
        private readonly Vector3 shoulder;
        private readonly MeshInstance3D housing, piston;
        private readonly Node3D hand;

        internal Vector3 Palm => hand.GlobalPosition;

        internal GripArm(Node3D body, float side) {
            shoulder = new(side * AutomatonCarryRoute.GripSpacing, .68f, .62f);
            housing = Box(body, new(.13f, .13f, 1), Vector3.Zero, steel);
            piston = Box(body, new(.073f, .076f, 1), Vector3.Zero, rod);
            hand = Pivot(body, Vector3.Zero);
            const float jaw = .044f, edge = (AutomatonCarryRoute.GripDepth - jaw) * .5f;
            Box(hand, new(.17f, .05f, AutomatonCarryRoute.GripDepth), Vector3.Down * .025f, brass);
            Box(hand, new(.17f, .13f, jaw), new(0, .044f, -edge), steel);
            Box(hand, new(.17f, .13f, jaw), new(0, .044f, edge), steel);
            Stow();
        }

        internal void Stow() => Reach(shoulder, 0);

        internal void Reach(Vector3 grip, float blend) {
            var palm = new Vector3(shoulder.X, .55f, .65f).Lerp(grip, blend);
            var wrist = palm + new Vector3(0, -.055f, -.12f);
            var joint = shoulder.Lerp(wrist, .6f);
            Link(housing, shoulder, joint);
            Link(piston, joint, wrist);
            hand.Position = palm;
        }

        private static void Link(Node3D part, Vector3 from, Vector3 to) {
            var delta = to - from;
            part.Transform = new Transform3D(Basis.LookingAt(delta, Vector3.Right).ScaledLocal(new(1, 1, delta.Length())), (from + to) * .5f);
        }
    }
}
