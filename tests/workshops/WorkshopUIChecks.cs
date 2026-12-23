using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunWorkshopUIChecks() {
        await TestClean(CheckWorkshopShowsOneProcessFromChassisToCheckout);
    }

    private async Task CheckWorkshopShowsOneProcessFromChassisToCheckout() {
        using var project = WorkshopSteps.RegisterReviewProject(Hosted.Data, WorkshopReview.Cart);
        var home = Hosted.Player;
        var workshop = Hosted.Add(ThingKind.Workshop, home.Round() + new Vector2(1, 0));
        await WarpAndWait(workshop.ToWorld(WorkshopReview.Cart.WorkStand));
        WorkshopSteps.Deliver(Hosted, workshop, "steel_parts", 4);
        WorkshopSteps.Deliver(Hosted, workshop, "steel_sheet", 2);
        Require(Hosted.Workshops.Start(workshop, WorkshopSteps.Project), "the mine cart should reserve the bay");
        await ClickOn(workshop);
        await Until(() => HasLabel(panel, "Assembly bay") && Named("craft_mine_cart") is ItemSlot && HasLabel(panel, "Mine cart") && HasLabel(panel, "1 / 3 · Assemble the chassis"),
            "the Workshop recipe card and first numbered stage", 3);
        Require(ShowsChild(panel, "supply_steel_parts") && ShowsChild(panel, "supply_steel_sheet") &&
            ShowsChild(panel, "output_mine_cart") && HasLabel(panel, "0.04 working days") && HasLabel(panel, "Receiving shelf"),
            "the cart should show both materials, its total time and one output above the receiving shelf");
        Require(Hosted.Workshops.Work(workshop, HostedMe, 6), "the builder should finish the chassis");
        await Until(() => HasLabel(panel, "2 / 3 · Fit the hopper") && OnPage("progress") is ProgressBar { Value: > .33 and < .35 },
            "the hopper starting with six of the full 17.5 seconds complete", 3);
        var crate = Hosted.Add(ThingKind.Crate, workshop.ToWorld(WorkshopSite.Checkout));
        Require(Hosted.Workshops.Work(workshop, HostedMe, 6), "the builder should finish the hopper");
        await Until(() => HasLabel(panel, "Clear the Workshop’s exit.") && OnPage("progress") is ProgressBar { Value: > .68 and < .70 },
            "the blocked checkout keeping both completed stages on the same bar", 3);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == workshop || t == crate);
        await WarpAndWait(home);
    }
}
