using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene GeologicalSurveyNetScene => new("geological-survey", StageGeologicalSurveyMap, HostPublishesTheGuestsSurvey, GuestReadsTheGeologicalSurvey);

    private void StageGeologicalSurveyMap() {
        var home = Hosted.Player;
        var iron = GeologicalSurveyReview.InlandIronCliff;
        Warp(Hosted, iron.MineSpot + iron.Face * 5);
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
        const int fee = 100;
        int original = Drop(guest, Inventory.Coins);
        int paid = fee - (int)System.Math.Min(Hosted.SpendableBankCoins, fee);
        Require(paid > 0, "the bank should need coins from the guest for this survey check");
        Signal("geological-survey-ready");
        await Signaled("geological-survey-insufficient-coins");
        Give(guest, Inventory.Coins, fee);
        var order = await Until(() => Hosted.GeologicalSurveys.Pending, pending => pending != null, "the guest's paid survey reaching the server", 10);
        Require(order!.Value.Paid == fee && guest.Backpack[Inventory.Coins] == fee - paid, "the server must charge the buyer's quote once");
        await Signaled("geological-survey-pending");
        var guestHome = guest.Pos;
        var cabin = Hosted.Things.Single(thing => thing.Kind == ThingKind.Hut);
        Warp(guest, NetHut + Vector2.Down * 3);
        Signal("geological-survey-at-cabin", guest.Warp.ToString());
        await Until(() => Hosted.GeologicalSurveys.Visit.OfferedCabin == cabin.Id, "the guest's cabin offer reaching the server");
        SkipClock(Hosted, Hosted.Day * Hosted.Data.DaySeconds - Hosted.Time);
        Hosted.Tick(0);
        Require(Hosted.GeologicalSurveys.Visit.Cabin == cabin.Id, "the geologist should take the guest's offered cabin at dawn");
        await Signaled("geological-survey-arrived");
        Warp(guest, guestHome);
        Signal("geological-survey-returned", guest.Warp.ToString());
        SkipClock(Hosted, Hosted.Day * Hosted.Data.DaySeconds - Hosted.Time);
        Hosted.Tick(0);
        await Until(() => world.GeologicalSurveys.At(order.Value.ZoneId) is { Published: true }, "the host window receiving the report");
        await Signaled("geological-survey-report");
        Drop(guest, Inventory.Coins, fee - paid);
        Give(guest, Inventory.Coins, original);
    }

    private async Task GuestReadsTheGeologicalSurvey() {
        await CloseWithEsc();
        await Signaled("geological-survey-ready");
        await Until(() => world.Coins == 0, "the guest seeing the survey fixture's empty backpack", 5);
        var map = (Button)hotbar.FindChild("land_ownership", true, false)!;
        await Until(map.IsVisibleInTree, "Land ownership becoming available to the guest", 5);
        await Click(map);
        await Click((Control)landOwnership.FindChild("land_ownership_whole", true, false)!);
        await Click((Control)landOwnership.FindChild("geological_survey", true, false)!);
        var chart = (LandOwnershipChart)landOwnership.FindChild("land_ownership_chart", true, false)!;
        var iron = GeologicalSurveyReview.InlandIronCliff;
        var point = iron.MineSpot + iron.Face * 5;
        await Click(chart.GetGlobalTransformWithCanvas() * chart.Project(point));
        var order = (Button)landOwnership.FindChild("order_geological_survey", true, false)!;
        Require(order.Text == "Order survey · 100 coins", "the map must offer the regular 100-coin quote");
        Require(order.IsVisibleInTree() && order.Disabled && HasLabel(landOwnership, "There are not enough coins in the bank and your backpack."),
            "the map must show why the guest cannot afford a survey");
        Signal("geological-survey-insufficient-coins");
        await Until(() => !order.Disabled, "the quote becoming payable once the guest receives the coins", 5);
        await Click(order);
        await Until(() => HasLabel(landOwnership, "The geologist arrives on day"), "the guest seeing their pending order");
        Signal("geological-survey-pending");
        await KeyStroke(Key.Escape);
        int atCabin = int.Parse(await Signaled("geological-survey-at-cabin"));
        await Until(() => world.Me.Warp == atCabin, "the guest standing near the cabin");
        var cabin = world.Things.Single(thing => thing.Kind == ThingKind.Hut);
        await ClickOn(cabin);
        await Click("offer_geologist_cabin");
        await Until(() => world.GeologicalSurveys.Visit.Cabin == cabin.Id
            && HasLabel(panel, "The geologist is staying here."), "the guest seeing the geologist in the offered cabin");
        Signal("geological-survey-arrived");
        int returnWarp = int.Parse(await Signaled("geological-survey-returned"));
        await Until(() => world.Me.Warp == returnWarp, "the guest seeing their return from the survey visit");
        await CloseWithEsc();
        await Click(map);
        await Click((Control)landOwnership.FindChild("land_ownership_whole", true, false)!);
        await Click((Control)landOwnership.FindChild("geological_survey", true, false)!);
        await Click(chart.GetGlobalTransformWithCanvas() * chart.Project(point));
        await Until(() => HasLabel(landOwnership, "Report ready. Maximum recoverable ore at each mine site.")
            && HasLabel(landOwnership, "Iron ore · 804") && HasLabel(landOwnership, "Coal · 268"), "the guest seeing the published reserve");
        Require(world.GeologicalSurveys.Visit.Geologist == null, "the geologist must leave the guest's view when the report is published");
        await KeyStroke(Key.Escape);
        Require(!landOwnership.Visible, "Escape should close the geological survey map");
        Signal("geological-survey-report");
    }

    private NetScene GeologistChaseNetScene => new("geologist chase", null, HostStartsGeologistChase, GuestSeesGeologistChase);

    private async Task HostStartsGeologistChase(PlayerState guest) {
        var at = BadlandsTerrain.Point(9, 35);
        var home = Hosted.Player;
        Warp(Hosted, at);
        Hosted.Look();
        int fee = Hosted.GeologicalSurveys.Price;
        Give(Hosted, Inventory.Coins, fee);
        Require(Hosted.GeologicalSurveys.Order(at, fee), "the host should be able to order another zone");
        Warp(Hosted, home);
        SkipClock(Hosted, (Hosted.Day + Hosted.Data.DuskStarts + .01f) * Hosted.Data.DaySeconds - Hosted.Time);
        ShutDens(Hosted);
        Hosted.Tick(0);
        var visitor = Hosted.GeologicalSurveys.Outside!;
        // The observers are beside the tent, so the wolf must have given up on each before it can hunt the visitor.
        var wolf = PatrolWolf(Hosted, new Wolf { Pos = visitor.Pos + Vector2.Right * 5, Heading = Mathf.Pi });
        foreach (var observer in Hosted.Players) wolf.Shunned.Add(observer.Id);
        await Signaled("guest-saw-geologist-run");
        RemoveWolves(Hosted, w => w == wolf);
    }

    private async Task GuestSeesGeologistChase() {
        await Until(() => world.GeologicalSurveys.Visit.Escape is { Running: true }
            && world.Wolves.Any(w => w.Mode == WolfMode.Geologist), "the guest seeing the geologist flee a pursuing wolf");
        var tent = world.GeologicalSurveys.Tent;
        var from = world.GeologicalSurveys.Outside!.Pos;
        await Until(() => world.GeologicalSurveys.Outside!.Pos.DistanceTo(from) > .5f, "the visitor running on the guest");
        Require(world.GeologicalSurveys.Tent == tent, "the moving geologist must leave the tent in place");
        Signal("guest-saw-geologist-run");
        await Until(() => world.GeologicalSurveys.Visit.Escape is not { Running: true }, "the guest seeing the chase end");
    }
}
