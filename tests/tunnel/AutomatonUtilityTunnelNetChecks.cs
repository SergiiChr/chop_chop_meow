using System.Threading.Tasks;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task HostRunsTheGuestsUtilityTunnelOrder(PlayerState guest, Thing site) {
        site.Progress = Hosted.Tunnel.StageSeconds * (2.5f / TunnelTerrain.Length);
        float before = site.Progress;
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(Hosted, TunnelTerrain.At(-2.8f));
        Warp(guest, TunnelTerrain.At(-1.8f, .7f));
        Signal("utility-tunnel-automaton-ready", $"{actor.Id}");
        await Until(() => site.Progress > before + 1 && actor.Automaton!.Excavation?.Stage == ExcavationStage.Working,
            "the host advancing the utility tunnel from the guest's order", 20);
        Require(actor.Automaton!.ActiveSeconds > 1 && actor.Automaton.Engine.WaterLeft < 1,
            "The guest's order should use the host Automaton's supply and condition.");
        await Signaled("utility-tunnel-work-seen");
        await Until(() => actor.Automaton.Excavation == null, "the guest stopping the host's machine", 12);
        RemoveThings(Hosted, thing => thing == actor);
    }

    private async Task GuestOrdersUtilityTunnelExcavation() {
        int actorId = int.Parse(await Signaled("utility-tunnel-automaton-ready"));
        var actor = (await Until(() => world.Find(actorId),
            t => t != null && world.Reaches(t) && view.PropOf(actorId) is { Shown: true }
                && world.Player.DistanceTo(TunnelTerrain.At(-1.8f, .7f)) < .1f && world.Tunnel.OpenLength > 2,
            "the guest seeing the Automaton and the excavated entrance", 15))!;
        var site = world.Tunnel.Site!;
        float before = site.Progress;
        await ClickOn(actor);
        await Click("automaton_excavate");
        var face = view.Screen(world.Tunnel.DigFace, .95f);
        Require(Uncovered(face) && view.PickTunnelFace(face) == site, "The guest must be able to select the rock face.");
        await Click(face);
        await Until(() => site.Progress > before + 1 && actor.Automaton is { Excavation.Stage: ExcavationStage.Working } state
            && state.ActiveSeconds > 1 && state.Supplies[Water.Liquid] == 0,
            "the guest seeing the machine working, using water and advancing the shared tunnel", 20);
        Signal("utility-tunnel-work-seen");
        await Click("automaton_stop_excavation");
        await CloseWithEsc();
    }
}
