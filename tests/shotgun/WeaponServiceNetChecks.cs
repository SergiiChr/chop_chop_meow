using System;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A guest services their Damaged shotgun at the host's weapon station and gets the same loaded shotgun back.</summary>
    private NetScene WeaponServiceNetScene => new("weapon-service", null, HostServicesTheGuestsShotgun, GuestServicesAShotgunThroughTheHost);

    private async Task HostServicesTheGuestsShotgun(PlayerState guest) {
        var home = Hosted.Player;
        var guestHome = guest.Pos;
        var station = Hosted.Add(ThingKind.WeaponStation, Terrain.Point(96, -3));
        var service = station.WeaponService!;
        var stand = Hosted.WorkSpot(station, Hosted.Selected(station)) ?? throw new InvalidOperationException("The weapon station has no place to stand.");
        Require(Hosted.CanStandDry(stand), "the guest should have a dry place to work at the Weapon station");
        string gun = GiveDamagedShotgun(Hosted, guest, loaded: 1, spent: 1);
        Require(Hosted.Describe(gun, guest.Backpack).Contains("Damaged", StringComparison.Ordinal), "the host should give the guest a Damaged shotgun");
        Warp(guest, stand);
        if (home.DistanceTo(station.Pos) < 3) Warp(Hosted, stand + station.Pos.DirectionTo(stand) * 3);
        Signal("weapon-service-station", station.Id.ToString());
        Signal("weapon-service-gun", gun);

        await Until(() => guest.Backpack[gun] == 0 && service.Queued && station.Progress is > 0 and < 4,
            "the host starting service as soon as the guest loads the shotgun and works at the station", 10);
        Require(service.Output[gun] == 0, "the shotgun must not be ready while service is in progress");
        await Until(() => service.Output[gun] == 1 && !service.Queued, "the host putting the serviced shotgun into its output", 10);
        var result = new InventoryView(service.Output);
        Require(!Hosted.Describe(gun, service.Output).Contains("Damaged", StringComparison.Ordinal) && Shotguns.Loaded(result, gun) == 1 && Shotguns.Spent(result, gun) == 1,
            "the host must reset the shotgun's condition without changing the shell or spent casing");
        Signal("weapon-service-output-ready");
        await Until(() => service.Output[gun] == 0 && guest.Backpack[gun] == 1, "the exact serviced shotgun returning to the guest's backpack", 10);
        await Signaled("weapon-service-taken");

        Drop(guest, gun);
        RemoveThings(Hosted, thing => thing == station);
        Warp(guest, guestHome);
        if (Hosted.Player != home) Warp(Hosted, home);
        Signal("weapon-service-return", GD.VarToStr(guestHome));
    }

    private async Task GuestServicesAShotgunThroughTheHost() {
        await CloseWithEsc();
        int id = int.Parse(await Signaled("weapon-service-station"));
        string gun = await Signaled("weapon-service-gun");
        await Until(() => world.Find(id) is Thing found && found.WeaponService != null && world.AtStation(found) && world.Backpack[gun] == 1,
            "the guest standing at the weapon station with the Damaged shotgun", 15);
        var station = world.Find(id)!;
        var service = station.WeaponService!;
        var input = service.Input;
        var output = service.Output;
        Require(world.Describe(gun, world.Backpack.Inventory).Contains("Damaged", StringComparison.Ordinal), "the guest must see that the shotgun is Damaged before service");

        world.Transfer(world.Backpack, input, gun, 1);
        await Until(() => world.Backpack[gun] == 0 && service.Queued && station.Progress is > 0 and < 4 && output[gun] == 0,
            "the guest seeing service start upon loading the shotgun, before it is ready", 10);
        await Signaled("weapon-service-output-ready");
        await Until(() => output[gun] == 1 && !service.Queued, "the guest's service output showing the finished shotgun", 10);

        world.Transfer(output, world.Backpack, gun, 1);
        await Until(() => world.Backpack[gun] == 1 && output[gun] == 0, "the serviced shotgun back in the guest's backpack", 10);
        Require(!world.Describe(gun, world.Backpack.Inventory).Contains("Damaged", StringComparison.Ordinal)
            && Shotguns.Loaded(world.Backpack, gun) == 1 && Shotguns.Spent(world.Backpack, gun) == 1,
            "the guest must get back the same shotgun, no longer Damaged and still holding its shell and spent casing");
        Signal("weapon-service-taken");
        var home = GD.StrToVar(await Signaled("weapon-service-return")).AsVector2();
        await Until(() => world.Player.DistanceTo(home) < .05f && world.Find(id) == null && world.Backpack[gun] == 0,
            "the guest seeing the station removed and their original position restored", 10);
    }
}
