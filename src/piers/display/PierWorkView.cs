using Godot;

namespace ChopChopMeow;

/// <summary>Places the boat builder's hands on the rib, plank, hammer or stern as the work moves through the shed.</summary>
internal static class PierWorkView {
    internal readonly record struct WorkPose(Transform3D Root, Pose Body, Vector3 Left, Vector3 Right,
        Transform3D Piece, Basis Hammer, int HeldRib, float Strike, Vector3? LeftBoot = null, Vector3? RightBoot = null, bool Hammering = false);

    internal static void Show(PierProp model, Thing pier, ActorRig rig, float progress, float seaLevel) {
        var frame = model.Body.GlobalTransform;
        var work = At(pier, progress, seaLevel);
        rig.Root.GlobalTransform = frame * work.Root;
        ShowPose(rig, work);
        if (work.HeldRib >= 0) model.HoldRib(work.HeldRib, work.Piece);
        bool planking = pier.BoatStage == BoatStage.Planking;
        var tool = new Transform3D(work.Hammer, work.Root * rig.Fist(false));
        model.SetPlanking(planking, frame * work.Piece, frame * tool);
    }

    internal static void ShowPose(ActorRig rig, WorkPose work) {
        rig.Show(HandsAt(work), null, false);
        if (work.LeftBoot is Vector3 left) rig.PlaceBoot(true, left, Basis.Identity);
        if (work.RightBoot is Vector3 right) rig.PlaceBoot(false, right, Basis.Identity);
    }

    internal static Pose HandsAt(WorkPose work) {
        var (left, leftRoll) = ArmReach.Reaching(work.Body, work.Left, work.Root, left: true,
            elbowToward: new(.76f, -.78f, -.12f));
        var (right, rightRoll) = ArmReach.Reaching(left, work.Right, work.Root,
            elbowToward: new(-.76f, -.78f, work.Hammering ? -1.55f : -.12f));
        return right with { ArmRollL = leftRoll, ArmRollR = rightRoll };
    }

    internal static WorkPose At(Thing pier, float progress, float seaLevel) {
        var hull = PierProp.WorkHullPose(pier, progress, seaLevel);
        if (pier.BoatStage == BoatStage.Launch) return Push(hull, progress);

        var feet = PierSite.BuildSpot;
        var root = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(feet.X, PierSite.DeckHeight, feet.Y));
        return pier.BoatStage == BoatStage.Keel ? FitRib(root, hull.Origin, progress) : FastenPlank(root, hull.Origin, progress);
    }

    // Carry this rib in both hands and release it when its own mesh reaches its fitted position.
    private static WorkPose FitRib(Transform3D root, Vector3 center, float progress) {
        var step = BoatRibs.At(progress);
        root.Origin += Vector3.Back * step.Along;
        var leftRest = root * new Vector3(.25f, .52f, .23f);
        var rightRest = root * new Vector3(-.25f, .52f, .23f);
        if (!step.InPlace) {
            var stance = new Pose(Hips: .55f, Lean: 27, Head: 10);
            var left = Boot(true, step.Left, step.LiftLeft);
            var right = Boot(false, step.Right, step.LiftRight);
            return new(root, stance, leftRest, rightRest, Transform3D.Identity, Basis.Identity, -1, 0, left, right);
        }

        float phase = step.Fit;
        float pickup = Mathf.SmoothStep(0, .15f, phase);
        float lift = Mathf.SmoothStep(.15f, .32f, phase);
        float settle = Mathf.SmoothStep(.32f, BoatRibs.Handoff, phase);
        float release = Mathf.SmoothStep(BoatRibs.Handoff, 1, phase);
        var part = new Transform3D(new Basis(Vector3.Back, .26f * (1 - settle)),
            new Vector3(-.12f * (1 - settle), (.13f + .11f * lift) * (1 - settle), 0));
        float handling = pickup * (1 - release);
        var pose = ActorAnimation.AtBoatFrame(new Pose(Hips: .55f - .15f * settle * (1 - release),
            Lean: 27 + 12 * handling + 13 * settle * (1 - release), Head: 10));
        var (leftGrip, rightGrip) = BoatShape.RibGrips(step.Rib);
        var leftGripAt = leftRest.Lerp(center + part * leftGrip, handling);
        var rightGripAt = rightRest.Lerp(center + part * rightGrip, handling);
        int held = phase >= .15f && !step.Fitted ? step.Rib : -1;
        return new(root, pose, leftGripAt, rightGripAt, part, Basis.Identity, held, 0);

        Vector3 Boot(bool left, float at, float lift) => new(
            (left ? ActorAnimation.LegSide : -ActorAnimation.LegSide) + step.Along - at,
            ActorAnimation.AboveSole + lift, left ? .09f : -.11f);
    }

    // The left palm braces the plank on its own side. The right fist carries the hammer's handle through a short blow.
    private static WorkPose FastenPlank(Transform3D root, Vector3 center, float progress) {
        float rows = progress * BoatShape.PlankRows;
        int row = Mathf.Min((int)rows, BoatShape.PlankRows - 1);
        float rowPhase = rows - row;
        float change = Mathf.SmoothStep(0, .19f, rowPhase);
        var edge = BoatShape.PlankEdge(3, Mathf.Max(0, row - 1), -1).Lerp(BoatShape.PlankEdge(3, row, -1), change);
        var part = new Transform3D(Basis.Identity, center + new Vector3(edge.X - .033f, edge.Y + .077f, 0));
        float phase = rowPhase * 2 % 1;
        float raised = Mathf.SmoothStep(0, .43f, phase) * (1 - Mathf.SmoothStep(.43f, .63f, phase));
        float rebound = .14f * Mathf.Sin(Mathf.Pi * Mathf.SmoothStep(.63f, 1, phase));
        float swing = raised + rebound;
        float height = edge.Y + .12f;
        var pose = ActorAnimation.AtBoatFrame(new Pose(Hips: .40f + .43f * height,
            Lean: 47 - 39 * height - 8 * raised, Twist: -5 * raised, Head: 12));
        // Put the hammer's handle along the plank, not across it toward the builder's chest.
        var swingPlane = root.Basis * new Basis(Vector3.Up, Mathf.DegToRad(-70));
        var hammer = swingPlane * new Basis(Vector3.Right, Mathf.DegToRad(-90 + 40 * swing));
        var face = part * new Vector3(.067f, .019f + .18f * swing, .43f);
        var left = part * new Vector3(.018f, .044f, -.27f);
        return new(root, pose, left, face - hammer * ActorRig.HammerFace, part, hammer, -1, swing, Hammering: true);
    }

    // The arms keep their side of the transom. The palms come free before the hull leaves the slip.
    private static WorkPose Push(Transform3D hull, float progress) {
        var stern = hull.Origin + Vector3.Back * BoatShape.Stern;
        var root = new Transform3D(Basis.Identity, new Vector3(stern.X, PierSite.DeckHeight, stern.Z - .31f));
        float travel = PierSite.PushDistance(progress);
        var gait = ActorAnimation.PoseAt(ActorAction.Walk, ActorAnimation.Advance(ActorAction.Walk, 0, travel), true);
        float release = Mathf.SmoothStep(PierSite.Release, .93f, progress);
        var pose = gait with { Lean = Mathf.Lerp(29, 12, release), Head = Mathf.Lerp(7, 4, release), Twist = 0 };
        float rim = BoatShape.PlankEdge(0, BoatShape.PlankRows - 1, -1).Y;
        var left = (hull * new Vector3(.23f, rim + .014f, BoatShape.Stern - .050f))
            .Lerp(root * new Vector3(.24f, .80f, .21f), release);
        var right = (hull * new Vector3(-.23f, rim + .014f, BoatShape.Stern - .050f))
            .Lerp(root * new Vector3(-.24f, .80f, .21f), release);
        return new(root, pose, left, right, Transform3D.Identity, Basis.Identity, -1, 0);
    }
}
