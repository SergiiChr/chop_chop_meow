using System.Linq;
using System.Threading.Tasks;
using Godot;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckDaylightShowsBeyondTheLastTunnelRubble() {
        var home = Hosted.Player;
        float time = Hosted.Time;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker)
            ?? throw new System.InvalidOperationException("The tunnel can be marked after reaching the Badlands.");
        try {
            SkipClock(Hosted, (Hosted.Day - 1 + .28f) * Hosted.Data.DaySeconds - time);
            site.TunnelStage = TunnelStage.ClearRubble;
            site.TunnelBlasts = Hosted.Tunnel.SpotCount;
            site.Progress = Hosted.Tunnel.StageSeconds * .5f;
            Warp(Hosted, TunnelTerrain.At(4));
            await Until(() => VisibleOpening(TunnelTerrain.ValleyEnd) != null
                && VisibleOpening(TunnelTerrain.BadlandsEnd) == null, "only the near opening lit behind the clearing crew");
            site.Progress = Hosted.Tunnel.StageSeconds * .97f;
            Warp(Hosted, TunnelTerrain.At(Hosted.Tunnel.ClearedLength - 1));
            await Until(() => VisibleOpening(TunnelTerrain.BadlandsEnd)?.MaterialOverride is ShaderMaterial light
                && light.GetShaderParameter("sill").AsSingle() > 0, "daylight above the last bank of rubble");
            site.TunnelStage = TunnelStage.SupplyMaterials;
            await Until(() => VisibleOpening(TunnelTerrain.BadlandsEnd)?.MaterialOverride is ShaderMaterial light
                && light.GetShaderParameter("sill").AsSingle() < 0, "the entire open arch visible from the overhead camera");
        } finally {
            SkipClock(Hosted, time - Hosted.Time);
            RemoveThings(Hosted, t => t == site);
            Warp(Hosted, home);
        }
        await CloseWithEsc();
        await Until(() => world.Player.DistanceTo(home) < .01f && world.Find(site.Id) == null, "back outside with the tunnel removed", 2);
    }

    private async Task CheckTheWorkerLightsTheTunnelUntilLeaving() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker)
            ?? throw new System.InvalidOperationException("The tunnel can be marked after reaching the Badlands.");
        site.Progress = Hosted.Tunnel.StageSeconds * .63f;
        var stand = Hosted.Tunnel.WorkSpot(TunnelStage.UtilityTunnel, .63f, 0);
        var worker = AddWorker(Hosted, TunnelTerrain.At(.8f));
        Warp(Hosted, TunnelTerrain.At(.45f));
        await Until(HeadlampBeams, "an idle worker's headlamp coming on at the daylight entrance");
        worker.Pos = stand;
        worker.Tool = "steel_pick";
        Hosted.SetDuty(worker, site, JobKind.TunnelWork, true);
        Warp(Hosted, TunnelTerrain.At(TunnelTerrain.Along(stand) - 1.6f));
        await Until(HeadlampBeams, "a nearby worker's headlamp lighting the dark excavation face");
        int before = sounds.Played;
        await Until(() => sounds.Heard("mine_ore", before), "the worker striking the rock with the steel pick", 5);
        var rig = view.WorkerRig(worker.Id);
        var tip = rig.Root.Transform * rig.Holds(ActorRig.PickPoint);
        var flat = new Vector2(tip.X, tip.Z);
        float side = TunnelTerrain.Across(flat);
        float surface = world.Tunnel.OpenLength + TunnelShape.FaceDepth(side, tip.Y);
        Checks.Require(view.WorkerAnimation(worker.Id) == ActorAction.SteelMine && tip.Y is > 1.3f and < 1.85f
            && Mathf.Abs(TunnelTerrain.Along(flat) - surface) < .12f
            && Mathf.Abs(side - TunnelTerrain.Across(worker.Pos)) < .43f,
            $"the steel point should hit the worker's side of the face as the blow sounds, got {tip} at {world.Tunnel.DigFace}");
        var motes = view.FindChild("Effects", true, false)!.GetChildren().OfType<MeshInstance3D>();
        Checks.Require(motes.Count(mote => mote.IsVisibleInTree() && mote.GlobalPosition.DistanceTo(tip) < .40f) >= 10,
            "a steel pick should throw rock chips, dust and sparks from the contact");
        await Until(() => {
            var lifted = rig.Root.Transform * rig.Holds(ActorRig.PickPoint);
            return lifted.Y > tip.Y + .15f && (tip - lifted).Dot(WorldView.To3(TunnelTerrain.Inward)) > .25f;
        }, "the pick lifting clear of the rock after the blow", 3);
        Hosted.SetDuty(worker, site, JobKind.TunnelWork, false);
        await Until(() => world.Workers.Single(w => w.Id == worker.Id).Assignment != site.Id, "the worker leaving the tunnel crew", 2);
        await NextFrame();
        Checks.Require(HeadlampBeams(), "the worker keeps the headlamp on when the job ends but they are still inside");
        worker.Pos = TunnelTerrain.At(-.8f);
        Warp(Hosted, TunnelTerrain.At(-1.5f));
        await Until(() => !HeadlampBeams(), "the worker switching off the headlamp after leaving the tunnel");
        await CloseWithEsc();
        worker.Tool = "";
        Hosted.Fire(worker);
        RemoveThings(Hosted, thing => thing == site);
        await WarpAndWait(home);
    }

    private bool HeadlampBeams() =>
        view.FindChildren("TunnelHeadlampBeam", "SpotLight3D", true, false).OfType<SpotLight3D>()
            .Any(light => light.IsVisibleInTree() && light.LightEnergy > 0 && light.SpotRange > 1 && light.ShadowEnabled);
}
