using ChopChopMeow;
using static Checks;

internal static class TunnelSteps {
    /// <summary>Skips three worker-days of excavation to reach the project stage under test.</summary>
    internal static World BreakThrough(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.Progress = world.Tunnel.StageSeconds - .25f;
        world.Tunnel.Work(site, .25f);
        Require(world.Tunnel.Stage == TunnelStage.RigExplosives, "the pickaxes must have broken through to the other side");
        return world;
    }
}
