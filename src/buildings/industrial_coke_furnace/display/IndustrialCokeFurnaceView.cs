using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>Shows the operator's contact with the refill pan, ladle arm and remelt lever.</summary>
internal sealed class IndustrialCokeFurnaceView(WorldView view) {
    internal void Update(Thing furnace, IndustrialCokeFurnaceProp prop, ActorRig? rig, CastingRun? run, bool live) {
        var phase = run?.Phase;
        float progress = furnace.Progress;
        bool pouring = phase == CastingPhase.Pouring;
        bool refilling = phase == CastingPhase.Refilling;
        bool remelting = phase == CastingPhase.Remelting;
        // Ease the full ladle up to its lip, then keep tipping as the steel runs out.
        float tilt = pouring ? (.168f * Mathf.SmoothStep(.19f, .4f, progress) + .722f * Mathf.SmoothStep(.4f, .8f, progress))
            * (1 - Mathf.SmoothStep(.8f, .94f, progress)) : 0;
        prop.Ladle.Rotation = new Vector3(tilt, 0, 0);
        float fill = phase switch {
            CastingPhase.Melting => Mathf.SmoothStep(.80f, 1, progress),
            CastingPhase.Molten => 1,
            CastingPhase.Pouring when progress < .8f => 1,
            _ => 0
        };
        prop.Pool.Update(fill, tilt);
        prop.ReturnLever.Rotation = new Vector3(0, 0, remelting ? Stroke(progress, .18f, .40f, .71f, .9f) * .25f : 0);
        prop.Pan.Visible = refilling && rig != null;
        prop.Defective.Visible = phase == CastingPhase.Defective || remelting && progress < .78f;
        prop.WasteOnGround.Visible = furnace.Inventory[Waste] > 0;
        float back = remelting ? Stroke(progress, .37f, .76f, .80f, 1) : 0;
        prop.ReturnTray.Position = MoldSurface + ReturnTravel * back;

        WorkerTier? tier = null;
        if (pouring && run is { Worker: true } work)
            foreach (var worker in view.World.Workers)
                if (worker.Id == work.OperatorId) { tier = worker.Tier; break; }
        bool spilling = pouring && PourOutcome(furnace.Id, furnace.BatchNumber, tier) == CastingOutcome.Spill;
        prop.FilledMold.Visible = pouring && !spilling && progress >= .40f;
        if (prop.FilledMold.Visible) prop.FilledMold.Scale = new Vector3(Mathf.Lerp(.06f, 1, Mathf.SmoothStep(.40f, .87f, progress)), 1, 1);
        prop.TapFlow.Visible = live && phase == CastingPhase.Melting && fill > 0;
        prop.LipFlow.Visible = live && pouring && progress is >= .40f and < .80f;
        prop.Stream.Visible = prop.TapFlow.Visible || prop.LipFlow.Visible;
        if (prop.Stream.Visible) {
            var spout = pouring ? prop.Ladle.Transform * IndustrialCokeFurnaceShape.Spout : new Vector3(0, 1.04f, .255f);
            var landing = pouring ? MoldSurface : LadlePivot + new Vector3(0, Mathf.Lerp(IndustrialCokeFurnaceShape.FloorY, .10f, fill), -.08f);
            if (spilling) landing = MoldSurface.Lerp(WorldView.To3(SpillCenter, .04f), Mathf.SmoothStep(.43f, .59f, progress));
            var line = spout - landing;
            prop.Stream.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, line.Normalized())).ScaledLocal(new Vector3(1, line.Length() + .034f, 1)),
                (spout + landing) * .5f);
        }
        if (rig?.Root.Visible != true || (!refilling && !pouring && !remelting)) return;

        var action = pouring ? CastingAction.Pour : refilling ? CastingAction.Refill : CastingAction.Remelt;
        var at = Stand(furnace, action);
        var facing = pouring ? new Vector3(-.86f, 0, .51f) : Vector3.Right;
        var rightTurn = new Basis(Vector3.Up, -furnace.Rotation);
        rig.Root.Transform = new Transform3D(Basis.LookingAt(-(rightTurn * facing), Vector3.Up),
            WorldView.To3(at, view.World.WalkingHeight(at)));
        float reach = Stroke(progress, 0, .18f, pouring ? .92f : .88f, 1);
        rig.Show(ActorAnimation.OnFeet(new Pose(Lean: reach * (remelting ? 24 : 13), Hips: .78f - reach * (remelting ? .155f : .06f)), .07f, -.08f), null, false);
        if (refilling) {
            float feed = Stroke(progress, .14f, .57f, .69f, .98f);
            var pan = new Transform3D(new Basis(Vector3.Right, .95f * feed), new Vector3(0, .89f + .11f * feed, .33f + .24f * feed));
            prop.Pan.GlobalTransform = rig.Root.GlobalTransform * pan;
            prop.PanStock.Visible = progress < .64f;
            rig.ReachGrips(pan * new Vector3(.185f, 0, -.119f), pan * new Vector3(-.185f, 0, -.119f), reach);
        } else {
            var lever = pouring ? prop.Ladle : prop.ReturnLever;
            var grip = pouring ? PourGrip : ReturnGrip;
            var offset = Vector3.Back * (pouring ? .14f : -.14f);
            var left = grip + offset;
            var right = grip - offset;
            rig.ReachGrips(rig.Root.ToLocal(lever.ToGlobal(left)), rig.Root.ToLocal(lever.ToGlobal(right)), reach);
        }
    }

    internal void Incident(WorkerSafetyIncident incident) {
        if (incident.Kind != ThingKind.IndustrialCokeFurnace) return;
        bool spill = incident.Cue == SpillCue;
        float ground = view.World.WalkingHeight(incident.At);
        var at = WorldView.To3(incident.At, ground + (spill ? .26f : .86f));
        view.Burst(at, Molten, spill ? 35 : 23, spill ? 3.7f : 2.6f, .72f, 9.8f, .057f, floor: ground);
        view.Burst(at, Ash, 11, 1.5f, .85f, -1.5f, .11f, grow: .21f, floor: ground);
    }

    private static float Stroke(float progress, float start, float lifted, float lower, float end) =>
        Mathf.SmoothStep(start, lifted, progress) * (1 - Mathf.SmoothStep(lower, end, progress));
}
