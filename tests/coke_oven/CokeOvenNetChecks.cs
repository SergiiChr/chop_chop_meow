using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static CokeOvenSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene CokeOvenNetScene => new("coke-oven", null, HostSharesMetalworkingAndRunsOvenLoads, GuestLearnsAndOperatesTheOven);

    private async Task HostSharesMetalworkingAndRunsOvenLoads(PlayerState guest) {
        await Signaled("coke-oven-guest-ready");
        const string book = Schematics.MetalworkingBook;
        Hosted.Schematics.ReachTimberLimit();
        TemporarilyDiscover(Hosted, book);
        Give(guest, book);
        await Until(() => Hosted.Construction.PlanKnown(ThingKind.BeehiveCokeOven)
            && Hosted.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace), "the guest's read teaching the host both plans");
        Require(Hosted.Backpack[book] == 0, "The host should learn both plans without taking their own copy.");

        var guestStart = guest.Pos;
        var oven = Hosted.Add(ThingKind.BeehiveCokeOven, guestStart + new Vector2(-2.5f, -2.5f));
        oven.Inventory.Add("coal", 4);
        Warp(guest, BeehiveCokeOven.Stand(oven) + Vector2.Down * 1.2f);
        await Until(() => oven.CokeOvenLoading is { Worker: false } loader && loader.OperatorId == guest.Id,
            "the server assigning the load after the guest walks to the hatch", 8);
        await Signaled("coke-oven-guest-loaded");
        Warp(guest, guestStart);
        await Until(() => guest.LoadingCokeOvenId == 0 && oven.CokeOvenLoading == null,
            "the server clearing the manual load when the guest leaves the steps");
        RemoveThings(Hosted, t => t == oven);

        oven = Hosted.Add(ThingKind.BeehiveCokeOven, guestStart + new Vector2(-2.5f, -2.5f));
        oven.Inventory.Add("coal", 4);
        if (Hosted.Dusk) SkipClock(Hosted, (1.12f - Hosted.DayPhase) * Hosted.Data.DaySeconds);
        SkipLunch();
        var worker = Loader(Hosted, oven, WorkerTier.Base, fall: true);
        worker.Pos = BeehiveCokeOven.Stand(oven);
        await Until(() => !Hosted.Workers.Contains(worker), "the oven removing its worker after the fatal slip", 10);
        await Signaled("coke-oven-guest-saw-fall");
        RemoveThings(Hosted, t => t == oven);
    }

    private async Task GuestLearnsAndOperatesTheOven() {
        WorkerSafetyIncident? seen = null;
        int heard = sounds.Played;
        void See(WorkerSafetyIncident incident) => seen = incident;
        view.WorkerSafetyIncidentShown += See;
        try {
            Signal("coke-oven-guest-ready");
            await Until(() => world.Schematics.CanRead(Schematics.MetalworkingBook), "the guest receiving a readable book");
            world.Schematics.Read(Schematics.MetalworkingBook);
            await Until(() => world.Construction.PlanKnown(ThingKind.BeehiveCokeOven)
                && world.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace), "the guest receiving both learned plans");
            var manual = await Until(() => world.ThingsOf(ThingKind.BeehiveCokeOven).FirstOrDefault(),
                t => t != null && world.Player.DistanceTo(BeehiveCokeOven.Stand(t) + Vector2.Down * 1.2f) < .1f,
                "the guest standing beyond the loading steps");
            await ClickOn(manual!);
            await Click("load_coke_oven");
            await Until(() => world.Find(manual!.Id)?.Processing == true, "the guest's load starting an unattended batch", 10);
            await CloseWithEsc();
            Signal("coke-oven-guest-loaded");
            await Until(() => world.ThingsOf(ThingKind.BeehiveCokeOven).Any(t => t.CokeOvenLoading is { Worker: true, Progress: > 0 }),
                "the guest receiving the worker's loading progress", 10);
            await Until(() => seen is { Cue: BeehiveCokeOven.FallCue } && sounds.Heard(BeehiveCokeOven.FallSound, heard),
                "the guest receiving the fall and its sound", 10);
            var report = seen!.Value;
            await Until(() => world.Find(report.StationId) is { Processing: false } oven && oven.Inventory["coal"] == 0
                && !world.Workers.Any(w => w.Id == report.OperatorId), "the guest seeing the failed batch and the worker gone", 5);
            Require(messages.Shown.Contains(report.Message) && report.Message.EndsWith("died."),
                "The guest should see why the worker died.");
            Signal("coke-oven-guest-saw-fall");
        } finally { view.WorkerSafetyIncidentShown -= See; }
    }
}
