using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunTunnelUIChecks() {
        await TestClean(CheckTheGoalGpsGuidesThePlayerToTheUnmarkedTunnel);
        await TestClean(CheckHoldingAtTheRockFaceFollowsItWithAPickaxe);
        await TestClean(CheckTheTunnelShowsItsAssignedCrewAndTools);
        await TestClean(CheckTheWorkerLightsTheTunnelUntilLeaving);
    }

    private async Task CheckTheGoalGpsGuidesThePlayerToTheUnmarkedTunnel() {
        const string title = "Build a tunnel";
        var home = Hosted.Player;
        await KeyStroke(Key.Escape);
        Require(FindButton(menu, title) == null,
            "the goal log should hide Build a tunnel before the Badlands are found");
        await KeyStroke(Key.Escape);

        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        await Until(() => world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Active,
            "the Badlands revealing Build a tunnel");
        Warp(Hosted, home);
        await Frames();
        await KeyStroke(Key.Escape);
        var goal = FindButton(menu, title);
        Require(goal != null && goal.IsVisibleInTree(),
            "the goal log should offer Build a tunnel after a visit to the Badlands");
        await Click(goal!);
        Require(HasLabel(menu.GoalDetails, "Establish presence in a new area and connect it to your base via a tunnel."),
            "the goal should explain that the tunnel connects a new area to your base");
        var gps = menu.GoalDetails.FindChild("goal_gps", true, false) as Button;
        Require(gps is { Disabled: false } && gps.IsVisibleInTree(), "the unmarked goal should offer a GPS button");
        await Click(gps!);
        Require(!menu.Visible, "starting GPS should close the pause menu");
        var marker = ui.FindChild("tunnel_gps", true, false) as Control;
        await Until(() => marker?.IsVisibleInTree() == true, "the tunnel GPS appearing in the HUD");

        Warp(Hosted, TunnelProject.Marker);
        await Until(() => HasLabel(marker!, "Tunnel site · 0 m"), "the GPS distance reaching zero at the tunnel site");
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker);
        Require(site != null, "the tunnel can be marked where GPS guides the player");
        await Until(() => world.Tunnel.Stage == TunnelStage.UtilityTunnel && marker?.IsVisibleInTree() == false,
            "the GPS ceasing to point at the site once marked");
        await Until(() => panel.Visible && panel.Selection.Thing == site!.Id, "the newly marked tunnel opening its panel");
        await CloseWithEsc();
        await Click(view.Screen(TunnelTerrain.At(0, 4.8f), 1.05f));
        Require(!panel.Visible || panel.Selection.Thing != site!.Id, "the cliff beside the entrance should not select the tunnel");
        await Click(view.Screen(TunnelTerrain.At(.4f, 1.5f), 1.05f));
        await Until(() => panel.Visible && panel.Selection.Thing == site!.Id, "clicking the rock rim opening the tunnel panel");
        await CloseWithEsc();
        RemoveThings(Hosted, thing => thing == site);
        Warp(Hosted, home);
        await Frames();
        // The goal notification is independent of GPS and must not cover a later check.
        goalPopup.SkipKnownGoals();
    }

    private async Task CheckTheTunnelShowsItsAssignedCrewAndTools() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker);
        Require(site != null, "the player can mark the tunnel after finding the Badlands");
        var worker = AddWorker(Hosted, TunnelProject.Marker + Vector2.Down);
        await Until(() => panel.Visible && HasLabel(panel, "Digging utility tunnel. Requires a pickaxe.")
            && Named("job_tunnel_work")?.IsVisibleInTree() == true, "the utility tunnel panel");
        Require(panel.FindChild("tunnel_worker_1", true, false) is TextureRect { Modulate: var free } && free == Style.Unready
            && ShowsChild(panel, "tunnel_worker_2") && !ShowsChild(panel, "tunnel_worker_3"),
            "utility digging should show two empty worker slots");
        await Click(Named("job_tunnel_work")!);
        string duty = $"duty_{worker.Id}";
        await Until(() => OnPage(duty) is CheckBox tick && tick.IsVisibleInTree(), "the worker on the tunnel job list");
        await Click(OnPage(duty)!);
        await Until(() => panel.FindChild("tunnel_worker_1", true, false) is TextureRect hat
            && hat.Modulate == Colors.White && hat.TooltipText == worker.Name, "the assigned worker's lit, named hat");
        await Click(OnPage(duty)!);
        await Until(() => panel.FindChild("tunnel_worker_1", true, false) is TextureRect hat
            && hat.Modulate == Style.Unready && hat.TooltipText == "", "the unassigned worker's hat going dim");

        site!.TunnelStage = TunnelStage.ClearRubble;
        site.TunnelBlasts = Hosted.Tunnel.SpotCount;
        await Until(() => Named("job_tunnel_work") is Button clear && HasLabel(clear, "Clear")
            && ShowsChild(panel, "tunnel_worker_5"), "the Clear crew showing five slots");
        Require(Named("job_tunnel_work")!.GetParent().GetChildCount() == 1,
            "the clearing stage must offer one assignment for shovelling and hauling");
        site.TunnelStage = TunnelStage.BuildLining;
        await Until(() => HasLabel(panel, "Building the lining. Requires a steel hammer.")
            && ShowsChild(panel, "tunnel_worker_5"), "the lining stage showing five slots and a steel hammer");
        await CloseWithEsc();
        Hosted.Fire(worker);
        RemoveThings(Hosted, thing => thing == site);
        Warp(Hosted, home);
        await Frames();
    }

}
