using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SurfaceCrossingNetScene => new("surface-crossing", null,
        CheckTheHostSeesTheGuestsPierCrossing, CheckTheGuestClimbsOntoThePier);

    private async Task CheckTheHostSeesTheGuestsPierCrossing(PlayerState guest) {
        await Signaled("guest-ready-for-pier-crossing");
        var home = Hosted.Player;
        var guestHome = guest.Pos;
        var pier = PlaceFinishedPier(Hosted);
        var shore = PierSite.Seaward(pier);
        var edge = pier.ToWorld(new Vector2(.05f, PierSite.MainDeck.Position.Y));
        var start = edge - shore * .25f;
        Warp(Hosted, edge - shore * 2);
        Warp(guest, start);
        CrossingRange report = default;
        await Until(() => world.ReportedCrossings.TryGetValue(guest.Id, out report),
            "the host's window receiving the guest's committed crossing", 20);
        Require(report == guest.ReportedCrossing && report.Start.DistanceTo(start) < .04f &&
            PierSite.Height(pier, report.End) == PierSite.DeckHeight,
            "the host's window must receive the actual shortened crossing from the sand to the Pier deck");
        Signal("host-saw-pier-crossing");
        await Until(() => !world.ReportedCrossings.ContainsKey(guest.Id) && world.PlayerById(guest.Id) is PlayerState shown &&
            PierSite.Height(pier, shown.Pos) == PierSite.DeckHeight, "the guest on the Pier with no remaining crossing report", 20);
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home); Warp(guest, guestHome);
    }

    private async Task CheckTheGuestClimbsOntoThePier() {
        await CloseWithEsc();
        Signal("guest-ready-for-pier-crossing");
        Thing? pier = null;
        await Until(() => (pier = world.Nearest(ThingKind.Pier, world.Player)) is { PierStage: PierStage.Open } &&
            world.Player.DistanceTo(pier.ToWorld(new Vector2(.05f, PierSite.MainDeck.Position.Y)) -
                PierSite.Seaward(pier) * .25f) < .04f, "the guest on the sand just before the Pier lip", 20);
        await Holding(Key.S, () => Until(() => world.Me.SurfaceCrossing.Crossing != null,
            "walking into the Pier lip and starting to climb", 6));
        // Hold the early pose so a dropped packet cannot hide the active crossing from the host's window.
        await KeyStroke(Key.Escape);
        Require(menu.Visible, "Escape should pause the guest's climb while the host keeps receiving it.");
        await Signaled("host-saw-pier-crossing");
        await KeyStroke(Key.Escape);
        await Until(() => world.Me.SurfaceCrossing.Crossing == null && PierSite.Height(pier!, world.Player) == PierSite.DeckHeight,
            "finishing the climb with no movement key held", 8);
    }
}
