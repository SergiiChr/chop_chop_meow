using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the eagle carrying one player, while only that player's screen fades between the two places.</summary>
public sealed class EagleView {
    private readonly EagleModel bird = new();
    private readonly ColorRect black;
    private readonly LocalClock clock = new(.25f);
    private int shownPlayer;
    private EagleStage shownStage;
    private float shownTime, opacityShown;
    private bool birdShown;
    public EagleView(Node3D scene, Node parent, Node3D warmStage) {
        scene.AddChild(bird.Root);
        bird.Root.Visible = false;
        var warm = new EagleModel();
        warmStage.AddChild(warm.Root);
        var layer = new CanvasLayer { Layer = 40 };
        parent.AddChild(layer);
        black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(black);
    }

    /// <summary>The feet's height above their standing position throughout pickup and release.</summary>
    public static float Height(PlayerState player) => Height(player.EagleStage, player.EagleTime);
    private static float Height(EagleStage stage, float time) => stage switch {
        EagleStage.Lift => Mathf.SmoothStep(0, 1, time / EagleEncounter.LiftSeconds) * 2.2f,
        EagleStage.Drop => DropHeight(time),
        _ => 0
    };
    /// <summary>The shared outward flight from the pickup point, followed by the bird and the player camera.</summary>
    public static Vector2 Offset(PlayerState player) {
        if (player.EagleStage != EagleStage.Lift) return Vector2.Zero;
        var outward = (player.Pos - BadlandsTerrain.Mouth).Normalized();
        return outward * (2.6f * Mathf.SmoothStep(0, 1, player.EagleTime / EagleEncounter.LiftSeconds));
    }
    private static float DropHeight(float time) {
        float fall = Math.Clamp((time - .6f) / (EagleEncounter.DropSeconds - .6f), 0, 1);
        return 2.2f * (1 - fall * fall);
    }
    public void Update(World world, WorldView view, float dt) {
        bool drawsBird = false, active = false;
        foreach (var player in world.Players) {
            if (world.Caves.Underground || player.EagleStage is EagleStage.None or EagleStage.Waiting) continue;
            if (player.Id != world.Me.Id && !world.Sees(player.Pos)) continue;
            active = true;
            var rig = view.RigOf(player.Id);
            if (rig == null) continue;
            if (shownPlayer != player.Id || shownStage != player.EagleStage) {
                shownPlayer = player.Id; shownStage = player.EagleStage;
                clock.Set(player.EagleTime, world.Time);
            }
            float time = world.Remote ? clock.Follow(player.EagleTime, world.Time, dt) : player.EagleTime;
            shownTime = time;
            ShowPlayer(world, player, rig, time, view.FirstPerson && player.Id == world.Me.Id);
            if (player.EagleStage == EagleStage.Startled) continue;
            drawsBird = true;
            float height = Height(player.EagleStage, time);
            var at = At(world, player.Pos, height + 2.06f) + WorldView.To3(Offset(player));
            if (player.EagleStage == EagleStage.Swoop) {
                float approach = 1 - Mathf.SmoothStep(0, 1, time / EagleEncounter.SwoopSeconds);
                at += new Vector3(-approach * 5, approach * 4, -approach * 5);
            } else if (player.EagleStage == EagleStage.Drop && time > .6f) {
                float away = time - .6f;
                at = At(world, player.Pos, 4.26f) + new Vector3(away * 5, away * 2, -away * 2);
            } else if (player.EagleStage == EagleStage.Impact)
                at = At(world, player.Pos, 6.5f) + new Vector3(5.25f + time * 5, time * 2, -2.1f - time * 2);
            bird.Root.Position = at;
            bird.Root.Rotation = new Vector3(0, rig.Root.Rotation.Y, 0);
            float flightTime = time + (player.EagleStage == EagleStage.Lift ? EagleEncounter.SwoopSeconds
                : player.EagleStage == EagleStage.Drop ? EagleEncounter.SwoopSeconds + EagleEncounter.LiftSeconds : 0);
            bird.Fly(flightTime, player.EagleStage == EagleStage.Lift || player.EagleStage == EagleStage.Drop && time <= .6f);
        }
        if (!active && !birdShown && opacityShown == 0) return;
        if (drawsBird != birdShown) { birdShown = drawsBird; bird.Root.Visible = drawsBird; }
        var me = world.Me;
        float localTime = me.Id == shownPlayer && me.EagleStage == shownStage ? shownTime : me.EagleTime;
        float opacity = me.EagleStage switch {
            EagleStage.Lift => Mathf.SmoothStep(0, 1, Math.Clamp((localTime / EagleEncounter.LiftSeconds - .55f) / .4f, 0, 1)),
            EagleStage.Drop => 1 - Mathf.SmoothStep(0, 1, Math.Clamp(localTime / .5f, 0, 1)),
            _ => 0
        };
        if (opacity != opacityShown) {
            if ((opacity > 0) != (opacityShown > 0)) black.Visible = opacity > 0;
            black.Color = new Color(0, 0, 0, opacity);
            opacityShown = opacity;
        }
    }
    private static Vector3 At(World world, Vector2 position, float height) => new(position.X, world.WalkingHeight(position) + height, position.Y);

    private static void ShowPlayer(World world, PlayerState player, ActorRig rig, float time, bool firstPerson) {
        if (player.EagleStage == EagleStage.Swoop) time += EagleEncounter.StartledSeconds;
        rig.Root.Visible = true;
        rig.Root.Position = At(world, player.Pos, Height(player.EagleStage, time)) + WorldView.To3(Offset(player));
        float yaw = firstPerson ? rig.Root.Rotation.Y : Mathf.Pi * .25f;
        rig.Root.Rotation = new Vector3(0, yaw, 0);
        if (player.EagleStage is EagleStage.Startled or EagleStage.Swoop) {
            float notice = Math.Clamp(time / .2f, 0, 1);
            float glance = MathF.Sin(time * 4) * 38 * notice;
            rig.Show(new Pose(Lean: -5 * notice, Twist: glance, Head: -18 * notice,
                RaiseL: 24 * notice, OutL: 22, ElbowL: 38 * notice,
                RaiseR: 20 * notice, OutR: 24, ElbowR: 32 * notice), null, false);
        } else if (player.EagleStage == EagleStage.Impact) {
            rig.Show(ActorAnimation.PoseAt(ActorAction.FallBack, ActorAnimation.FallBackSeconds, false), null, false);
            rig.Root.Rotation = new Vector3(-Mathf.Pi * .5f, yaw, 0);
            rig.Root.Position += Vector3.Up * .17f;
        } else {
            float kick = MathF.Sin(time * 10);
            var carried = new Pose(Lean: -8, Head: -10, RaiseL: 148, OutL: 28, ElbowL: 32,
                RaiseR: 143, OutR: 30, ElbowR: 38, SwingL: 8 + kick * 12, KneeL: 32 + kick * 14,
                SwingR: 8 - kick * 12, KneeR: 32 - kick * 14, Hips: .88f, FootL: 12, FootR: 12);
            if (player.EagleStage == EagleStage.Lift) {
                var startled = new Pose(Lean: -5, Head: -18, RaiseL: 24, OutL: 22, ElbowL: 38,
                    RaiseR: 20, OutR: 24, ElbowR: 32);
                carried = Pose.Lerp(startled, carried, Mathf.SmoothStep(0, 1, Math.Clamp(time / .22f, 0, 1)));
            }
            if (player.EagleStage == EagleStage.Drop) {
                float tumble = Mathf.SmoothStep(0, 1, Math.Clamp((time - 1.05f) / .6f, 0, 1));
                carried = Pose.Lerp(carried, ActorAnimation.PoseAt(ActorAction.FallBack, ActorAnimation.FallBackSeconds, false), tumble);
                rig.Root.Rotation = new Vector3(-Mathf.Pi * .5f * tumble, yaw, 0);
                rig.Root.Position += Vector3.Up * (.17f * tumble);
            }
            rig.Show(carried, null, false);
        }
    }
}
