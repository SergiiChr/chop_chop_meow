using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static PlayerTemperatureSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene PlayerTemperatureNetScene => new("player temperature", null,
        HostAndGuestHaveDifferentExposure, GuestSeesTheirOwnTemperature);

    private async Task HostAndGuestHaveDifferentExposure(PlayerState guest) {
        RemoveThings(Hosted, thing => thing.Kind == ThingKind.Tree && thing.Pos.DistanceTo(CabinSite) < 25);
        Hosted.Add(ThingKind.Hut, CabinSite);
        Warp(Hosted, CabinShadow + Vector2.Right * 4);
        Warp(guest, CabinShadow);
        SummerSunArc(Hosted, .5f);
        await Until(() => world.Temperature is { SunExposure: SunExposure.DirectSun, Trend: TemperatureTrend.Warming, Level: > 0 },
            "the host's temperature warming in direct sun");
        Require(guest.TemperatureReading is { SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Steady, Level: 0 },
            $"the guest should still be comfortable in the cabin shadow, got {guest.TemperatureReading}");
        await Signaled("guest-saw-temperature");
    }

    private async Task GuestSeesTheirOwnTemperature() {
        await Until(() => world.Season == Season.Summer && world.Player.DistanceTo(CabinShadow) < .1f
            && world.Temperature is { SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Steady, Level: 0 }
            && needsPlate.Temperature.TooltipText.Contains("Shade")
            && world.Players.Any(p => p.Id != world.LocalId && p.TemperatureReading is { SunExposure: SunExposure.DirectSun, Level: > 0 }),
            "the guest seeing their own shade reading and a warming host in the same update");
        Signal("guest-saw-temperature");
    }
}
