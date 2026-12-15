using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SteamEngineNetScene => new("steam_engine", () => SteamEngineSteps.LearnSteamTechnology(Hosted),
        HostSeesTheGuestAssembleAnEngine, GuestAssemblesAnEngine, Slow: true);

    private async Task HostSeesTheGuestAssembleAnEngine(PlayerState guest) {
        var home = guest.Pos;
        var workshop = Hosted.Add(ThingKind.Workshop, new Vector2(26, 26));
        Warp(guest, Workshops.Stand(workshop, SteamEngines.Item));
        int original = guest.Backpack["steel_sheet"];
        Give(guest, "steel_sheet", 2);
        Signal("steam-workshop", $"{workshop.Id}:{original}");
        await Until(() => workshop.WorkshopWork is { Project: SteamEngines.Item, Step: 1 } && workshop.Inventory["steel_sheet"] == 0
            && guest.Backpack["steel_sheet"] == original, "the host seeing the guest finish fitting the engine base", 30);
        await Signaled("steam-base-seen");
        RemoveThings(Hosted, t => t == workshop);
        Warp(guest, home);
        Signal("steam-workshop-return", GD.VarToStr(home));
    }

    private async Task GuestAssemblesAnEngine() {
        var start = (await Signaled("steam-workshop")).Split(':');
        int id = int.Parse(start[0]), original = int.Parse(start[1]);
        var workshop = await Until(() => world.Find(id),
            t => t != null && world.Workshops.Known(SteamEngines.Item) && world.Workshops.AtStand(t, SteamEngines.Item) && world.Backpack["steel_sheet"] == original + 2,
            "the unlocked Workshop and the guest's sheets coming into reach", 20);
        world.Workshops.StartOrder(workshop!, SteamEngines.Item);
        world.Transfer(world.Backpack, workshop!.Inventory, "steel_sheet", 2);
        await Until(() => workshop.WorkshopWork is { Project: SteamEngines.Item, Step: 0 } && workshop.Inventory["steel_sheet"] == 2,
            "the engine order and the sheets on the receiving shelf", 15);
        world.Workshops.Operate(workshop, SteamEngines.Item, 0);
        await Until(() => workshop.WorkshopWork is { Step: 1, Progress: 0 } && workshop.Inventory["steel_sheet"] == 0,
            "the guest seeing the host fit the base and wait for the cylinder", 15);
        Signal("steam-base-seen");
        var home = GD.StrToVar(await Signaled("steam-workshop-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Player.DistanceTo(home) < .05f,
            "the Workshop removed and the guest standing at their original position", 20);
    }
}
