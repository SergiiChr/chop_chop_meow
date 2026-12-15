using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SawmillNetScene => new("Sawmill", null, HostRunsTheSawmillForTheGuest, GuestFeedsTheSawmill, Slow: true);

    private async Task HostRunsTheSawmillForTheGuest(PlayerState guest) {
        var home = guest.Pos;
        var at = SawmillSteps.Clearing;
        WorldSteps.RunUntilOnDutyFor(Hosted, 40);
        RemoveThings(Hosted, t => t.Kind == ThingKind.Tree && t.Pos.DistanceSquaredTo(at) < 100);
        var mill = Hosted.Add(ThingKind.Sawmill, at);
        SawmillSteps.ChooseRisk(mill, kickback: true);
        var log = SawmillSteps.PlaceLog(Hosted, mill);
        var (first, second) = SawmillSteps.PlaceCarriers(Hosted, log);
        mill.Inventory.Add(Sawmill.Coal, 1);
        mill.Inventory.Add(Water.Liquid, 2);
        Give(guest, SteamEngines.Item);
        Warp(guest, at + Vector2.Down * 6);
        Signal("sawmill-site", FormattableString.Invariant($"{mill.Id}:{log.Id}"));
        await Until(() => mill.Sawmill?.Engine.Installed == true && Hosted.Find(log.Id) == null && mill.Sawmill.LogWood == 21,
            "the host seeing the guest fit the engine and deliver the whole Log", 35);
        await Signaled("sawmill-log-seen");
        var worker = AddWorker(Hosted, mill.ToWorld(SawmillSite.Stand));
        Hosted.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        await Until(() => mill.Inventory[Sawmill.Planks] == 20, "the host seeing one finished stack of Wood planks", 15);
        Require(worker.Health == 70, "The real Log kickback should injure the ordinary operator on the host.");
        await Signaled("sawmill-result-seen");
        Hosted.Fire(worker);
        Hosted.Fire(first);
        Hosted.Fire(second);
        RemoveThings(Hosted, t => t == mill);
        Warp(guest, home);
        Signal("sawmill-return", GD.VarToStr(home));
    }

    private async Task GuestFeedsTheSawmill() {
        await CloseWithEsc();
        var site = (await Signaled("sawmill-site")).Split(':');
        int millId = int.Parse(site[0], CultureInfo.InvariantCulture), logId = int.Parse(site[1], CultureInfo.InvariantCulture);
        var mill = await Until(() => world.Find(millId), t => t?.Sawmill != null && world.Backpack[SteamEngines.Item] > 0
            && world.Reaches(t), "the Sawmill and engine reaching the guest", 10);
        await ClickOn(mill!);
        await OpenWorkers();
        Require(HasLabel(panel.Workers, "kick back") && HasLabel(panel.Workers, "A Skilled operator"),
            "The Sawmill assignment warning should name the injury risk and Skilled prevention.");
        await Click("workers");
        await Click("fit_sawmill_engine");
        await Until(() => world.Find(millId)?.Sawmill?.Engine.Installed == true, "the fitted engine seen by the guest", 10);
        await CloseWithEsc();

        WorkerSafetyIncident? injury = null;
        int heard = sounds.Played;
        void OnIncident(WorkerSafetyIncident incident) { if (incident.StationId == millId) injury = incident; }
        view.WorkerSafetyIncidentShown += OnIncident;
        try {
            var log = await Until(() => world.Find(logId), t => t != null && world.Reaches(t), "the Log ready to deliver", 8);
            await ClickOn(log!);
            await Click("heavy_carry_two_workers");
            await ClickOn(mill!);
            await Until(() => world.Find(millId)?.Sawmill?.LogWood == 21 && world.Find(logId) == null,
                "the Log on the loading skids in the guest world", 20);
            Signal("sawmill-log-seen");
            await Until(() => world.Find(millId)?.Sawmill is { Operator: > 0, Motion: SawmillMotion.Feeding },
                "the operator feeding the Log on the guest", 10);
            await Until(() => injury is { Cue: Sawmill.KickbackCue } && sounds.Heard(Sawmill.KickbackSound, heard) &&
                world.Workers.Any(w => w.Id == injury.Value.OperatorId && w.Health == 70),
                "the guest seeing and hearing the same kickback and injury", 12);
            await Until(() => world.Find(millId)?.Inventory[Sawmill.Planks] == 20,
                "the Wood planks reaching the guest's outfeed", 15);
            await CloseWithEsc();
            Signal("sawmill-result-seen");
            var home = GD.StrToVar(await Signaled("sawmill-return")).AsVector2();
            await Until(() => world.Find(millId) == null && world.Player.DistanceTo(home) < .05f,
                "the Sawmill cleared and the guest back at their start", 15);
        } finally { view.WorkerSafetyIncidentShown -= OnIncident; }
    }
}
