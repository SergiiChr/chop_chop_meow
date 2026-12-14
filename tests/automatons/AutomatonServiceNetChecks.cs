using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene AutomatonServiceNetScene => new("automaton-service", null, HostSeesTheGuestServiceAnAutomaton, GuestServicesAnAutomaton, Slow: true);

    private async Task HostSeesTheGuestServiceAnAutomaton(PlayerState guest) {
        var home = guest.Pos;
        var site = new Vector2(26, 26);
        RemoveThings(Hosted, t => t.IsResource && WorkshopSite.Overlaps(site, 0, t.Kind, t.Pos, t.Rotation, resource: true));
        var workshop = Hosted.Add(ThingKind.Workshop, site);
        var actor = AutomatonSteps.WornAutomaton(Hosted, new Vector2(26, 35));
        var stand = Workshops.Stand(workshop, Automatons.Project);
        Warp(guest, stand);
        Signal("automaton-service-ready", $"{workshop.Id} {actor.Id}");
        await Until(() => actor.Automaton?.RestingPoint?.Destination == new Vector2(26, 35),
            "the host applying the guest’s resting point", 14);
        await Until(() => actor.Automaton?.Service is { Parking: AutomatonParking.Parked }, "the host parking the Automaton in the bay", 18);
        Require(actor.Pos == workshop.Pos && Hosted.AutomatonService.At(workshop) == actor, "The host should reserve the Workshop for the same parked Automaton.");
        await Until(() => workshop.WorkshopOperator == guest.Id && actor.Automaton?.Service?.Progress > 0, "the guest operating the Workshop on the host", 12);
        await Until(() => actor.Automaton?.Service == null && Hosted.Automatons.Condition(actor) == 1, "service restoring full condition on the host", 12);
        await Signaled("automaton-service-done");
        RemoveThings(Hosted, t => t == workshop || t == actor);
        Warp(guest, home);
        Signal("automaton-service-return", GD.VarToStr(home));
    }

    private async Task GuestServicesAnAutomaton() {
        var ids = (await Signaled("automaton-service-ready")).Split(' ');
        var workshop = (await Until(() => world.Find(int.Parse(ids[0])), t => t != null && world.Workshops.AtStand(t, Automatons.Project),
            "the guest arriving at the Workshop work spot", 15))!;
        var actor = (await Until(() => world.Find(int.Parse(ids[1])), t => t?.Automaton is { ActiveSeconds: > 0 },
            "the guest seeing the Automaton and its condition", 10))!;
        var point = new Vector2(26, 35);
        world.Automatons.SetRestingPoint(actor, point);
        await Until(() => actor.Automaton?.RestingPoint?.Destination == point, "the resting point returning to the guest", 12);
        world.AutomatonService.Order(actor, workshop);
        await Until(() => actor.Automaton?.Service is { Parking: AutomatonParking.Parked, Progress: 0 } && actor.Pos.DistanceTo(workshop.Pos) < .01f,
            "the guest seeing the same Automaton parked in the Workshop bay", 18);
        world.Workshops.OperateService(workshop, actor.Id);
        await Until(() => workshop.WorkshopOperator == world.Me.Id && actor.Automaton?.Service?.Progress > 0,
            "the guest seeing their operator and service progress", 12);
        await Until(() => actor.Automaton?.Service == null && world.Automatons.Condition(actor) == 1,
            "the guest seeing service finish with full condition", 12);
        Signal("automaton-service-done");
        var home = GD.StrToVar(await Signaled("automaton-service-return")).AsVector2();
        await Until(() => world.Find(workshop.Id) == null && world.Find(actor.Id) == null && world.Player.DistanceTo(home) < .05f,
            "both service fixtures removed and the guest back home", 15);
    }
}
