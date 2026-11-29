using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BoatNetScene => new("shared-boat", null, HostRidesWithGuest, GuestRowsWithHost);

    private async Task HostRidesWithGuest(PlayerState guest) {
        var start = Hosted.Player;
        var guestStart = guest.Pos;
        var pier = PlaceFinishedPier(Hosted);
        var boat = Hosted.Boats.Launch(pier, 2);
        var landing = pier.ToWorld(new Vector2(-.15f, 8.9f));
        Warp(Hosted, landing); Warp(guest, landing);
        await Until(() => guest.BoatId == boat.Id, "the guest boarding as rower", 20);
        await OpenBoatAndBoard();
        await Until(() => world.Me.BoatSeat == 1 && world.Me.BoatId == boat.Id, "the host sitting in the passenger seat");
        Signal("both-aboard");
        await Until(() => Hosted.Boats.Docked(pier, 2) == null && boat.Pos.DistanceTo(landing) > 4, "rowing carrying both players away from the Pier");
        Require(Hosted.Me.Pos.DistanceTo(boat.Pos) < 1 && guest.Pos.DistanceTo(boat.Pos) < 1, "one boat should carry both players on the server");
        Signal("passenger-saw-coast");
        await Until(() => guest.BoatId == 0 && Hosted.Me.BoatSeat == 0, "the guest stepping onto the dock and passing over the oars", 20);
        await Click(FindButton(panel, "Get off")!);
        await Until(() => Hosted.Me.BoatId == 0 && Hosted.Boats.Docked(pier, 2) == boat, "the host leaving the boat moored in its berth");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == boat || t == pier);
        Warp(Hosted, start); Warp(guest, guestStart);
    }

    private async Task GuestRowsWithHost() {
        await CloseWithEsc();
        await Until(() => world.ThingsOf(ThingKind.Boat).Any(t => world.Player.DistanceTo(t.Pos) < 2.5f), "reaching the boat beside the Pier", 20);
        var boat = await OpenBoatAndBoard();
        await Signaled("both-aboard");
        var start = boat.Pos;
        await Holding(Key.W, async () => {
            await Until(() => boat.Pos.DistanceTo(start) > 3, "W rowing the boat outward");
            await Signaled("passenger-saw-coast");
        });
        await Holding(Key.S, () => Until(() => boat.Pos.DistanceTo(start) < 1.4f, "S backing the hull into the approach to the berth"));
        await Click(FindButton(panel, "Get off")!);
        await Until(() => world.Me.BoatId == 0, "the guest returning to the dock");
        await CloseWithEsc();
    }

    private async Task<Thing> OpenBoatAndBoard() {
        var boat = world.ThingsOf(ThingKind.Boat).Single(t => t.Pos.DistanceTo(world.Player) < 2.65f);
        var bow = boat.Pos + Vector2.FromAngle(boat.Boat!.Heading) * .72f;
        await Click(view.Screen(bow, .28f));
        await Until(() => FindButton(panel, "Board boat") != null, "clicking the hull opening its boarding control");
        await Click(FindButton(panel, "Board boat")!);
        await Until(() => world.Me.BoatId == boat.Id, "this player boarding the selected boat");
        return boat;
    }
}
