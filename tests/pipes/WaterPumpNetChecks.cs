using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static SteelPipeSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2I NetPump = Terrain.TileAt(Terrain.Spawn) + new Vector2I(5, 4);

    private NetScene WaterPumpNetScene => new("water-pump", null, HostSeesTheGuestRunTheSteamPump, GuestRunsTheSteamPump, Slow: true);

    private async Task HostSeesTheGuestRunTheSteamPump(PlayerState guest) {
        var home = guest.Pos;
        var stood = Hosted.Player;
        LayPipe(Hosted, NetPump);
        Hosted.Player = stood;
        var pump = Hosted.Add(ThingKind.Pump, NetPump);
        Warp(guest, pump.Pos + Vector2.Down);
        Give(guest, SteamEngines.Item, 1);
        Give(guest, SteamEngineSlot.Coal, 1);
        string bottle = GiveVessel(Hosted, guest, Water.Empty, Water.Liquid, 1);
        string refill = GiveVessel(Hosted, guest, Water.Empty, Water.Liquid, 1);
        Signal("water-pump-ready", $"{pump.Id}:{bottle}:{refill}");

        await Signaled("water-pump-flowing");
        Require(pump.PumpEngine is { Installed: true }, "The guest's fitting should install an engine on the host.");
        Hosted.Tick(16);
        await Signaled("water-pump-stopped");
        await Signaled("water-pump-restarted");
        await Until(() => pump.PumpEngine is { Installed: false }, "the guest removing the engine on the host", 15);
        await Signaled("water-pump-engine-returned");

        stood = Hosted.Player;
        Hosted.Player = pump.Pos + Vector2.Down;
        Require(Hosted.Construction.TakeUpPipe(NetPump), "The host should take up the test pipe.");
        Drop(Hosted, Plumbing.InstallMaterial, 1);
        Hosted.Player = stood;
        RemoveThings(Hosted, t => t == pump);
        Drop(guest, SteamEngines.Item, 1);
        Drop(guest, Water.Empty, 2);
        Warp(guest, home);
    }

    private async Task GuestRunsTheSteamPump() {
        var start = (await Signaled("water-pump-ready")).Split(':');
        int id = int.Parse(start[0]);
        string bottle = start[1];
        var pump = await Until(() => world.Find(id), t => t != null && world.Reaches(t) && world.Backpack[bottle] > 0,
            "the host's Water pump and supplies arriving within reach", 20);
        int engines = world.Backpack[SteamEngines.Item];
        world.SlotTool(pump!, SteamEngines.Item);
        world.Transfer(world.Backpack, pump!.Inventory, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, bottle, 1);
        await Until(() => pump.PumpEngine is { Installed: true, WaterLeft: > 0 and < 1 } && world.Backpack[SteamEngines.Item] == engines - 1
            && world.PipeReading(NetPump) is { FlowRate: > 0, Liters: > 0 }, "the guest seeing steam fill and pressurize the pipe", 15);
        Signal("water-pump-flowing");

        await Until(() => world.PipeReading(NetPump) is { FlowRate: 0, Liters: 1 },
            "steam running out while standing water remains in the guest's pipe", 20);
        Signal("water-pump-stopped");
        world.Transfer(world.Backpack, pump.Inventory, start[2], 1);
        await Until(() => world.PipeReading(NetPump).FlowRate > 0, "the guest seeing pressure return after refilling", 15);
        Signal("water-pump-restarted");
        world.UnslotTool(pump, SteamEngines.Item);
        await Until(() => world.Backpack[SteamEngines.Item] == engines, "the removed engine returning to the guest", 15);
        Signal("water-pump-engine-returned");
        await Until(() => world.Find(id) == null, "the host clearing the test pump before the next scene", 15);
    }
}
