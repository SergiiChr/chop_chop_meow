using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SteamEngineNetScene => new("steam_engine", null,
        HostSeesTheGuestAssembleAnEngine, GuestAssemblesAnEngine, Slow: true);

    private async Task HostSeesTheGuestAssembleAnEngine(PlayerState guest) {
        var home = guest.Pos;
        const float rotation = Mathf.Pi / 2;
        var site = Enumerable.Range(0, 144).Select(cell => new Vector2(17 + 2 * (cell % 12), 17 + 2 * (cell / 12)))
            .First(at => WorkshopSite.GroundFits(Hosted, at, rotation, WorkshopSite.Floor)
                && WorkshopSite.GroundFits(Hosted, at, rotation, WorkshopSite.Apron)
                && !Hosted.Things.Any(t => t.Kind != ThingKind.Tree && t.CaveFloor == null && t.TakesGround
                    && !World.BuiltOver(t.Kind) && (!t.IsResource || t.Remaining > 0)
                    && WorkshopSite.Overlaps(at, rotation, t)));
        // This scene lasts through checkout. Keep the test site clear of trees that can grow into the bay.
        RemoveThings(Hosted, t => t.Kind == ThingKind.Tree && WorkshopSite.Reserves(site, rotation, t.Pos, 1));
        var workshop = Hosted.Add(ThingKind.Workshop, site, rotation: rotation);
        Require(Hosted.Workshops.ExitClear(workshop), "The rotated Workshop should have a clear checkout route.");
        var exit = workshop.ToWorld(WorkshopSite.Checkout);
        Warp(guest, Hosted.SteamEngines.Stand(workshop));
        int sheets = guest.Backpack["steel_sheet"], engines = guest.Backpack[SteamEngines.Item];
        Give(guest, "steel_sheet", 2);
        Give(guest, SteamEngines.Cylinder);
        Give(guest, SteamEngines.Flywheel);
        Give(guest, "steel_parts", 2);
        Signal("steam-workshop", $"{workshop.Id}:{sheets}:{engines}");
        await Signaled("steam-locked-seen");
        SteamEngineSteps.LearnSteamTechnology(Hosted);
        var engine = await Until(() => Hosted.ThingsOf(ThingKind.SteamEngine).FirstOrDefault(t => t.Pos == exit),
            t => t != null && workshop.WorkshopWork == null && workshop.Inventory.Count == 0 && guest.Backpack["steel_sheet"] == sheets,
            "the host receiving the guest's work and seeing the completed engine at the rotated Workshop exit", 55);
        await Until(() => Hosted.Find(engine!.Id) == null && guest.Backpack[SteamEngines.Item] == engines + 1,
            "the host seeing that the guest picked up the completed engine", 20);
        RemoveThings(Hosted, t => t == workshop);
        Warp(guest, home);
        Signal("steam-workshop-return", GD.VarToStr(home));
    }

    private async Task GuestAssemblesAnEngine() {
        var start = (await Signaled("steam-workshop")).Split(':');
        int id = int.Parse(start[0]), sheets = int.Parse(start[1]), engines = int.Parse(start[2]);
        var workshop = (await Until(() => world.Find(id),
            t => t != null && world.Player.DistanceSquaredTo(world.SteamEngines.Stand(t)) < .01f && world.Backpack["steel_sheet"] == sheets + 2,
            "the Workshop and the guest's sheets coming into reach", 20))!;
        Require(!world.SteamEngines.Known, "The guest should see the schematic locked before the settlement reads the book.");
        Signal("steam-locked-seen");
        await Until(() => world.SteamEngines.Known, "the guest seeing the settlement learn Steam technology", 15);
        world.Transfer(world.Backpack, workshop.Inventory, "steel_sheet", 2);
        await Until(() => workshop.Inventory["steel_sheet"] == 2, "the sheets on the receiving shelf", 15);
        world.SteamEngines.Toggle(workshop);
        await Until(() => workshop.WorkshopWork is { Step: 1, Progress: 0, Builder: 0 } && workshop.Inventory["steel_sheet"] == 0,
            "the guest seeing the host fit the base and wait for the cylinder", 15);
        world.Transfer(world.Backpack, workshop.Inventory, SteamEngines.Cylinder, 1);
        world.Transfer(world.Backpack, workshop.Inventory, SteamEngines.Flywheel, 1);
        world.Transfer(world.Backpack, workshop.Inventory, "steel_parts", 2);
        await Until(() => workshop.Inventory[SteamEngines.Cylinder] == 1 && workshop.Inventory[SteamEngines.Flywheel] == 1 && workshop.Inventory["steel_parts"] == 2,
            "the remaining parts on the receiving shelf", 15);
        world.SteamEngines.Toggle(workshop);
        var exit = workshop.ToWorld(WorkshopSite.Checkout);
        var engine = await Until(() => world.ThingsOf(ThingKind.SteamEngine).FirstOrDefault(t => t.Pos.DistanceSquaredTo(exit) < .01f),
            t => t != null && workshop.WorkshopWork == null && world.Reached(SteamEngines.Item) && world.Near(t),
            "the guest seeing the completed engine and its first-build milestone", 30);
        world.Gather(engine!, 0);
        var home = GD.StrToVar(await Signaled("steam-workshop-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Player.DistanceTo(home) < .05f && world.Backpack[SteamEngines.Item] == engines + 1,
            "the completed engine in the guest's backpack and the guest standing at their original position", 20);
    }
}
