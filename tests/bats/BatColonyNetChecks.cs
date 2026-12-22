using System;
using System.Globalization;
using System.Threading.Tasks;
using static BatColonySteps;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BatColonyNetScene => new("bat colony", null, HostLogsTheBatHabitat, GuestSeesTheColonyShrink);

    private async Task HostLogsTheBatHabitat(PlayerState guest) {
        int before = Hosted.Bats.Population(BatHabitats.Valley);
        Require(before > 4, "the multiplayer valley should start with bats supported by its forest");
        await Signaled("guest-saw-forested-colony");
        FellValleyTrees(Hosted);
        float dawn = Hosted.Day * world.Data.DaySeconds;
        while (Hosted.Time < dawn) {
            NourishEveryone(Hosted);
            Hosted.Tick(Math.Min(1, dawn - Hosted.Time), sleeping: true);
        }
        int after = Hosted.Bats.Population(BatHabitats.Valley);
        Require(after < before && after >= 4, "the server should shrink the colony after a logged night");
        Signal("logged-colony", after.ToString(CultureInfo.InvariantCulture));
        await Until(() => world.Bats.Population(BatHabitats.Valley) == after, "the host window showing the new colony size");
    }

    private async Task GuestSeesTheColonyShrink() {
        int before = world.Bats.Population(BatHabitats.Valley);
        Require(before > 4, "the guest should see the colony the forest supports");
        Signal("guest-saw-forested-colony");
        int after = int.Parse(await Signaled("logged-colony"), CultureInfo.InvariantCulture);
        await Until(() => world.Bats.Population(BatHabitats.Valley) == after, "the guest window showing the new colony size");
        Require(after < before && world.Bats.RoostPopulation(0) + world.Bats.RoostPopulation(1) == after,
            "the guest should see the smaller colony shared between both roosts");
    }
}
