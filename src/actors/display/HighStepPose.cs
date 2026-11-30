using Godot;

namespace ChopChopMeow;

/// <summary>Plants one boot on either side of a ledge and moves the body over the boot taking its weight.</summary>
internal struct HighStepPose {
    private Vector2 direction, uphill, lip, upperAnchor, lowerAnchor, alongLip;
    private bool oblique;
    internal Vector2 Offset { get; private set; }
    private bool upperLeft, ascending;
    private float weight, toolWeight, distance, rise, low;
    internal float Yaw { get; private set; }
    internal readonly bool Active => weight > 0 || toolWeight > 0 || Offset != Vector2.Zero;

    internal bool Stand(World world, Pose gait, Vector2 at, Vector2 travel, float floor, float yaw, bool keepFacing, out Pose pose, out float height) {
        pose = gait;
        height = floor;
        // Keep the same footholds if the walker pauses or backs out midway.
        var facing = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        // Backing across the lip follows the opposite step in reverse, with the knees still facing the view.
        var heading = keepFacing && travel.Dot(facing) < -.5f ? -travel : travel;
        bool held = weight > 0 && Mathf.Abs((at - lip).Dot(direction.Orthogonal())) < .45f;
        var path = held ? direction : heading;
        Offset = alongLip = Vector2.Zero;
        // A grazing approach starts moving the hips across the face before the boots leave their ordinary gait.
        const float approach = HighStep.Approach + .65f;
        if (!HighStep.TryFind(world, at, path, floor, out var step, HighStep.Approach) &&
            !HighStep.TryFind(world, at, path, floor, out step, approach)) {
            weight = toolWeight = 0;
            return false;
        }
        bool risesAlongPath = step.ToHeight > step.FromHeight;
        var towards = risesAlongPath ? path : -path;
        if (!held) {
            direction = path;
            lip = step.Edge;
            var normal = step.Normal(world, towards, floor);
            oblique = normal.Dot(towards) < .65f;
            uphill = oblique ? normal : towards;
            var body = risesAlongPath ? uphill : -uphill;
            float facingAcross = facing.Dot(uphill);
            ascending = oblique && keepFacing
                ? (Mathf.Abs(facingAcross) > .5f ? facingAcross > 0 : travel.Dot(uphill) > 0)
                : risesAlongPath;
            var side = (keepFacing ? facing : body).Orthogonal();
            float sideways = uphill.Dot(side);
            upperLeft = keepFacing && Mathf.Abs(sideways) > .5f ? sideways > 0 : ascending == (gait.SwingL >= gait.SwingR);
            var spacing = side * (upperLeft ? ActorAnimation.LegSide : -ActorAnimation.LegSide);
            upperAnchor = FootEdge(world, lip + spacing, uphill, floor);
            lowerAnchor = FootEdge(world, lip - spacing, uphill, floor);
            // In a sideways step, keep the raised knee over its boot as the hips travel along the bank.
            if (oblique && keepFacing && Mathf.Abs(facingAcross) < .5f) upperAnchor += facing.Slide(uphill) * .24f;
        }
        distance = (at - step.Edge).Dot(towards);
        if (oblique) {
            var tangent = uphill.Orthogonal();
            float along = (at - lip).Dot(tangent);
            // Keep the plants still through the transfer. Outside it, keep each foot within reach along the bank.
            float plant = (ascending ? -.29f : -.54f) * towards.Dot(tangent);
            alongLip = tangent * (along - Mathf.Clamp(along - plant, -.13f, .13f));
            float approachWeight = 1 - Mathf.SmoothStep(HighStep.Approach, approach, Mathf.Abs(distance));
            distance *= .8f;
            float across = (at - step.Edge).Dot(uphill);
            Offset = uphill * (Mathf.Clamp(distance - across, -.35f, .35f) * approachWeight);
        }
        bool up = ascending;
        toolWeight = 1 - Mathf.SmoothStep(1.08f, HighStep.Approach, Mathf.Abs(distance));
        float blend = !up && distance < 0
            ? 1 - Mathf.SmoothStep(.78f, 1.06f, -distance)
            : 1 - Mathf.SmoothStep(.59f, .90f, Mathf.Abs(distance));
        if (blend <= 0) {
            weight = 0;
            if (Offset == Vector2.Zero) return false;
            Yaw = yaw;
            height = world.WalkingHeight(at + Offset, floor);
            return true;
        }
        weight = blend;
        low = Mathf.Min(step.FromHeight, step.ToHeight);
        rise = Mathf.Abs(step.ToHeight - step.FromHeight);
        var stepFacing = risesAlongPath ? uphill : -uphill;
        Yaw = keepFacing ? yaw : Mathf.LerpAngle(yaw, ActorAnimation.Yaw(stepFacing, yaw), weight);
        // The uphill sole has landed before the hips start to travel over it.
        float load = up ? Mathf.SmoothStep(-.33f, .25f, distance) : Mathf.SmoothStep(-.50f, .12f, distance);
        height = low + rise * load;
        float effort = Mathf.Sin(Mathf.Pi * Mathf.SmoothStep(-.67f, .49f, distance));
        var climb = gait with {
            Hips = up ? .755f - .02f * effort : .766f,
            HipShift = up ? -.02f * Mathf.Sin(Mathf.Pi * Mathf.SmoothStep(-.36f, .36f, distance)) : 0,
            Lean = (up ? 22 : 9) * effort,
            Head = 7 * effort,
            Sway = (upperLeft ? -4 : 4) * effort,
            RaiseL = 12 + (upperLeft == up ? 9 : 31) * effort,
            RaiseR = 12 + (upperLeft == up ? 31 : 9) * effort,
            OutL = 9 + 5 * effort,
            OutR = 9 + 5 * effort,
            ElbowL = 18 + 22 * effort,
            ElbowR = 18 + 22 * effort
        };
        pose = Pose.Lerp(gait, climb, weight);
        return true;
    }

    /// <summary>Brings the forearm up so the head of a carried tool clears the upper surface.</summary>
    internal readonly Pose CarryTool(Pose pose) => pose with {
        RaiseR = Mathf.Lerp(pose.RaiseR, 30, toolWeight),
        ElbowR = Mathf.Lerp(pose.ElbowR, 89, toolWeight),
        OutR = Mathf.Lerp(pose.OutR, 18, toolWeight)
    };

    private static Vector2 FootEdge(World world, Vector2 beside, Vector2 uphill, float floor) =>
        HighStep.TryFind(world, beside, uphill, floor, out var lip) ? lip.Edge : beside;

    internal readonly void PlaceBoots(ActorRig rig) {
        if (weight <= 0) return;
        if (ascending) StepUp(rig); else StepDown(rig);
    }

    private readonly void StepUp(ActorRig rig) {
        // Lift on the sand side, swing across the fascia, then plant the whole sole.
        float cross = Mathf.SmoothStep(-.63f, -.35f, distance);
        float lift = Mathf.SmoothStep(-.83f, -.60f, distance);
        float settle = Mathf.SmoothStep(-.42f, -.32f, distance);
        Place(rig, upperLeft, upperAnchor + uphill * Mathf.Lerp(-.34f, .24f, cross), low + rise * lift + .09f * (lift - settle));

        // The lower boot pushes off on its toe as the hips rise over the upper boot.
        cross = Mathf.SmoothStep(.11f, .47f, distance);
        lift = Mathf.SmoothStep(-.20f, .19f, distance);
        settle = Mathf.SmoothStep(.40f, .54f, distance);
        float toeOff = Mathf.SmoothStep(-.32f, -.20f, distance) * (1 - Mathf.SmoothStep(0, .18f, distance));
        Place(rig, !upperLeft, lowerAnchor + uphill * Mathf.Lerp(-.38f, .48f, cross), low + rise * lift + .085f * (lift - settle), toeOff * .48f);
    }

    private readonly void StepDown(ActorRig rig) {
        // Distance decreases on descent. The high heel lifts about a toe planted just inside the lip.
        float heel = Mathf.SmoothStep(-.81f, -.59f, distance) * (1 - Mathf.SmoothStep(-.16f, .15f, distance));
        float across = .169f - .36f * (1 - Mathf.SmoothStep(-.68f, -.50f, distance))
            - .65f * (1 - Mathf.SmoothStep(-.91f, -.63f, distance)) + Mathf.Max(0, distance - .37f);
        float sole = rise * Mathf.SmoothStep(-.91f, -.60f, distance) +
            .055f * (Mathf.SmoothStep(-.91f, -.64f, distance) - Mathf.SmoothStep(-.56f, -.49f, distance))
            + .045f * Mathf.SmoothStep(.43f, .63f, distance);
        Place(rig, upperLeft, upperAnchor + uphill * across, low + sole, Mathf.DegToRad(68) * heel);

        // Reach the other boot out in front of the face before lowering it onto the sand.
        across = -.50f + .34f * Mathf.SmoothStep(-.22f, .12f, distance) + .74f * Mathf.SmoothStep(.12f, .47f, distance)
            - Mathf.Max(0, -distance - .72f) + Mathf.Max(0, distance - .78f);
        sole = rise * Mathf.SmoothStep(-.45f, .10f, distance) +
            .095f * (Mathf.SmoothStep(-.45f, -.13f, distance) - Mathf.SmoothStep(.32f, .52f, distance));
        heel = Mathf.SmoothStep(-.44f, -.23f, distance) * (1 - Mathf.SmoothStep(-.05f, .15f, distance));
        Place(rig, !upperLeft, lowerAnchor + uphill * across, low + sole, Mathf.DegToRad(12) * heel);
    }

    private readonly void Place(ActorRig rig, bool left, Vector2 mark, float sole, float tilt = 0) {
        var root = rig.Root.Transform;
        var facing = new Basis(Vector3.Up, Yaw);
        var boot = facing * new Basis(Vector3.Right, tilt);
        // Roll about the ball of the foot while it still carries weight.
        var toe = new Vector3(0, -ActorAnimation.AboveSole, ActorAnimation.Toe);
        mark += alongLip;
        var ankle = root.AffineInverse() * (new Vector3(mark.X, sole + ActorAnimation.AboveSole, mark.Y) + facing * toe - boot * toe);
        boot = root.Basis.Transposed() * boot;
        if (weight < 1) {
            var drawn = rig.BootTransform(left);
            ankle = drawn.Origin.Lerp(ankle, weight);
            boot = drawn.Basis.Slerp(boot, weight);
        }
        rig.PlaceBoot(left, ankle, boot, stepOver: true);
    }
}
