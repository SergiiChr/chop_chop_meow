using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>Shows the operator's contact with the loading pan, tap, mold lever and broken steel.</summary>
internal sealed class IndustrialCokeFurnaceView(WorldView view) {
    internal void Update(Thing furnace, IndustrialCokeFurnaceProp prop, (ActorRig? Rig, ActorState? State) person, float dt, bool watched) {
        bool inMold = prop.Flow.HitMold, overRim = prop.Flow.OverRim;
        int full = view.World.CokeFurnace.Pattern(furnace).SteelBars;
        int landed = prop.Motion.Landed;
        prop.Motion.Show(prop, furnace, full, dt, watched);
        if (watched && !view.Paused && prop.Motion.Landed > landed) view.Sounds?.Play(IngotClink, furnace.ToWorld(BodyCenter));
        if (!view.Paused && furnace.Casting is { Phase: CastingPhase.Pouring } pour) {
            float time = furnace.Progress * PourSeconds;
            if (time >= OpenTap * PourSeconds && time < SteelFlow.Settled(full, pour.StopAt))
                view.Sounds?.Hold(PourSound, -furnace.Id, furnace.ToWorld(MoldCenter));
            if (!overRim && prop.Flow.OverRim && !prop.Flow.HitGround)
                view.Sounds?.Play(OverflowSound, furnace.ToWorld(MoldCenter));
        }
        if (watched && !inMold && prop.Flow.HitMold) {
            var atMold = prop.Body.ToGlobal(MoldSurface);
            view.Burst(atMold, Molten, 12, 1.7f, .34f, 9.8f, .028f, floor: atMold.Y);
        }
        if (person.Rig is not { Root.Visible: true } rig || person.State is not { } state || furnace.Casting is not { } run) return;
        bool pouring = run.Phase == CastingPhase.Pouring;
        bool remelting = run.Phase == CastingPhase.Remelting;
        bool tipping = run.Phase == CastingPhase.Tipping;
        if (remelting && furnace.Progress < CastingReturn.Tilt) {
            CastingReturnView.Carry(prop, furnace, rig, state);
            return;
        }
        var action = pouring || tipping ? CastingAction.Pour : CastingAction.Refill;
        float progress = remelting ? CastingReturn.PanStroke(furnace.Progress) : furnace.Progress;
        float release = pouring ? .82f : .89f;
        float settle = CastingMotion.Stroke(progress, 0, pouring ? .1f : .16f, release + .035f, 1);
        float reach = CastingMotion.Stroke(progress, pouring ? .02f : .105f, pouring ? .115f : .23f, release, .977f);
        var facing = tipping ? Vector2.Down : pouring ? new Vector2(-.86f, .51f) : Vector2.Right;
        float yaw = ActorAnimation.Yaw(facing.Rotated(furnace.Rotation), state.Yaw);
        var at = Stand(furnace, action);
        var target = new Transform3D(new Basis(Vector3.Up, yaw), WorldView.To3(at, view.World.WalkingHeight(at)));
        rig.Root.Transform = rig.Root.Transform.InterpolateWith(target, settle);
        // Leave the actor facing the station so the next step starts where the hands let go.
        if (settle == 1) { state.Yaw = yaw; state.Turning.Hold(yaw); }

        var (handle, grip, offset, effort) = run.Phase switch {
            CastingPhase.Tipping => (prop.MoldLever, MoldGrip, Vector3.Right * .135f, prop.MoldLever.Rotation.X / MoldAngle),
            CastingPhase.Pouring => (prop.Crank, PourGrip, Vector3.Back * .14f, prop.Crank.Rotation.X / CrankLift),
            _ => (prop.Pan, PanGrip, Vector3.Forward * .14f, prop.Pan.Position.Y - PanHinge.Y)
        };
        var pose = ActorAnimation.OnFeet(new Pose(Lean: 13 - effort * 3, Head: 9, Hips: .72f + .028f * effort), .07f, -.08f);
        var into = rig.Root.GlobalTransform.AffineInverse() * handle.GlobalTransform;
        float stow = remelting ? 1 - Mathf.SmoothStep(release, 1, progress) : settle;
        rig.WorkAtGrips(Pose.Lerp(rig.ShownPose, pose, settle), stow, into * (grip + offset), into * (grip - offset), reach);
    }

    internal void Incident(WorkerSafetyIncident incident) {
        if (incident.Kind != ThingKind.IndustrialCokeFurnace) return;
        bool spill = incident.Cue == SpillCue;
        var source = !spill && view.World.Find(incident.StationId) is Thing station
            ? station.ToWorld(new Vector2(PanHinge.X, PanHinge.Z + .04f)) : incident.At;
        float ground = view.World.WalkingHeight(source);
        var at = WorldView.To3(source, ground + (spill ? .04f : PanHinge.Y + .11f));
        view.Burst(at, Molten, spill ? 18 : 23, spill ? 2.1f : 2.6f, .72f, 9.8f, spill ? .038f : .057f, floor: ground);
        view.Burst(at, Ash, 11, spill ? .5f : 1.5f, .85f, -1.5f, .11f, grow: .21f, floor: ground);
    }
}
