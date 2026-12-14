using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A floating boat or the same hull under construction, with independent oars and planking rows.</summary>
internal sealed partial class BoatModel : Node3D {
    private readonly Node3D[] frames = new Node3D[BoatShape.RibCount], planks = new Node3D[BoatShape.PlankRows];
    private readonly Node3D fittings, keel;
    private readonly MeshInstance3D waterMask;
    private readonly Node3D leftOar, rightOar;
    private float phase, leftStroke, rightStroke, leftSweep, rightSweep;

    internal BoatModel() {
        keel = Pivot(this, Vector3.Zero);
        BoatShape.AddKeel(keel);
        for (int i = 0; i < frames.Length; i++) {
            frames[i] = Pivot(this, Vector3.Zero);
            BoatShape.AddFrame(frames[i], i + 1);
        }
        for (int i = 0; i < planks.Length; i++) {
            planks[i] = Pivot(this, Vector3.Zero);
            BoatShape.AddPlankRow(planks[i], i);
        }
        fittings = Pivot(this, Vector3.Zero);
        waterMask = BoatShape.AddFittings(fittings);
        leftOar = MakeOar(-1);
        rightOar = MakeOar(1);
        StowOars();
    }

    private Node3D MakeOar(float side) {
        var oar = Pivot(this, new(side * BoatShape.GunwaleX, BoatShape.OarlockY, BoatShape.OarlockZ));
        BoatShape.AddOar(oar);
        return oar;
    }

    /// <summary>The construction stage reveals each rib and long plank row in the order they are attached.</summary>
    internal void ShowWork(BoatStage stage, float progress) {
        keel.Show();
        var step = BoatRibs.At(progress);
        int framesBuilt = stage == BoatStage.Keel ? step.Rib + (step.Fitted ? 1 : 0) : frames.Length;
        int planksBuilt = stage == BoatStage.Keel ? 0 : stage == BoatStage.Planking
            ? (int)(Mathf.Clamp(progress, 0, 1) * planks.Length) : planks.Length;
        for (int i = 0; i < frames.Length; i++) {
            frames[i].Transform = Transform3D.Identity;
            frames[i].Visible = i < framesBuilt;
        }
        for (int i = 0; i < planks.Length; i++) planks[i].Visible = i < planksBuilt;
        fittings.Visible = planksBuilt == planks.Length;
        leftOar.Visible = rightOar.Visible = fittings.Visible;
    }

    internal void HoldRib(int rib, Transform3D pose) {
        frames[rib].Transform = pose;
        frames[rib].Show();
    }

    /// <summary>Fits the hull to the water under its bow, stern and sides, then moves the oars in their locks.</summary>
    internal void Float(Vector2 at, float heading, BoatState state, float dt, float oarsOut, float seaLevel, bool still, float heel) {
        var pose = FloatingPose(at, heading, seaLevel, still);
        Transform = new Transform3D(pose.Basis.Rotated(Vector3.Back, heel), pose.Origin);
        waterMask.Visible = heel < Mathf.Pi / 2;
        phase = (phase + dt * (.85f + .33f * Mathf.Max(Mathf.Abs(state.Thrust), Mathf.Abs(state.Helm)))) % 1;
        const float follow = 9;
        leftStroke = Mathf.MoveToward(leftStroke, oarsOut > 0 ? Mathf.Clamp(state.Thrust - state.Helm, -1, 1) : 0, dt * follow);
        rightStroke = Mathf.MoveToward(rightStroke, oarsOut > 0 ? Mathf.Clamp(state.Thrust + state.Helm, -1, 1) : 0, dt * follow);
        if (oarsOut > 0) {
            leftSweep = Stroke(leftOar, -1, leftStroke, oarsOut);
            rightSweep = Stroke(rightOar, 1, rightStroke, oarsOut);
        } else StowOars();
    }

    internal static Transform3D FloatingPose(Vector2 at, float heading, float seaLevel, bool still) {
        var forward = Vector2.FromAngle(heading);
        var lateral = new Vector2(forward.Y, -forward.X);
        float bow = LakeAppearance.SeaHeight(at + forward * 1.1f, still);
        float stern = LakeAppearance.SeaHeight(at - forward * 1.1f, still);
        float right = LakeAppearance.SeaHeight(at + lateral * .56f, still);
        float left = LakeAppearance.SeaHeight(at - lateral * .56f, still);
        var position = Vector3.Up * (seaLevel - LakeAppearance.Level + BoatShape.Freeboard + (bow + stern + left + right) / 4);
        var rotation = new Vector3(MathF.Atan2(stern - bow, 2.2f), 0, MathF.Atan2(right - left, 1.12f));
        return new Transform3D(Basis.FromEuler(rotation), position);
    }

    private static Transform3D Stowed(float side) => new(new Basis(Vector3.Up, -Mathf.Pi / 2), new(side * .35f, .255f, -.40f));

    private void StowOars() {
        leftOar.Transform = Stowed(-1);
        rightOar.Transform = Stowed(1);
    }

    // 0: blades enter at the catch. 0 to .53: blades sweep with their edges under water.
    // .53 to .65: blades leave water and turn flat. .65 to 1: they return just above the surface.
    private float Stroke(Node3D oar, float side, float effort, float oarsOut) {
        float drive = Mathf.SmoothStep(0, .53f, phase);
        float recover = Mathf.SmoothStep(.53f, 1, phase);
        float sweep = Mathf.Lerp(.39f, -.39f, drive - recover) * effort;
        float wet = Mathf.SmoothStep(.94f, 1, phase) + 1 - Mathf.SmoothStep(.53f, .65f, phase);
        wet = Mathf.Clamp(wet, 0, 1) * Mathf.Abs(effort);
        float drop = Mathf.Lerp(.12f, .54f, wet);
        // Feather the wide face toward the water on the return, then turn it vertical for the drive.
        var shaft = new Vector3(side * Mathf.Cos(sweep) * Mathf.Cos(drop), -Mathf.Sin(drop), Mathf.Sin(sweep) * Mathf.Cos(drop));
        var normal = Vector3.Up.Slide(shaft).Normalized().Rotated(shaft, side * wet * 1.3f);
        var inLock = new Transform3D(new Basis(shaft, normal, shaft.Cross(normal)),
            new Vector3(side * BoatShape.GunwaleX, BoatShape.OarlockY, BoatShape.OarlockZ));
        oar.Transform = oarsOut < 1 ? Stowed(side).InterpolateWith(inLock, oarsOut) : inLock;
        return sweep;
    }

    /// <summary>Keeps both seated models on the moving hull, with the rower's fists wrapped around its oar grips.</summary>
    internal void ShowRider(ActorRig rig, float atOars, int seat, BoatStep step, float share, Vector2 landing, bool crossesLeft, float shoreHeight, bool freeHands = false) {
        float seatZ = Mathf.Lerp(BoatShape.PassengerZ, BoatShape.RowerZ, atOars);
        var root = GlobalTransform * new Transform3D(new Basis(Vector3.Up, Mathf.Pi * atOars), new(0, BoatShape.FloorTop, seatZ));
        var pose = ActorAnimation.OnBoatSeat(new Pose(Hips: BoatShape.SeatTop - BoatShape.FloorTop + .052f,
            Lean: Mathf.Lerp(5, 3 - (leftSweep + rightSweep) * 10, atOars), Twist: (leftSweep - rightSweep) * 7, Sway: 0));
        float stand = Mathf.Sin(Mathf.Pi * atOars);
        if (atOars is > 0 and < 1) {
            var shifting = ActorAnimation.AcrossBoatSide(new Pose(Hips: .70f, Lean: 8), new(.14f, .15f * stand), new(-.14f, 0));
            pose = Pose.Lerp(pose, shifting, stand);
        }
        float grip = freeHands ? 0 : Mathf.SmoothStep(.68f, 1, atOars);
        var handL = (root * new Vector3(.19f, .49f + .22f * stand, .32f)).Lerp(leftOar.GlobalTransform * new Vector3(-.57f, 0, 0), grip);
        var handR = (root * new Vector3(-.19f, .49f + .22f * stand, .32f)).Lerp(rightOar.GlobalTransform * new Vector3(-.57f, 0, 0), grip);
        if (step != BoatStep.None) {
            var shore = WorldView.To3(landing, shoreHeight);
            CrossSide(rig, root, shore, seat, step, crossesLeft, share, pose, handL, handR);
            return;
        }
        rig.Root.GlobalTransform = root;
        ShowHands(rig, pose, root, handL, handR);
    }

    // At .10 the knees flex. The first boot clears the side at .40 and lands by .62.
    // The trailing boot follows by .78. Both hands leave the gunwale as the hips settle onto the thwart.
    private void CrossSide(ActorRig rig, Transform3D seat, Vector3 shore, int seatNumber, BoatStep step, bool leftSide, float share,
        Pose seated, Vector3 seatLeft, Vector3 seatRight) {
        float across = Boats.AcrossGunwale(share), settle = Mathf.SmoothStep(.69f, 1, share);
        var bench = new Vector2(seat.Origin.X, seat.Origin.Z);
        var other = ToGlobal(new Vector3(0, BoatShape.FloorTop, seatNumber == 0 ? BoatShape.PassengerZ : BoatShape.RowerZ));
        Vector2 At(float t) => Boats.CrossingPoint(new Vector2(shore.X, shore.Z), bench, new Vector2(other.X, other.Z), seatNumber, leftSide, t);
        var at = At(across);
        float sign = step == BoatStep.Leaving ? -1 : 1;
        var walk = (At(Math.Min(1, across + .025f)) - At(Math.Max(0, across - .025f))) * sign;
        var facing = new Basis(Vector3.Up, ActorAnimation.Yaw(walk, seat.Basis.GetEuler().Y));
        var root = new Transform3D(facing.Slerp(seat.Basis, settle), WorldView.To3(at, Mathf.Lerp(shore.Y, seat.Origin.Y, across)));
        float arc = Mathf.Sin(Mathf.Pi * across);
        root.Origin += Vector3.Up * (.25f * arc);
        rig.Root.GlobalTransform = root;
        float hips = .72f - .11f * Mathf.Sin(Mathf.Pi * Mathf.SmoothStep(0, .35f, share)) - .08f * arc;
        // Each boot follows its own path from shore to the floor. Remove the body's lift
        // from the ankle target so the weight-bearing foot stays down as the other crosses.
        Vector2 Boot(float from, float to) {
            float swing = Mathf.SmoothStep(from, to, share);
            float ahead = Mathf.Clamp((At(swing) - at).Dot(walk.Normalized()), -.38f, .38f);
            float height = Mathf.Lerp(shore.Y, seat.Origin.Y, swing) + .53f * Mathf.Sin(Mathf.Pi * swing);
            return new Vector2(ahead, height - root.Origin.Y);
        }
        var leading = Boot(.04f, .58f);
        var trailing = Boot(.35f, .83f);
        var standing = ActorAnimation.AcrossBoatSide(new Pose(Hips: hips, Lean: 5 + 17 * arc, Head: 5 * arc,
            SplayL: 4, SplayR: 4), leading, trailing);
        var pose = Pose.Lerp(standing, seated, settle);
        // As the rider passes the other bench the supporting hand slides along the near gunwale.
        float z = Mathf.Clamp(ToLocal(root.Origin).Z, BoatShape.Stern + .26f, BoatShape.Bow - .31f);
        var brace = ToGlobal(Gunwale(z, leftSide ? -1 : 1));
        var left = root * new Vector3(.25f, .62f, .11f);
        var right = root * new Vector3(-.25f, .62f, .11f);
        float catchRail = Mathf.SmoothStep(.13f, .42f, share) * (1 - Mathf.SmoothStep(.66f, .91f, share));
        float leftShare = Mathf.SmoothStep(-.12f, .12f, (root.AffineInverse() * brace).X);
        left = left.Lerp(brace, leftShare * catchRail);
        right = right.Lerp(brace, (1 - leftShare) * catchRail);
        ShowHands(rig, pose, root, left.Lerp(seatLeft, settle), right.Lerp(seatRight, settle));
    }

    private static Vector3 Gunwale(float z, float side) {
        int next = 1;
        while (BoatShape.Stations[next] < z) next++;
        var start = BoatShape.PlankEdge(next - 1, BoatShape.PlankRows - 1, side);
        var end = BoatShape.PlankEdge(next, BoatShape.PlankRows - 1, side);
        return start.Lerp(end, Mathf.InverseLerp(start.Z, end.Z, z));
    }

    internal static void ShowHands(ActorRig rig, Pose pose, Transform3D root, Vector3 left, Vector3 right) {
        var (l, lRoll) = ArmReach.Reaching(pose, left, root, left: true, elbowToward: new(.65f, -1, -.2f));
        var (r, rRoll) = ArmReach.Reaching(l, right, root, elbowToward: new(-.65f, -1, -.2f));
        rig.Show(r with { ArmRollL = lRoll, ArmRollR = rRoll }, null, false);
    }
}
