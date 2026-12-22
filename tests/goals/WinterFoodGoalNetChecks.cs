using System;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene WinterFoodGoalNetScene => new("winter-food-goal", null, HostSeesOnlyTheirOwnWinterFood, GuestSeesTheirWinterFoodUpdate);

    private async Task HostSeesOnlyTheirOwnWinterFood(PlayerState guest) {
        SkipClock(Hosted, Math.Max(0, 61 * Hosted.Data.DaySeconds - Hosted.Time));
        Require(Give(Hosted, "canned_jam", 30) == 30 && Give(guest, "canned_meat_stew") == 1, "both players need room for their canned food");
        await Until(() => world is { Season: Season.Autumn, Goals.CannedFoodDays: 30 } && world.Goals.Status(GoalId.WinterFood) == GoalStatus.Completed,
            "the host seeing 30 days of their own food and a completed goal", 5);
        await Signaled("guest-winter-goal-open");
        Require(Give(guest, "canned_jam") == 1, "the guest should have room for one more can");
        await Signaled("guest-ate-winter-food");
        Require(guest.Backpack["canned_jam"] == 0 && world.Goals.CannedFoodDays == 30,
            "the server should remove only the can the guest ate, leaving the host's 30 days intact");
    }

    private async Task GuestSeesTheirWinterFoodUpdate() {
        await CloseWithEsc();
        await Until(() => world is { Season: Season.Autumn, Goals.CannedFoodDays: 1.5 } && world.Goals.Status(GoalId.WinterFood) == GoalStatus.Active,
            "the guest seeing 1.5 days of their own food and an active goal", 5);
        await KeyStroke(Key.Escape);
        await Click(FindButton(menu, "Winter is coming")!);
        Require(menu.GoalDetails.Visible && HasLabel(menu.GoalDetails, "1.5 of 30 days covered"), "the guest should see 1.5 days in the goal details");
        Signal("guest-winter-goal-open");
        await Until(() => HasLabel(menu.GoalDetails, "2.5 of 30 days covered"), "the guest seeing another day appear in the open goal", 5);
        await KeyStroke(Key.Escape); await KeyStroke(Key.Escape);
        await KeyStroke(Key.Tab);
        await DoubleClick(BagCellOf("canned_jam"));
        await Until(() => world.Goals.CannedFoodDays == 1.5, "the guest seeing their supply fall after eating a can", 5);
        await CloseWithEsc();
        Signal("guest-ate-winter-food");
    }
}
