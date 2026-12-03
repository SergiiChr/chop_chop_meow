using Godot;

namespace ChopChopMeow;

/// <summary>Fits a crossing's keyed weight shift, hand plants and boot plants to the measured lip.</summary>
internal struct SurfaceCrossingPose {
    private const float Touchdown = .53f, PalmDown = .60f, PalmLeaves = .71f, PalmClear = .82f;
    private const float RiseFrom = .70f, CrouchTravel = .62f;
    private SurfaceCrossing crossing;
    private World? slopingSurface;
    private float phase, weight, leftKneeTurn, rightKneeTurn, kneeReturn, travelOn;
    private bool leadLeft;
    private Vector2 feetFacing;
    private Profile profile;
    private Vector3? palmLeft, palmRight;

    internal float Yaw { get; private set; }
    internal Vector2 Offset { get; private set; }

    internal Pose Stand(World world, Pose gait, SurfaceCrossing crossing, float phase, Vector2 at, float yaw,
        bool keepFacing, out float height, bool movingOn = false) {
        bool handLanding = crossing.Tier == SurfaceCrossingTier.HandLanding;
        var approach = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        var along = (crossing.End - crossing.Start).Normalized();
        var toward = crossing.ToHeight > crossing.FromHeight ? crossing.Up : -crossing.Up;
        if (this.crossing != crossing || phase + .06f < this.phase) {
            profile = Profiles[(int)crossing.Tier];
            leftKneeTurn = rightKneeTurn = 0;
            leadLeft = gait.SwingL >= gait.SwingR;
            feetFacing = handLanding ? along : keepFacing ? approach : profile.Hands > 0 ? toward : along;
            travelOn = movingOn ? 1 : 0;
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
        travelOn = Mathf.MoveToward(travelOn, movingOn ? 1 : 0, kneeReturn);
        this.crossing = crossing;
        this.phase = phase;
        slopingSurface = crossing.Sloping ? world : null;
        // Let the landing's trailing boot meet the running cycle over more than one recovery stride key.
        float settle = crossing.Tier == SurfaceCrossingTier.HopDown ? .73f : .85f;
        weight = Window(phase, 0, .18f, settle, 1);
        var body = At(profile.Body, phase);
        if (handLanding && phase > RiseFrom) {
            float rise = Ramp(phase, RiseFrom, 1);
            // Come to rest over the feet, or carry a little momentum into the next stride.
            float progress = Mathf.Lerp(rise * rise * (3 - 2 * rise), rise * rise, travelOn);
            body = body with { Travel = Mathf.Lerp(CrouchTravel, 1, progress) };
        }
        // Turn to the lip after an angled approach without moving a first-person view or disturbing a plant.
        Yaw = keepFacing ? yaw : Mathf.LerpAngle(yaw, ActorAnimation.Yaw(feetFacing, yaw), weight);
        var onPath = body.Travel < 0 ? crossing.Edge.Lerp(crossing.Start, -body.Travel)
            : crossing.Edge.Lerp(crossing.End, body.Travel);
        var fromLip = onPath - crossing.Edge;
        float directness = Mathf.Abs(along.Dot(crossing.Up));
        float oblique = 1 - Mathf.SmoothStep(.35f, .70f, directness);
        // A glancing approach still has to shift its weight across the edge, not just travel along the face.
        float weightShift = Window(phase, 0, .19f, .79f, 1);
        if (!handLanding && (profile.Hands > 0 || oblique > 0))
            onPath -= fromLip.Slide(crossing.Up) * (weightShift * (profile.Hands > 0 ? 1 : oblique));
        if (!handLanding && oblique > 0) {
            var support = body.Travel < 0 ? crossing.Start : crossing.End;
            float across = (support - crossing.Edge).Dot(crossing.Up);
            float reach = Mathf.Max(Mathf.Abs(across), support.DistanceTo(crossing.Edge) * .66f);
            float needed = Mathf.Abs(body.Travel) * Mathf.Sign(across) * reach;
            onPath += crossing.Up * ((needed - fromLip.Dot(crossing.Up)) * weightShift * oblique);
        }
        // At a grazing angle, leave space between the hips and the lifted heel before loading the front foot.
        if (crossing.Tier == SurfaceCrossingTier.HandStep)
            onPath -= crossing.Up * (.14f * oblique * Window(phase, .055f, .17f, .26f, .40f));
        Offset = onPath - at;
        float level = body.Level, clearance = 0;
        if (profile.FlightEnd > profile.FlightStart) {
            float air = Ramp(phase, profile.FlightStart, profile.FlightEnd);
            level = air * air;
            clearance = profile.LaunchLift * (4 * air * (1 - air));
        }
        float fromHeight = crossing.FromHeight, toHeight = crossing.ToHeight;
        if (slopingSurface != null) {
            // Use the actual support on each side without stepping the body up or down at the face itself.
            if (body.Travel < 0) fromHeight = phase <= 0 ? crossing.StartHeight :
                world.WalkingHeight(crossing.Edge.Lerp(crossing.Start, -body.Travel), fromHeight);
            if (body.Travel > 0) toHeight = phase >= 1 ? crossing.EndHeight :
                world.WalkingHeight(crossing.Edge.Lerp(crossing.End, body.Travel), toHeight);
        }
        height = Mathf.Lerp(fromHeight, toHeight, level) + clearance;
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
    private static float Ramp(float t, float from, float to) => Mathf.Clamp((t - from) / (to - from), 0, 1);

    private static float Window(float t, float start, float hold, float release, float end) =>
        Mathf.SmoothStep(start, hold, t) * (1 - Mathf.SmoothStep(release, end, t));

    private static Body At(Body[] keys, float t) {
        for (int i = 1; i < keys.Length; i++) {
            var a = keys[i - 1];
            var b = keys[i];
            if (t > b.Time) continue;
            float u = Ramp(t, a.Time, b.Time);
            float pose = u * u * (3 - 2 * u);
            return new Body(t, Mathf.Lerp(a.Travel, b.Travel, u), Mathf.Lerp(a.Level, b.Level, pose), Mathf.Lerp(a.Hips, b.Hips, pose),
                Mathf.Lerp(a.Lean, b.Lean, pose), Mathf.Lerp(a.Head, b.Head, pose), Mathf.Lerp(a.Side, b.Side, pose),
                Mathf.Lerp(a.Arm, b.Arm, pose), Mathf.Lerp(a.Counter, b.Counter, pose), Mathf.Lerp(a.Out, b.Out, pose), Mathf.Lerp(a.Elbow, b.Elbow, pose));
        }
        return keys[^1];
    }

    private static Foot At(Foot[] keys, float t) {
        for (int i = 1; i < keys.Length; i++) {
            var a = keys[i - 1];
            var b = keys[i];
            if (t > b.Time) continue;
            float u = Mathf.SmoothStep(a.Time, b.Time, t);
            return new Foot(t, Mathf.Lerp(a.Across, b.Across, u), Mathf.Lerp(a.Level, b.Level, u),
                Mathf.Lerp(a.Clearance, b.Clearance, u), Mathf.Lerp(a.Toe, b.Toe, u), Mathf.Lerp(a.Aside, b.Aside, u));
        }
        return keys[^1];
    }

    // Travel is relative to the lip (-1 at Start, 1 at End). Level moves from the starting surface to the destination.
    private readonly record struct Body(float Time, float Travel, float Level, float Hips = .77f,
        float Lean = 0, float Head = 0, float Side = 0, float Arm = 10, float Counter = 13, float Out = 9, float Elbow = 18);

    // The sole may stay on one surface, arc clear over the lip, or turn about the toe while it pushes.
    private readonly record struct Foot(float Time, float Across, float Level, float Clearance = 0, float Toe = 0, float Aside = 0);

    private readonly record struct Profile(Body[] Body, Foot[] Lead, Foot[] Trail, int Hands = 0,
        float HandPlant = 0, float HandRelease = 0, float FlightStart = 0, float FlightEnd = 0, float LaunchLift = 0);

    private static readonly Profile[] Profiles = [
        // Step up. No separate crouch. The higher foot takes the weight of an otherwise ordinary stride.
        new(
            [new(0, -1, 0), new(.32f, -.35f, .1f, .756f, 5), new(.52f, -.04f, .56f, .765f, 7),
                new(.72f, .42f, .99f, .767f, 3), new(1, 1, 1)],
            [new(0, -.74f, 0), new(.22f, -.20f, 1, .07f, -9), new(.38f, .20f, 1), new(.73f, .20f, 1, 0, 16), new(1, .79f, 1)],
            [new(0, -.64f, 0), new(.48f, -.38f, 0), new(.58f, -.38f, 0, 0, 31), new(.70f, -.19f, 1, .08f, 18), new(.89f, .64f, 1), new(1, .64f, 1)]),
        // Push step. Dwell over the upper boot and extend the lower leg to push through the raised heel.
        new(
            [new(0, -1, 0), new(.22f, -.63f, 0, .68f, 13, 6), new(.37f, -.32f, .08f, .72f, 22, 8, -4, 17),
                new(.57f, -.04f, .57f, .75f, 26, 8, -5, 26), new(.78f, .48f, 1, .77f, 10), new(1, 1, 1)],
            [new(0, -.76f, 0), new(.25f, -.20f, 1, .11f, -13), new(.38f, .22f, 1), new(.80f, .22f, 1, 0, 14), new(1, .81f, 1)],
            [new(0, -.68f, 0), new(.28f, -.44f, 0), new(.52f, -.44f, 0, 0, 27), new(.60f, -.44f, 0, 0, 42),
                new(.72f, -.18f, 1, .105f, 7), new(.88f, .65f, 1), new(1, .65f, 1)]),
        // Hand step. One low, forward shoulder loads over the opposite knee and palm.
        new(
            [new(0, -1, 0), new(.19f, -.61f, 0, .65f, 42, 13, 5, 30, 16, 18, 29),
                new(.36f, -.44f, .06f, .64f, 56, 16, 8, 38, 12, 23, 44),
                new(.52f, -.22f, .27f, .60f, 60, 19, 9, 32, 18, 25, 44),
                new(.66f, .12f, .72f, .66f, 48, 15, 7), new(.82f, .50f, 1, .73f, 23, 8), new(1, 1, 1)],
            [new(0, -.73f, 0), new(.28f, -.13f, 1, .08f, -10), new(.41f, .23f, 1), new(.75f, .23f, 1),
                new(.84f, .23f, 1, 0, 24), new(1, .81f, 1)],
            [new(0, -.68f, 0), new(.25f, -.49f, 0), new(.51f, -.49f, 0, 0, 38),
                new(.62f, -.36f, .49f, .085f, 29), new(.74f, -.15f, 1, .13f), new(.89f, .64f, 1), new(1, .64f, 1)],
            Hands: 1, HandPlant: .25f, HandRelease: .56f),
        // Leg over. The raised knee goes out around its hand, then the hips follow the sole onto the top.
        new(
            [new(0, -1, 0), new(.18f, -.53f, .04f, .65f, 46, 13, 2, 40, 0, 21, 34),
                new(.34f, -.39f, .19f, .63f, 57, 17, -5, 50, 0, 26, 52),
                new(.52f, -.25f, .38f, .54f, 60, 19, -14, 50, 0, 28, 54),
                new(.67f, .03f, .65f, .48f, 62, 13, -13), new(.79f, .31f, .94f, .62f, 33, 9, -5), new(1, 1, 1)],
            [new(0, -.72f, 0), new(.23f, -.30f, .46f, .06f, -22, .20f), new(.48f, -.18f, 1, .18f, -8, .36f),
                new(.61f, .25f, 1, 0, 0, .29f), new(.79f, .25f, 1, 0, 16, .29f), new(1, .83f, 1)],
            [new(0, -.69f, 0), new(.29f, -.40f, 0, 0, 24), new(.44f, -.40f, 0, 0, 48),
                new(.57f, -.24f, .65f, .09f, 13), new(.70f, -.15f, 1, .14f, 7), new(.88f, .57f, 1), new(1, .57f, 1)],
            Hands: 2, HandPlant: .22f, HandRelease: .68f),
        // Muscle up. Take off into a high grip, pull chest past the edge, then press while the boots tuck.
        new(
            [new(0, -1, 0), new(.12f, -.65f, 0, .64f, 3, -8, 0, 58, 0, 16, 22),
                new(.25f, -.42f, .25f, .62f, -6, -20, 0, 135, 0, 18, 23),
                new(.42f, -.30f, .42f, .60f, 2, -11, 0, 145, 0, 22, 52),
                new(.55f, -.26f, .57f, .58f, 38, 5, 0, 75, 0, 23, 71),
                new(.68f, -.19f, .77f, .49f, 62, 16, 0, 46, 0, 24, 52),
                new(.81f, .11f, .94f, .46f, 48, 15, -5), new(.91f, .53f, 1, .63f, 24, 10), new(1, 1, 1)],
            [new(0, -.67f, 0), new(.13f, -.43f, 0, 0, 27), new(.29f, -.175f, .23f, 0, -82),
                new(.43f, -.175f, .23f, 0, -77), new(.58f, -.27f, .56f, .04f, 10), new(.73f, -.18f, 1, .12f, 21, .12f),
                new(.83f, .27f, 1, 0, 0, .12f), new(1, .83f, 1)],
            [new(0, -.72f, 0), new(.17f, -.42f, 0, 0, 38), new(.36f, -.175f, .41f, 0, -76),
                new(.53f, -.24f, .45f, .07f, 32), new(.79f, -.16f, 1, .14f, 22), new(.95f, .65f, 1), new(1, .65f, 1)],
            Hands: 2, HandPlant: .24f, HandRelease: .74f),
        // Step down. Lower on the upper stance leg and catch the lower ground with the other boot.
        new(
            [new(0, -1, 0), new(.24f, -.44f, .16f, .69f, 9, 7, 1), new(.44f, -.10f, .61f, .72f, 12, 8, 3),
                new(.63f, .40f, 1, .69f, 10, 3), new(.82f, .70f, 1, .75f, 4), new(1, 1, 1)],
            [new(0, .64f, 1), new(.22f, .10f, 1, .06f, 8), new(.33f, -.20f, .58f, .02f, 21),
                new(.47f, -.47f, 0, 0, 8), new(.76f, -.47f, 0), new(1, -.86f, 0)],
            [new(0, .73f, 1), new(.23f, .19f, 1), new(.47f, .19f, 1, 0, 35), new(.56f, .19f, 1, 0, 46),
                new(.67f, -.08f, 1, .08f, 19), new(.86f, -.65f, 0), new(1, -.65f, 0)]),
        // Hop down. A little air between a one-foot takeoff and an almost staggered landing.
        new(
            [new(0, -1, 0), new(.22f, -.22f, 0, .73f, 7, 6, 0, 21, 16, 16, 32),
                new(.34f, .06f, 0, .71f, 10, 5, 0, 36, 13, 23, 48), new(.55f, .51f, 1, .73f, 10, 9, 0, 45, 8, 23, 55),
                new(.67f, .60f, 1, .60f, 19, 8, 0, 46, 7, 22, 53), new(.82f, .77f, 1, .73f, 8), new(1, 1, 1)],
            [new(0, .64f, 1), new(.25f, -.06f, 1, .12f, 5), new(.40f, -.31f, .79f, .04f, 18),
                new(.57f, -.53f, 0, 0, 11), new(.76f, -.53f, 0), new(1, -.91f, 0)],
            [new(0, .72f, 1), new(.18f, .19f, 1), new(.26f, .19f, 1, 0, 38), new(.40f, -.20f, .84f, .09f, 17),
                new(.62f, -.43f, 0), new(.74f, -.43f, 0, 0, 14), new(.92f, -.81f, 0), new(1, -.81f, 0)],
            FlightStart: .26f, FlightEnd: .57f, LaunchLift: .055f),
        // Jump down. More flight and a two-foot catch before the knees and arms absorb the landing.
        new(
            [new(0, -1, 0), new(.14f, -.43f, 0, .63f, 17, 5, 0, -18, 5, 19, 31),
                new(.26f, -.10f, 0, .76f, 5, 6, 0, 39, 11, 23, 36), new(.48f, .37f, 1, .68f, 12, 10, 0, 53, 4, 24, 52),
                new(.60f, .57f, 1, .74f, 12, 10, 0, 58, 3, 22, 46), new(.73f, .62f, 1, .48f, 41, 19, 0, 79, 5, 22, 64),
                new(.87f, .73f, 1, .64f, 20, 8, 0, 42, 8, 17, 37), new(1, 1, 1)],
            [new(0, .65f, 1), new(.25f, -.08f, 1, .13f, -6), new(.42f, -.31f, .83f, .14f, 27),
                new(.60f, -.55f, 0, 0, 13), new(.81f, -.55f, 0), new(1, -.98f, 0)],
            [new(0, .72f, 1), new(.17f, .19f, 1), new(.25f, .19f, 1, 0, 45), new(.42f, -.23f, .81f, .17f, 18),
                new(.60f, -.48f, 0, 0, 14), new(.80f, -.48f, 0, 0, 12), new(.97f, -.81f, 0), new(1, -.81f, 0)],
            FlightStart: .25f, FlightEnd: .60f, LaunchLift: .084f),
        // Hand landing. Catch the fall in a low split stance, then leave the floor by the leading boot.
        new(
            [new(0, -1, 0), new(.12f, -.40f, 0, .68f, 13, 5, 0, -5, 7, 21, 24),
                new(.21f, -.05f, 0, .75f, 8, 4, 0, 27, 8, 24, 34),
                new(.38f, .31f, .8f, .70f, 12, 8, 0, 49, 9, 36, 34),
                new(Touchdown, .56f, 1, .69f, 23, 15, 7, 62, 14, 27, 40),
                new(.59f, .60f, 1, .38f, 47, 22, 22, 36, 11, 31, 33),
                new(.65f, CrouchTravel, 1, .32f, 55, 28, 24, 20, 10, 33, 29),
                new(RiseFrom, CrouchTravel, 1, .34f, 51, 25, 22, 20, 9, 30, 28),
                new(.79f, .73f, 1, .52f, 34, 18, 12, 24, 9, 28, 33),
                new(.90f, .90f, 1, .73f, 14, 8, 4, 21, 8, 18, 29), new(1, 1, 1)],
            [new(0, .65f, 1), new(.22f, -.08f, 1, .11f, -3), new(.36f, -.33f, .76f, .14f, 20),
                new(.46f, -.65f, .39f, .05f, 10), new(Touchdown, -1.04f, 0), new(1, -1.04f, 0)],
            [new(0, .71f, 1), new(.15f, .19f, 1), new(.22f, .19f, 1, 0, 43), new(.36f, -.21f, .78f, .12f, 25),
                new(.48f, -.42f, .28f, .06f, 39), new(Touchdown, -.49f, 0, 0, 30),
                new(.62f, -.49f, 0, 0, 54), new(.76f, -.49f, 0, 0, 54), new(1, -.49f, 0, 0, 54)],
            FlightStart: .21f, FlightEnd: Touchdown, LaunchLift: .034f)
    ];
}
