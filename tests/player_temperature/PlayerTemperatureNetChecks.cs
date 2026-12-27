using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static PlayerTemperatureSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene PlayerTemperatureNetScene => new("player temperature", null,
        HostAndGuestHaveDifferentExposure, GuestSeesTheirOwnTemperature);

    private async Task HostAndGuestHaveDifferentExposure(PlayerState guest) {
        // The cabin scene ends with the guest inside. Step out before moving to the outdoor shadow.
        Hosted.As(guest, Hosted.Doorways.Leave);
        await Until(() => guest.Sheltered == 0 && guest.Door == Doorway.None, "the guest outside their cabin");
        RemoveThings(Hosted, thing => thing.Kind == ThingKind.Tree && thing.Pos.DistanceTo(CabinSite) < 25);
        var cabin = Hosted.Add(ThingKind.Hut, CabinSite);
        Warp(Hosted, CabinShadow + Vector2.Right * 4);
        Warp(guest, CabinShadow);
        SummerSunArc(Hosted, .5f);
        await Until(() => world.Temperature is { SunExposure: SunExposure.DirectSun, Trend: TemperatureTrend.Warming, Level: > 0 },
            "the host's temperature warming in direct sun");
        Require(guest.TemperatureReading is { SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Steady, Level: 0 },
            $"the guest should still be comfortable in the cabin shadow, got {guest.TemperatureReading}");
        await Signaled("guest-saw-temperature");

        var sunny = CabinShadow + Vector2.Right * 4;
        Warp(Hosted, CabinShadow);
        Warp(guest, sunny);
        Hosted.As(guest, () => Nourished(Hosted));
        SummerSunArc(Hosted, .5f);
        SkipClock(Hosted, -1.5f * Hosted.Data.HourSeconds);
        SafeTick(Hosted, 3 * Hosted.Data.HourSeconds + .25f, step: .25f);
        Require(guest.TemperatureReading.Collapse == TemperatureCollapseCause.Heat, "the host should knock out the exposed guest");
        await Until(() => view.RigOf(guest.Id) is ActorRig rig && RestingOnGround(rig, world.WalkingHeight(sunny)),
            "the host seeing the guest's head and trailing hand settle near the ground");
        await Signaled("guest-saw-collapse");
        Require(guest.Pos == sunny, "continued movement reports must leave the guest where they collapsed");
        Require(Hosted.TemperatureCollapse.TryMove(guest.Id, Vector2.Zero, cabin.Id), "server rescue should move the same guest into the cabin");
        await Signaled("guest-saw-cabin");
        SafeTick(Hosted, 3.1f * Hosted.Data.HourSeconds, step: .25f);
        await Signaled("guest-saw-recovery");
        Hosted.As(guest, Hosted.Doorways.Leave);
        await Until(() => guest.Sheltered == 0 && guest.Door == Doorway.None, "the recovered guest leaving the cabin");
        Warp(Hosted, sunny);
        Warp(guest, CabinShadow);
        await Signaled("guest-saw-shade-again");
    }

    private async Task GuestSeesTheirOwnTemperature() {
        await Until(() => world.Season == Season.Summer && world.Player.DistanceTo(CabinShadow) < .1f
            && world.Temperature is { SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Steady, Level: 0 }
            && needsPlate.Temperature.TooltipText == "Temperature\nComfortable"
            && world.Players.Any(p => p.Id != world.LocalId && p.TemperatureReading is { SunExposure: SunExposure.DirectSun, Level: > 0 }),
            "the guest seeing their own shade reading and a warming host in the same update");
        Signal("guest-saw-temperature");
        await Until(() => world.Downed && world.Temperature.Collapse == TemperatureCollapseCause.Heat && heatCollapseMessage.Visible
            && heatCollapseMessage.Text == "Collapsed from heat" && heatCollapseMessage.GetParent() == messages && deathLabel.Text == "",
            "the guest seeing only the collapse status in the top messages");
        var downedAt = world.Player;
        await Holding(Key.W, () => Seconds(.5));
        await Until(() => RestingOnGround(view.PlayerRig, world.WalkingHeight(downedAt)),
            "the guest seeing their own head and trailing hand settle near the ground");
        Require(world.Player == downedAt && world.Downed, "walking input should leave the collapsed guest in place");
        Signal("guest-saw-collapse");
        await Until(() => world.Sheltered != 0 && world.Player != downedAt && world.Temperature.Recovering && heatCollapseMessage.Visible
            && needsPlate.Temperature.TooltipText == "Temperature\nCooling",
            "the guest seeing their rescue position and the gauge cooling in the cabin");
        Signal("guest-saw-cabin");
        await Until(() => !world.Downed && world.Temperature.Collapse == TemperatureCollapseCause.None && !heatCollapseMessage.Visible,
            "the guest seeing recovery and the collapse text removed");
        Signal("guest-saw-recovery");
        await Until(() => world.Sheltered == 0 && world.Door == Doorway.None && world.Player.DistanceTo(CabinShadow) < .1f,
            "the recovered guest back at the outdoor position for the next scene");
        Signal("guest-saw-shade-again");
    }
}
