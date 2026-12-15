using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private Task RunLandClaimUIChecks() => TestClean(CheckFirstBadlandsBuildRevealsTheFogAwareLandOwnershipMap);

    private async Task CheckFirstBadlandsBuildRevealsTheFogAwareLandOwnershipMap() {
        var home = world.Player;
        var badge = (Button)hotbar.FindChild("land_ownership", true, false)!;
        Require(!badge.IsVisibleInTree(), "Land ownership must be hidden before the first Badlands build attempt.");
        var approach = BadlandsTerrain.Point(9, 35);
        await WarpAndWait(approach);
        Require(!badge.IsVisibleInTree(), "Exploring the Badlands should leave Land ownership hidden.");
        int added = Give(Hosted, "wood", 8);
        int wood = Hosted.Backpack["wood"];
        var at = BadlandsTerrain.Point(10, 33).Round();
        await KeyStroke(Key.B);
        await DoubleClick("build_chest");
        await Click(view.Screen(at, BadlandsTerrain.Height(at)));
        await Until(() => badge.IsVisibleInTree() && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "the refused Badlands build revealing Land ownership and Private property", 3);
        Require(world.Backpack["wood"] == wood, "The blocked plan must leave the player's wood alone.");
        Drop(Hosted, "wood", added);

        await Click(badge);
        Require(landOwnership.Visible && kit.Paused, "The Land ownership toolbar button must open a full-screen map and hold movement.");
        var chart = (LandOwnershipChart)landOwnership.FindChild("land_ownership_chart", true, false)!;
        var point = chart.GetGlobalTransformWithCanvas() * chart.Project(at);
        await Hover(point);
        Require(HasLabel(landOwnership, "Owner · State property") && HasLabel(landOwnership, "Price · 5,000 coins"),
            "an explored Badlands claim should show its owner and its price");
        var buy = (Button)landOwnership.FindChild("buy_land_claim", true, false)!;
        Require(!buy.IsVisibleInTree(), "hovering alone must not pick a claim to buy");
        await Click(point);
        Require(buy.IsVisibleInTree() && buy.Disabled, "a selected claim must show Buy claim disabled when both balances are too low");
        await Hover(chart.GetGlobalTransformWithCanvas() * chart.Project(BadlandsTerrain.Point(18, 150)));
        Require(!HasLabel(landOwnership, "Owner · State property") && !HasLabel(landOwnership, "Price · 5,000 coins") && !buy.IsVisibleInTree(),
            "hovering over unexplored ground should hide the claim's details and Buy claim");
        await Hover(chart.GetGlobalTransformWithCanvas() * chart.Project(Terrain.Spawn));
        Require(HasLabel(landOwnership, "Owner · Your land"), "The map should show the Valley claim as Your land.");
        await KeyStroke(Key.Escape);
        Require(!landOwnership.Visible, "Escape should close Land ownership.");
        await CloseWithEsc();
        await WarpAndWait(home);
    }
}
