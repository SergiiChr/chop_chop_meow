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

    private NetScene CokeWindowNetScene => new("coke-window", null, HostRunsCokePickup, GuestRakesCoke);

    private async Task HostRunsCokePickup(PlayerState guest) {
        var guestStart = guest.Pos;
        var oven = Hosted.Add(ThingKind.BeehiveCokeOven, guestStart + new Vector2(-2.5f, -2.5f));
        oven.Inventory.Add("coal", 4);
        Hosted.StartStationBatch(oven, Hosted.Data.Recipes["coke"], wasBurning: false);
        // Leave stock from an earlier batch in the output while this batch runs.
        oven.Inventory.Add("coke", 3);
        await Until(() => oven.CokeOvenRaking is { Worker: false, Progress: > 0 } rake && rake.OperatorId == guest.Id,
            "the guest opening the bottom window", 8);
        Require(guest.Pos.DistanceTo(CokeOvenWindow.At(oven)) <= .2f && oven.Inventory["coke"] == 3,
            "The server must see the guest at the bottom window before releasing the stock.");
        await Signaled("coke-oven-guest-raked");
        Require(guest.Backpack["coke"] == 3 && oven.Inventory["coke"] == 0 && oven.Processing,
            "Only the previous batch should have left the oven.");
        Warp(guest, guestStart);
        guest.Backpack.Remove("coke", 3);
        RemoveThings(Hosted, t => t == oven);
    }

    private async Task GuestRakesCoke() {
        var oven = await Until(() => world.ThingsOf(ThingKind.BeehiveCokeOven).FirstOrDefault(t => t.Inventory["coke"] > 0),
            t => t != null, "the guest seeing finished Coke");
        await ClickOn(oven!);
        await Click("output_coke");
        await Until(() => world.Find(oven!.Id)?.CokeOvenRaking is { Progress: > 0 }, "the guest seeing the rake stroke", 8);
        await Until(() => world.Backpack["coke"] == 3, "the finished Coke reaching the guest's backpack", 6);
        await CloseWithEsc();
        int windowWarp = world.Me.Warp;
        Signal("coke-oven-guest-raked");
        await Until(() => world.Me.Warp != windowWarp && world.Find(oven!.Id) == null, "the guest returning from the bottom window");
    }

    private async Task HostSharesMetalworkingAndRunsOvenLoads(PlayerState guest) {
        await Signaled("coke-oven-guest-ready");
        const string book = Schematics.MetalworkingBook;
        Hosted.Schematics.ReachTimberLimit();
        TemporarilyDiscover(Hosted, book);
        Require(Give(guest, book) == 1, "The guest should receive the settlement's only Metalworking book.");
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
            await KeyStroke(Key.Escape);
            await Click(FindButton(menu, "Metalworking")!);
            var read = await Until(() => FindButton(menu.GoalDetails, "Read Metalworking book"),
                button => button?.IsVisibleInTree() == true, "the guest's Goal Log offering to read the book");
            await Click(read!);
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
