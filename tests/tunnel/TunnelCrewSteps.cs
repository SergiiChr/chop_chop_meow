using System.Linq;
using ChopChopMeow;
using static Checks;
using static SetupSteps;

internal static class TunnelCrewSteps {
    /// <summary>Places the crew just before a batch so the checks can focus on the split between shovelling and hauling.</summary>
    internal static (World World, Thing Site, Worker[] Crew) NearHourlyBatch(GameData data, int count) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.ClearRubble;
        site.TunnelBlasts = world.Tunnel.SpotCount;
        site.Progress = data.HourSeconds - .25f;
        var crew = new Worker[count];
        for (int i = 0; i < crew.Length; i++) {
            float side = (i % 3 - 1) * .65f;
            crew[i] = AddWorker(world, TunnelTerrain.At(-2.5f - .65f * (i / 3), side));
            crew[i].Tool = "steel_shovel";
            world.SetDuty(crew[i], site, JobKind.TunnelWork, true);
        }
        return (world, site, crew);
    }

    /// <summary>Starts all five workers deep enough that the widened face has room for a complete shovel stroke.</summary>
    internal static (World World, Thing Site, Worker[] Crew) DeepCrew(GameData data) {
        var (world, site, crew) = NearHourlyBatch(data, 5);
        site.Progress = .28f * world.Tunnel.StageSeconds;
        for (int i = 0; i < crew.Length; i++)
            crew[i].Pos = world.Tunnel.WorkSpot(TunnelStage.ClearRubble, world.Tunnel.ClearingProgress, i);
        var store = world.Add(ThingKind.Chest, TunnelTerrain.At(world.Tunnel.ClearedLength - 6, -.9f));
        WorldSteps.TakeEverything(world, store);
        return (world, site, crew);
    }

    internal static void CheckStoneBalance(World world, Thing site, Worker[] crew, Thing chest) {
        int produced = (int)(site.Progress / world.Data.HourSeconds) * 64;
        int accountedFor = site.TunnelRubble + crew.Sum(w => w.Bag["stone"]) + chest.Inventory["stone"];
        Require(produced == accountedFor,
            $"{produced} stone from whole worker-hours must equal stone in piles, bags and storage, got {accountedFor}");
    }

    /// <summary>Finishes the last partial worker-hour with all earlier stone delivered and the shovel still moving.</summary>
    internal static (World World, Thing Site, Worker Worker) FinalStroke(GameData data) {
        var (world, site, crew) = NearHourlyBatch(data, 1);
        var worker = crew[0];
        site.Progress = world.Tunnel.StageSeconds - .1f;
        worker.Pos = world.Tunnel.WorkSpot(site.TunnelStage, world.Tunnel.ClearingProgress, 0);
        world.Tick(.25f, sleeping: true);
        Require(site.Progress == world.Tunnel.StageSeconds && site.TunnelRubble == 0 && worker.TunnelWorkClock == .25f,
            "the final fraction of an hour must end partway through a stroke without producing another stone batch");
        return (world, site, worker);
    }
}
