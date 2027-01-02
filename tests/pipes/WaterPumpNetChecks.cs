using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static SteelPipeSteps;

namespace ChopChopMeow;

public partial class Game {
    private static Vector2I NetPump => PlumbingSteps.LakeIntake;
    private const string SelfFeeding = "Running under steam · Draws water from the lake";

    private NetScene WaterPumpNetScene => new("water-pump", null, HostSeesTheGuestRunTheSteamPump, GuestRunsTheSteamPump, Slow: true);

    private async Task HostSeesTheGuestRunTheSteamPump(PlayerState guest) {
        var home = guest.Pos;
        var stood = Hosted.Player;
        LayPipe(Hosted, NetPump);
        Hosted.SteelPipes.Insulate(NetPump);
        Hosted.Player = stood;
        var pump = Hosted.Add(ThingKind.Pump, NetPump);
        Warp(guest, pump.ToWorld(World.BellowsStand));
        Give(guest, SteamEngines.Item, 1);
        Give(guest, SteamEngineSlot.Coal, 1);
        Signal("water-pump-ready", pump.Id.ToString());

        await Until(() => pump.PumpEngine is { Installed: true }, "the guest fitting one engine on the host", 15);
        await Signaled("water-pump-flowing");
        Hosted.Tick(26);
        await Signaled("water-pump-stopped");
        Give(guest, SteamEngineSlot.Coal, 1);
        await Signaled("water-pump-restarted");
        await Until(() => pump.PumpEngine is { Installed: false }, "the guest removing the engine on the host", 15);
        await Signaled("water-pump-engine-returned");

        stood = Hosted.Player;
        Hosted.Player = pump.ToWorld(World.BellowsStand);
        Require(Hosted.Construction.TakeUpPipe(NetPump), "The host should take up the test pipe.");
        Drop(Hosted, Plumbing.InstallMaterial, 1);
        Hosted.Player = stood;
        RemoveThings(Hosted, t => t == pump);
        Drop(guest, SteamEngines.Item, 1);
        Warp(guest, home);
    }

    private async Task GuestRunsTheSteamPump() {
        int id = int.Parse(await Signaled("water-pump-ready"));
        var pump = (await Until(() => world.Find(id), t => t != null && world.Reaches(t) && world.Backpack[SteamEngineSlot.Coal] > 0,
            "the host's Water pump and supplies arriving within reach", 20))!;
        int engines = world.Backpack[SteamEngines.Item];
        await ClickOn(pump);
        await ShowBackpack();
        Require(cursor.Empty, "The empty slot should fit the engine directly from the backpack.");
        await Click("steam_engine_slot");
        await Until(() => cursor.Empty && pump.PumpEngine is { Installed: true } && HasLabel(panel, "Steam engine needs Coal")
            && view.PropOf(pump.Id) is WaterPumpProp { EngineMount.Visible: true }, "the guest fitting an engine directly from the backpack and seeing its model beside the pump", 15);
        await PickUp(await ShownBagCellOf(SteamEngineSlot.Coal));
        await Click("input_coal");
        await Until(() => cursor.Empty && pump.PumpEngine is { Installed: true, CoalLeft: > 0 and < 1 } && world.Backpack[SteamEngines.Item] == engines - 1
            && HasLabel(panel, SelfFeeding) && OnPage("pump_pressure") is Godot.Range { Value: > 0 }
            && world.PipeReading(NetPump) is { FlowRate: > 0, Liters: > 0 }, "the guest seeing steam fill and pressurize the pipe on Coal alone", 15);
        Signal("water-pump-flowing");

        await Until(() => HasLabel(panel, "Steam engine needs Coal") && world.PipeReading(NetPump) is { FlowRate: 0, Liters: 1 },
            "Coal running out while standing water remains in the guest's pipe", 20);
        Signal("water-pump-stopped");
        await PickUp(await ShownBagCellOf(SteamEngineSlot.Coal));
        await Click("input_coal");
        await Until(() => HasLabel(panel, SelfFeeding) && world.PipeReading(NetPump).FlowRate > 0,
            "the guest seeing pressure return after adding Coal", 15);
        Signal("water-pump-restarted");
        await Click("steam_engine_slot");
        await Until(() => world.Backpack[SteamEngines.Item] == engines
            && view.PropOf(pump.Id) is WaterPumpProp { EngineMount.Visible: false }, "the engine leaving its platform and returning to the guest", 15);
        await PickUpHalf(await ShownBagCellOf(SteamEngines.Item));
        await Click("steam_engine_slot");
        await Until(() => cursor.Empty && pump.PumpEngine is { Installed: true, CoalLeft: > 0 }, "the guest refitting their held engine and resuming on its remaining Coal", 15);
        await Click("steam_engine_slot");
        await Until(() => world.Backpack[SteamEngines.Item] == engines, "the refitted engine returning to the guest", 15);
        Signal("water-pump-engine-returned");
        await Until(() => world.Find(id) == null, "the host clearing the test pump before the next scene", 15);
        await CloseWithEsc();
    }
}
