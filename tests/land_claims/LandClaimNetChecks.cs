using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2 ClaimApproach = BadlandsTerrain.Point(9, 35);
    private static readonly Vector2 ClaimChest = BadlandsTerrain.Point(10, 33).Round();
    private static readonly Vector2 ExploredBeforeJoining = BadlandsTerrain.Point(-44, 28);

    private NetScene LandClaimNetScene => new("land-claims", ExploreBeforeGuestJoins, HostSeesTheGuestsRefusedBuild, GuestAttemptsAChestOnStateProperty);

    private void ExploreBeforeGuestJoins() {
        var home = Hosted.Player;
        Warp(Hosted, ExploredBeforeJoining);
        Hosted.Look();
        Warp(Hosted, home);
    }

    private async Task HostSeesTheGuestsRefusedBuild(PlayerState guest) {
        var home = guest.Pos;
        int added = Give(guest, "wood", 8);
        int wood = guest.Backpack["wood"];
        Warp(guest, ClaimApproach);
        await Until(() => Hosted.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active, "the server recording the guest's refused build");
        await Until(() => world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active, "the host's window showing the shared unlocks");
        Require(guest.Backpack["wood"] == wood && !Hosted.ThingsOf(ThingKind.Chest).Any(chest => chest.Pos == ClaimChest),
            "the server must refuse the guest's chest without spending any of their wood");
        await Signaled("land-claims-guest-saw-unlocks");
        Drop(guest, "wood", added);
        Warp(guest, home);
        Signal("land-claims-returned", guest.Warp.ToString());
    }

    private async Task GuestAttemptsAChestOnStateProperty() {
        Require(world.Explored(ExploredBeforeJoining), "a guest should receive Badlands fog uncovered before they joined");
        await CloseWithEsc();
        await Until(() => world.Player.IsEqualApprox(ClaimApproach), "the guest standing in the Badlands");
        await KeyStroke(Key.B);
        await DoubleClick("build_chest");
        await Click(view.Screen(ClaimChest, BadlandsTerrain.Height(ClaimChest)));
        await Until(() => world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "the guest receiving the land claim unlocks from the server");
        await CloseWithEsc();
        Signal("land-claims-guest-saw-unlocks");
        int returnWarp = int.Parse(await Signaled("land-claims-returned"));
        await Until(() => world.Me.Warp == returnWarp, "the guest seeing their return from the Badlands", 5);
    }
}
