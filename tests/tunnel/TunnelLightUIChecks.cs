using System.Linq;
using System.Threading.Tasks;
using Godot;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckTheWorkerLightsTheDarkWorkFace() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker)
            ?? throw new System.InvalidOperationException("The tunnel can be marked after reaching the Badlands.");
        site.Progress = Hosted.Tunnel.StageSeconds * .63f;
        var stand = Hosted.Tunnel.WorkSpot(TunnelStage.UtilityTunnel, .63f, 0);
        var worker = AddWorker(Hosted, stand);
        worker.Tool = "steel_pick";
        Hosted.SetDuty(worker, site, JobKind.TunnelWork, true);
        Warp(Hosted, TunnelTerrain.At(TunnelTerrain.Along(stand) - 1.6f));
        await Until(HeadlampBeams, "a nearby worker's headlamp lighting the dark excavation face");
        Hosted.SetDuty(worker, site, JobKind.TunnelWork, false);
        await Until(() => !HeadlampBeams(), "the worker switching off the headlamp after stopping work");
        await CloseWithEsc();
        worker.Tool = "";
        Hosted.Fire(worker);
        RemoveThings(Hosted, thing => thing == site);
        Warp(Hosted, home);
        await Frames();
    }

    private bool HeadlampBeams() =>
        view.FindChildren("TunnelHeadlampBeam", "SpotLight3D", true, false).OfType<SpotLight3D>()
            .Any(light => light.IsVisibleInTree() && light.LightEnergy > 0 && light.SpotRange > 1 && light.ShadowEnabled);
}
