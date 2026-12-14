using System.Globalization;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene HeavyCarryNetScene => new("heavy carry", null, HostSeesTheGuestCarryWithAWorker, GuestCarriesWithAWorker);
    private static readonly Vector2 HeavyCarryAt = new(12, 12);

    private async Task HostSeesTheGuestCarryWithAWorker(PlayerState guest) {
        var original = guest.Pos;
        if (Hosted.Lunch || Hosted.Dusk) SkipClock(Hosted, Hosted.Data.DaySeconds * ((Hosted.Dusk ? 1 : 0) + .31f - Hosted.DayPhase));
        var load = Hosted.Add(ThingKind.SteelBeam, HeavyCarryAt, 1);
        var worker = AddWorker(Hosted, HeavyCarryAt + Vector2.Right * 2);
        Warp(guest, HeavyCarryAt + Vector2.Left * 2);
        Signal("heavy-load", load.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => load.HeavyCarried && guest.HeavyCarryId == load.Id && worker.HeavyCarryId == load.Id, "the guest and the worker lifting one beam on the server", 8);
        await Until(() => load.Pos.Y < HeavyCarryAt.Y - .3f, "the server following the guest's movement keys", 5);
        await Until(() => load.Pos.Y > HeavyCarryAt.Y + .4f, "the server returning to the worker's route after the guest goes idle", 6);
        await Until(() => !load.HeavyCarried && load.HeavyOrderBy == 0, "the guest setting down the beam", 5);
        await Signaled("beam-down");
        Warp(guest, original);
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == load);
    }

    private async Task GuestCarriesWithAWorker() {
        await CloseWithEsc();
        int id = int.Parse(await Signaled("heavy-load"), CultureInfo.InvariantCulture);
        await Until(() => view.PropOf(id) is { Shown: true } && world.Player.DistanceTo(HeavyCarryAt + Vector2.Left * 2) < .2f,
            "the beam and the player's position arriving on the guest", 8);
        var beam = world.Find(id)!;
        await Click(view.Screen(beam.Pos, .15f));
        await Click("heavy_carry_with_worker");
        await Click(view.Screen(HeavyCarryAt + Vector2.Down * 7));
        await Until(() => beam.HeavyCarried && world.Me.HeavyCarryId == id, "the guest seeing one beam in the pair's hands", 8);
        await Until(() => BothCarriersHold(beam), "all four rendered palms meeting the Steel beam", 3);
        await Holding(Key.W, async () => await Until(() => beam.Pos.Y < HeavyCarryAt.Y - .5f, "the guest steering away from the destination", 5));
        await Until(() => beam.Pos.Y > HeavyCarryAt.Y + .5f, "the worker taking over again", 6);
        await KeyStroke(Key.Escape);
        await Until(() => !beam.HeavyCarried && world.Me.HeavyCarryId == 0, "the guest seeing the beam back on the ground", 5);
        Signal("beam-down");
    }
}
