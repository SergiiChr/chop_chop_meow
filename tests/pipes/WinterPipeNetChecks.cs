using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static PlumbingSteps;
using static SetupSteps;
using static SteelPipeSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2I NetWinterInlet = Terrain.TileAt(Terrain.Spawn) + new Vector2I(-4, -4);
    private static readonly Vector2I NetWinterPipe = NetWinterInlet + Vector2I.Right;

    private NetScene WinterPipeNetScene => new("winter-pipes", null, HostRepairsTheBurstPipe, GuestAssignsRepairOnTheBurstPipe);

    private async Task HostRepairsTheBurstPipe(PlayerState guest) {
        var host = Hosted;
        var stood = host.Player;
        Require(host.Season == Season.Winter, "the winter pipes scene should follow the lake ice scene");
        host.Player = NetWinterInlet + Vector2I.Down;
        host.Look();
        LayPipe(host, NetWinterInlet);
        LayPipe(host, NetWinterPipe);
        host.SteelPipes.Insulate(NetWinterInlet);
        var pump = host.Add(ThingKind.Pump, NetWinterInlet);
        PumpFully(host, pump);
        host.Tick(12, sleeping: true);
        Require(host.SteelPipes.Broken(NetWinterPipe) && pump.FlowRate == 0,
            "the winter supply should burst the bare tile, then the pump should lose its pressure before repair");
        var worker = AddWorker(host, NetWinterPipe + Vector2I.Down);
        worker.Tool = "steel_hammer";
        host.Player = stood;
        Signal("burst-pipe-worker", worker.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => World.HasPipeRepairDuty(worker, NetWinterPipe), "the guest assigning Repair on the pipe tile", 6);
        await Signaled("guest-saw-pipe-repaired");
        Require(!host.SteelPipes.Broken(NetWinterPipe) && host.SteelPipes.ConnectionMask(NetWinterPipe) != 0,
            "the guest should see the same repaired pipe and connected run as the host");

        worker.Tool = "";
        host.Fire(worker);
        RemoveThings(host, t => t == pump);
        host.Player = NetWinterInlet + Vector2I.Down;
        Require(host.Construction.TakeUpPipe(NetWinterInlet) && host.Construction.TakeUpPipe(NetWinterPipe), "the host should be able to remove the fixture pipes");
        Drop(host, "steel_pipe", 2);
        host.Player = stood;
    }

    private async Task GuestAssignsRepairOnTheBurstPipe() {
        int workerId = int.Parse(await Signaled("burst-pipe-worker"), CultureInfo.InvariantCulture);
        await Until(() => world.Season == Season.Winter && world.SteelPipes.Broken(NetWinterPipe)
            && world.SteelPipes.Insulated(NetWinterInlet) && !world.SteelPipes.Broken(NetWinterInlet)
            && world.PipeReading(NetWinterPipe) == (0, 0) && world.Workers.Any(w => w.Id == workerId),
            "the host's burst, insulated inlet and worker reaching the guest", 7);
        float initial = world.SteelPipes.RepairSecondsLeft(NetWinterPipe);
        int index = Terrain.TileIndex(NetWinterPipe);
        world.SetPipeRepairDuty(world.Workers.Single(w => w.Id == workerId), NetWinterPipe, true);
        await Until(() => world.SteelPipes.RepairSecondsLeft(NetWinterPipe) > 0 && world.SteelPipes.RepairSecondsLeft(NetWinterPipe) < initial,
            "progress on the host's pipe repair reaching the guest", 9);
        await Until(() => world.SteelPipes.Excavation(index) == 1
            && world.Workers.Any(w => w.Id == workerId && w.RepairPipeIndex == index),
            "the guest seeing the worker repair the exposed pipe", 8);
        await Until(() => !world.SteelPipes.Broken(NetWinterPipe)
            && world.SteelPipes.Excavation(index) == 0
            && world.SteelPipes.ConnectionMask(NetWinterPipe) != 0
            && world.Workers.Any(w => w.Id == workerId && World.HasPipeRepairDuty(w, NetWinterPipe)),
            "the guest seeing the restored connection and the worker's tile duty", 13);
        Signal("guest-saw-pipe-repaired");
    }
}
