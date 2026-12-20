using Godot;
using static ChopChopMeow.CrossingProfiles;

namespace ChopChopMeow;

/// <summary>Fits a crossing's keyed weight shift, hand plants and boot plants to the measured lip.</summary>
internal struct SurfaceCrossingPose {
    private const float PalmDown = .60f, PalmLeaves = .71f, PalmClear = .82f;
    private SurfaceCrossing crossing;
    private World? slopingSurface;
    private float phase, weight, leftKneeTurn, rightKneeTurn, kneeReturn, travelOn;
    private bool leadLeft;
    private Vector2 feetFacing;
    private Profile profile;
    private Vector3? palmLeft, palmRight;

    internal float Yaw { get; private set; }

    internal Pose Stand(World world, Pose gait, SurfaceCrossing crossing, float phase, float yaw,
        bool keepFacing, out float height, float travelOn = 0) {
        bool handLanding = crossing.Tier == SurfaceCrossingTier.HandLanding;
        var approach = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        var along = (crossing.End - crossing.Start).Normalized();
        var toward = crossing.ToHeight > crossing.FromHeight ? crossing.Up : -crossing.Up;
        if (this.crossing != crossing || phase + .06f < this.phase) {
            profile = Profiles[(int)crossing.Tier];
            leftKneeTurn = rightKneeTurn = 0;
            leadLeft = gait.SwingL >= gait.SwingR;
            feetFacing = handLanding ? along : keepFacing ? approach : profile.Hands > 0 ? toward : along;
            if (handLanding) {
                var side = BodySide.Out(along, BodySide.Left);
                palmLeft = crossing.LandingPalm(world, side);
                palmRight = crossing.LandingPalm(world, -side);
                if (leadLeft ? !palmRight.HasValue : !palmLeft.HasValue) leadLeft = !leadLeft;
            } else if (profile.Hands > 0) {
                var side = BodySide.Out(feetFacing, BodySide.Left).Slide(crossing.Up);
                side = side.LengthSquared() > .01f ? side.Normalized() : BodySide.Out(crossing.Up, BodySide.Left);
                palmLeft = crossing.Handhold(world, side);
                palmRight = crossing.Handhold(world, -side);
            }
        }
        kneeReturn = 8 * Mathf.Max(0, phase - this.phase);
        this.travelOn = travelOn;
        this.crossing = crossing;
        this.phase = phase;
        slopingSurface = crossing.Sloping ? world : null;
        // Let the landing's trailing boot meet the running cycle over more than one recovery stride key.
        float settle = crossing.Tier == SurfaceCrossingTier.HopDown ? .73f : .85f;
        weight = Window(phase, 0, .18f, settle, 1);
        var body = At(profile.Body, phase);
        // Turn to the lip after an angled approach without moving a first-person view or disturbing a plant.
        Yaw = keepFacing ? yaw : Mathf.LerpAngle(yaw, ActorAnimation.Yaw(feetFacing, yaw), weight);
        height = crossing.BodyAt(world, phase, travelOn).Height;
        float sideLean = leadLeft ? body.Side : -body.Side;
        var keyed = gait with {
            Hips = body.Hips,
            Lean = body.Lean,
            Head = body.Head,
            Sway = sideLean,
            Twist = sideLean * 1.25f,
            RaiseL = body.Arm + (leadLeft ? -1 : 1) * body.Counter,
            RaiseR = body.Arm + (leadLeft ? 1 : -1) * body.Counter,
            OutL = body.Out,
            OutR = body.Out,
            ElbowL = body.Elbow,
            ElbowR = body.Elbow
        };
        if (keepFacing && profile.Hands > 0) {
            var local = new Basis(Vector3.Up, -Yaw) * H3(toward);
            var tilt = new Basis(Vector3.Up.Cross(local).Normalized(), Mathf.DegToRad(body.Lean));
            var angles = (tilt * new Basis(Vector3.Up, Mathf.DegToRad(sideLean))).GetEuler() * (180 / Mathf.Pi);
            keyed = keyed with { Lean = angles.X, Twist = angles.Y, Sway = angles.Z };
        }
        if (handLanding) {
            float counterbalance = Window(phase, .35f, .62f, .71f, .91f);
            keyed = ArmReach.WithArm(keyed, leadLeft, -22, 79, 17, counterbalance);
            if (keepFacing) {
                float turn = Mathf.AngleDifference(Yaw, ActorAnimation.Yaw(feetFacing, Yaw));
                var angles = (new Basis(Vector3.Up, turn * counterbalance) * ArmReach.TrunkBasis(keyed)).GetEuler() * (180 / Mathf.Pi);
                keyed = keyed with { Lean = angles.X, Twist = angles.Y, Sway = angles.Z };
            }
        }
        return Pose.Lerp(gait, keyed, weight);
    }

    /// <summary>Keeps a carried tool clear of the face during the transfer.</summary>
    internal static Pose ClearTool(Pose pose, float weight) {
        if (weight <= 0) return pose;
        var ready = Basis.FromEuler(new Vector3(Mathf.DegToRad(-30), 0, Mathf.DegToRad(-18)));
        var held = ArmReach.TrunkBasis(pose).Transposed() * ready;
        var angles = held.GetEuler(EulerOrder.Xzy) * (180 / Mathf.Pi);
        pose = ArmReach.WithArm(pose, false, -angles.X, -angles.Z, 89, weight);
        return pose with { ArmRollR = Mathf.Lerp(pose.ArmRollR, angles.Y, weight) };
    }

    /// <summary>Places the supporting pads after the pose knows which hands are free to plant.</summary>
    internal readonly Pose Brace(Pose pose, Transform3D root, bool leftFree, bool rightFree) {
        if (crossing.Tier == SurfaceCrossingTier.HandLanding) {
            bool braceLeft = !leadLeft;
            var pad = braceLeft ? palmLeft : palmRight;
            float hold = Window(phase, .45f, PalmDown, PalmLeaves, PalmClear);
            return hold > 0 && (braceLeft ? leftFree : rightFree) && pad is Vector3 contact
                ? PlantPalm(pose, root, contact, braceLeft, hold, landing: true) : pose;
        }
        if (profile.Hands == 0 || weight <= 0) return pose;
        if (profile.Hands == 1) {
            if (SingleBraceHand(leftFree, rightFree) is not bool useLeft) return pose;
            leftFree = useLeft; rightFree = !useLeft;
        }
        float reach = Window(phase, .08f, profile.HandPlant, profile.HandRelease, profile.HandRelease + .14f);
        if (reach <= 0) return pose;
        if (leftFree && palmLeft is Vector3 left) pose = PlantPalm(pose, root, left, true, reach);
        if (rightFree && palmRight is Vector3 right) pose = PlantPalm(pose, root, right, false, reach);
        return pose;
    }

    /// <summary>The free hand to plant, normally the one opposite the leading boot.</summary>
    internal readonly bool? SingleBraceHand(bool leftFree, bool rightFree) {
        if (profile.Hands != 1) return null;
        bool canLeft = leftFree && palmLeft.HasValue, canRight = rightFree && palmRight.HasValue;
        if (!canLeft) return canRight ? false : null;
        if (!canRight) return true;
        float beside = BodySide.Out(feetFacing, BodySide.Left).Dot(crossing.Up);
        return Mathf.Abs(beside) > .4f ? beside > 0 : !leadLeft;
    }

    private readonly Pose PlantPalm(Pose pose, Transform3D root, Vector3 pad, bool left, float reach, bool landing = false) {
        var rest = ArmReach.FromTrunk(pose, ArmReach.PastFist(pose, left, ActorRig.HandPadReach));
        var point = (root * rest).Lerp(pad, reach);
        var horizontal = new Vector2(point.X, point.Z);
        float over = Mathf.SmoothStep(-.15f, -.035f, (horizontal - crossing.Edge).Dot(crossing.Up));
        float clearance = Mathf.Sin(reach * Mathf.Pi) * .085f;
        point.Y = Mathf.Lerp(point.Y, Mathf.Max(point.Y, pad.Y), landing ? 1 : over) + clearance;
        var inTrunk = ArmReach.ToTrunk(pose, root.AffineInverse() * point);
        var oldElbow = new Basis(Vector3.Right, Mathf.DegToRad(-(left ? pose.RaiseL : pose.RaiseR))) * Vector3.Down;
        float side = left ? BodySide.Left : BodySide.Right;
        float pressing = crossing.Tier == SurfaceCrossingTier.MuscleUp ? Mathf.SmoothStep(.42f, .66f, phase) : 1;
        var elbowOut = landing ? new Vector3(side * 1.25f, .30f, -.62f) : new Vector3(side * 1.35f, .95f * pressing, -.52f);
        var bend = ArmReach.TrunkBasis(pose).Transposed() * elbowOut;
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(inTrunk, left, oldElbow.Lerp(bend, reach), ActorRig.Palm,
            forearm: ActorRig.Forearm + ActorRig.HandPadReach);
        pose = ArmReach.WithArm(pose, left, raise, outward, elbow, 1);
        return left ? pose with { ArmRollL = roll } : pose with { ArmRollR = roll };
    }

    internal void PlaceBoots(ActorRig rig) {
        if (weight <= 0) return;
        Place(rig, leadLeft, At(profile.Lead, phase), lead: true);
        Place(rig, !leadLeft, At(profile.Trail, phase), lead: false);
    }

    private void Place(ActorRig rig, bool left, Foot foot, bool lead) {
        int bodySide = left ? BodySide.Left : BodySide.Right;
        var side = BodySide.Out(feetFacing, bodySide);
        var mark = crossing.Edge + crossing.Up * foot.Across + side * (ActorAnimation.LegSide + foot.Aside);
        float sole = Mathf.Lerp(Mathf.Min(crossing.FromHeight, crossing.ToHeight),
            Mathf.Max(crossing.FromHeight, crossing.ToHeight), foot.Level) + foot.Clearance;
        float bootWeight = weight;
        var kneeOut = new Vector3(bodySide * 2, .8f, .7f);
        Vector3? bend = lead && foot.Aside > .08f ? Vector3.Back.Lerp(kneeOut, Mathf.SmoothStep(.08f, .24f, foot.Aside)) : null;
        bool landing = crossing.Tier == SurfaceCrossingTier.HandLanding;
        float tilt = foot.Toe;
        if (landing) {
            // Keep the front boot down while the hips rise. The back boot takes the first step out of the landing.
            var planted = crossing.End - feetFacing * (lead ? .16f : .81f) + side * (lead ? .19f : .15f);
            mark = mark.Lerp(planted, Mathf.SmoothStep(.24f, Touchdown, phase));
            float step = lead
                ? (1 - travelOn) * Mathf.SmoothStep(.91f, .995f, phase)
                : Mathf.SmoothStep(.76f, Mathf.Lerp(.93f, .97f, travelOn), phase);
            var next = crossing.End + side * ActorAnimation.LegSide + feetFacing * (!lead ? .20f * travelOn : 0);
            mark = mark.Lerp(next, step);
            sole += Mathf.Sin(Mathf.Pi * step) * (lead ? .048f : .115f);
            tilt = Mathf.Lerp(tilt, !lead ? -12 * travelOn : 0, step);
            bootWeight = Window(phase, 0, .18f, Mathf.Lerp(.97f, .86f, travelOn), 1);
            if (!lead) {
                var low = new Vector3(bodySide * .95f, -.60f, .90f);
                bend = Vector3.Back.Lerp(low, Window(phase, .45f, .60f, .70f, .86f));
            }
        }
        if (slopingSurface is World slope) FollowSlope(slope, mark, foot.Level, ref sole, ref tilt);
        var root = rig.Root.Transform;
        var upright = root.Basis.Orthonormalized();
        var flat = new Basis(Vector3.Up, ActorAnimation.Yaw(feetFacing, Yaw));
        var boot = flat * new Basis(Vector3.Right, Mathf.DegToRad(tilt));
        var toe = new Vector3(0, -ActorAnimation.AboveSole, ActorAnimation.Toe);
        var flatAnkle = new Vector3(mark.X, sole + ActorAnimation.AboveSole, mark.Y);
        var ankle = root.AffineInverse() * (flatAnkle + flat * toe - boot * toe);
        var drawn = rig.BootTransform(left);
        var posed = drawn.Origin.Lerp(ankle, bootWeight);
        var posedBoot = drawn.Basis.Slerp(upright.Transposed() * boot, bootWeight);
        var uphill = upright.Transposed() * H3(crossing.Up);
        float bottom = Mathf.Min(crossing.ToHeight, crossing.FromHeight);
        bool protectKnee = landing && phase >= Touchdown;
        if (protectKnee && slopingSurface is World slopedLanding) bottom = slopedLanding.WalkingHeight(Ground(root.Origin), bottom);
        var lip = new ActorRig.LegLip(uphill, (crossing.Edge - Ground(root.Origin)).Dot(crossing.Up),
            Mathf.Max(crossing.ToHeight, crossing.FromHeight) - root.Origin.Y, bottom - root.Origin.Y, protectKnee);
        posed = slopingSurface is World sloping ? ClearSlopingBoot(sloping, root, posed, posedBoot, lip) : ClearBoot(posed, posedBoot, lip);
        ref float turn = ref (left ? ref leftKneeTurn : ref rightKneeTurn);
        turn = rig.PlaceBoot(left, posed, posedBoot, stepOver: true, lip: lip,
            bendToward: bend,
            kneeTurn: crossing.Tier == SurfaceCrossingTier.HandStep ? new ActorRig.KneeTurn(turn, kneeReturn) : null);
    }

    private readonly void FollowSlope(World world, Vector2 mark, float level, ref float sole, ref float tilt) {
        var toe = mark + feetFacing * ActorAnimation.Toe;
        var heel = mark - feetFacing * ActorAnimation.Heel;
        bool uphill = (toe - crossing.Edge).Dot(crossing.Up) >= 0;
        if (uphill != ((heel - crossing.Edge).Dot(crossing.Up) >= 0) || !world.GroundOpen(toe) || !world.GroundOpen(heel)) return;
        float support = uphill ? Mathf.Max(crossing.FromHeight, crossing.ToHeight) : Mathf.Min(crossing.FromHeight, crossing.ToHeight);
        float weight = uphill ? level : 1 - level;
        float toeHeight = world.WalkingHeight(toe), heelHeight = world.WalkingHeight(heel);
        // The toe is the fixed point when a boot rolls. Tilt it along the floor before adding that roll.
        sole += weight * (toeHeight - support);
        tilt += weight * Mathf.RadToDeg(Mathf.Atan2(heelHeight - toeHeight, ActorAnimation.Toe + ActorAnimation.Heel));
    }

    private static Vector3 ClearSlopingBoot(World world, Transform3D root, Vector3 ankle, Basis boot, ActorRig.LegLip lip) {
        var toe = ankle + boot * new Vector3(0, -ActorAnimation.AboveSole, ActorAnimation.Toe);
        var heel = ankle + boot * new Vector3(0, -ActorAnimation.AboveSole, -ActorAnimation.Heel);
        bool uphill = toe.Dot(lip.Uphill) >= lip.Face;
        if (uphill != (heel.Dot(lip.Uphill) >= lip.Face)) return ClearBoot(ankle, boot, lip);
        var toeAt = root * toe;
        var heelAt = root * heel;
        float support = (uphill ? lip.Top : lip.Bottom) + root.Origin.Y;
        float toeLift = world.WalkingHeight(Ground(toeAt), support) - toeAt.Y;
        float heelLift = world.WalkingHeight(Ground(heelAt), support) - heelAt.Y;
        return ankle + Vector3.Up * Mathf.Max(0, Mathf.Max(toeLift, heelLift));
    }

    private static Vector3 ClearBoot(Vector3 ankle, Basis boot, ActorRig.LegLip lip) {
        var toe = ankle + boot * new Vector3(0, -ActorAnimation.AboveSole, ActorAnimation.Toe);
        var heel = ankle + boot * new Vector3(0, -ActorAnimation.AboveSole, -ActorAnimation.Heel);
        float front = Mathf.Max(toe.Dot(lip.Uphill), heel.Dot(lip.Uphill)) - lip.Face;
        float sole = Mathf.Min(toe.Y, heel.Y);
        float clearFloor = Mathf.Max(0, lip.Bottom - sole);
        ankle += Vector3.Up * clearFloor;
        sole += clearFloor;
        if (front < -.008f || sole >= lip.Top) return ankle;
        // A foot partly below the face stays off it. Once clear in height it may swing all the way over.
        if (front < .065f) return ankle - lip.Uphill * (front + .008f);
        return ankle + Vector3.Up * (lip.Top - sole);
    }

    private static Vector3 H3(Vector2 ground) => new(ground.X, 0, ground.Y);
    private static Vector2 Ground(Vector3 at) => new(at.X, at.Z);
}
