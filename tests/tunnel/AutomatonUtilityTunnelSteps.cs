using ChopChopMeow;
using static Checks;
using static WorldSteps;

internal static class AutomatonUtilityTunnelSteps {
    /// <summary>Opens a length of tunnel to exercise the narrow route or the last seconds of work without three days of digging.</summary>
    internal static (World World, Thing Site, Thing Actor) AtTunnelFace(GameData data, float depth, float? actorDepth = null, float? workRemaining = null) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.Progress = workRemaining is float remaining ? world.Tunnel.StageSeconds - remaining : world.Tunnel.StageSeconds * (depth / TunnelTerrain.Length);
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(world, TunnelTerrain.At(actorDepth ?? world.Tunnel.OpenLength - 1.5f));
        world.Player = actor.Pos - TunnelTerrain.Inward * 1.55f;
        return (world, site, actor);
    }

    internal static void StartTunnelExcavation(World world, Thing site, Thing actor) {
        world.AutomatonExcavation.Start(actor, site);
        Require(actor.Automaton!.Excavation != null, "The Automaton should accept the marked utility tunnel as its excavation target.");
        SafeTick(world, 12, step: .05f, until: () => actor.Automaton.Excavation?.Stage == ExcavationStage.Working);
        Require(actor.Automaton.Excavation?.Stage == ExcavationStage.Working, "The Automaton should reach the utility tunnel face.");
    }
}
