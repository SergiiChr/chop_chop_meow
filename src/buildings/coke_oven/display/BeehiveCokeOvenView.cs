using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Poses the person loading the hatch and plays a worker's fall after the server removes them.</summary>
internal sealed class BeehiveCokeOvenView(WorldView view, Node3D scene) {
    private static readonly StandardMaterial3D Sparks = ModelKit.Flat(new Color("ffb446"));
    private static readonly StandardMaterial3D Blood = ModelKit.Flat(new Color("881b13"), lit: true);
    private const float ApproachEnd = .31f, RetreatStart = .73f;

    private readonly List<Fall> falls = new();

    private sealed class Fall(int workerId, ActorRig rig, Node3D pan, Vector3 hatch, Basis toward) {
        internal int WorkerId { get; } = workerId;
        internal ActorRig Rig { get; } = rig;
        internal Node3D Pan { get; } = pan;
        internal Vector3 Hatch { get; } = hatch;
        internal Basis Toward { get; } = toward;
        internal float Elapsed;
        internal bool Struck;
    }

    internal void Load(Thing oven, BeehiveCokeOvenProp prop, ActorRig rig, float progress) {
        var turn = new Basis(Vector3.Up, -oven.Rotation);
        var at = WorldView.To3(oven.Pos, view.World.WalkingHeight(oven.Pos));
        float steps = progress < ApproachEnd ? progress / ApproachEnd
            : 1 - Mathf.SmoothStep(RetreatStart, 1, progress);
        var ground = new Vector2(BasisHeight(oven), BeehiveCokeOven.LoadingStand.Y);
        var first = BeehiveCokeOvenProp.FirstTread;
        var second = BeehiveCokeOvenProp.SecondTread;
        var apron = BeehiveCokeOvenProp.Apron;
        var left = steps < .46f ? Step(ground, first, steps, 0, .30f) : Step(first, apron, steps, .46f, .77f);
        var right = steps < .74f ? Step(ground, second, steps, .23f, .57f) : Step(second, apron, steps, .74f, 1);
        var pivot = (left + right) * .5f + new Vector2(0, .073f * Mathf.SmoothStep(0, 1, steps));
        float reaches = Mathf.SmoothStep(ApproachEnd, .5f, progress) * (1 - Mathf.SmoothStep(.61f, RetreatStart, progress));
        var pose = ActorAnimation.OnUnevenGround(new Pose(Lean: 38 * reaches + 4 * steps, Head: 17 * reaches, Hips: .78f - .11f * reaches),
            new Vector2(pivot.Y - left.Y, left.X - pivot.X), new Vector2(pivot.Y - right.Y, right.X - pivot.X));
        var root = new Vector3(0, pivot.X, pivot.Y);
        var pan = PanPose(reaches);
        rig.Root.Transform = new Transform3D(turn * new Basis(Vector3.Up, Mathf.Pi), at + turn * root);
        rig.Show(pose, null, false);
        rig.ReachGripPair(pan * new Vector3(.185f, 0, -.119f), pan * new Vector3(-.185f, 0, -.119f));

        prop.Pan.GlobalTransform = rig.Root.GlobalTransform * pan;
        prop.Pan.Show();
        prop.PanCoal.Visible = progress < BeehiveCokeOven.PourAt;
    }

    private static Vector2 Step(Vector2 from, Vector2 to, float steps, float start, float end) {
        float swing = Mathf.SmoothStep(start, end, steps);
        return from.Lerp(to, swing) + Vector2.Right * (.15f * Mathf.Sin(Mathf.Pi * swing));
    }

    private float BasisHeight(Thing oven) => view.World.WalkingHeight(BeehiveCokeOven.Stand(oven)) - view.World.WalkingHeight(oven.Pos);

    private static Transform3D PanPose(float reach) =>
        new(new Basis(Vector3.Right, .84f * reach), new Vector3(0, 1.02f - .19f * reach, .36f + .25f * reach));

    internal bool Falling(int workerId) {
        foreach (var fall in falls) if (fall.WorkerId == workerId) return true;
        return false;
    }

    internal void ShowFall(WorkerSafetyIncident incident) {
        if (incident.Kind != ThingKind.BeehiveCokeOven || incident.Cue != BeehiveCokeOven.FallCue) return;
        var rig = new ActorRig(ActorSkin.Worker);
        scene.AddChild(rig.Root);
        var pan = BeehiveCokeOvenProp.CreatePan(scene, out var coal);
        coal.Hide();
        var hatch = WorldView.To3(incident.At, view.World.WalkingHeight(incident.At) + BeehiveCokeOven.HatchHeight);
        var toward = new Basis(Vector3.Up, -(view.World.Find(incident.StationId)?.Rotation ?? 0));
        var fall = new Fall(incident.OperatorId, rig, pan, hatch, toward);
        falls.Add(fall);
        PoseFall(fall);
        view.Burst(hatch, Sparks, 22, 2.3f, .65f, 8, .042f, floor: hatch.Y - .48f);
    }

    internal void Tick(float dt, bool reset) {
        for (int i = falls.Count - 1; i >= 0; i--) {
            var fall = falls[i];
            fall.Elapsed += dt;
            if (reset || fall.Elapsed >= 1.6f) {
                fall.Rig.Root.QueueFree();
                fall.Pan.QueueFree();
                falls.RemoveAt(i);
                continue;
            }
            PoseFall(fall);
            if (fall.Struck || fall.Elapsed < .36f) continue;
            fall.Struck = true;
            var rim = fall.Hatch + fall.Toward * new Vector3(0, .07f, .33f);
            view.Burst(rim, Blood, 23, 2.9f, .75f, 8, .059f, floor: fall.Hatch.Y - .35f);
            view.Burst(rim, Sparks, 56, 4.75f, .8f, 8, .055f);
        }
    }

    private static void PoseFall(Fall fall) {
        float time = fall.Elapsed;
        float pitch = Mathf.SmoothStep(0, .33f, time);
        float drop = Math.Max(0, time - .19f);
        var orientation = fall.Toward * new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, Mathf.Lerp(.65f, 2.8f, pitch));
        var pivot = fall.Hatch + fall.Toward * new Vector3(0, .31f - 4.5f * drop * drop, Mathf.Lerp(.58f, .10f, pitch));
        fall.Rig.Root.Transform = new Transform3D(orientation, pivot - orientation * new Vector3(0, 1.02f, 0));
        fall.Rig.Root.Visible = time < .67f;
        var brace = new Pose(Lean: 12, Head: -19, RaiseL: 119, RaiseR: 136, OutL: 23, OutR: 29, ElbowL: 43, ElbowR: 24,
            SwingL: -8, SwingR: -31, KneeL: 31, KneeR: 52);
        var curl = new Pose(Lean: 22, Head: 29, RaiseL: 103, RaiseR: 105, OutL: 7, OutR: 4, ElbowL: 72, ElbowR: 63,
            SwingL: 17, SwingR: 12, KneeL: 43, KneeR: 35);
        fall.Rig.Show(Pose.Lerp(brace, curl, pitch), null, false);

        float panTime = Math.Min(time, .53f);
        float panHeight = Math.Max(.035f - BeehiveCokeOven.HatchHeight, .04f + 1.45f * panTime - 6.5f * panTime * panTime);
        fall.Pan.Transform = new Transform3D(fall.Toward * new Basis(Vector3.Right, -.7f + panTime * 12),
            fall.Hatch + fall.Toward * new Vector3(-2.3f * panTime, panHeight, .31f + 1.4f * panTime));
        if (time >= .53f) fall.Pan.Rotation = new Vector3(0, fall.Pan.Rotation.Y, 0);
    }
}
