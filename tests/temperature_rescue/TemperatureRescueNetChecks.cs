using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static PlayerTemperatureSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene TemperatureRescueNetScene => new("temperature rescue", null, HostIsCarriedToWarmth, GuestCarriesTheHostToWarmth, Slow: true);

    private async Task HostIsCarriedToWarmth(PlayerState guest) {
        if (guest.Sheltered != 0) {
            Hosted.As(guest, Hosted.Doorways.Leave);
            await Until(() => guest.Sheltered == 0 && guest.Door == Doorway.None, "the guest outside before the rescue scene", 5);
        }
        // The barrel scene leaves empty barrels in the guest's backpack. Set those aside for this rescue.
        int barrels = Drop(guest, Barrel.Item);
        var patient = Hosted.Me;
        var from = CabinShadow + Vector2.Right * 4;
        var way = PlayerControl.KeyDirection(0, 1);
        var fireAt = from + way * 8;
        RemoveThings(Hosted, t => t.Kind != ThingKind.Water && t.Pos.DistanceTo(from.Lerp(fireAt, .5f)) < 7);
        var fire = Hosted.Add(ThingKind.Campfire, fireAt);
        SetDangerousCold(Hosted);
        Warp(Hosted, from);
        Warp(guest, fireAt);
        Hosted.As(guest, () => { Give(Hosted, "wood"); Hosted.FuelFire(fire); Nourished(Hosted); });
        SafeTick(Hosted, Hosted.Data.HourSeconds * .3f, step: .25f);
        Require(patient.TemperatureReading.Collapse == TemperatureCollapseCause.Cold, "the outdoor host should collapse from the fixture's cold");
        Warp(guest, from + way * .65f);
        Signal("rescue-ready");

        await Until(() => patient.RescueCarrier == guest.Id && world.Me.RescueCarrier == guest.Id && deathLabel.Text.Contains("Being carried"),
            "the guest lifting the host and the host seeing the carry", 4);
        Signal("rescue-lifted");
        await Until(() => patient.RescueCarrier == 0 && world.Me.RescueCarrier == 0 && world.Downed,
            "the guest setting the host down while they are still unconscious", 4);
        Require(patient.Pos.DistanceTo(from) < 1.4f && !patient.TemperatureReading.Recovering, "the interruption should leave the host out in the cold");
        Signal("rescue-interrupted");

        await Until(() => patient.RescueCarrier == 0 && patient.TemperatureReading.Recovering && Hosted.Protected(patient.Pos)
            && world.Me.RescueCarrier == 0 && world.Temperature.Recovering && deathLabel.Text.Contains("Warming up"),
            "the host warming beside the burning fire after being set down", 8);
        Require(world.Player.DistanceTo(patient.Pos) < .15f, "the host's window should show the same rescue position as the server");
        await Signaled("rescue-warming");
        SafeTick(Hosted, Hosted.Data.HourSeconds, step: .25f, until: () => !Hosted.Downed);
        Require(!Hosted.Downed && patient.Health > 0 && patient.Pos.DistanceTo(fire.Pos) < World.FireReach, "the same player should wake alive by the fire");
        await Signaled("rescue-awake");
        if (barrels > 0) Give(guest, Barrel.Item, barrels);
        Hosted.TemperatureCollapse.ColdTiming = null;
    }

    private async Task GuestCarriesTheHostToWarmth() {
        await Signaled("rescue-ready");
        await CloseWithEsc();
        var patient = world.Players.Single(p => p != world.Me);
        await Until(() => patient.TemperatureCollapsed && world.Player.DistanceTo(patient.Pos) < 1, "the guest next to the collapsed host", 4);
        await LiftInWorld(patient);
        await Signaled("rescue-lifted");
        await KeyStroke(Key.Escape);
        await Signaled("rescue-interrupted");
        await LiftInWorld(patient);
        await Holding(Key.S, () => Until(() => patient.TemperatureReading.Recovering, "the carried host coming into fire warmth", 5));
        await KeyStroke(Key.Escape);
        await Until(() => patient.RescueCarrier == 0 && patient.TemperatureReading.Recovering,
            "the guest seeing the host on the ground and warming up", 4);
        Signal("rescue-warming");
        await Until(() => !patient.TemperatureCollapsed, "the guest seeing the host regain consciousness", 4);
        Signal("rescue-awake");
    }
}
