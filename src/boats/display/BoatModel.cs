using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A floating boat or the same hull under construction, with independent oars and planking rows.</summary>
internal sealed partial class BoatModel : Node3D {
    private readonly Node3D[] frames = new Node3D[BoatShape.RibCount], planks = new Node3D[BoatShape.PlankRows];
    private readonly Node3D fittings, keel;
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
        BoatShape.AddFittings(fittings);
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
        int framesBuilt = stage == BoatStage.Keel ? (int)(Mathf.Clamp(progress, 0, 1) * frames.Length) : frames.Length;
        int planksBuilt = stage == BoatStage.Keel ? 0 : stage == BoatStage.Planking
            ? (int)(Mathf.Clamp(progress, 0, 1) * planks.Length) : planks.Length;
        for (int i = 0; i < frames.Length; i++) frames[i].Visible = i < framesBuilt;
        for (int i = 0; i < planks.Length; i++) planks[i].Visible = i < planksBuilt;
        fittings.Visible = planksBuilt == planks.Length;
        leftOar.Visible = rightOar.Visible = fittings.Visible;
    }

    /// <summary>Fits the hull to the water under its bow, stern and sides, then moves the oars in their locks.</summary>
    internal void Float(Vector2 at, float heading, float thrust, float helm, float dt, bool occupied, float seaLevel, bool still) {
        var forward = Vector2.FromAngle(heading);
        var lateral = new Vector2(forward.Y, -forward.X);
        float bow = LakeAppearance.SeaHeight(at + forward * 1.1f, still);
        float stern = LakeAppearance.SeaHeight(at - forward * 1.1f, still);
        float right = LakeAppearance.SeaHeight(at + lateral * .56f, still);
        float left = LakeAppearance.SeaHeight(at - lateral * .56f, still);
        Position = Vector3.Up * (seaLevel - LakeAppearance.Level + BoatShape.Freeboard + (bow + stern + left + right) / 4);
        Rotation = new Vector3(MathF.Atan2(stern - bow, 2.2f), 0, MathF.Atan2(right - left, 1.12f));
        phase = (phase + dt * (.85f + .33f * Mathf.Max(Mathf.Abs(thrust), Mathf.Abs(helm)))) % 1;
        const float follow = 9;
        leftStroke = Mathf.MoveToward(leftStroke, occupied ? Mathf.Clamp(thrust - helm, -1, 1) : 0, dt * follow);
        rightStroke = Mathf.MoveToward(rightStroke, occupied ? Mathf.Clamp(thrust + helm, -1, 1) : 0, dt * follow);
        if (occupied) {
            leftSweep = Stroke(leftOar, -1, leftStroke);
            rightSweep = Stroke(rightOar, 1, rightStroke);
        } else StowOars();
    }

    private void StowOars() {
        var across = new Basis(Vector3.Up, -Mathf.Pi / 2);
        leftOar.Transform = new Transform3D(across, new(-.35f, .255f, -.40f));
        rightOar.Transform = new Transform3D(across, new(.35f, .255f, -.40f));
    }

    // 0: blades enter at the catch. 0 to .53: blades sweep with their edges under water.
    // .53 to .65: blades leave water and turn flat. .65 to 1: they return just above the surface.
    private float Stroke(Node3D oar, float side, float effort) {
        float drive = Mathf.SmoothStep(0, .53f, phase);
        float recover = Mathf.SmoothStep(.53f, 1, phase);
        float sweep = Mathf.Lerp(.39f, -.39f, drive - recover) * effort;
        float wet = Mathf.SmoothStep(.94f, 1, phase) + 1 - Mathf.SmoothStep(.53f, .65f, phase);
        wet = Mathf.Clamp(wet, 0, 1) * Mathf.Abs(effort);
        float drop = Mathf.Lerp(.12f, .54f, wet);
        // Feather the wide face toward the water on the return, then turn it vertical for the drive.
        var shaft = new Vector3(side * Mathf.Cos(sweep) * Mathf.Cos(drop), -Mathf.Sin(drop), Mathf.Sin(sweep) * Mathf.Cos(drop));
        var normal = Vector3.Up.Slide(shaft).Normalized().Rotated(shaft, side * wet * 1.3f);
        oar.Transform = new Transform3D(new Basis(shaft, normal, shaft.Cross(normal)),
            new Vector3(side * BoatShape.GunwaleX, BoatShape.OarlockY, BoatShape.OarlockZ));
        return sweep;
    }

    /// <summary>Keeps both seated models on the moving hull, with the rower's fists wrapped around its oar grips.</summary>
    internal void ShowRider(ActorRig rig, bool rower) {
        float seatZ = rower ? BoatShape.RowerZ : BoatShape.PassengerZ;
        var root = GlobalTransform * new Transform3D(new Basis(Vector3.Up, rower ? Mathf.Pi : 0), new(0, BoatShape.FloorTop, seatZ));
        rig.Root.GlobalTransform = root;
        var pose = ActorAnimation.OnBoatSeat(new Pose(Hips: BoatShape.SeatTop - BoatShape.FloorTop + .052f,
            Lean: rower ? 3 - (leftSweep + rightSweep) * 10 : 5, Twist: (leftSweep - rightSweep) * 7, Sway: 0));
        var handL = rower ? leftOar.GlobalTransform * new Vector3(-.57f, 0, 0) : root * new Vector3(.19f, .49f, .32f);
        var handR = rower ? rightOar.GlobalTransform * new Vector3(-.57f, 0, 0) : root * new Vector3(-.19f, .49f, .32f);
        ShowHands(rig, pose, root, handL, handR);
    }

    internal static void ShowHands(ActorRig rig, Pose pose, Transform3D root, Vector3 left, Vector3 right) {
        var (l, lRoll) = ArmReach.Reaching(pose, left, root, left: true, elbowToward: new(.65f, -1, -.2f));
        var (r, rRoll) = ArmReach.Reaching(l, right, root, elbowToward: new(-.65f, -1, -.2f));
        rig.Show(r with { ArmRollL = lRoll, ArmRollR = rRoll }, null, false);
    }
}
