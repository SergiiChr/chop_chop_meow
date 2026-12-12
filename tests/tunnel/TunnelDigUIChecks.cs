using System.Threading.Tasks;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckHoldingAtTheRockFaceFollowsItWithAPickaxe() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker);
        Require(site != null, "mark the utility tunnel after finding the Badlands");
        site!.Progress = Hosted.Tunnel.StageSeconds * .05f;
        float before = site.Progress;
        Give(Hosted, "steel_pick");
        var approach = Hosted.Tunnel.DigStand - TunnelTerrain.Inward * .65f;
        Warp(Hosted, approach);
        await CloseWithEsc();
        await Until(() => world.Tunnel.ExcavationProgress > .04f && world.Player.DistanceTo(approach) < .1f,
            "the player seeing the partial excavation from the entrance");
        var point = RightPress(world.Tunnel.DigFace, .95f);
        await Until(() => site.Progress > before && view.PlayerAnimation == ActorAction.SteelMine,
            "holding RMB walking up to the excavation and digging with the pickaxe", 6);
        float reached = TunnelTerrain.Along(Hosted.Player);
        await Until(() => TunnelTerrain.Along(Hosted.Player) > reached + .08f && site.Progress > before + 1,
            "holding RMB following the moving rock face without another click", 6);
        RightRelease(point);
        await Until(() => HostedMe.GatherTarget == 0, "the dig input released on the server", 2);
        Drop(Hosted, "steel_pick", 1);
        RemoveThings(Hosted, thing => thing == site);
        await WarpAndWait(home);
        await CloseWithEsc();
    }
}
