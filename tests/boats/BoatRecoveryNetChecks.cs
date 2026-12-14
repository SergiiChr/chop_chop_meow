using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BoatRecoveryNetScene => new("boat-recovery", null, HostWaitsWhileGuestRecoversBoat, GuestRecoversBoat, Slow: true);

    private async Task HostWaitsWhileGuestRecoversBoat(PlayerState guest) {
        var start = Hosted.Player;
        var guestStart = guest.Pos;
        var pier = PlaceFinishedPier(Hosted);
        var second = Hosted.Boats.PlaceDocked(pier, 1);
        var dock = pier.ToWorld(new Vector2(1, 6.55f));
        Warp(Hosted, dock); Warp(guest, dock);
        Require(Hosted.Boats.Board(second) && Hosted.As(guest, () => Hosted.Boats.Board(second)), "both players should board the second boat");
        await Until(() => Hosted.Me.BoatStep == BoatStep.None && guest.BoatStep == BoatStep.None, "the recovery crew taking their seats");
        Hosted.Boats.Row(1, 0); Hosted.Boats.Row(0, 0);
        second.Pos = Terrain.Point(348, -18.4f);
        second.Boat!.Heading = Terrain.Seaward.Angle();
        var lost = Hosted.Add(ThingKind.Boat, Terrain.Point(354, -20));
        lost.Boat!.Heading = Terrain.Seaward.Angle();
        await Until(() => lost.Boat.Overturned && !Boats.Drifting(lost), "the empty hull overturning and drifting into reach", 20);
        Signal("recoverable-boat-ready");
        await Signaled("guest-saw-recovery");
        Require(Hosted.Me.BoatId == second.Id && guest.BoatId == lost.Id && !lost.Boat.Overturned && guest.BoatSeat == 0,
            "the host must keep a rower in each hull after the guest's recovery");
        second.Pos = Hosted.Boats.DockPoint(pier, 1);
        lost.Pos = Hosted.Boats.DockPoint(pier, 2);
        second.Boat.Heading = lost.Boat.Heading = pier.Rotation + Mathf.Pi / 2;
        Require(Hosted.Boats.Leave() && Hosted.As(guest, () => Hosted.Boats.Leave()), "both rowers should be able to step onto the Pier after returning");
        await Until(() => Hosted.Me.BoatId == 0 && guest.BoatId == 0, "both rowers reaching the dock");
        RemoveThings(Hosted, t => t == lost || t == second || t == pier);
        Warp(Hosted, start); Warp(guest, guestStart);
    }

    private async Task GuestRecoversBoat() {
        await CloseWithEsc();
        await Signaled("recoverable-boat-ready");
        await Until(() => world.ThingsOf(ThingKind.Boat).Any(t => t.Boat!.Overturned && !Boats.Drifting(t)), "the guest seeing the overturned boat in reach");
        var lost = world.ThingsOf(ThingKind.Boat).Single(t => t.Boat!.Overturned);
        await Click(view.Screen(lost.Pos, .12f));
        await Until(() => FindButton(panel, "Recover boat") != null, "selecting the overturned hull opening its recovery control");
        await Click("recover_boat");
        await Until(() => world.Me.BoatId == lost.Id && world.Me.BoatStep == BoatStep.Recovering, "the guest seeing the crossing start");
        await Until(() => world.Me.BoatStep == BoatStep.None && world.Find(lost.Id)?.Boat is { Overturned: false }, "the guest seeing the hull right and taking its oars");
        Signal("guest-saw-recovery");
        await Until(() => world.Me.BoatId == 0, "the guest returning to the dock");
        await CloseWithEsc();
    }
}
