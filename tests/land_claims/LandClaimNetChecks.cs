using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    // Keep the purchase site clear of the boars that use the bend and riverbank.
    private static readonly Vector2 ClaimApproach = BadlandsTerrain.Point(32, 36);
    private static readonly Vector2 ClaimChest = BadlandsTerrain.Point(33, 34).Round();
    private static readonly Vector2 ExploredBeforeJoining = BadlandsTerrain.Point(-44, 28);
    private static readonly LandClaim PurchasedClaim = LandClaims.At(ClaimChest)!;

    private NetScene LandClaimNetScene => new("land-claims", ExploreBeforeGuestJoins, HostBuildsOnTheGuestsPurchasedClaim, GuestBuysTheClaimAfterARefusedBuild);

    private void ExploreBeforeGuestJoins() {
        var home = Hosted.Player;
        Warp(Hosted, ExploredBeforeJoining);
        Hosted.Look();
        Warp(Hosted, home);
    }

    private async Task HostBuildsOnTheGuestsPurchasedClaim(PlayerState guest) {
        var guestHome = guest.Pos;
        var hostHome = world.Player;
        int guestWood = Give(guest, "wood", 8);
        int wood = guest.Backpack["wood"];
        var bank = Hosted.Add(ThingKind.Signpost, WorldSteps.ByTheSea);
        bank.Wages!.Add(Inventory.Coins, 4_000);
        Give(guest, Inventory.Coins, 1_200);
        int guestCoins = guest.Backpack[Inventory.Coins];
        int hostCoins = world.Coins;
        Warp(guest, ClaimApproach);
        await Until(() => Hosted.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active, "the server recording the guest's refused build");
        await Until(() => world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active, "the host's window showing the shared unlocks");
        Require(guest.Backpack["wood"] == wood && !Hosted.ThingsOf(ThingKind.Chest).Any(chest => chest.Pos == ClaimChest),
            "the server must refuse the guest's chest without spending any of their wood");
        Signal("land-claims-host-saw-refusal");
        await Signaled("land-claims-guest-bought");
        Require(Hosted.LandClaims.Owns(PurchasedClaim) && bank.Wages[Inventory.Coins] == 0 && guest.Backpack[Inventory.Coins] == guestCoins - 1_000,
            "the server must give the claim to the settlement and charge the bank and guest 5,000 coins in total");
        await Until(() => world.LandClaims.Owns(PurchasedClaim), "the host's window receiving the claim the guest bought");
        Require(world.Coins == hostCoins, "the host's backpack must stay out of the guest's purchase");
        Drop(guest, "wood", guestWood);
        Warp(guest, guestHome);
        int hostWood = Hosted.Backpack["wood"];
        Give(Hosted, "wood", 8);
        await WarpAndWait(ClaimApproach);
        await Until(() => world.Backpack["wood"] == hostWood + 8, "the host's window receiving the wood for the chest");
        await CloseWithEsc();
        await PlaceChestOnClaim();
        await Until(() => PlacedClaimChest, "the host placing a chest on the claim purchased by the guest");
        await CloseWithEsc();
        await WarpAndWait(hostHome);
        Signal("land-claims-returned", guest.Warp.ToString());
    }

    private async Task GuestBuysTheClaimAfterARefusedBuild() {
        Require(world.Explored(ExploredBeforeJoining), "a guest should receive Badlands fog uncovered before they joined");
        await CloseWithEsc();
        await Until(() => world.Player.IsEqualApprox(ClaimApproach), "the guest standing in the Badlands");
        await PlaceChestOnClaim();
        await Until(() => world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "the guest receiving the land claim unlocks from the server");
        await CloseWithEsc();
        await Signaled("land-claims-host-saw-refusal");
        int coins = world.Coins;
        await SelectClaimInLandOwnership(ClaimChest);
        await Click((Button)landOwnership.FindChild("buy_land_claim", true, false)!);
        await Until(() => HasLabel(landOwnership, "Owner · Your land") && world.Coins == coins - 1_000 && world.WageCoins == 0,
            "the guest's map showing the purchase and the bank paying before the backpack");
        await KeyStroke(Key.Escape);
        Require(!landOwnership.Visible, "the guest must be able to close Land ownership after buying the claim");
        Signal("land-claims-guest-bought");
        int returnWarp = int.Parse(await Signaled("land-claims-returned"));
        await Until(() => world.Me.Warp == returnWarp, "the guest seeing their return from the Badlands", 5);
        await Until(() => PlacedClaimChest, "the guest receiving the chest placed on the purchased claim");
    }
}
