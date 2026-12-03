using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunTunnelUIChecks() => await TestClean(CheckTheGoalGpsGuidesThePlayerToTheUnmarkedTunnel);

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
        RemoveThings(Hosted, thing => thing == site);
        Warp(Hosted, home);
        await Frames();
        // The goal notification is independent of GPS and must not cover a later check.
        goalPopup.SkipKnownGoals();
    }
}
