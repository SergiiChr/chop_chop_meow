using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MineNetScene => new("mine", null, HostChecksTheGuestExcavatesTheMine, GuestExcavatesTheMine);

    private async Task HostChecksTheGuestExcavatesTheMine(PlayerState guest) {
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = Hosted.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        var home = guest.Pos;
        int picks = Give(guest, "steel_pick");
        Warp(guest, cliff.MineSpot - cliff.Face * 4.5f);
        Signal("mine-ready");
        await Until(() => mine.Output!["stone"] > 0, "the server receiving the guest's work at the mine face", 9);
        await Signaled("mine-floor-seen");
        Warp(guest, home);
        Drop(guest, "steel_pick", picks);
        RemoveThings(Hosted, t => t == mine);
    }

    private async Task GuestExcavatesTheMine() {
        await Signaled("mine-ready");
        var cliff = Cliff.Of(ThingKind.Iron);
        var face = cliff.MineSpot - cliff.Face * 5.28f;
        var nextFloor = cliff.MineSpot - cliff.Face * 5.4f;
        await Until(() => world.ThingsOf(ThingKind.Mine).Any() && world.Player.DistanceTo(face) < 1
            && view.PickMineFace(view.Screen(face, .95f)) != null, "the guest seeing the mine face within reach", 7);
        Require(!world.CanStand(nextFloor), "the guest must see solid rock before the face advances");
        var point = RightPress(face, .95f);
        await Until(() => world.ThingsOf(ThingKind.Mine).Single().Output!["stone"] > 0 && world.CanStand(nextFloor),
            "the guest seeing the excavated stone and its new walkable floor", 6);
        RightRelease(point);
        Signal("mine-floor-seen");
        // The next scene aims at the cabin by its screen position, so let the return trip reach this window first.
        await Until(() => world.ThingsOf(ThingKind.Mine).Count == 0, "the guest receiving the return to the clearing", 5);
    }
}
