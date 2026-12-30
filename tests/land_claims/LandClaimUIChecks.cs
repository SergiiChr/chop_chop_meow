using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunLandClaimUIChecks() {
        await TestClean(CheckFirstBadlandsBuildRevealsTheFogAwareLandOwnershipMap);
        await TestClean(CheckTheMapCanBeMovedAndKeepAClaimSelected);
    }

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
        // The stamp lasts under half a second, so the check watches for it from before the click.
        var stamped = Until(() => badge.IsVisibleInTree() && badge.Scale != Vector2.One && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "the refused Badlands build stamping in Land ownership and revealing Private property", 3);
        await Click(view.Screen(at, BadlandsTerrain.Height(at)));
        await stamped;
        await Until(() => badge.Scale.IsEqualApprox(Vector2.One) && Mathf.IsZeroApprox(badge.RotationDegrees) && Mathf.IsEqualApprox(badge.Modulate.A, 1),
            "the Land ownership badge settling into its normal size", 2);
        Require(world.Backpack["wood"] == wood, "The blocked plan must leave the player's wood alone.");
        Drop(Hosted, "wood", added);

        await Click(badge);
        Require(landOwnership.Visible && kit.Paused, "The Land ownership toolbar button must open a full-screen map and hold movement.");
        var chart = (LandOwnershipChart)landOwnership.FindChild("land_ownership_chart", true, false)!;
        await Hover(chart.GetGlobalTransformWithCanvas() * chart.Project(at));
        Require(HasLabel(landOwnership, "Owner · State property") && HasLabel(landOwnership, "Price · 5,000 coins"),
            "an explored Badlands claim should show its owner and its price");
        var buy = (Button)landOwnership.FindChild("buy_land_claim", true, false)!;
        Require(!buy.IsVisibleInTree(), "pointing to a claim should leave Buy claim hidden until the player selects it");
        await Click((Button)landOwnership.FindChild("land_ownership_whole", true, false)!);
        var fog = chart.GetGlobalTransformWithCanvas() * chart.Project(BadlandsTerrain.Point(18, 150));
        await Hover(fog);
        Require(!HasLabel(landOwnership, "Owner · State property") && !HasLabel(landOwnership, "Price · 5,000 coins"),
            "hovering over unexplored ground should hide the claim's details");
        await Hover(chart.GetGlobalTransformWithCanvas() * chart.Project(Terrain.Spawn));
        Require(HasLabel(landOwnership, "Owner · Your land"), "The map should show the Valley claim as Your land.");
        var point = chart.GetGlobalTransformWithCanvas() * chart.Project(at);
        await Hover(point);
        await Click(point);
        Require(buy.IsVisibleInTree() && buy.Disabled, "Buy claim should be disabled when the selected claim costs more than the available coins");
        await Hover(fog);
        Require(buy.IsVisibleInTree(), "pointing to fog should keep the selected claim's offer open");
        await Click(fog);
        Require(!buy.IsVisibleInTree(), "selecting fog should clear the purchase offer");
        await KeyStroke(Key.Escape);
        Require(!landOwnership.Visible, "Escape should close Land ownership.");
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    private async Task CheckTheMapCanBeMovedAndKeepAClaimSelected() {
        await Click((Button)hotbar.FindChild("land_ownership", true, false)!);
        var chart = (LandOwnershipChart)landOwnership.FindChild("land_ownership_chart", true, false)!;
        var playerPoint = chart.Project(world.Player);
        var nearby = world.Player + Vector2.Right * 10;
        float separation = chart.Project(nearby).DistanceTo(playerPoint);
        await Click((Button)landOwnership.FindChild("land_ownership_zoom_in", true, false)!);
        Require(chart.Project(nearby).DistanceTo(playerPoint) > separation,
            "zooming in on the map should spread surface points farther apart");

        var start = WindowPoint(chart, playerPoint);
        var end = WindowPoint(chart, playerPoint + new Vector2(60, 36));
        await LetGo(await HoldOver(start, end));
        Require(chart.Project(world.Player).DistanceTo(playerPoint) > 40,
            "dragging the map should move the player's marker across the screen");
        await Click((Button)landOwnership.FindChild("land_ownership_center", true, false)!);
        Require(chart.Project(world.Player).IsEqualApprox(playerPoint), "Center on me should return the map to the player.");

        var valley = chart.GetGlobalTransformWithCanvas() * chart.Project(Terrain.Spawn);
        await Hover(valley);
        await Click(valley);
        var fog = chart.GetGlobalTransformWithCanvas() * chart.Project(Terrain.Spawn + Vector2.Right * 53);
        await Hover(fog);
        Require(HasLabel(landOwnership, "Owner · Your land"), "Selecting an explored claim should keep its details open.");
        await Click(fog);
        Require(!HasLabel(landOwnership, "Owner · Your land"), "Selecting unexplored ground should clear the current details.");
        await KeyStroke(Key.Escape);
        Require(!landOwnership.Visible, "Escape should close the map after moving it.");
    }
}
