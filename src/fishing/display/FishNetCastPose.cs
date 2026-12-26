using Godot;

namespace ChopChopMeow;

/// <summary>A side cast from the boat floor, with a low leading hand and the handline held high.</summary>
internal static class FishNetCastPose {
    internal const float RimRelease = .43f, Release = .54f, Settle = .69f;
    private const float Coil = .26f, FollowThrough = .66f;

    internal static void Show(ActorRig rig, Transform3D seat, Pose seated, Vector3 restLead, Vector3 restLine,
        bool left, float atOars, float bearing, float age) {
        float side = left ? BodySide.Left : BodySide.Right;
        float rise = Mathf.SmoothStep(.015f, .265f, age) * (1 - Mathf.SmoothStep(Settle, .965f, age));
        float wind = Mathf.SmoothStep(.03f, Coil, age);
        float sweep = Mathf.SmoothStep(Coil, Release, age);
        float follow = Mathf.SmoothStep(Release, FollowThrough, age);
        float stepYaw = Mathf.Clamp(bearing, -1.65f, 1.65f);
        float turn = (stepYaw + side * (-.66f * wind + .95f * sweep - .12f * follow)) * rise;
        float lean = 8 - 9 * wind + 30 * sweep - 8 * follow;
        float shift = side * (-.065f * wind + .17f * sweep) * rise;
        var root = seat * new Transform3D(new Basis(Vector3.Up, turn), new(shift, 0, .20f * rise));
        rig.Root.GlobalTransform = root;
        var pose = seated with {
            Hips = Mathf.Lerp(seated.HipHeight, .70f - .045f * sweep, rise),
            Lean = Mathf.Lerp(seated.Lean, lean, rise),
            Twist = Mathf.Lerp(seated.Twist, side * (-28 * wind + 52 * sweep - 12 * follow), rise),
            Sway = -side * (6 * wind - 10 * sweep) * rise
        };

        float ready = Mathf.SmoothStep(.015f, .15f, age) * (1 - Mathf.SmoothStep(.70f, .96f, age));
        float hip = pose.HipHeight;
        var leadWindup = new Vector3(side * .32f, hip + .25f, .20f).Lerp(new Vector3(side * .42f, hip + .28f, .05f), wind);
        var lineWindup = new Vector3(-side * .16f, hip + .36f, .24f).Lerp(new Vector3(-side * .18f, hip + .58f, .23f), wind);
        var direction = seat.Basis * new Vector3(Mathf.Sin(bearing), 0, Mathf.Cos(bearing));
        var up = seat.Basis.Y;
        var across = up.Cross(direction) * side;
        // Aim from the turned shoulders so the release still reads as a long low reach beside the raised fist.
        var leadReach = ArmReach.Shoulder(pose, root, left) + direction * (.55f - .06f * follow) + across * .10f - up * (.15f + .13f * follow);
        var lineReach = ArmReach.Shoulder(pose, root, !left) + direction * (.28f - .08f * follow) + up * (.27f - .15f * follow);
        var lead = restLead.Lerp((root * leadWindup).Lerp(leadReach, sweep), ready);
        var lineHand = restLine.Lerp((root * lineWindup).Lerp(lineReach, sweep), ready);
        BoatModel.ShowHands(rig, pose, root, left ? lead : lineHand, left ? lineHand : lead);

        if (rise > 0) {
            var fromSeat = root.AffineInverse() * seat;
            PlantBoot(rig, fromSeat, left, leading: true, atOars, stepYaw, age);
            PlantBoot(rig, fromSeat, !left, leading: false, atOars, stepYaw, age);
            float look = Mathf.RadToDeg(Mathf.AngleDifference(turn, bearing));
            rig.Head.RotationDegrees += new Vector3(0, Mathf.Clamp(look, -65, 65) * rise, 0);
        }
    }

    private static void PlantBoot(ActorRig rig, Transform3D fromSeat, bool left, bool leading, float atOars, float yaw, float age) {
        float step = leading ? Mathf.SmoothStep(.035f, .19f, age) : Mathf.SmoothStep(.095f, .255f, age);
        float sit = leading ? Mathf.SmoothStep(.75f, .935f, age) : Mathf.SmoothStep(.685f, .865f, age);
        float spread = step * (1 - sit);
        float side = left ? BodySide.Left : BodySide.Right;
        var rest = new Vector3(side * .115f, ActorAnimation.AboveSole, left ? .43f : .45f);
        float width = leading ? Mathf.Lerp(.12f, .23f, atOars) : Mathf.Lerp(.11f, .20f, atOars);
        float ahead = leading ? Mathf.Lerp(.34f, .54f, atOars) : .25f;
        var plant = new Vector3(side * width, ActorAnimation.AboveSole, ahead);
        var ankle = rest.Lerp(plant, spread) + Vector3.Up * (.063f * (Mathf.Sin(Mathf.Pi * step) + Mathf.Sin(Mathf.Pi * sit)));
        float toeYaw = Mathf.Clamp(yaw + side * .13f, -1.12f, 1.12f) * spread;
        var flatBoot = new Basis(Vector3.Up, toeYaw);
        float push = leading ? 0 : Mathf.SmoothStep(.30f, .50f, age) * (1 - Mathf.SmoothStep(.59f, .72f, age));
        var tip = new Basis(Vector3.Right, .38f * push);
        var toe = new Vector3(0, -ActorAnimation.AboveSole, ActorAnimation.Toe);
        // The rear heel rises around the planted toe as the caster pushes onto the leading boot.
        ankle += flatBoot * (toe - tip * toe);
        var foot = fromSeat.Basis * flatBoot;
        rig.PlaceBoot(left, fromSeat * ankle, foot * tip, bendToward: foot.Z);
    }
}
