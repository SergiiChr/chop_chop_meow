using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Draws a diving eagle, its shoulder grip, the high release and only the carried player's fade.</summary>
public sealed class EagleView {
    public const float CarryHeight = 7, ReleaseAt = .9f;
    private readonly EagleModel bird = new();
    private readonly ColorRect black;
    private readonly Node3D blood;
    private readonly LocalClock clock = new(.25f);
    private int shownPlayer;
    private EagleStage shownStage;
    private float shownTime, opacityShown, bloodLeft, yaw;
    private bool birdShown;
    private Pose heldPose;
    internal static readonly StandardMaterial3D BloodMaterial = Mat("7a1414", .6f);
    private static readonly Vector2 Escape = new(14, -6);
    private static float DiveHeading => ActorAnimation.Yaw(-EagleEncounter.Approach, 0);
    private static readonly Pose Grasp = new(Lean: -12, Head: -24, RaiseL: 72, OutL: 32, ElbowL: 85,
        RaiseR: 80, OutR: 30, ElbowR: 95, KneeL: 8, KneeR: 8);
    private static readonly Pose Flail = new(Lean: 12, Head: 20, RaiseL: 112, OutL: 72, ElbowL: 22,
        RaiseR: 128, OutR: 65, ElbowR: 32, SwingL: 38, KneeL: 72, SwingR: 18, KneeR: 48, Hips: .88f);
    private static readonly Pose Curled = new(Lean: 18, Head: 28, RaiseL: 80, OutL: 56, ElbowL: 90,
        RaiseR: 90, OutR: 48, ElbowR: 100, SwingL: 52, KneeL: 92, SwingR: 25, KneeR: 72, Hips: .88f);
    private static readonly Pose Landed = new(Head: 24, RaiseL: 92, OutL: 32, ElbowL: 88,
        RaiseR: 82, OutR: 28, ElbowR: 92, SwingL: 12, KneeL: 28, SwingR: -8, KneeR: 18, Hips: .82f);

    public EagleView(Node3D scene, Node parent, Node3D warmStage) {
        scene.AddChild(bird.Root); bird.Root.Visible = false;
        warmStage.AddChild(new EagleModel().Root);
        blood = Blood(); scene.AddChild(blood); blood.Visible = false;
        warmStage.AddChild(Blood());
        var layer = new CanvasLayer { Layer = 40 }; parent.AddChild(layer);
        black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); layer.AddChild(black);
    }
    private static Node3D Blood() {
        var root = new Node3D();
        var red = BloodMaterial;
        for (int i = 0; i < 7; i++) {
            float angle = i * 2.4f, radius = i == 0 ? 0 : .12f + i * .035f;
            var at = new Vector3(MathF.Cos(angle) * radius, .012f, MathF.Sin(angle) * radius);
            Sphere(root, i == 0 ? .12f : .045f + i % 3 * .009f, at, red, new Vector3(1.2f, .035f, .8f), 8);
        }
        return root;
    }
    public static float Height(PlayerState player) => Height(player.EagleStage, player.EagleTime);
    public float HeightOf(PlayerState player) => Height(player.EagleStage, TimeOf(player));
    public static Vector2 Offset(PlayerState player) => Offset(player, player.EagleTime);
    public Vector2 OffsetOf(PlayerState player) => Offset(player, TimeOf(player));
    private float TimeOf(PlayerState player) => player.Id == shownPlayer && player.EagleStage == shownStage ? shownTime : player.EagleTime;
    private static float Height(EagleStage stage, float time) => stage switch {
        EagleStage.Lift => CarryHeight * MathF.Pow(Math.Clamp(time / EagleEncounter.LiftSeconds, 0, 1), 1.35f),
        EagleStage.Drop => CarryHeight * (1 - Fall(time) * Fall(time)),
        _ => 0
    };
    private static float Fall(float time) => Math.Clamp((time - ReleaseAt) / (EagleEncounter.DropSeconds - ReleaseAt), 0, 1);
    private static Vector2 Offset(PlayerState player, float time) {
        if (player.EagleStage != EagleStage.Lift) return Vector2.Zero;
        float p = Math.Clamp(time / EagleEncounter.LiftSeconds, 0, 1);
        return (player.Pos - BadlandsTerrain.Mouth).Normalized() * (6.5f * p * p * (2 - p));
    }
    private static Vector3 At(World world, Vector2 position, float height) => new(position.X, world.WalkingHeight(position) + height, position.Y);

    public void Update(World world, WorldView view, float dt) {
        if (bloodLeft > 0 && (bloodLeft -= dt) <= 0) blood.Visible = false;
        bool drawsBird = false, active = false;
        foreach (var player in world.Players) {
            if (world.Caves.Underground || player.EagleStage is EagleStage.None or EagleStage.Waiting) continue;
            if (player.Id != world.Me.Id && !world.Sees(player.Pos)) continue;
            var rig = view.RigOf(player.Id);
            if (rig == null) continue;
            active = true;
            bool changed = shownPlayer != player.Id || shownStage != player.EagleStage;
            if (changed) {
                if (shownPlayer != player.Id || player.EagleStage == EagleStage.Startled) {
                    yaw = rig.Root.Rotation.Y; heldPose = Carried(ReleaseAt);
                }
                shownPlayer = player.Id; shownStage = player.EagleStage;
                clock.Set(player.EagleTime, world.Time);
            }
            float time = world.Remote ? clock.Follow(player.EagleTime, world.Time, dt) : player.EagleTime;
            shownTime = time;
            var pose = ShowPlayer(world, player, rig, time, yaw);
            if (changed && player.EagleStage == EagleStage.Impact) {
                var hit = rig.Root.GlobalTransform * new Vector3(0, .85f, 0);
                var ground = At(world, new Vector2(hit.X, hit.Z), 0);
                blood.Position = ground; blood.Visible = true; bloodLeft = 5;
                view.EagleImpact(ground + Vector3.Up * .12f);
            }
            if (player.EagleStage == EagleStage.Startled) continue;
            drawsBird = true;
            ShowBird(world, player, rig, time);
            if (player.EagleStage == EagleStage.Lift || player.EagleStage == EagleStage.Drop && time <= ReleaseAt)
                heldPose = GripHands(rig, pose, player.EagleStage == EagleStage.Lift ? Smooth(time / .12f) : 1);
        }
        if (!active && !birdShown && opacityShown == 0) return;
        if (drawsBird != birdShown) { birdShown = drawsBird; bird.Root.Visible = drawsBird; }
        var me = world.Me;
        float local = TimeOf(me);
        float opacity = me.EagleStage switch {
            EagleStage.Lift => Smooth((local / EagleEncounter.LiftSeconds - .6f) / .36f),
            EagleStage.Drop => 1 - Smooth(local / .38f),
            _ => 0
        };
        if (opacity != opacityShown) {
            if ((opacity > 0) != (opacityShown > 0)) black.Visible = opacity > 0;
            black.Color = new Color(0, 0, 0, opacity); opacityShown = opacity;
        }
    }
    private void ShowBird(World world, PlayerState player, ActorRig rig, float time) {
        float pitch = 0, roll = 0, heading = player.EagleStage >= EagleStage.Drop ? yaw : DiveHeading, reach = 1, effort = 1;
        var stage = player.EagleStage;
        float flight = time + (stage == EagleStage.Lift ? EagleEncounter.SwoopSeconds : stage >= EagleStage.Drop ? EagleEncounter.SwoopSeconds + EagleEncounter.LiftSeconds : 0);
        if (stage == EagleStage.Swoop) {
            float p = Math.Clamp(time / EagleEncounter.SwoopSeconds, 0, 1);
            float flare = Smooth((p - .72f) / .28f);
            pitch = Mathf.Lerp(35, -10, flare); roll = -18 * (1 - flare);
            reach = Smooth((p - .55f) / .35f); effort = flare;
        } else if (stage == EagleStage.Lift) {
            float turn = Smooth(time / .2f);
            heading = Mathf.LerpAngle(DiveHeading, ActorAnimation.Yaw(player.Pos - BadlandsTerrain.Mouth, DiveHeading), turn);
            pitch = Mathf.Lerp(-18, -8, Smooth(time / .24f));
            roll = -25 * MathF.Sin(turn * Mathf.Pi);
        } else if (stage == EagleStage.Drop && time > ReleaseAt || stage == EagleStage.Impact) {
            float away = stage == EagleStage.Impact ? EagleEncounter.DropSeconds - ReleaseAt + time : time - ReleaseAt;
            heading = ActorAnimation.Yaw(EscapeVelocity(away, yaw), yaw);
            roll = -48 * Smooth(away / .08f) * MathF.Exp(-away * 1.2f); pitch = -16 * Smooth(away / .08f);
            reach = 1 - Smooth(away / .12f);
        }
        bird.Fly(flight, reach, effort, roll);
        var basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), heading, Mathf.DegToRad(roll)));
        var shoulder = rig.Chest.GlobalTransform * new Vector3(0, ActorRig.ShoulderUp, 0);
        var at = shoulder - basis * bird.Grip;
        if (stage == EagleStage.Swoop) {
            float p = Math.Clamp(time / EagleEncounter.SwoopSeconds, 0, 1);
            // A steep committed dive, then a short flare at shoulder contact.
            float left = p < .8f ? 1 - p / .8f * .94f : .06f * (1 - Smooth((p - .8f) / .2f));
            at += WorldView.To3(EagleEncounter.Approach * left, 8 * left);
        } else if (stage == EagleStage.Drop && time > ReleaseAt || stage == EagleStage.Impact) {
            float away = stage == EagleStage.Impact ? EagleEncounter.DropSeconds - ReleaseAt + time : time - ReleaseAt;
            var heldRoot = new Transform3D(new Basis(Vector3.Up, yaw), At(world, player.Pos, CarryHeight));
            var held = Carried(ReleaseAt);
            var centre = (ArmReach.Shoulder(held, heldRoot, true) + ArmReach.Shoulder(held, heldRoot, false)) * .5f;
            var release = centre - new Basis(Vector3.Up, yaw) * EagleModel.ExtendedGrip;
            at = release + WorldView.To3(EscapeOffset(away, yaw), away * 4);
        }
        bird.Root.Transform = new Transform3D(basis, at);
    }
    private static Vector2 EscapeVelocity(float time, float heading) =>
        (ActorAnimation.Forward(heading) * 14).Lerp(Escape, Smooth(time / .13f));
    private static Vector2 EscapeOffset(float time, float heading) {
        const float turn = .13f;
        float p = Math.Clamp(time / turn, 0, 1);
        var initial = ActorAnimation.Forward(heading) * 14;
        return initial * Math.Min(time, turn) + (Escape - initial) * (turn * (p * p * p - .5f * p * p * p * p))
            + Escape * Math.Max(0, time - turn);
    }
    private static float Smooth(float p) => Mathf.SmoothStep(0, 1, Math.Clamp(p, 0, 1));
    private static Pose Carried(float time) {
        float kick = MathF.Sin(time * 15);
        var pose = new Pose(Lean: -10, Head: -12, SwingL: 16 + kick * 18, KneeL: 46 + kick * 22,
            SwingR: 8 - kick * 16, KneeR: 40 - kick * 18, Hips: .88f, FootL: 15, FootR: 10);
        var left = ArmReach.ArmTo(new Vector3(.23f, ActorRig.ShoulderUp + .2f, .12f), true);
        var right = ArmReach.ArmTo(new Vector3(-.23f, ActorRig.ShoulderUp + .16f, .14f), false);
        return pose with {
            RaiseL = left.Raise,
            OutL = left.Out,
            ElbowL = left.Elbow,
            RaiseR = right.Raise,
            OutR = right.Out,
            ElbowR = right.Elbow
        };
    }
    private Pose ShowPlayer(World world, PlayerState player, ActorRig rig, float time, float heading) {
        var stage = player.EagleStage;
        rig.Root.Visible = true;
        rig.Root.Position = At(world, player.Pos, Height(stage, time)) + WorldView.To3(Offset(player, time));
        float pitch = 0, roll = 0;
        Pose pose;
        if (stage is EagleStage.Startled or EagleStage.Swoop) {
            float notice = Smooth(time / .14f);
            float scan = MathF.Sin((stage == EagleStage.Swoop ? time + EagleEncounter.StartledSeconds : time) * 4.6f) * 48;
            pose = new Pose(Lean: -8 * notice, Twist: scan * notice, Head: -25 * notice,
                RaiseL: 30 * notice, OutL: 24, ElbowL: 46 * notice, RaiseR: 24 * notice, OutR: 20, ElbowR: 40 * notice);
            if (stage == EagleStage.Swoop) pose = Pose.Lerp(pose, Grasp, Smooth(time / EagleEncounter.SwoopSeconds));
        } else if (stage == EagleStage.Impact) {
            float settle = Smooth(time / .22f);
            pose = Pose.Lerp(Landed, Landed with { Head = 2, RaiseL = 55, RaiseR = 35, ElbowL = 30, ElbowR = 45 }, settle);
            pitch = -90; roll = Mathf.Lerp(-10, -4, settle);
            rig.Root.Position += Vector3.Up * (.17f + .08f * MathF.Sin(Math.Clamp(time / .2f, 0, 1) * Mathf.Pi));
        } else {
            pose = Carried(time);
            if (stage == EagleStage.Lift) pose = Pose.Lerp(Grasp, pose, Smooth(time / .12f));
            if (stage == EagleStage.Drop && time > ReleaseAt) {
                float fall = Fall(time);
                pose = heldPose;
                pose = fall < .18f ? Pose.Lerp(pose, Flail, Smooth(fall / .18f))
                    : fall < .55f ? Pose.Lerp(Flail, Curled, Smooth((fall - .18f) / .37f))
                    : Pose.Lerp(Curled, Landed, Smooth((fall - .55f) / .45f));
                pitch = fall < .2f ? Mathf.Lerp(0, 12, Smooth(fall / .2f)) : Mathf.Lerp(12, -90, Smooth((fall - .2f) / .8f));
                roll = -10 * Smooth(fall / .6f);
                rig.Root.Position += Vector3.Up * (.17f * Smooth(fall));
            }
        }
        rig.Root.Rotation = new Vector3(Mathf.DegToRad(pitch), heading, Mathf.DegToRad(roll));
        rig.Show(pose, null, false);
        return pose;
    }
    private Pose GripHands(ActorRig rig, Pose pose, float blend) {
        var into = rig.Chest.GlobalTransform.AffineInverse();
        var left = ArmReach.ArmTo(into * (bird.Root.GlobalTransform * bird.Ankle(true)), true, new Vector3(1, 0, .4f));
        var right = ArmReach.ArmTo(into * (bird.Root.GlobalTransform * bird.Ankle(false)), false, new Vector3(-1, 0, .4f));
        var grasping = pose with {
            RaiseL = left.Raise,
            OutL = left.Out,
            ElbowL = left.Elbow,
            ArmRollL = left.Roll,
            RaiseR = right.Raise,
            OutR = right.Out,
            ElbowR = right.Elbow,
            ArmRollR = right.Roll
        };
        var shown = Pose.Lerp(pose, grasping, blend);
        rig.Show(shown, null, false);
        return shown;
    }
}
