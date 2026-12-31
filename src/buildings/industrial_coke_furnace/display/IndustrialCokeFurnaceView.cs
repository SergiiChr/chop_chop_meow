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
        bool inMold = prop.Spill.HitMold, onGround = prop.Spill.HitGround;
        prop.Motion.Show(prop, furnace, PourOutcome(furnace.Id, furnace.BatchNumber, tier), dt, watched);
        if (watched && !inMold && prop.Spill.HitMold) {
            var atMold = prop.Body.ToGlobal(MoldSurface);
            view.Burst(atMold, Molten, 12, 1.7f, .34f, 9.8f, .028f, floor: atMold.Y);
        }
        if (watched && !onGround && prop.Spill.HitGround) {
            var splash = prop.Body.ToGlobal(WorldView.To3(SpillCenter));
            view.Burst(splash + Vector3.Up * .022f, Molten, 18, 2.1f, .47f, 9.8f, .033f, floor: splash.Y);
        }
        if (person.Rig is not { Root.Visible: true } rig || person.State is not { } state || furnace.Casting is not { } run) return;
        bool pouring = run.Phase == CastingPhase.Pouring;
        bool remelting = run.Phase == CastingPhase.Remelting;
        var action = pouring ? CastingAction.Pour : remelting ? CastingAction.Remelt : CastingAction.Refill;
        float progress = furnace.Progress;
        float release = pouring ? .86f : remelting ? .85f : .84f;
        float settle = CastingMotion.Stroke(progress, 0, .16f, release + .035f, 1);
        float reach = CastingMotion.Stroke(progress, .105f, .23f, release, .977f);
        var facing = pouring ? new Vector2(-.86f, .51f) : Vector2.Right;
        float yaw = ActorAnimation.Yaw(facing.Rotated(furnace.Rotation), state.Yaw);
        var at = Stand(furnace, action);
        var target = new Transform3D(new Basis(Vector3.Up, yaw), WorldView.To3(at, view.World.WalkingHeight(at)));
        rig.Root.Transform = rig.Root.Transform.InterpolateWith(target, settle);
        // Leave the actor facing the station so the next step starts where the hands let go.
        if (settle == 1) { state.Yaw = yaw; state.Turning.Hold(yaw); }

        float effort = pouring ? prop.Ladle.Rotation.X / .89f : remelting ? prop.ReturnLever.Rotation.Z / .25f : prop.Pan.Position.Y - PanHinge.Y;
        float lean = remelting ? 24 : 13;
        var pose = ActorAnimation.OnFeet(new Pose(Lean: lean - effort * 3, Head: 9, Hips: (remelting ? .625f : .72f) + .028f * effort), .07f, -.08f);
        var handle = pouring ? prop.Ladle : remelting ? prop.ReturnLever : prop.Pan;
        var grip = pouring ? PourGrip : remelting ? ReturnGrip : PanGrip;
        var offset = pouring ? Vector3.Back * .14f : Vector3.Forward * .14f;
        var into = rig.Root.GlobalTransform.AffineInverse() * handle.GlobalTransform;
        rig.WorkAtGrips(Pose.Lerp(rig.ShownPose, pose, settle), settle, into * (grip + offset), into * (grip - offset), reach);
    }

    internal void Incident(WorkerSafetyIncident incident) {
        if (incident.Kind != ThingKind.IndustrialCokeFurnace) return;
        bool spill = incident.Cue == SpillCue;
        var source = !spill && view.World.Find(incident.StationId) is Thing station
            ? station.ToWorld(new Vector2(PanHinge.X, PanHinge.Z + .04f)) : incident.At;
        float ground = view.World.WalkingHeight(source);
        var at = WorldView.To3(source, ground + (spill ? .04f : PanHinge.Y + .11f));
        view.Burst(at, Molten, spill ? 17 : 23, spill ? 2.9f : 2.6f, .72f, 9.8f, spill ? .038f : .057f, floor: ground);
        view.Burst(at, Ash, 11, spill ? .5f : 1.5f, .85f, -1.5f, .11f, grow: .21f, floor: ground);
    }
}
