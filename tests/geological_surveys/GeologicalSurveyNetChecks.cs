using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene GeologicalSurveyNetScene => new("geological-survey", StageGeologicalSurveyMap, HostPublishesTheGuestsSurvey, GuestReadsTheGeologicalSurvey);

    private void StageGeologicalSurveyMap() {
        var home = Hosted.Player;
        Warp(Hosted, GeologicalSurveyReview.Site.MineSpot + GeologicalSurveyReview.Site.Face * 5);
        Hosted.Look();
        Warp(Hosted, home);
    }

    private async Task HostPublishesTheGuestsSurvey(PlayerState guest) {
        if (!Hosted.LandClaims.MapRevealed) {
            var home = Hosted.Player;
            Hosted.Player = BadlandsTerrain.Point(9, 35);
            Hosted.Construction.Build(ThingKind.Chest, BadlandsTerrain.Point(10, 33).Round());
            Hosted.Player = home;
        }
        int fee = GeologicalSurveyReview.SamplePrice;
        int original = guest.Backpack[Inventory.Coins];
        int paid = fee - System.Math.Min(Hosted.WageCoins, fee);
        Give(guest, Inventory.Coins, fee);
        var order = await Until(() => Hosted.GeologicalSurveys.Pending, pending => pending != null, "the guest's paid survey reaching the server", 10);
        Require(order!.Value.Paid == fee && guest.Backpack[Inventory.Coins] == original + fee - paid, "the server must charge the buyer's quote once");
        await Signaled("geological-survey-pending");
        Require(Hosted.GeologicalSurveys.Publish(order.Value), "the staged successful visit must publish the pending report");
        await Until(() => world.GeologicalSurveys.At(order.Value.ZoneId) is { Published: true }, "the host window receiving the report");
        await Signaled("geological-survey-report");
        Drop(guest, Inventory.Coins, fee - paid);
    }

    private async Task GuestReadsTheGeologicalSurvey() {
        await CloseWithEsc();
        int fee = GeologicalSurveyReview.SamplePrice;
        await Until(() => world.Backpack[Inventory.Coins] >= fee, "the guest receiving the coins for the survey");
        var map = (Button)hotbar.FindChild("land_ownership", true, false)!;
        await Until(map.IsVisibleInTree, "Land ownership becoming available to the guest", 5);
        await Click(map);
        await Click((Control)landOwnership.FindChild("geological_survey", true, false)!);
        var chart = (LandOwnershipChart)landOwnership.FindChild("land_ownership_chart", true, false)!;
        var point = GeologicalSurveyReview.Site.MineSpot + GeologicalSurveyReview.Site.Face * 5;
        await Click(chart.GetGlobalTransformWithCanvas() * chart.Project(point));
        await Click((Control)landOwnership.FindChild("order_geological_survey", true, false)!);
        await Until(() => HasLabel(landOwnership, "Survey ordered. Report pending."), "the guest seeing their pending order");
        Signal("geological-survey-pending");
        await Until(() => HasLabel(landOwnership, "Report ready. Maximum recoverable ore at each mine site.")
            && HasLabel(landOwnership, "Iron ore · 804") && HasLabel(landOwnership, "Coal · 268"), "the guest seeing the published reserve");
        await KeyStroke(Key.Escape);
        Require(!landOwnership.Visible, "Escape should close the geological survey map");
        Signal("geological-survey-report");
    }
}
