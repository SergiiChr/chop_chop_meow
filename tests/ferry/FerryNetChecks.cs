using System.Linq;
using System.Threading.Tasks;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private const string NetFerryRider = "Ferry rider";

    /// <summary>
    /// The network scene of the ferry: a worker the host has waiting in Town brings the ferry in, and the guest's window
    /// shows it sailing toward its landing with the worker aboard.
    /// </summary>
    private NetScene FerryNetScene => new("ferry", null, HostBringsAWorkerInOnTheFerry, GuestSeesTheFerrySailIn, Slow: true);

    private async Task HostBringsAWorkerInOnTheFerry(PlayerState guest) {
        var rider = AddWorker(Hosted, Terrain.Spawn);
        rider.Name = NetFerryRider; rider.Passage = Passage.Town;
        await Signaled("ferry-seen");
        // The rider leaves the session, so no later scene finds a worker walking up from the sea.
        Hosted.Fire(rider);
    }

    private async Task GuestSeesTheFerrySailIn() {
        await Until(() => world.Workers.Any(w => w.Name == NetFerryRider && w.Passage == Passage.Aboard) &&
            world.Ferries.Fleet.Any(ferry => ferry.Leg == FerryLeg.Inbound), "the host's ferry setting out with its rider aboard", 30);
        var ferry = world.Ferries.Fleet.First(f => f.Leg == FerryLeg.Inbound);
        float from = ferry.Out;
        await Until(() => ferry.Out < from - 1 || ferry.Leg == FerryLeg.Landed, "the ferry sailing in toward its landing on the guest's window", 30);
        Require(world.Ferries.Hides(world.Workers.First(w => w.Name == NetFerryRider)) == false, "a rider on deck should show on the guest's window");
        Signal("ferry-seen");
    }
}
