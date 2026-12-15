using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SteamCarNetScene => new("steam_car", null, HostSeesTheGuestDriveTheSteamCar, GuestDrivesTheSteamCar, Slow: true);

    private async Task HostSeesTheGuestDriveTheSteamCar(PlayerState guest) {
        var home = guest.Pos;
        var workshop = Hosted.Add(ThingKind.Workshop, new Vector2(26, 26));
        var car = Hosted.Add(ThingKind.SteamCar, workshop.ToWorld(WorkshopSite.Checkout));
        var start = car.Pos;
        // This scene checks what the guest can drive and see. It needs a clear stretch beyond the apron.
        RemoveThings(Hosted, t => t.Kind == ThingKind.Tree && Mathf.Abs(t.X - start.X) < 2.5f && t.Y >= start.Y - 2 && t.Y <= start.Y + 5);
        var state = car.SteamCar!;
        var stand = Workshops.Stand(workshop, SteamCarAssembly.Project);
        Warp(guest, stand);
        Give(guest, SteamEngines.Item, 2);
        Hosted.As(guest, () => Hosted.SteamCars.SetEngine(car, install: true));
        Give(guest, "stone", 7);
        Give(guest, SteamEngineSlot.Coal, 2);
        string water = GiveVessel(Hosted, guest, Water.Empty, Water.Liquid, 2);
        Signal("steam-car-ready", $"{car.Id}:{water}");
        var (drove, at) = await TryUntil(() => car.Pos, position => guest.SteamCarId == car.Id && position.Y > start.Y + 2 && state.Engine.WaterLeft > 0, 30, 0);
        Require(drove, $"The host should see the guest drive more than two metres out of the apron from {start}, but the car reached {at}.");
        Require(car.Inventory["stone"] == 7 && state.CoalBunker.Count == 1 && state.WaterTank.Count == 1,
            "The host should see separately loaded cargo, Coal and water after the guest starts driving.");
        await Signaled("steam-car-guest-refitted");
        Require(guest.SteamCarId == 0 && state.Engine.Installed && car.Inventory["stone"] == 7
            && state.CoalBunker.Count == 1 && state.WaterTank.Count == 1, "The host should retain the cargo and supplies after the guest changes engines.");
        RemoveThings(Hosted, t => t == car || t == workshop);
        Warp(guest, home);
        Signal("steam-car-return", GD.VarToStr(home));
    }

    private async Task GuestDrivesTheSteamCar() {
        var ready = (await Signaled("steam-car-ready")).Split(':', 2);
        int id = int.Parse(ready[0]);
        var car = await Until(() => world.Find(id), t => t?.SteamCar?.Engine.Installed == true && world.Reaches(t) &&
            world.Backpack["stone"] >= 7 && world.Backpack[ready[1]] > 0, "the Steam car and the guest's cargo and supplies", 20);
        var state = car!.SteamCar!;
        var start = car.Pos;
        world.Transfer(world.Backpack, car.Inventory, "stone", 7);
        world.Transfer(world.Backpack, state.CoalBunker, SteamEngineSlot.Coal, 2);
        world.Transfer(world.Backpack, state.WaterTank, ready[1], 1);
        await Until(() => car.Inventory["stone"] == 7 && state.CoalBunker.Count == 2 && state.WaterTank.Count == 2,
            "the cargo, Coal and water arriving in separate boxes", 20);
        Require(!world.SteamCars.InReach(car), "The guest should have to walk out of the Workshop to reach the driver's seat.");
        panel.Select(car);
        await Click("board_steam_car");
        await Until(() => world.Me.SteamCarId == id, "the guest walking out of the bay and taking the driver's seat", 15);
        await Holding(Key.W, () => Until(() => car.Pos.Y > start.Y + 2, "the Steam car moving from the guest's key input", 15));
        await Click("leave_steam_car");
        await Until(() => world.Me.SteamCarId == 0, "the guest getting out", 15);
        await Click("fit_steam_car_engine");
        await Until(() => !state.Engine.Installed && world.Backpack[SteamEngines.Item] == 2, "the first engine returning to the guest", 15);
        await Click("fit_steam_car_engine");
        await Until(() => state.Engine.Installed && world.Backpack[SteamEngines.Item] == 1 && car.Inventory["stone"] == 7,
            "a replacement engine on the same car with the same cargo", 15);
        Signal("steam-car-guest-refitted");
        var home = GD.StrToVar(await Signaled("steam-car-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Player.DistanceTo(home) < .05f, "the guest returning to the original position", 20);
        panel.Close();
    }
}
