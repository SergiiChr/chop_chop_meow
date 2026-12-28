using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The joint saw and all four grips move together on the timber frame.</summary>
internal sealed class SawingStationProp : Prop {
    private const float LogHeight = .91f, GripWidth = .105f;
    private readonly HeavyCarryProp log = new(ThingKind.Log) { Kind = ThingKind.Log };
    private readonly Node3D rails = new();
    private readonly Node3D boards = WorldModels.LoosePlanks().Root;
    private readonly (MeshInstance3D Mesh, Material Material)[] bark;
    private readonly Node3D saw = new();
    private readonly AimGait[] steps = [new(), new()];
    private const float LoadSeconds = .81f, LandSeconds = .91f, ReturnSeconds = .49f, ReleaseSeconds = .46f;
    private const float OpenAt = SawingStation.Seconds - .26f;
    private static readonly Basis AlongFrame = new(Vector3.Up, -Mathf.Pi / 2);
    private Transform3D delivered;
    private float loading = LoadSeconds, unloading = LandSeconds, release = ReleaseSeconds;
    private SawingState last, operators;
    internal int DeliveryId { get; private set; }
    private int outputCount;
    internal bool Sliding => unloading < LandSeconds;
    internal int Operator(int end) => operators.Operator(end);
    internal int SawdustEnd { get; private set; }
    private readonly Aabb bounds = new(new Vector3(-.55f, 0, -1.77f), new Vector3(1.25f, 1.25f, 3.54f));

    internal SawingStationProp() {
        var timber = Wood("805437");
        var endGrain = Wood("b47b4d");
        var metal = Metal("3e4247", .55f, .65f);
        var blade = Metal("aeb8bf", .52f, .60f);
        var grip = Wood("a0542e");
        foreach (float z in (ReadOnlySpan<float>)[-.99f, .99f]) {
            foreach (float x in (ReadOnlySpan<float>)[-.31f, .31f])
                Box(Body, new Vector3(.145f, .79f, .16f), new Vector3(x, .39f, z), timber, new Vector3(0, 0, -x * 25));
            Box(Body, new Vector3(.89f, .15f, .24f), new Vector3(.04f, .695f, z), endGrain);
            foreach (float x in (ReadOnlySpan<float>)[-.18f, .18f])
                Box(Body, new Vector3(.10f, .13f, .26f), new Vector3(x, .79f, z), endGrain, new Vector3(0, 0, -x * 135));
            Box(Body, new Vector3(.13f, .16f, .19f), new Vector3(-.32f, .826f, z), timber);
            Box(Body, new Vector3(.085f, .054f, .14f), new Vector3(-.30f, .902f, z), metal);
            Box(Body, new Vector3(.49f, .063f, .21f), new Vector3(.43f, .776f, z), metal);
            Cylinder(Body, .04f, .04f, .22f, new Vector3(.62f, .812f, z), metal, new Vector3(90, 0, 0), 10);
        }
        foreach (float x in (ReadOnlySpan<float>)[-.32f, .32f])
            Box(Body, new Vector3(.11f, .13f, 2.36f), new Vector3(x, .32f, 0), timber);
        Body.AddChild(rails);
        foreach (float z in (ReadOnlySpan<float>)[-.99f, .99f])
            Box(rails, new Vector3(1, .063f, .13f), new Vector3(.5f, 0, z), metal);
        rails.Hide();
        Body.AddChild(log.Root);
        log.Body.Position = Vector3.Zero;
        bark = FadeParts(log.Body);
        log.Root.Hide();
        Body.AddChild(boards);
        boards.Hide();

        Body.AddChild(saw);
        Box(saw, new Vector3(.027f, .14f, 3.08f), new Vector3(0, -.034f, 0), blade);
        Box(saw, new Vector3(.034f, .025f, 3.08f), new Vector3(0, .041f, 0), metal);
        for (int i = 0; i < 56; i++)
            Box(saw, new Vector3(.022f, .038f, .038f), new Vector3(0, -.101f, (i - 27.5f) * .053f), blade,
                Vector3.Right * (i % 2 == 0 ? 40 : -40));
        foreach (float side in (ReadOnlySpan<float>)[-1, 1]) {
            Box(saw, new Vector3(.055f, .074f, .18f), new Vector3(0, .015f, side * 1.555f), metal);
            Cylinder(saw, .035f, .035f, .30f, new Vector3(0, .015f, side * SawingStation.GripEnd), grip, new Vector3(0, 0, 90), 12);
        }
        saw.Position = Parked;
    }

    private static readonly Vector3 Parked = new(-.30f, LogHeight + .12f, 0);

    /// <summary>Start exactly where the carriers last held the Log, including a reversed load and the guest's smoothed position.</summary>
    internal void Step(SawingState state, float dt, bool watched, HeavyCarryProp? carried = null, int id = 0, float floor = 0) {
        SawdustEnd = 0;
        if (watched && state == last && !state.Cutting && loading == LoadSeconds && !Sliding && release >= ReleaseSeconds) return;
        bool loaded = state.LogWood > 0;
        if (!watched) {
            loading = LoadSeconds;
            unloading = LandSeconds;
            release = ReleaseSeconds;
            operators = default;
            delivered = new Transform3D(AlongFrame, Vector3.Zero);
        } else if (loaded && last.LogWood == 0) {
            delivered = carried == null ? new Transform3D(AlongFrame, new Vector3(SawingStation.DeliveryOffset.X, .89f, 0))
                : Body.GlobalTransform.AffineInverse() * carried.Root.GlobalTransform;
            DeliveryId = id;
            loading = 0;
            unloading = LandSeconds;
        } else if (!loaded && last.LogWood > 0) {
            unloading = 0;
            outputCount = last.Planks;
        }
        if (loaded) {
            // A second pair can already be at the handles when the delivery arrives.
            loading = Math.Min(LoadSeconds, loading + dt * (state.Seconds > 0 ? 2.6f : 1));
            float open = Mathf.SmoothStep(OpenAt, SawingStation.Seconds, state.Seconds);
            Load(open);
            if (watched && state.Cutting && state.Seconds > .26f) {
                int stroke = (int)(state.Seconds * 2 / SawingStation.StrokeSeconds);
                if (stroke > (int)(last.Seconds * 2 / SawingStation.StrokeSeconds)) SawdustEnd = stroke % 2 == 0 ? -1 : 1;
            }
        } else {
            loading = LoadSeconds;
            log.Root.Hide();
            rails.Hide();
            unloading = Math.Min(LandSeconds, unloading + dt);
            if (unloading < LandSeconds) SlideBoards(floor);
            else boards.Hide();
        }
        if (!loaded || loading >= LoadSeconds) DeliveryId = 0;
        if (state.Cutting) { operators = state; release = 0; } else if (loaded || (release += dt) >= ReleaseSeconds) {
            operators = default;
            release = ReleaseSeconds;
        }
        saw.Position = loaded ? Blade(state.Seconds) : unloading < ReturnSeconds ? ReturnBlade(unloading) : Parked;
        last = state;
    }

    private void Load(float open) {
        var from = delivered.Origin;
        float travel = loading / LoadSeconds;
        // A short lift clears the roller lip. The two slides withdraw beneath the rolling Log.
        float across = travel * (1 + travel * (1 - travel));
        float x = from.X * (1 - across);
        float lifted = Mathf.SmoothStep(0, .20f, loading);
        float seated = 1 - Mathf.SmoothStep(.04f, .47f, x);
        float height = Mathf.Lerp(from.Y, 1.015f, lifted) - .105f * seated;
        var axis = delivered.Basis.X.Z < 0 ? new Basis(Vector3.Up, Mathf.Pi / 2) : AlongFrame;
        var aligned = loading >= LoadSeconds ? axis : delivered.Basis.Slerp(axis, lifted);
        float roll = Mathf.SmoothStep(.42f, LoadSeconds, loading);
        log.Root.Transform = new Transform3D(new Basis(Vector3.Back, Mathf.Tau * roll) * aligned,
            new Vector3(x, height, from.Z * (1 - lifted)));
        log.Root.Visible = open < 1;
        if (open > 0 || last.Seconds > OpenAt || last.LogWood == 0) SetFade(bark, open);
        float length = (x - .4f) * Mathf.SmoothStep(0, .13f, loading);
        rails.Visible = length > .01f;
        if (rails.Visible) rails.Transform = new Transform3D(Basis.FromScale(new Vector3(length, 1, 1)), new Vector3(.58f, .823f, 0));
        boards.Visible = open > 0;
        if (open > 0) ShowBoards(0, LogHeight - .0625f, Mathf.Lerp(.36f, .55f, open));
    }

    private void ShowBoards(float x, float height, float spread, float tip = 0) {
        var tilt = new Basis(Vector3.Back, tip);
        boards.Transform = new Transform3D(tilt * AlongFrame.ScaledLocal(new Vector3(1, 1, spread)), new Vector3(x, height, 0));
    }

    /// <summary>The first stack is selectable where the boards are moving. Earlier stacks stay on the ground.</summary>
    internal void ShowOutput(World world, WorldView view, Thing station) {
        var at = station.ToWorld(SawingStation.OutputOffset);
        foreach (var stack in world.ThingsOf(ThingKind.LoosePlanks)) {
            if (stack.Pos != at || stack.Rotation != SawingStation.LogAngle(station.Rotation)) continue;
            if (stack.Remaining > outputCount || view.PropOf(stack.Id) is not LooseProp { Shown: true } output) return;
            output.Body.GlobalTransform = boards.GlobalTransform;
            output.Sliding = true;
            break;
        }
        // The stack now shows the motion, or the boards have already been collected.
        boards.Hide();
    }

    /// <summary>The boards pass under the lifted blade, clear the support and land under gravity, then skid to a stop.</summary>
    private void SlideBoards(float floor) {
        const float clear = .36f, skid = .18f, start = .12f, ramp = .14f;
        float t = Math.Max(0, unloading - start);
        float remaining = LandSeconds - unloading;
        float travel = LandSeconds - start - (ramp + skid) / 2;
        float way = remaining < skid ? 1 - remaining * remaining / (2 * skid * travel) : Movement.Ramped(t, ramp) / travel;
        float height = LogHeight - .0625f + .10f * Mathf.SmoothStep(.05f, .2f, unloading);
        float falling = Math.Max(0, unloading - clear);
        height = Math.Max(floor, height - Movement.Gravity * falling * falling / 2);
        float tip = .16f * Mathf.SmoothStep(0, .24f, falling) * Mathf.SmoothStep(0, .25f, height - floor);
        boards.Show();
        ShowBoards(SawingStation.OutputOffset.X * way, height, Mathf.Lerp(.55f, 1, Mathf.SmoothStep(start, .78f, unloading)), tip);
    }

    private static Vector3 Blade(float seconds) {
        float draw = Mathf.SmoothStep(.17f, .36f, seconds);
        float cut = Mathf.Clamp((seconds - .34f) / (SawingStation.Seconds - .34f), 0, 1);
        float lift = .19f * Mathf.SmoothStep(.12f, .26f, seconds);
        return new Vector3(Parked.X * (1 - draw), Parked.Y + lift - .33f * cut,
            -.15f * draw * Mathf.Cos(seconds / SawingStation.StrokeSeconds * Mathf.Tau));
    }

    private static Vector3 ReturnBlade(float seconds) {
        var end = Blade(SawingStation.Seconds);
        float raise = Mathf.SmoothStep(0, .18f, seconds);
        float back = Mathf.SmoothStep(.11f, .33f, seconds);
        return new Vector3(Parked.X * back, end.Y + .37f * raise - .23f * Mathf.SmoothStep(.38f, ReturnSeconds, seconds),
            end.Z * (1 - raise));
    }

    /// <summary>The carriers guide the Log until the slides support it, then ease their hands off as they turn.</summary>
    internal void Guide(ActorRig rig, ActorState actor, bool far, float dt, World world) {
        if (actor.Action is not (ActorAction.Walk or ActorAction.Idle or ActorAction.Jog)) return;
        // A player can stay beside the slides while a worker walks on toward the saw.
        float offset = Math.Abs(log.Root.ToLocal(rig.Root.GlobalPosition).Z);
        float weight = (1 - Mathf.SmoothStep(.18f, .47f, loading)) * (1 - Mathf.SmoothStep(.18f, .66f, offset));
        if (weight <= 0) return;
        var along = log.Root.GlobalBasis.X;
        var heading = new Vector2(along.X, along.Z) * (far ? -1 : 1);
        float yaw = Mathf.LerpAngle(rig.Root.Rotation.Y, ActorAnimation.Yaw(heading, actor.Yaw), weight);
        rig.Root.Rotation = Vector3.Up * yaw;
        var pose = rig.ShownPose;
        float press = Mathf.Sin(Mathf.Pi * loading / .47f);
        var gait = actor.HeavyCarryFeet!;
        gait.Advance(actor.Position, yaw, dt);
        rig.Show(Pose.Lerp(pose, pose with { Lean = 11 + 8 * press, Hips = pose.HipHeight - gait.Dip - .04f * press }, weight), null, false);
        rig.HoldAtStation(log.Grip(far, true), log.Grip(far, false), weight);
        PlaceFeet(rig, world, gait, weight);
    }

    private static void PlaceFeet(ActorRig rig, World world, AimGait gait, float weight) {
        foreach (bool left in (ReadOnlySpan<bool>)[true, false]) {
            var (at, lift, _) = gait.Boot(left);
            var ankle = WorldView.To3(at, world.WalkingHeight(at) + ActorAnimation.AboveSole + lift);
            var boot = rig.BootTransform(left);
            rig.PlaceBoot(left, boot.Origin.Lerp(rig.Root.ToLocal(ankle), weight), boot.Basis.Orthonormalized().Slerp(Basis.Identity, weight));
        }
    }

    internal bool Pick(Vector3 origin, Vector3 ray, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * ray, bounds, out distance);
    }

    internal void Grip(ActorRig rig, ActorState actor, int end, World world, float dt) {
        if (!rig.Root.Visible) return;
        float hold;
        if (last.Cutting) {
            if (actor.Action != ActorAction.SawAtStation) return;
            hold = Mathf.SmoothStep(0, .60f, actor.Blend);
            steps[end].Reset();
        } else {
            // The worker may already be walking through an idle pose. Ease out of the stroke that actually ended.
            if (actor.Action is not (ActorAction.Idle or ActorAction.Walk or ActorAction.Jog)) return;
            float recovering = 1 - Mathf.SmoothStep(.05f, ReleaseSeconds, release);
            float stroke = operators.Seconds + end * SawingStation.StrokeSeconds / 2;
            var finish = ActorAnimation.PoseAt(ActorAction.SawAtStation, stroke, false);
            var facing = Body.GlobalBasis.Z * (end == 0 ? 1 : -1);
            float yaw = Mathf.LerpAngle(rig.Root.Rotation.Y, Mathf.Atan2(facing.X, facing.Z), recovering);
            rig.Root.Rotation = Vector3.Up * yaw;
            rig.Show(Pose.Lerp(rig.ShownPose, finish, recovering), null, false);
            var gait = steps[end];
            if (!gait.Started) gait.Start(actor.Position, Boot(true), Boot(false));
            gait.Advance(actor.Position, yaw, dt);
            PlaceFeet(rig, world, gait, recovering);
            hold = 1 - Mathf.SmoothStep(.09f, .33f, release);

            Vector3 Boot(bool left) {
                var ankle = rig.BootTransform(left).Origin;
                return (rig.Root.Transform * ankle) with { Y = ankle.Y - ActorAnimation.AboveSole };
            }
        }
        rig.HoldAtStation(GripPoint(end, true), GripPoint(end, false), hold);
    }

    internal Vector3 GripPoint(int end, bool left) {
        float side = end == 0 ? -1 : 1;
        return saw.ToGlobal(new Vector3(side * (left ? -GripWidth : GripWidth), .015f, side * SawingStation.GripEnd));
    }
}
