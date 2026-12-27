using System.Globalization;
using System.Threading.Tasks;
using Godot;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene RainNetScene => new("rain", null, HostRainsOnCampfire, GuestSeesRainAndCampfireGoOut);

    private async Task HostRainsOnCampfire(PlayerState guest) {
        var restore = RestoreWeatherFor(Hosted);
        var fire = Hosted.Add(ThingKind.Campfire, Terrain.Spawn + new Vector2(3, -1));
        fire.Burn = Hosted.Data.CampfireSeconds;
        StartRainToday(Hosted, Precipitation.Light);
        Signal("rain-fire", fire.Id.ToString(CultureInfo.InvariantCulture));
        await Signaled("rain-light-seen");

        StartRainToday(Hosted, Precipitation.Heavy);
        await Signaled("rain-heavy-seen");
        SafeTick(Hosted, 9);
        await Signaled("rain-extinguished-seen");
        RemoveThings(Hosted, t => t == fire);
        restore();
    }

    private async Task GuestSeesRainAndCampfireGoOut() {
        int fire = int.Parse(await Signaled("rain-fire"), CultureInfo.InvariantCulture);
        await Until(() => world.Find(fire) is { Burn: > 0 } lit && world.Weather.RainAt(lit) == Precipitation.Light,
            "light rain reaching the burning campfire on the guest", 6);
        Signal("rain-light-seen");
        await Until(() => world.Find(fire) is { Burn: > 0 } lit && world.Weather.RainAt(lit) == Precipitation.Heavy,
            "heavy rain reaching the burning campfire on the guest", 6);
        Signal("rain-heavy-seen");
        await Until(() => world.Find(fire) is { Burn: 0 } outFire && world.Weather.RainAt(outFire) == Precipitation.Heavy,
            "the campfire going out in heavy rain on the guest", 6);
        Signal("rain-extinguished-seen");
    }
}
