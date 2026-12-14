using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>
    /// The guest joins with a completed goal and an active goal, then receives the active goal's completion from the host.
    /// </summary>
    private NetScene GoalNetScene => new("goals", () => Achieve(Hosted, "campfire", Goals.StairwayToHeavenReview), HostGathersSulfurForTheGoal, GuestSeesOnlyNewGoalProgress);

    private async Task GuestSeesOnlyNewGoalProgress() {
        Require(world.Goals.Status(GoalId.Campfire) == GoalStatus.Completed, "Joining must bring over the host's completed campfire goal.");
        Require(world.Goals.Status(GoalId.StairwayToHeaven) == GoalStatus.Active, "Joining the review fixture must bring over the host's active Stairway to heaven goal.");
        // The scene starts as soon as the guest has joined: longer than the popup's own refresh, so a popup for what
        // joining brought over would have started.
        await Seconds(.5);
        // The guest's window shows no game before it joins, so any popup it started came with joining.
        Require(goalPopup.Shown == 0, $"Joining must pop up none of the goals the game had, not \"{goalPopup.Heading} {goalPopup.Title}\".");
        Signal("stairway-to-heaven-active");
        await Until(() => world.Goals.Status(GoalId.StairwayToHeaven) == GoalStatus.Completed, "the guest seeing Stairway to heaven completed by the host's Sulfur");
    }

    private async Task HostGathersSulfurForTheGoal(PlayerState _) {
        await Signaled("stairway-to-heaven-active");
        var home = Hosted.Player;
        var deposit = Hosted.ThingsOf(ThingKind.SulfurDeposit)[0];
        int stock = deposit.Remaining;
        Hosted.Player = deposit.Pos + Vector2.Right;
        Hosted.Gather(deposit, Hosted.Data.GatherSeconds);
        Hosted.ResetGather();
        Hosted.Player = home;
        Require(deposit.Remaining < stock && Drop(Hosted, SulfurDeposit.Item, stock - deposit.Remaining) == stock - deposit.Remaining,
            "what the host gathered by hand should come from the deposit");
    }
}
