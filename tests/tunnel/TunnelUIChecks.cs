using System;
using System.Linq;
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
        await TestClean(CheckDaylightShowsBeyondTheLastTunnelRubble);
        await TestClean(CheckTheWorkerLightsTheTunnelUntilLeaving);
        await TestClean(CheckTheRecoveryBoxRestsOnTheBadlandsTunnelFloor);
        await TestClean(CheckWolvesPinAndFeedOnTheBadlandsTunnelFloor);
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
        await WarpAndWait(home);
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

        site!.TunnelStage = TunnelStage.SupplyMaterials;
        Warp(Hosted, TunnelTerrain.At(TunnelTerrain.Length + 3));
        Hosted.Look();
        float originalTurn = view.CameraTurn;
        view.CameraTurn = 135;
        await Until(() => world.Tunnel.Stage == TunnelStage.SupplyMaterials && world.Player.DistanceTo(Hosted.Player) < .2f,
            "standing outside the widened Badlands entrance");
        var rim = TunnelTerrain.At(TunnelTerrain.Length, -2.16f);
        await Until(() => view.Pick(view.Screen(rim, 1.05f))?.Id == site.Id, "the widened Badlands rim showing under the pointer", 3);
        await Click(view.Screen(rim, 1.05f));
        await Until(() => panel.Visible && panel.Selection.Thing == site.Id, "clicking the Badlands rock rim from the front");
        await CloseWithEsc();
        view.CameraTurn = originalTurn;
        RemoveThings(Hosted, thing => thing == site);
        await WarpAndWait(home);
        // The goal notification is independent of GPS and must not cover a later check.
        goalPopup.SkipKnownGoals();
    }

    private async Task CheckTheRecoveryBoxRestsOnTheBadlandsTunnelFloor() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker)
            ?? throw new System.InvalidOperationException("The tunnel site could not be marked.");
        site.TunnelStage = TunnelStage.Complete;
        site.TunnelBlasts = Hosted.Tunnel.SpotCount;
        var at = TunnelTerrain.At(TunnelTerrain.Length - .65f);
        Require(BadlandsTerrain.Contains(at) && BadlandsTerrain.Height(at) > 1, "the bluff must cover the doorway here");
        Warp(Hosted, at - TunnelTerrain.Inward * 1.8f);
        var box = Hosted.RecoveryBox(at);
        box.Inventory.Add("stone", 1);
        await CloseWithEsc();
        await Until(() => world.Player.DistanceTo(Hosted.Player) < .1f && view.PropOf(box.Id) is { Shown: true } prop
            && prop.Root.GlobalPosition.DistanceTo(WorldView.To3(at, TunnelTerrain.Floor)) < .02f,
            "the recovery box on the tunnel floor beneath the Badlands bluff");
        await Click(view.Screen(at, TunnelTerrain.Floor + .35f));
        await Until(() => panel.Visible && panel.Selection.Thing == box.Id, "opening the box where it rests");
        await CloseWithEsc();
        RemoveThings(Hosted, thing => thing == site || thing == box);
        await WarpAndWait(home);
    }

    private async Task CheckWolvesPinAndFeedOnTheBadlandsTunnelFloor() {
        var home = Hosted.Player;
        float health = Hosted.Health;
        var site = Hosted.Add(ThingKind.Tunnel, TunnelProject.Marker);
        site.TunnelStage = TunnelStage.Complete;
        site.TunnelBlasts = Hosted.Tunnel.SpotCount;
        WorldSteps.RunUntilNight(Hosted);
        var at = TunnelTerrain.At(TunnelTerrain.Length - .65f);
        Warp(Hosted, at);
        await Until(() => world.Tunnel.Stage == TunnelStage.Complete && world.Player.DistanceTo(at) < .1f,
            "standing on the tunnel floor under the Badlands bluff");
        var pin = PlaceWolf(Hosted, new Wolf { Pos = at + TunnelTerrain.Inward * .8f, Heading = (-TunnelTerrain.Inward).Angle() });
        Hosted.WolfHunt.Pin(pin);
        var feeder = PlaceWolf(Hosted, new Wolf { Pos = at + TunnelTerrain.Side, Feeding = true });
        WolfModel? Shown(Wolf wolf) => world.Wolves.FirstOrDefault(w => w.Id == wolf.Id) is Wolf seen ? view.ModelOf(seen) : null;
        try {
            await Until(() => view.PlayerAnimation == ActorAction.Mauled && Shown(pin) is { Motion: WolfMotion.Pin }
                && Shown(feeder) is { Motion: WolfMotion.Feed }, "both wolves settling over the fallen player", 3);
            await Seconds(.4);
            var pinned = Shown(pin)!;
            var feeding = Shown(feeder)!;
            var player = view.PlayerRig.Root.Position;
            float floor = Hosted.WalkingHeight(at);
            Require(BadlandsTerrain.Height(at) > floor + 1 && Math.Abs(player.Y - floor) < .3f,
                $"The fallen player should lie on the excavated floor at {floor}, with the rig drawn at {player.Y}.");
            foreach (var wolf in new[] { pinned, feeding }) {
                var place = wolf.Root.Position;
                Require(Hosted.Tunnel.Stands(new Vector2(place.X, place.Z)) && Math.Abs(place.Y - floor) < .03f,
                    $"The {wolf.Motion} wolf should stand on the tunnel floor at {floor}, with its paws drawn at {place}.");
            }
            var bite = pinned.Root.GlobalTransform * pinned.Bite;
            Require(Math.Abs(bite.Y - (floor + .23f)) < .18f, $"The pinning wolf should hold the throat near the floor, with jaws at {bite.Y}.");
        } finally {
            RemoveWolves(Hosted, w => w == pin || w == feeder);
            SetMauled(Hosted, false);
            RemoveThings(Hosted, t => t == site);
            WorldSteps.RunUntilMorning(Hosted);
            SetNeeds(Hosted, health: health);
            await WarpAndWait(home);
        }
    }

    private async Task CheckTheTunnelShowsItsAssignedCrewAndTools() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, TunnelProject.Marker);
        var site = Hosted.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker);
        Require(site != null, "the player can mark the tunnel after finding the Badlands");
        var worker = AddWorker(Hosted, TunnelProject.Marker + Vector2.Down);
        await Until(() => panel.Visible && HasLabel(panel, "1 / 5 · Dig a utility tunnel.") && HasLabel(panel, "Requires a pickaxe.")
            && Named("workers")?.IsVisibleInTree() == true, "the utility tunnel panel");
        Require(panel.FindChild("tunnel_worker_1", true, false) is TextureRect { Modulate: var free } && free == Style.Unready
            && ShowsChild(panel, "tunnel_worker_2") && !ShowsChild(panel, "tunnel_worker_3"),
            "utility digging should show two empty worker slots");
        Require(!HasLabel(panel, "hold the right mouse button") && OnPage("batch_time") is Label { Text: "3 working days" } time
            && OnPage("progress") is ProgressBar { Value: 0 } bar && time.GetGlobalRect().End.Y <= bar.GlobalPosition.Y,
            "the digging page should show its total above an empty progress bar");
        site!.Progress = Hosted.Tunnel.StageSeconds * .25f;
        await Until(() => OnPage("progress") is ProgressBar { Value: .25 }, "a quarter of the digging work shown on the bar");
        await OpenWorkers();
        await Click(Named("job_tunnel_work")!);
        string duty = $"duty_{worker.Id}";
        await Until(() => OnPage(duty) is CheckBox tick && tick.IsVisibleInTree(), "the worker on the tunnel job list");
        await Click(OnPage(duty)!);
        await Until(() => panel.FindChild("tunnel_worker_1", true, false) is TextureRect hat
            && hat.Modulate == Colors.White && hat.TooltipText == worker.Name, "the assigned worker's lit, named hat");
        await Click(OnPage(duty)!);
        await Until(() => panel.FindChild("tunnel_worker_1", true, false) is TextureRect hat
            && hat.Modulate == Style.Unready && hat.TooltipText == "", "the unassigned worker's hat going dim");

        site.TunnelStage = TunnelStage.RigExplosives;
        await Until(() => Named("job_haul") is Button haul && HasLabel(haul, "Haul")
            && HasLabel(panel, "2 / 5 · Lodge charges in marked spots along the tunnel and light the fuse."), "the rigging stage offering Haul");
        site.TunnelStage = TunnelStage.ClearRubble;
        site.TunnelBlasts = Hosted.Tunnel.SpotCount;
        await Until(() => Named("job_tunnel_work") is Button clear && HasLabel(clear, "Clear")
            && HasLabel(panel, "Requires a shovel.") && HasLabel(panel, "Stone needs to be removed.")
            && ShowsChild(panel, "tunnel_worker_5"), "the Clear crew showing five slots and the shovel requirement");
        Require(Named("job_tunnel_work")!.GetParent().GetChildren().OfType<Button>().Count() == 1,
            "the clearing stage must offer one assignment for shovelling and hauling");
        site.TunnelStage = TunnelStage.BuildLining;
        await Until(() => HasLabel(panel, "5 / 5 · Build the tunnel lining.") && HasLabel(panel, "Requires a steel hammer.")
            && ShowsChild(panel, "tunnel_worker_5"), "the lining stage showing five slots and a steel hammer");
        await CloseWithEsc();
        Hosted.Fire(worker);
        RemoveThings(Hosted, thing => thing == site);
        await WarpAndWait(home);
    }

}
