using Godot;

namespace ChopChopMeow;

/// <summary>Both grips follow the same part from the receiving shelf to the frame, then the hands fasten it and push the rear brace.</summary>
internal static class WorkshopWorkView {
    internal readonly record struct Motion(Transform3D Root, Pose Pose, Vector3 Left, Vector3 Right, Transform3D Piece, Basis? Hammer) {
        internal void Apply(ActorRig rig) {
            var (left, rollL) = ArmReach.Reaching(Pose, Left, Root, left: true, elbowToward: new(.76f, -.78f, -.12f));
            var (both, rollR) = ArmReach.Reaching(left, Right, Root, elbowToward: new(-.76f, -.78f, Hammer == null ? -.12f : -1.55f));
            rig.Show(both with { ArmRollL = rollL, ArmRollR = rollR }, Hammer == null ? null : "steel_hammer", false);
            if (Hammer is Basis aim) rig.AimRightGrip(Root.Basis.Inverse() * aim);
        }
    }

    // The assembly drops from rail height to the ground as it crosses the threshold.
    internal static Vector3 Mount(WorkshopWork work, WorkshopProject project) {
        var at = Workshops.AssemblyOffset(work, project);
        float ground = Mathf.SmoothStep(WorkshopSite.HalfLength - .28f, WorkshopSite.HalfLength + .28f, at.Y);
        return WorldView.To3(at, WorkshopShape.RailTop * (1 - ground));
    }

    internal static Motion At(WorkshopWork work, WorkshopProject project) {
        var route = WorkshopRoute.At(work, project);
        var root = new Transform3D(new Basis(Vector3.Up, route.Yaw), WorldView.To3(route.Stand, WorkshopSite.FloorTop));
        float p = work.Progress;
        var gait = ActorAnimation.PoseAt(ActorAction.Walk, ActorAnimation.Advance(ActorAction.Walk, 0, route.Walked), true);
        var stance = ActorAnimation.OnFeet(new Pose(Hips: .78f, Lean: 7, Head: 7), .09f, -.11f);
        var body = Pose.Lerp(stance, gait, route.Walking);
        var left = root * new Vector3(.25f, .78f, .23f);
        var right = root * new Vector3(-.25f, .78f, .23f);
        if (work.Step == project.Steps.Length) {
            float push = Mathf.SmoothStep(.4f, WorkshopRoute.Push, p) * (1 - Mathf.SmoothStep(.96f, 1, p));
            var brace = project.PushAt + Mount(work, project);
            float lean = 23 + 55 * Mathf.Max(0, 1 - brace.Y);
            body = body with { Lean = Mathf.Lerp(body.Lean, lean, Mathf.Sqrt(push)), Twist = 0 };
            return new(root, body, left.Lerp(brace + Vector3.Right * .23f, push), right.Lerp(brace + Vector3.Left * .23f, push), Transform3D.Identity, null);
        }

        var step = project.Steps[work.Step];
        var seat = step.ComponentAt;
        bool fetch = work.ComponentSlot.HasValue;
        float grip = fetch ? Mathf.SmoothStep(.23f, .31f, p) : Mathf.SmoothStep(0, .1f, p);
        float lift = fetch ? Mathf.SmoothStep(.31f, .38f, p) : 1;
        float fit = fetch ? Mathf.SmoothStep(.63f, WorkshopRoute.Fitted, p) : grip;
        float release = Mathf.SmoothStep(.93f, 1, p);
        var shelf = WorkshopRoute.Shelf(work.ComponentSlot ?? 0);
        var carry = root * new Vector3(0, .94f, .44f);
        var part = shelf.Lerp(carry, lift).Lerp(seat, fit);
        var piece = new Transform3D(new Basis(Vector3.Up, p < .38f ? 0 : route.Yaw - 1.5f * Mathf.Pi), part);
        float held = grip * (1 - release);
        float reach = grip * (1 - lift);
        float bend = Mathf.Clamp((1 - seat.Y) * 1.45f, 0, 1) * fit * (1 - release);
        float strike = Mathf.Clamp((p - (fetch ? .76f : .1f)) / (fetch ? .17f : .83f), 0, 1);
        float swing = Mathf.Sin(strike * Mathf.Pi * 2);
        swing *= swing;
        var crouch = ActorAnimation.OnFeet(new Pose(Hips: .78f - .09f * reach - (.29f + Mathf.Max(0, .34f - seat.Y)) * bend,
            Lean: 7 + 31 * reach + (33 - 8 * swing) * bend, Head: 8 + 7 * bend), .09f, -.11f);
        body = Pose.Lerp(crouch, gait, route.Walking);
        // Take the near edge of a part at the back of the shelf, then draw it into both hands.
        float near = shelf.X < -3 ? .15f * (1 - lift) : 0;
        var hand = part + Vector3.Up * .05f - root.Basis.Z * near;
        var side = root.Basis.X * .16f;
        left = left.Lerp(hand + side, held);
        right = right.Lerp(hand - side, held);
        Basis? hammer = null;
        if (p >= (fetch ? .73f : .07f) && p < .96f) {
            var aim = root.Basis * new Basis(Vector3.Up, Mathf.DegToRad(65)) * new Basis(Vector3.Right, Mathf.DegToRad(-90 + 48 * swing));
            var face = seat + Vector3.Up * (.09f + .25f * swing) - root.Basis.X * .075f;
            float take = Mathf.SmoothStep(fetch ? .73f : .07f, fetch ? .76f : .1f, p) * (1 - Mathf.SmoothStep(.93f, .96f, p));
            right = right.Lerp(face - aim * ActorRig.HammerFace, take);
            if (take >= 1) hammer = aim;
        }
        return new(root, body, left, right, piece, hammer);
    }
}
