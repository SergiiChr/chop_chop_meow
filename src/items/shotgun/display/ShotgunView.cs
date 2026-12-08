using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// Draws shotguns in players' hands and what a shot throws out: the flash and smoke at the muzzles, each pellet's
/// streak, and the dust or splinters where it stops.
/// A player holding one faces the pointer with it at the shoulder and steps any way under it (<see cref="AimGait"/>),
/// lowers it across the body in a sprint, and breaks it open over the hip to reload.
/// </summary>
internal sealed class ShotgunView {
    /// <summary>One player's shotgun as drawn: the model, how far it is raised, and the clocks of its kick and reload.</summary>
    internal sealed class Hold {
        public readonly ShotgunShape Gun = new();
        public readonly AimGait Gait = new();
        /// <summary>A shell between the pocket and the breech during a reload.</summary>
        public readonly Node3D Shell = ShotgunShape.Shell(true);
        public readonly LocalClock Reload = new(.2f);
        /// <summary>From 0, lowered across the body, to 1, at the shoulder.</summary>
        public float Raised;
        /// <summary>Seconds since this shotgun last fired; large when it has not.</summary>
        public float Kick = 10;
        /// <summary>Whether the model shows this frame, and the mode it was posed in.</summary>
        public bool Shown;
        public Transform3D Planned;
        public float ReloadTime;
        public int ReloadShells;
        /// <summary>How far the right hand is off the grip, at the breech or the pocket, from 0 to 1.</summary>
        public float HandOff;
        public bool Aiming;
        /// <summary>How much the stepping feet stand the boots: all while aiming, fading out as a sprint's own legs take over.</summary>
        public float Stepping;
    }

    /// <summary>How high over the shooter's ground the pointer is taken to be: the middle of a standing wolf's body.</summary>
    public const float AimHeight = .45f;
    /// <summary>Seconds the gun takes to come up to the shoulder or down across the body.</summary>
    private const float RaiseSeconds = .2f;
    /// <summary>How far the gun drives back and its muzzles rise as it fires, and the seconds the kick takes to die away.</summary>
    private const float KickBack = .075f, KickRise = 13, KickSeconds = .32f;
    /// <summary>Degrees the chest turns its left shoulder toward the target, and the most it turns to follow the pointer ahead of the feet.</summary>
    private const float Bladed = 28, MostTwist = 75;
    private const float TracerSeconds = .09f, FlashSeconds = .07f;
    private const int MostTracers = 4 * Shotguns.Pellets;

    private static readonly StandardMaterial3D Fire = Glowing("ffd58a", 6), Flare = Fading("ffd58a", 6, .55f), Streak = Glowing("ffe9bd", 3),
        Smoke = Flat(new Color(.78f, .78f, .76f, .5f)), Dust = Flat(new Color(.62f, .55f, .44f, .75f)),
        Splinter = Mat("b98552", .9f);
    private static readonly CylinderMesh StreakMesh = new() { TopRadius = .006f, BottomRadius = .012f, Height = 1, RadialSegments = 4, Rings = 1, CapTop = false, CapBottom = false };
    // The flash opens out from the muzzles.
    private static readonly CylinderMesh FlashMesh = new() { TopRadius = .085f, BottomRadius = .02f, Height = .28f, RadialSegments = 8, Rings = 1, CapTop = false, CapBottom = false };

    private static StandardMaterial3D Glowing(string hex, float energy) => new() {
        AlbedoColor = new Color(hex),
        EmissionEnabled = true,
        Emission = new Color(hex),
        EmissionEnergyMultiplier = energy,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    /// <summary>A glowing material that is partly seen through from both sides, for the flash's open cone.</summary>
    private static StandardMaterial3D Fading(string hex, float energy, float alpha) {
        var material = Glowing(hex, energy);
        material.AlbedoColor = new Color(material.AlbedoColor, alpha);
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return material;
    }

    private sealed class Tracer {
        public required MeshInstance3D Node;
        public float Age = TracerSeconds;
        public Vector3 From, To;
    }

    private readonly WorldView view;
    private readonly Node3D root = new() { Name = "Shots" };
    private readonly Dictionary<int, Hold> holds = new();
    private readonly Tracer[] tracers = new Tracer[MostTracers];
    private readonly MeshInstance3D flash;
    private readonly OmniLight3D light = new() { LightColor = new Color("ffcf8f"), OmniRange = 9, ShadowEnabled = false, Visible = false };
    private float flashAge = FlashSeconds;
    private int nextTracer;

    public ShotgunView(WorldView view, Node3D scene) {
        this.view = view;
        scene.AddChild(root);
        for (int i = 0; i < MostTracers; i++) {
            var node = Add(root, StreakMesh, Streak, Vector3.Zero);
            node.Visible = false; node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            tracers[i] = new Tracer { Node = node };
        }
        flash = Add(root, FlashMesh, Flare, Vector3.Zero);
        flash.Visible = false; flash.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        root.AddChild(light);
    }

    /// <summary>Builds a shot's materials in the first frames, behind the ground, so the first shot stalls nothing.</summary>
    public static void Warm(Node3D stage) {
        foreach (var material in (ReadOnlySpan<StandardMaterial3D>)[Fire, Flare, Streak, Smoke, Dust, Splinter])
            Sphere(stage, .05f, Vector3.Zero, material, null, 4);
        stage.AddChild(new ShotgunShape().Root);
        stage.AddChild(ShotgunShape.Shell(true));
    }

    /// <summary>The shotgun a player's rig holds, made the first time they are seen with one.</summary>
    public Hold HoldOf(int player, ActorRig rig) {
        if (holds.TryGetValue(player, out var hold)) {
            if (GodotObject.IsInstanceValid(hold.Gun.Root) && hold.Gun.Root.GetParent() == rig.Root) return hold;
            Forget(player);
        }
        hold = holds[player] = new Hold();
        rig.Root.AddChild(hold.Gun.Root); rig.Root.AddChild(hold.Shell);
        hold.Gun.Root.Visible = hold.Shell.Visible = false;
        return hold;
    }

    /// <summary>Forgets a player's shotgun, as when their figure is gone or rebuilt.</summary>
    public void Forget(int player) {
        if (!holds.Remove(player, out var hold)) return;
        if (GodotObject.IsInstanceValid(hold.Gun.Root)) hold.Gun.Root.QueueFree();
        if (GodotObject.IsInstanceValid(hold.Shell)) hold.Shell.QueueFree();
    }

    /// <summary>Whether a player's figure holds a shotgun in its hands for an action: standing, stepping, sprinting or aiming.</summary>
    public static bool InHands(PlayerState who, ActorAction action) =>
        Shotguns.Is(who.Selected) && who.Backpack[who.Selected] > 0 && action is ActorAction.Aim or ActorAction.Run or ActorAction.Jog or ActorAction.Walk or ActorAction.Idle;

    /// <summary>
    /// Poses a player's trunk and arms for the shotgun in their hands, and moves their stepping feet on.
    /// <paramref name="yaw"/> is the way the body is drawn facing and <paramref name="aimYaw"/> the way the gun points.
    /// </summary>
    public Pose Pose(Hold hold, ActorRig rig, Pose pose, PlayerState who, ActorState state, float yaw, float aimYaw, float dt, float reloadTime) {
        bool aiming = state.Action == ActorAction.Aim;
        hold.Aiming = aiming;
        hold.Raised = Mathf.MoveToward(hold.Raised, aiming ? 1 : 0, dt / RaiseSeconds);
        hold.Kick += dt;
        hold.ReloadShells = who.ReloadShells; hold.ReloadTime = reloadTime;
        var reload = ReloadPose(hold);
        float raised = Mathf.SmoothStep(0, 1, hold.Raised) * (1 - reload.Lowered);
        float kick = Kicked(hold.Kick);
        // The chest turns to keep the gun on the pointer while the feet catch up with it.
        float ahead = Math.Clamp(Mathf.RadToDeg(Mathf.AngleDifference(yaw, aimYaw)), -MostTwist, MostTwist);
        if (aiming) {
            // The first step starts from where the boots were last drawn.
            if (!hold.Gait.Started) hold.Gait.Start(state.Position, Boot(rig, true), Boot(rig, false));
            hold.Gait.Advance(state.Position, yaw, dt);
            var stepping = hold.Gait.Way;
            var forward = ActorAnimation.Forward(yaw);
            float along = stepping.Dot(forward) * hold.Gait.Pace, across = stepping.Dot(BodySide.Out(forward, BodySide.Left)) * hold.Gait.Pace;
            pose = pose with {
                // The hips sink into the stance as the aim blends in, not at once.
                Hips = Mathf.Lerp(pose.HipHeight, ActorAnimation.AimHips - hold.Gait.Dip, Mathf.SmoothStep(0, 1, state.Blend)),
                Lean = 7 + 5 * along - 4 * kick,
                Sway = -5 * across,
                Twist = Mathf.Lerp(0, -Bladed, raised) + ahead + 5 * kick,
                Head = 4,
            };
            hold.Stepping = 1;
        } else {
            // Breaking into a sprint, the feet step on under the body until the run's own legs have blended in.
            hold.Stepping = state.From == ActorAction.Aim && state.Blend < 1 && hold.Gait.Started ? 1 - Mathf.SmoothStep(0, 1, state.Blend) : 0;
            if (hold.Stepping > 0) hold.Gait.Advance(state.Position, yaw, dt); else hold.Gait.Reset();
            // The hips rise out of the stance as the stepping feet give way, not at once.
            pose = pose with { Twist = pose.Twist * .4f, Hips = Mathf.Lerp(pose.HipHeight, ActorAnimation.AimHips - hold.Gait.Dip, hold.Stepping) };
        }
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(aiming ? ahead : 0));
        var lowered = Lowered(pose);
        var shouldered = new Transform3D(turn, Vector3.Zero) * Shouldered(pose, kick);
        var held = lowered.InterpolateWith(shouldered, raised);
        if (reload.Lowered > 0) held = held.InterpolateWith(new Transform3D(turn, Vector3.Zero) * OverTheHip(pose), reload.Lowered * Mathf.SmoothStep(0, 1, hold.Raised));
        hold.Planned = held;
        hold.HandOff = reload.HandOff;
        hold.Gun.Open = reload.Open;
        // The left hand holds the fore-end. The right holds the grip, or goes to the pocket and the breech for a shell.
        (pose, float rollL) = ArmReach.Reaching(pose, held * hold.Gun.ForeGrip, Transform3D.Identity, left: true, elbowToward: new(1, -1, .1f));
        var grip = held.Origin;
        if (reload.HandOff > 0) grip = grip.Lerp(reload.Hand(held, hold.Gun, pose), reload.HandOff);
        (pose, float rollR) = ArmReach.Reaching(pose, grip, Transform3D.Identity, elbowToward: new(-1, -.6f, -.3f));
        return pose with { ArmRollL = rollL, ArmRollR = rollR };
    }

    /// <summary>Where a rig's boot is in the world as last drawn, with its sole's height over the rig's ground.</summary>
    private static Vector3 Boot(ActorRig rig, bool left) {
        var ankle = rig.BootTransform(left).Origin;
        return (rig.Root.Transform * ankle) with { Y = ankle.Y - ActorAnimation.AboveSole };
    }

    /// <summary>How hard the gun is still kicking, from 1 as it fires down to 0: a blow that dies away.</summary>
    private static float Kicked(float since) => since >= KickSeconds ? 0
        : since < .03f ? since / .03f : MathF.Pow(1 - (since - .03f) / (KickSeconds - .03f), 2.2f);

    /// <summary>
    /// The gun at the shoulder, from the rig's root, facing forward: the heel of its butt level with the top of the right
    /// shoulder, so the barrels run a hand's width under the eye, level, driven back and tipped up by a kick.
    /// </summary>
    private static Transform3D Shouldered(Pose pose, float kick) {
        var butt = new Vector3(-.125f, pose.HipHeight + .545f, pose.Lean * .004f);
        var tip = new Basis(Vector3.Right, Mathf.DegToRad(-KickRise * kick));
        return new Transform3D(tip, butt - tip * ShotgunShape.Butt - Vector3.Back * (KickBack * kick));
    }

    /// <summary>The gun lowered across the body for a sprint: the grip by the right hip, the muzzles up past the left shoulder.</summary>
    private static Transform3D Lowered(Pose pose) {
        var way = new Vector3(.52f, .74f, .42f).Normalized();
        var top = Vector3.Back.Slide(way).Normalized();
        return new Transform3D(new Basis(top.Cross(way), top, way), new Vector3(-.17f, pose.HipHeight + .2f, .2f));
    }

    /// <summary>The gun held over the right hip to reload: the stock under the forearm and the barrels out ahead, to drop open.</summary>
    private static Transform3D OverTheHip(Pose pose) {
        var way = new Vector3(.3f, .12f, .95f).Normalized();
        var top = (Vector3.Up + Vector3.Left * .35f).Slide(way).Normalized();
        return new Transform3D(new Basis(top.Cross(way), top, way), new Vector3(-.2f, pose.HipHeight + .22f, .17f));
    }

    /// <summary>
    /// Where a reload stands: how far the gun has come down over the hip and dropped open, and where the right hand is
    /// when it is off the grip, fetching a shell from the pocket or pushing it into a barrel.
    /// </summary>
    private readonly record struct Reloading(float Lowered, float Open, float HandOff, float Fetch, int Barrel, bool Carries) {
        /// <summary>Where the hand is, from the rig's root: at the right pocket, at the breech, or between them.</summary>
        public Vector3 Hand(Transform3D held, ShotgunShape gun, Pose pose) {
            var pocket = new Vector3(-.21f, pose.HipHeight + .03f, .02f);
            var breech = held * (gun.Breech(Barrel) + gun.BreechWay * -.05f);
            return pocket.Lerp(breech, Fetch) + Vector3.Up * (.06f * MathF.Sin(Fetch * MathF.PI));
        }
    }

    private static Reloading ReloadPose(Hold hold) {
        if (hold.ReloadShells <= 0) return default;
        float time = hold.ReloadTime, total = Shotguns.ReloadSeconds(hold.ReloadShells), closing = total - Shotguns.CloseSeconds;
        float lowered = Mathf.SmoothStep(0, .22f, time) * (1 - Mathf.SmoothStep(closing + .22f, total, time));
        float open = Mathf.SmoothStep(.2f, Shotguns.EjectAt, time) * (1 - Mathf.SmoothStep(closing + .08f, closing + .2f, time));
        if (time < Shotguns.OpenSeconds || time >= closing) {
            // The hand leaves the grip as the barrels drop, and is back on it before they shut.
            float off = time < Shotguns.OpenSeconds ? Mathf.SmoothStep(Shotguns.EjectAt, Shotguns.OpenSeconds, time)
                : 1 - Mathf.SmoothStep(closing, closing + .1f, time);
            return new(lowered, open, off, time < Shotguns.OpenSeconds ? 0 : 1, 0, false);
        }
        float into = (time - Shotguns.OpenSeconds) % Shotguns.ShellSeconds;
        int shell = Math.Min(hold.ReloadShells - 1, (int)((time - Shotguns.OpenSeconds) / Shotguns.ShellSeconds));
        // Down to the pocket, up to the breech with a shell, then the thumb pushes it home.
        float fetch = into < Shotguns.SeatAt ? Mathf.SmoothStep(.12f, Shotguns.SeatAt - .04f, into) : 1 - Mathf.SmoothStep(Shotguns.SeatAt + .05f, Shotguns.ShellSeconds, into) * (shell < hold.ReloadShells - 1 ? 1 : 0);
        return new(lowered, open, 1, fetch, Shotguns.Barrels - hold.ReloadShells + shell, into is > .1f and < Shotguns.SeatAt);
    }

    /// <summary>
    /// Places the gun in the hands of a rig just shown, stands its boots where they step, turns the head to the sights,
    /// and shows what its barrels hold.
    /// </summary>
    public void Place(Hold hold, ActorRig rig, PlayerState who, ActorState state, World world, float aimYaw, float yaw) {
        var gun = hold.Gun.Root;
        gun.Visible = hold.Shown = true;
        // The gun hangs from the fist that holds it, so no gap opens where an arm falls short of its grip.
        var held = hold.Planned;
        var fist = hold.HandOff < .5f ? rig.Fist(false) : rig.Fist(true) - held.Basis * hold.Gun.ForeGrip;
        gun.Transform = new Transform3D(held.Basis, held.Origin.Lerp(fist, .85f));
        var carried = who.Backpack.Object(who.Selected);
        hold.Gun.Load(Shotguns.Loaded(carried), Shotguns.Spent(carried));
        var reload = ReloadPose(hold);
        hold.Shell.Visible = reload.Carries;
        if (reload.Carries) hold.Shell.Transform = new Transform3D(held.Basis * new Basis(Vector3.Right, -MathF.PI / 2), rig.Fist(false) + held.Basis * new Vector3(0, .02f, .03f));
        if (hold.Aiming) {
            var pose = rig.ShownPose;
            // The eyes follow the barrels, the cheek down on the stock.
            float ahead = Mathf.RadToDeg(Mathf.AngleDifference(yaw, aimYaw));
            rig.Head.RotationDegrees = new Vector3(6 - pose.Lean * .5f, Math.Clamp(ahead, -MostTwist, MostTwist) - pose.Twist, -6 * Mathf.SmoothStep(0, 1, hold.Raised) - pose.Sway * .6f);
        }
        if (hold.Stepping <= 0) return;
        var toRoot = rig.Root.Transform.AffineInverse();
        float? cave = who.CaveFloor;
        foreach (bool left in (ReadOnlySpan<bool>)[true, false]) {
            var (at, lift, step) = hold.Gait.Boot(left);
            float ground = cave ?? world.WalkingHeight(at);
            var ankle = toRoot * new Vector3(at.X, ground + ActorAnimation.AboveSole + lift, at.Y);
            // A boot left behind the hips rolls onto its toes to push off, hangs them as it swings and comes down flat.
            float behind = (state.Position - at).Dot(hold.Gait.Way) * Math.Min(1, hold.Gait.Pace * 2);
            float toes = step < 0 ? 38 * Mathf.SmoothStep(.12f, .34f, behind) : Mathf.Lerp(38, 0, Mathf.SmoothStep(0, .7f, step));
            var drawn = rig.BootTransform(left);
            var boot = new Basis(Vector3.Right, Mathf.DegToRad(toes));
            rig.PlaceBoot(left, drawn.Origin.Lerp(ankle, hold.Stepping), drawn.Basis.Orthonormalized().Slerp(boot, hold.Stepping));
        }
    }

    /// <summary>Hides a rig's shotgun on a frame it does not hold one.</summary>
    public void Hide(int player) {
        if (!holds.TryGetValue(player, out var hold) || !hold.Shown || !GodotObject.IsInstanceValid(hold.Gun.Root)) return;
        hold.Gun.Root.Visible = hold.Shell.Visible = hold.Shown = false;
        hold.Raised = 0; hold.Gait.Reset();
    }

    /// <summary>Where the muzzles of a player's shotgun are in the world, or null when it is not in their hands.</summary>
    public Vector3? Muzzle(int player) =>
        holds.TryGetValue(player, out var hold) && hold.Shown && GodotObject.IsInstanceValid(hold.Gun.Root) ? hold.Gun.Root.GlobalTransform * ShotgunShape.Muzzle : null;

    /// <summary>Where the opened breech of a player's shotgun is in the world, for the casings that drop from it.</summary>
    public Vector3? Breech(int player) =>
        holds.TryGetValue(player, out var hold) && hold.Shown && GodotObject.IsInstanceValid(hold.Gun.Root) ? hold.Gun.Root.GlobalTransform * hold.Gun.Breech(0) : null;

    /// <summary>A shot goes off: the shooter's gun kicks, the muzzles flash and smoke, and each pellet streaks to where it stopped.</summary>
    public void Show(Shot shot, float ground) {
        if (holds.TryGetValue(shot.Shooter, out var hold)) hold.Kick = 0;
        var from = Muzzle(shot.Shooter) ?? WorldView.To3(shot.From + shot.Aim * .8f, ground + Shotguns.MuzzleHeight);
        var way = WorldView.To3(shot.Aim).Normalized();
        flash.Position = from + way * (FlashMesh.Height / 2);
        flash.Basis = Basis.LookingAt(way, Vector3.Up, useModelFront: true) * new Basis(Vector3.Right, MathF.PI / 2);
        flash.Visible = light.Visible = true; flashAge = 0;
        light.Position = from + way * .3f;
        view.Burst(from + way * .15f, Fire, 7, 7, .06f, 0, .05f, push: way * 3);
        view.Burst(from + way * .25f, Smoke, 10, 1.6f, .9f, -.5f, .09f, 2.2f, push: way * 1.6f);
        foreach (var pellet in shot.Pellets) {
            var flight = WorldView.To3(Vector2.FromAngle(pellet.Angle));
            // Pellets leave level with the barrels and drop a hand's width over their flight; one that flies itself out comes down in the dirt.
            float drop = pellet.End == PelletEnd.Spent ? from.Y - ground - .03f : .12f * pellet.Reach / 20;
            var to = from + flight * pellet.Reach + Vector3.Down * drop;
            var tracer = tracers[nextTracer]; nextTracer = (nextTracer + 1) % MostTracers;
            (tracer.From, tracer.To, tracer.Age) = (from, to, 0);
            switch (pellet.End) {
                case PelletEnd.Spent: view.Burst(to, Dust, 3, 1.2f, .5f, 2, .07f, 1.5f, ground); break;
                case PelletEnd.Cover:
                    view.Burst(to - flight * .05f, Splinter, 3, 2.4f, .45f, 9, .03f, floor: ground, push: -flight * .8f);
                    view.Burst(to - flight * .05f, Dust, 2, .8f, .5f, -.2f, .08f, 1.6f, push: -flight * .5f);
                    break;
            }
        }
    }

    /// <summary>Moves the streaks on and lets the flash die.</summary>
    public void Update(float dt) {
        if (flashAge < FlashSeconds) {
            flashAge += dt;
            float left = Math.Max(0, 1 - flashAge / FlashSeconds);
            light.LightEnergy = 7 * left;
            flash.Scale = Vector3.One * (.6f + .7f * (1 - left));
            if (flashAge >= FlashSeconds) flash.Visible = light.Visible = false;
        }
        foreach (var tracer in tracers) {
            if (tracer.Age >= TracerSeconds) continue;
            tracer.Age += dt;
            if (tracer.Age >= TracerSeconds) { tracer.Node.Visible = false; continue; }
            // A short streak runs out along the pellet's way, far faster than the eye follows.
            float share = tracer.Age / TracerSeconds;
            var line = tracer.To - tracer.From;
            float length = line.Length(), head = Math.Min(1, share * 1.6f), tail = Math.Max(0, head - .35f);
            if (length < .05f) { tracer.Node.Visible = false; continue; }
            var along = line / length;
            var middle = tracer.From + line * ((head + tail) / 2);
            tracer.Node.Transform = new Transform3D(Basis.LookingAt(along, Vector3.Up, useModelFront: true) * new Basis(Vector3.Right, MathF.PI / 2), middle)
                .ScaledLocal(new Vector3(1, Math.Max(.05f, (head - tail) * length), 1));
            tracer.Node.Visible = true;
        }
    }
}
