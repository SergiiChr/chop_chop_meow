using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene AutomatonNetScene => new("automaton", null, HostSeesTheGuestMoveAnAutomaton, GuestMovesAnAutomaton, Slow: true);

    private async Task HostSeesTheGuestMoveAnAutomaton(PlayerState guest) {
        var home = guest.Pos;
        var site = new Vector2(26, 26);
        RemoveThings(Hosted, t => t.IsResource && WorkshopSite.Overlaps(site, 0, t.Kind, t.Pos, t.Rotation, resource: true));
        var workshop = Hosted.Add(ThingKind.Workshop, site);
        Require(Hosted.Workshops.ExitClear(workshop), "The network Workshop fixture should have a clear apron.");
        var local = Hosted.Player;
        var stand = Workshops.Stand(workshop, Automatons.Project);
        Hosted.Player = stand;
        Hosted.Schematics.RevealForbiddenSteamDiscoveries();
        Give(Hosted, Schematics.ForbiddenSteamDiscoveries);
        TemporarilyDiscover(Hosted, Schematics.ForbiddenSteamDiscoveries);
        Hosted.Schematics.Read(Schematics.ForbiddenSteamDiscoveries);
        Require(Hosted.Workshops.Start(workshop, Automatons.Project), "The host fixture needs an empty Workshop bay.");
        // Supply only the components of the first two stages here. The guest fits the final engine.
        Give(Hosted, Automatons.FrameCasting, 2);
        Give(Hosted, Automatons.Fittings, 2);
        Hosted.Transfer(Hosted.Backpack, workshop.Inventory, Automatons.FrameCasting, 2);
        Hosted.Transfer(Hosted.Backpack, workshop.Inventory, Automatons.Fittings, 2);
        Require(Hosted.Workshops.Work(workshop, 12) && Hosted.Workshops.Work(workshop, 10),
            "The guest should begin with a Workshop ready for its final Steam engine.");
        Hosted.Player = local;
        Warp(guest, stand);
        Give(guest, SteamEngines.Item);
        Signal("automaton-ready", workshop.Id.ToString());
        var actor = (await Until(() => Hosted.ThingsOf(ThingKind.Automaton).FirstOrDefault(), value => value != null,
            "the host receiving an Automaton after the guest fits the engine and moves it out", 32))!;
        Require(actor.Automaton is { Engine.Installed: true } && workshop.WorkshopWork == null && workshop.Inventory[SteamEngines.Item] == 0,
            "Checkout should hand the installed engine to one live actor.");
        await Until(() => actor.Pos.Y >= 36.99f, "the guest’s movement command reaching the host and completing", 18);
        await Signaled("automaton-moved");
        RemoveThings(Hosted, t => t == workshop || t == actor);
        Warp(guest, home);
        Signal("automaton-return", GD.VarToStr(home));
    }

    private async Task GuestMovesAnAutomaton() {
        int id = int.Parse(await Signaled("automaton-ready"));
        var workshop = (await Until(() => world.Find(id),
            t => t?.WorkshopWork is { Step: 2 } && world.Automatons.Known && world.Backpack[SteamEngines.Item] > 0
                && world.Workshops.AtStand(t, Automatons.Project), "the prepared Workshop coming into the guest's reach", 20))!;
        world.Transfer(world.Backpack, workshop.Inventory, SteamEngines.Item, 1);
        await Until(() => workshop.Inventory[SteamEngines.Item] == 1, "the engine reaching the Workshop shelf", 10);
        world.Workshops.Operate(workshop, Automatons.Project, 2);
        await Until(() => workshop.WorkshopOperator == world.Me.Id && workshop.WorkshopWork is { Step: 2, Progress: > 0 },
            "the guest seeing their operator and fitting progress from the host", 12);
        await Until(() => workshop.WorkshopWork is { Step: 3 }, "the guest seeing the installed engine advance the stage", 23);
        world.Workshops.Operate(workshop, Automatons.Project, 3);
        var actor = (await Until(() => world.ThingsOf(ThingKind.Automaton).FirstOrDefault(),
            value => value?.Automaton is { Engine.Installed: true }, "the guest seeing a live Automaton at checkout", 12))!;
        var destination = new Vector2(26, 37);
        world.Automatons.OrderMove(actor, destination);
        await Until(() => actor.Automaton?.Move == null && actor.Pos.DistanceTo(destination) < .03f,
            "the guest seeing the same Automaton finish its directed move", 15);
        Signal("automaton-moved");
        var home = GD.StrToVar(await Signaled("automaton-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Find(actor.Id) == null && world.Player.DistanceTo(home) < .05f,
            "both Workshop and Automaton removed and the guest back home", 15);
    }
}
