using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>Shows the operator's contact with the refill pan, ladle arm and remelt lever.</summary>
internal sealed class IndustrialCokeFurnaceView(WorldView view) {
    internal void Update(Thing furnace, IndustrialCokeFurnaceProp prop, (ActorRig? Rig, ActorState? State) person, float dt, bool watched) {
        WorkerTier? tier = null;
        if (furnace.Casting is { Phase: CastingPhase.Pouring, Worker: true } work)
            foreach (var worker in view.World.Workers)
                if (worker.Id == work.OperatorId) { tier = worker.Tier; break; }
        prop.Motion.Show(prop, furnace, PourOutcome(furnace.Id, furnace.BatchNumber, tier), dt, watched);
        if (person.Rig is not { Root.Visible: true } rig || person.State is not { } state || furnace.Casting is not { } run) return;
        bool pouring = run.Phase == CastingPhase.Pouring;
        bool remelting = run.Phase == CastingPhase.Remelting;
        var action = pouring ? CastingAction.Pour : remelting ? CastingAction.Remelt : CastingAction.Refill;
        float progress = furnace.Progress;
        float release = pouring ? .86f : remelting ? .85f : .80f;
        float settle = CastingMotion.Stroke(progress, 0, .16f, release + .035f, 1);
        float reach = CastingMotion.Stroke(progress, .105f, .23f, release, .977f);
        var facing = pouring ? new Vector2(-.86f, .51f) : Vector2.Right;
        float yaw = ActorAnimation.Yaw(facing.Rotated(furnace.Rotation), state.Yaw);
        var at = Stand(furnace, action);
        var target = new Transform3D(new Basis(Vector3.Up, yaw), WorldView.To3(at, view.World.WalkingHeight(at)));
        rig.Root.Transform = rig.Root.Transform.InterpolateWith(target, settle);
        // Leave the actor facing the station so the next step starts where the hands let go.
        if (settle == 1) { state.Yaw = yaw; state.Turning.Hold(yaw); }

        float effort = pouring ? prop.Ladle.Rotation.X / .89f : remelting ? prop.ReturnLever.Rotation.Z / .25f : prop.Pan.Position.Y - .843f;
        float lean = remelting ? 24 : 13;
        var pose = ActorAnimation.OnFeet(new Pose(Lean: lean - effort * 3, Head: 9, Hips: (remelting ? .625f : .72f) + .028f * effort), .07f, -.08f);
        var handle = pouring ? prop.Ladle : remelting ? prop.ReturnLever : prop.Pan;
        var grip = pouring ? PourGrip : remelting ? ReturnGrip : Vector3.Forward * .119f;
        var offset = pouring ? Vector3.Back * .14f : remelting ? Vector3.Forward * .14f : Vector3.Right * .185f;
        var into = rig.Root.GlobalTransform.AffineInverse() * handle.GlobalTransform;
        rig.WorkAtGrips(Pose.Lerp(rig.ShownPose, pose, settle), settle, into * (grip + offset), into * (grip - offset), reach);
    }

    internal void Incident(WorkerSafetyIncident incident) {
        if (incident.Kind != ThingKind.IndustrialCokeFurnace) return;
        bool spill = incident.Cue == SpillCue;
        var source = !spill && view.World.Find(incident.StationId) is Thing station
            ? station.ToWorld(new Vector2(-.68f, .19f)) : incident.At;
        float ground = view.World.WalkingHeight(source);
        var at = WorldView.To3(source, ground + (spill ? .04f : .83f));
        view.Burst(at, Molten, spill ? 35 : 23, spill ? 3.7f : 2.6f, .72f, 9.8f, .057f, floor: ground);
        view.Burst(at, Ash, 11, 1.5f, .85f, -1.5f, .11f, grow: .21f, floor: ground);
    }
}
