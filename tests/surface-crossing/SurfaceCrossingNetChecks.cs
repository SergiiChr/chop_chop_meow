using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2 NetworkLandingEdge = Terrain.Spawn + new Vector2(9, 14);
    private static Vector2 NetworkLandingStart => NetworkLandingEdge - PlayerControl.KeyDirection(0, -1) * .25f;

    private NetScene SurfaceCrossingNetScene => new("surface-crossing", null,
        async guest => {
            await CheckTheHostSeesTheGuestsPierCrossing(guest);
            await CheckTheHostSeesTheGuestsLandingIntent(guest);
        },
        async () => {
            await CheckTheGuestClimbsOntoThePier();
            await CheckTheGuestChangesLandingIntent();
        });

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
        // The guest's reports move on through the climb until it pauses, so the window waits to catch up with the server's latest.
        await Until(() => world.ReportedCrossings.TryGetValue(guest.Id, out report) && report == guest.ReportedCrossing,
            "the host's window showing the guest's committed crossing as the server last heard it", 20);
        Require(report.Start.DistanceTo(start) < .04f &&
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

    private async Task CheckTheHostSeesTheGuestsLandingIntent(PlayerState guest) {
        await Signaled("guest-ready-for-hand-landing");
        var home = guest.Pos;
        var serverPlatform = new WalkingSurfaceSteps.FlatSurface(NetworkLandingEdge) { Height = 1.60f };
        var observerPlatform = new WalkingSurfaceSteps.FlatSurface(NetworkLandingEdge) { Height = 1.60f };
        Hosted.WalkingSurfaces.Add(serverPlatform);
        world.WalkingSurfaces.Add(observerPlatform);
        try {
            Warp(guest, NetworkLandingStart);
            CrossingRange moving = default;
            // The guest's reports move on through the landing until it pauses, so the window waits to catch up with the server's latest.
            await Until(() => world.ReportedCrossings.TryGetValue(guest.Id, out moving) && moving.MovingOn && moving == guest.ReportedCrossing,
                "the host's window showing the guest's intent to move on from the hand landing as the server last heard it", 20);
            Require(moving.Start.DistanceTo(NetworkLandingStart) < .04f,
                "the host must show the guest's actual landing report while the key is held");
            Signal("host-saw-moving-landing");
            CrossingRange stopping = default;
            await Until(() => world.ReportedCrossings.TryGetValue(guest.Id, out stopping) && !stopping.MovingOn && stopping == guest.ReportedCrossing,
                "the host's window showing the released movement key during the same hand landing as the server last heard it", 20);
            Require(stopping.Start == moving.Start && stopping.End == moving.End,
                "releasing the key must change the reported landing intent without changing the committed crossing");
            Signal("host-saw-stopping-landing");
            await Until(() => !world.ReportedCrossings.ContainsKey(guest.Id), "the report clearing after the hand landing", 20);
        } finally {
            Hosted.WalkingSurfaces.Remove(serverPlatform);
            world.WalkingSurfaces.Remove(observerPlatform);
            Warp(guest, home);
        }
    }

    private async Task CheckTheGuestChangesLandingIntent() {
        var platform = new WalkingSurfaceSteps.FlatSurface(NetworkLandingEdge) { Height = 1.60f };
        world.WalkingSurfaces.Add(platform);
        try {
            Signal("guest-ready-for-hand-landing");
            await Until(() => world.Player.DistanceTo(NetworkLandingStart) < .04f, "the guest on the tall landing fixture", 20);
            // The guest's pause menu holds the pose while the other player keeps the server running.
            await Holding(Key.W, async () => {
                await Until(() => world.Me.SurfaceCrossing is { Crossing: { Tier: SurfaceCrossingTier.HandLanding }, MovingOn: true },
                    "the guest committing to the drop with the movement key held", 6);
                await KeyStroke(Key.Escape);
            });
            Require(menu.Visible, "The guest must pause the landing while the host receives the held movement.");
            await Signaled("host-saw-moving-landing");
            await KeyStroke(Key.Escape);
            await Until(() => world.Me.SurfaceCrossing is { Crossing: { Tier: SurfaceCrossingTier.HandLanding }, MovingOn: false },
                "the guest resuming the committed drop without the key held", 6);
            await KeyStroke(Key.Escape);
            Require(menu.Visible, "The guest must pause the landing again while the host receives the released movement.");
            await Signaled("host-saw-stopping-landing");
            await KeyStroke(Key.Escape);
            await Until(() => world.Me.SurfaceCrossing.Crossing == null, "the guest finishing the hand landing", 8);
        } finally { world.WalkingSurfaces.Remove(platform); }
    }
}
