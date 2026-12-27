using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private bool PlacedClaimChest => world.ThingsOf(ThingKind.Chest).Any(chest => chest.Pos == ClaimChest);

    private void RequirePurchasedClaimInWindow() {
        Require(world.LandClaims.Owns(PurchasedClaim) && PlacedClaimChest,
            "after a rejoin the guest must still see the claim as settlement property and the host's chest on it");
    }

    private async Task PlaceChestOnClaim() {
        await KeyStroke(Key.B);
        await DoubleClick("build_chest");
        await Click(view.Screen(ClaimChest, BadlandsTerrain.Height(ClaimChest)));
    }

    private async Task SelectClaimInLandOwnership(Vector2 point) {
        var badge = (Button)hotbar.FindChild("land_ownership", true, false)!;
        await Until(() => badge.IsVisibleInTree() && badge.Scale.IsEqualApprox(Vector2.One), "the Land ownership badge settling into place", 3);
        await Click(badge);
        var chart = (LandOwnershipChart)landOwnership.FindChild("land_ownership_chart", true, false)!;
        var onMap = chart.GetGlobalTransformWithCanvas() * chart.Project(point);
        await Hover(onMap);
        Require(HasLabel(landOwnership, "Owner · State property") && HasLabel(landOwnership, "Price · 5,000 coins"),
            "hovering over an explored claim on the map must show its owner and price");
        await Click(onMap);
        var buy = (Button)landOwnership.FindChild("buy_land_claim", true, false)!;
        Require(buy.IsVisibleInTree(), "selecting State property on the map must show Buy claim");
    }
}
