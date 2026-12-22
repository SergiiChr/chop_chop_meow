using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static FishSchoolSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene FishSchoolNetScene => new("fish-school", null, HostScattersFish, GuestSeesRelocatedFish);

    private async Task HostScattersFish(PlayerState _) {
        await Signaled("watching-lake-school");
        var before = Hosted.FishSchools.All.ToArray();
        var home = Hosted.Player;
        Warp(Hosted, SouthBank - Terrain.Seaward * 2.1f);
        await Until(() => Hosted.FishSchools.SchoolAt(FishingWater.Lake, SouthLakeSchool) == null, "the host wading near the fish and scattering them");
        Warp(Hosted, home);
        var regrouped = await Until(() => Regrouped(Hosted, before, FishingWater.Lake), school => school.HasValue, "the fish settling at a new spot");
        var center = regrouped.GetValueOrDefault().Center;
        Signal("fish-regrouped", JsonSerializer.Serialize(new[] { center.X, center.Y }));
    }

    private async Task GuestSeesRelocatedFish() {
        Require(world.FishSchools.SchoolAt(FishingWater.Lake, SouthLakeSchool) != null, "the guest should start with the lake school at its original spot");
        Signal("watching-lake-school");
        await Until(() => world.FishSchools.SchoolAt(FishingWater.Lake, SouthLakeSchool) == null, "the guest seeing the old fishing spot empty");
        var coordinates = JsonSerializer.Deserialize<float[]>(await Signaled("fish-regrouped"))!;
        var center = new Vector2(coordinates[0], coordinates[1]);
        await Until(() => world.FishSchools.SchoolAt(FishingWater.Lake, center) is { } school && school.Center == center,
            "the guest seeing the same new fishing spot as the host");
    }
}
