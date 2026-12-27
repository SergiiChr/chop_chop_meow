using System.Linq;
using System.Threading.Tasks;
using static BoatFishingSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BoatFishingNetScene => new("boat-fishing", null, HostRunsAssignedFishingBoat, GuestAssignsFishingBoat);

    private async Task HostRunsAssignedFishingBoat(PlayerState guest) {
        // Keep the trips and the fill time in one work shift. The next scene starts at night.
        float afterLunch = Hosted.Data.LunchHour + 1;
        if (Hosted.Hour < afterLunch) SkipClock(Hosted, (afterLunch - Hosted.Hour) * Hosted.Data.HourSeconds + 1);
        var guestStart = guest.Pos;
        var hostStart = Hosted.Player;
        var (pier, boat, rack, chest, worker) = StockFishingYard(Hosted);
        Hosted.Player = hostStart;
        Warp(guest, Hosted.Boats.LandingPoint(boat)!.Value);
        Signal("boat-fishing-fixture", $"{boat.Id} {chest.Id} {worker.Id}");
        await Until(() => World.HasDuty(worker, boat.Id, JobKind.NetFishing), "the host accepting the guest's fishing assignment");
        SafeTick(Hosted, 30, .05f, until: () => worker.FishingTrip?.Phase == BoatFishingPhase.Outbound && boat.Boat!.PierId == 0);
        await Signaled("boat-fishing-guest-saw-rower");
        await ShareWorkerNetHandling(worker, collecting: false, "boat-fishing-guest-saw-cast");
        SafeTick(Hosted, 60, .05f, until: () => Hosted.FishNets.Deployed.Count == 1 && worker.FishingTrip == null);
        Require(Hosted.FishNets.Deployed.Count == 1, $"the worker should have set a shared net, status {worker.Status}");
        await Signaled("boat-fishing-guest-saw-float");
        SkipClock(Hosted, Hosted.Data.HourSeconds);
        await ShareWorkerNetHandling(worker, collecting: true, "boat-fishing-guest-saw-haul");
        SafeTick(Hosted, 60, .05f, until: () => chest.Inventory[FishingRod.RawFish] == 4);
        Require(chest.Inventory[FishingRod.RawFish] == 4, $"the worker should have unloaded four Raw fish, status {worker.Status}");
        Hosted.SetDuty(worker, boat, JobKind.NetFishing, false);
        await Signaled("boat-fishing-guest-saw-catch");
        worker.ToolSlot.TransferTo(rack.Inventory, FishNets.Item, 1);
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == boat || t == pier || t == rack || t == chest);
        Warp(guest, guestStart);
    }

    private async Task ShareWorkerNetHandling(Worker worker, bool collecting, string seen) {
        SafeTick(Hosted, 60, .05f, until: () => worker.FishingTrip?.FishNetHandling?.Collecting == collecting);
        var trip = worker.FishingTrip;
        Require(trip?.FishNetHandling?.Collecting == collecting, $"the worker should begin the net action, status {worker.Status}");
        var action = trip!.FishNetHandling!.Value;
        // A slow guest still has time to see this short motion.
        trip.FishNetHandling = action with { StartedAt = Hosted.Time + Hosted.Data.HourSeconds };
        await Signaled(seen);
        trip.FishNetHandling = action with { StartedAt = Hosted.Time };
    }

    private async Task GuestAssignsFishingBoat() {
        var start = world.Player;
        string[] fixture = (await Signaled("boat-fishing-fixture")).Split(' ');
        int boatId = int.Parse(fixture[0]), storageId = int.Parse(fixture[1]), workerId = int.Parse(fixture[2]);
        await Until(() => world.Find(boatId) != null && world.Workers.Any(w => w.Id == workerId), "the guest seeing the boat and crew");
        world.SetDuty(world.Workers.Single(w => w.Id == workerId), world.Find(boatId)!, JobKind.NetFishing, true);
        await Until(() => world.Workers.Any(w => w.Id == workerId && w.FishingTrip is { Phase: BoatFishingPhase.Outbound } trip
            && trip.BoatId == boatId) && world.Find(boatId)?.Boat is { PierId: 0 }, "the guest seeing the assigned worker row out");
        Signal("boat-fishing-guest-saw-rower");
        await Until(() => world.FishNets.Deployed.Count == 1 && world.Workers.Any(w => w.Id == workerId &&
            w.FishingTrip?.FishNetHandling is { Collecting: false } cast && cast.Position == world.FishNets.Deployed[0].Position),
            "the guest seeing the worker cast the actual net");
        Signal("boat-fishing-guest-saw-cast");
        await Until(() => world.FishNets.Deployed.Count == 1 && world.Find(boatId)?.Boat?.FishingNet == world.FishNets.Deployed[0].Id,
            "the guest seeing the worker's deployed net and its boat");
        Signal("boat-fishing-guest-saw-float");
        await Until(() => world.FishNets.Deployed.Count == 0 && world.Workers.Any(w => w.Id == workerId &&
            w.FishingTrip?.FishNetHandling is { Collecting: true, Caught: FishNets.CatchSize } haul && haul.BoatId == boatId),
            "the guest seeing the worker haul the net and its fish");
        Signal("boat-fishing-guest-saw-haul");
        await Until(() => world.Find(storageId)?.Inventory[FishingRod.RawFish] == 4 && world.FishNets.Deployed.Count == 0 &&
            world.Find(boatId)?.Boat is { FishingNet: 0 } &&
            world.Workers.Any(w => w.Id == workerId && w.FishingTrip == null), "the guest seeing the float lifted and the catch unloaded");
        Signal("boat-fishing-guest-saw-catch");
        await Until(() => world.Find(boatId) == null && world.Player.DistanceTo(start) < .05f,
            "the guest back in the clearing after the fishing yard is removed");
    }
}
