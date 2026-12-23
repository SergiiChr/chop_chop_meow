using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene WinterEffectsNetScene => new("winter effects", null, HostStartsWinterWithWheatAndBerries, GuestSeesWinterCropDamageAndBerryAvailability);

    private async Task HostStartsWinterWithWheatAndBerries(PlayerState guest) {
        var farm = Hosted.Add(ThingKind.Farm, Terrain.Spawn + new Vector2(-8, -6));
        // Rats from earlier scenes can eat ripe wheat on the last night of autumn.
        farm.FarmStage = FarmStage.Growing;
        var bush = Hosted.Add(ThingKind.Berries, Terrain.Spawn + new Vector2(-8, -10), 8);
        float dawn = 90 * Hosted.Data.DaySeconds;
        bush.Regrow = dawn;
        SkipClock(Hosted, dawn - Hosted.Time - Hosted.Data.HourSeconds);
        Signal("winter-farm", farm.Id.ToString());
        Signal("winter-bush", bush.Id.ToString());
        await Signaled("guest-saw-autumn-crops");
        RunUntilDawn(Hosted);
        Require(Hosted is { Season: Season.Winter, DayInSeason: 1 } && Hosted.Find(farm.Id)?.FarmStage == FarmStage.Dead
            && Hosted.Find(bush.Id) is { Remaining: 8 } && Hosted.GatherBlock(bush) == null,
            $"the host should start winter with the dead crop and 8 berries still available. Day {Hosted.Day}, farm {Hosted.Find(farm.Id)?.FarmStage}, bush {Hosted.Find(bush.Id)?.Remaining}");
        await Signaled("guest-saw-winter-effects");
        RemoveThings(Hosted, t => t == farm || t == bush);
    }

    private async Task GuestSeesWinterCropDamageAndBerryAvailability() {
        int farm = int.Parse(await Signaled("winter-farm"));
        int bush = int.Parse(await Signaled("winter-bush"));
        await Until(() => world.Season == Season.Autumn && world.Find(farm)?.FarmStage == FarmStage.Growing
            && world.Find(bush) is { Remaining: 8 },
            "the guest seeing growing wheat and 8 berries before first winter");
        Signal("guest-saw-autumn-crops");
        await Until(() => world is { Season: Season.Winter, DayInSeason: 1 } && world.Find(farm)?.FarmStage == FarmStage.Dead
            && world.Find(bush) is { Remaining: 8 } winterBush && world.GatherBlock(winterBush) == null,
            "the guest seeing the first winter clock, dead crop and the berries still available to pick", 6);
        Signal("guest-saw-winter-effects");
    }
}
