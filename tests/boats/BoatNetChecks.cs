using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BoatNetScene => new("shared-boat", null, HostRidesWithGuest, GuestRowsWithHost, Slow: true);

    private async Task HostRidesWithGuest(PlayerState guest) {
        // The guest checks its arrival at the clearing before this scene moves it to the dock.
        await Signaled("guest-ready-to-board");
        var start = Hosted.Player;
        var guestStart = guest.Pos;
        var pier = PlaceFinishedPier(Hosted);
        var boat = Hosted.Boats.PlaceDocked(pier, 2);
        var landing = pier.ToWorld(new Vector2(1, 10.95f));
        Warp(Hosted, landing); Warp(guest, landing);
        bool SeesGuestCross(BoatStep step) {
            if (world.PlayerById(guest.Id) is not PlayerState copy || copy.BoatStep != step ||
                view.RigOf(guest.Id) is not ActorRig rig) return false;
            var foot = rig.Root.GlobalPosition;
            var at = new Vector2(foot.X, foot.Z);
            return at.DistanceTo(copy.BoatShore) > .18f && at.DistanceTo(Boats.SeatPoint(boat, 0)) > .18f;
        }
        await Until(() => SeesGuestCross(BoatStep.Boarding), "the host seeing the guest step from the dock toward the rower's seat", 20);
        Require(pier.BoatMarked, "the host must receive the guest's boat recipe mark");
        await OpenBoatAndBoard();
        await Until(() => world.Me.BoatSeat == 1 && world.Me.BoatId == boat.Id, "the host sitting in the passenger seat");
        Signal("both-aboard");
        await Until(() => Hosted.Boats.Docked(pier, 2) == null && boat.Pos.DistanceTo(landing) > 4, "rowing carrying both players away from the Pier");
        Require(Hosted.Me.Pos.DistanceTo(boat.Pos) < 1 && guest.Pos.DistanceTo(boat.Pos) < 1, "one boat should carry both players on the server");
        Signal("passenger-saw-coast");
        await Until(() => SeesGuestCross(BoatStep.Leaving), "the host seeing the guest step ashore", 20);
        await Until(() => guest.BoatId == 0 && Hosted.Me.BoatSeat == 0, "the guest stepping onto the dock and passing over the oars", 20);
        // The boat page redraws its buttons when this window learns of the new seat, so it clicks only once that page is up.
        await Until(() => world.Me.BoatSeat == 0 && HasLabel(panel, "W/S to row forward or backward · A/D to turn"),
            "the host's boat page showing the oars passed over", 5);
        await Click(FindButton(panel, "Get off")!);
        await Until(() => Hosted.Me.BoatId == 0 && Hosted.Boats.Docked(pier, 2) == boat, "the host leaving the boat moored in its berth");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == boat || t == pier);
        Warp(Hosted, start); Warp(guest, guestStart);
    }

    private async Task GuestRowsWithHost() {
        Signal("guest-ready-to-board");
        await CloseWithEsc();
        await Until(() => world.ThingsOf(ThingKind.Boat).Any(t => world.Player.DistanceTo(t.Pos) < 2.5f), "reaching the boat beside the Pier", 20);
        var pier = world.ThingsOf(ThingKind.Pier).Single();
        world.Piers.SetBoatMark(pier, true);
        await Until(() => pier.BoatMarked, "the guest seeing the boat recipe marked by the server");
        var boat = await OpenBoatAndBoard();
        await Signaled("both-aboard");
        var start = boat.Pos;
        await Holding(Key.W, async () => {
            await Until(() => boat.Pos.DistanceTo(start) > 3, "W rowing the boat outward");
            await Signaled("passenger-saw-coast");
        });
        await Holding(Key.S, () => Until(() => boat.Pos.DistanceTo(start) < 1.4f && world.Boats.LandingPoint(boat).HasValue,
            "S backing the hull within stepping distance of the dock"));
        await Click(FindButton(panel, "Get off")!);
        await Until(() => world.Me.BoatId == 0, "the guest returning to the dock");
        await CloseWithEsc();
    }
}
