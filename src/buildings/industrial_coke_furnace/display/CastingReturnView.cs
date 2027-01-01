using Godot;
using static ChopChopMeow.CastingReturn;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>The tray, the hands and finally the loading pan support the same two broken pieces.</summary>
internal static class CastingReturnView {
    private static Vector3 OnPan(int i) => new(-.084f, .008f, i == 0 ? -.12f : .12f);

    /// <summary>Places the pieces on the tray or pan and returns how much steel has entered the pot.</summary>
    internal static float RestingPieces(IndustrialCokeFurnaceProp prop, Thing furnace, float level) {
        var tray = prop.Defective.Transform.AffineInverse();
        float stroke = PanStroke(furnace.Progress);
        var run = furnace.Casting!.Value;
        float returned = 0;
        for (int i = 0; i < 2; i++) {
            var piece = prop.Halves[i];
            if (furnace.Progress < (i + 1) * SecondPiece) {
                if (furnace.Progress >= i * SecondPiece && run.SetDown is { } at) {
                    var feet = (at.Position - furnace.Pos).Rotated(-furnace.Rotation);
                    piece.Position = tray * WorldView.To3(feet + Vector2.Up * PickupReach, .018f);
                }
                continue;
            }
            var scale = piece.Scale;
            var pose = Slide(prop.Pan.Transform, OnPan(i), (stroke - FirstBar) * RefillSeconds);
            float depth = .70f * scale.X * Mathf.Abs(pose.Basis.X.Y) + .19f * scale.Y;
            float sink = pose.Origin.X < PanHinge.X ? 0 : Mathf.SmoothStep(-depth, depth, level - pose.Origin.Y);
            returned += run.Bars * .5f * sink;
            piece.Visible = sink < 1;
            piece.Transform = tray * pose;
            piece.Scale = scale;
        }
        return returned;
    }

    private static Transform3D Slide(Transform3D pan, Vector3 start, float time) {
        // Gravity accelerates each piece along the rails until its weight tips it over the edge.
        var lip = CastingMotion.PanAt(FirstBar);
        float acceleration = -SteelFlow.Gravity * lip.Basis.X.Y;
        float slide = Mathf.Sqrt(2 * (PanHalfLength - start.X) / acceleration);
        if (time < slide) {
            if (time > 0) start.X += .5f * acceleration * time * time;
            return pan * new Transform3D(Basis.Identity, start);
        }
        float fall = time - slide;
        float speed = acceleration * slide;
        var edge = PanHinge + lip.Basis * new Vector3(0, start.Y, start.Z);
        float drop = .5f * SteelFlow.Gravity * fall * fall - speed * lip.Basis.X.Y * fall;
        float across = Mathf.Min(IndustrialCokeFurnaceShape.PotCenter.X - edge.X, speed * lip.Basis.X.X * fall);
        var tilt = new Basis(Vector3.Back, -.62f * Mathf.SmoothStep(0, .32f, fall));
        return new Transform3D(lip.Basis * tilt, edge + new Vector3(across, -drop, 0));
    }

    internal static void Carry(IndustrialCokeFurnaceProp prop, Thing furnace, ActorRig rig, ActorState state) {
        int index = furnace.Progress < SecondPiece ? 0 : 1;
        var piece = prop.Halves[index];
        var scale = piece.Scale;
        var body = prop.Body.GlobalTransform;
        float step = (furnace.Progress - index * SecondPiece) / Lift;
        bool picking = step < 1;
        float lower = CastingMotion.Stroke(step, 0, .42f, .47f, .95f);
        float lift = Mathf.SmoothStep(.47f, .95f, step);
        float place = Mathf.SmoothStep(1.28f, 1.74f, step);
        float release = Mathf.SmoothStep(1.77f, 2, step);
        float settle = picking ? Mathf.SmoothStep(0, .34f, step) : Mathf.SmoothStep(1, 1.25f, step);
        float grip = Mathf.SmoothStep(.14f, .43f, step) * (1 - release);
        var facing = picking ? Vector2.Up : new Vector2(.42f, -1);
        float yaw = ActorAnimation.Yaw(facing.Rotated(furnace.Rotation), state.Yaw);
        var root = rig.Root.GlobalTransform;
        root.Basis = new Basis(Vector3.Up, Mathf.LerpAngle(root.Basis.GetEuler().Y, yaw, settle));
        rig.Root.GlobalTransform = root;
        if (settle == 1) { state.Yaw = yaw; state.Turning.Hold(yaw); }

        // Keep the walking legs and their weight shift until the operator plants both feet.
        var actor = body.AffineInverse() * root;
        float distance = new Vector2(actor.Origin.X, actor.Origin.Z).DistanceTo(PanStand);
        float raise = 1 - Mathf.SmoothStep(.33f, 1.05f, distance);
        float forward = place * (index == 0 ? 1 : .4f);
        var lean = new Pose(Lean: 10 + 56 * lower + 8 * forward, Head: 9 - 19 * lower, Hips: .82f - .48f * lower) { HipShift = .127f * forward };
        var standing = ActorAnimation.OnFeet(lean, .095f, -.03f);
        var pose = Pose.Lerp(rig.ShownPose, standing, settle * (1 - release));
        var carried = actor * new Transform3D(new Basis(Vector3.Up, Mathf.Pi), new Vector3(0, 1.07f + .535f * raise, .41f - .113f * raise));
        var tray = prop.Defective.Transform;
        var held = tray * piece.Transform;
        held.Basis = held.Basis.Orthonormalized();
        if (picking) held = held.InterpolateWith(carried, lift);
        else held = carried.InterpolateWith(prop.Pan.Transform * new Transform3D(Basis.Identity, OnPan(index)), place);
        piece.Transform = tray.AffineInverse() * held;
        piece.Scale = scale;
        float width = Mathf.Clamp(.45f * scale.X, .077f, .19f);
        var palm = new Vector3(0, .046f * scale.Y + .031f, .071f + .04f * place);
        var into = actor.AffineInverse() * held;
        rig.WorkAtGrips(pose, Mathf.SmoothStep(0, .30f, furnace.Progress / Lift),
            into * (palm + Vector3.Left * width), into * (palm + Vector3.Right * width), grip);
    }
}
