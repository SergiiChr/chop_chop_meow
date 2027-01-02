using System.Collections.Generic;
using Godot;
using static ChopChopMeow.BeehiveCokeOven;

namespace ChopChopMeow;

/// <summary>Poses the person loading the hatch and plays a worker's fall after the server removes them.</summary>
internal sealed class BeehiveCokeOvenView(WorldView view, Node3D scene) {
    private static readonly StandardMaterial3D Sparks = ModelKit.Flat(new Color("ffb446"));
    private static readonly StandardMaterial3D Blood = ModelKit.Flat(new Color("881b13"), lit: true);
    private readonly List<Fall> falls = new();

    private sealed class Fall(int workerId, ActorRig rig, CokeOvenPan pan, Transform3D frame) {
        internal int WorkerId { get; } = workerId;
        internal ActorRig Rig { get; } = rig;
        internal CokeOvenPan Pan { get; } = pan;
        internal Transform3D Frame { get; } = frame;
        internal float Elapsed;
    }

    private Transform3D FacingHatch(Vector2 at, float rotation) =>
        new(new Basis(Vector3.Up, Mathf.Pi - rotation), WorldView.To3(at, view.World.WalkingHeight(at)));

    internal void Load(Thing oven, BeehiveCokeOvenProp prop, ActorRig rig, float progress) {
        var frame = FacingHatch(oven.Pos, oven.Rotation);
        float ground = view.World.WalkingHeight(Stand(oven)) - frame.Origin.Y;
        var (root, pose, pan) = CokeOvenMotion.Load(progress, ground);
        float grip = Mathf.SmoothStep(0, .042f, progress) * (1 - Mathf.SmoothStep(.956f, 1, progress));
        rig.Root.Transform = rig.Root.Transform.InterpolateWith(frame * root, grip);
        rig.Show(Pose.Lerp(rig.ShownPose, pose, grip), null, false);
        // After release each piece falls at the same speed even if the worker loads faster or walks away.
        prop.Pan.Show(frame, pan, oven.Processing ? oven.Progress : (progress - PourAt) * LoadingSeconds);
    }

    /// <summary>After the Coal is spent, leaving the steps no longer interrupts its fall.</summary>
    internal void FinishPour(Thing oven, BeehiveCokeOvenProp prop) =>
        prop.Pan.Show(FacingHatch(oven.Pos, oven.Rotation), CokeOvenMotion.Tipped, oven.Progress, showPan: false);

    internal void Rake(Thing oven, BeehiveCokeOvenProp prop, ActorRig rig, CokeOvenRaking action) {
        var frame = new Transform3D(new Basis(Vector3.Up, -oven.Rotation), WorldView.To3(oven.Pos, view.World.WalkingHeight(oven.Pos)));
        float ground = view.World.WalkingHeight(CokeOvenWindow.At(oven)) - frame.Origin.Y;
        float p = action.Progress;
        var (root, pose, door, rake) = CokeRakingMotion.Stroke(p, ground);
        float bend = Mathf.SmoothStep(0, .12f, p) * (1 - Mathf.SmoothStep(.894f, 1, p));
        rig.Root.Transform = rig.Root.Transform.InterpolateWith(frame * root, bend);
        rig.Show(Pose.Lerp(rig.ShownPose, pose, bend), null, false);
        prop.Door.Basis = door;
        prop.Rake.Transform = rake;
        for (int i = 0; i < prop.Pieces.Length; i++) {
            var piece = prop.Pieces[i];
            piece.Visible = i < action.Count;
            if (piece.Visible) piece.Transform = CokeRakingMotion.Piece(i, p);
        }
    }

    internal bool Falling(int workerId) {
        foreach (var fall in falls) if (fall.WorkerId == workerId) return true;
        return false;
    }

    internal void ShowFall(WorkerSafetyIncident incident) {
        if (incident.Kind != ThingKind.BeehiveCokeOven || incident.Cue != FallCue) return;
        var rig = new ActorRig(ActorSkin.Worker);
        scene.AddChild(rig.Root);
        var frame = FacingHatch(incident.At, view.World.Find(incident.StationId)?.Rotation ?? 0);
        var fall = new Fall(incident.OperatorId, rig, new CokeOvenPan(scene), frame);
        falls.Add(fall);
        PoseFall(fall);
    }

    internal void Tick(float dt, bool reset) {
        for (int i = falls.Count - 1; i >= 0; i--) {
            var fall = falls[i];
            float before = fall.Elapsed;
            fall.Elapsed += dt;
            if (reset || fall.Elapsed >= 1.6f) {
                fall.Rig.Root.QueueFree();
                fall.Pan.Root.QueueFree();
                falls.RemoveAt(i);
                continue;
            }
            PoseFall(fall);
            if (before < CokeOvenMotion.Impact && fall.Elapsed >= CokeOvenMotion.Impact) {
                var rim = fall.Frame * new Vector3(0, HatchHeight + .04f, -.44f);
                view.Burst(rim, Blood, 14, 2.2f, .65f, 9.81f, .032f, floor: rim.Y - .39f);
                view.Burst(rim, Sparks, 16, 2.3f, .65f, 8, .023f, floor: rim.Y - .52f);
            }
            if (before < .7f && fall.Elapsed >= .7f)
                view.Burst(fall.Frame * Vector3.Up * HatchHeight, Sparks, 31, 3.85f, .84f, 8, .025f);
        }
    }

    private static void PoseFall(Fall fall) {
        var (root, pose, pan) = CokeOvenMotion.Fall(fall.Elapsed);
        fall.Rig.Root.Transform = fall.Frame * root;
        fall.Rig.Root.Visible = fall.Elapsed < .98f;
        fall.Rig.Show(pose, null, false, closeEyes: fall.Elapsed >= CokeOvenMotion.Impact);
        fall.Pan.Show(fall.Frame, pan, fall.Elapsed);
    }
}
