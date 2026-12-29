using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class GeologicalSurveyChecks {
    internal static void Run(GameData data) {
        Test(CheckSurveyOrdersKeepTheirCoinsUntilDeliveryIsAvailable, data);
        var delivery = GameData.Create(geologicalSurveyDeliveryAvailable: true);
        Test(CheckAnUnownedSurveyZoneCanBeOrderedUsingTheBankFirst, delivery);
        Test(CheckAReportPublishesTheMinesInItsZoneAndSurvivesReload, delivery);
    }

    private static void CheckSurveyOrdersKeepTheirCoinsUntilDeliveryIsAvailable(GameData data) {
        var world = EmptyWorld(data);
        var bank = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(2, 2));
        SetCoins(world, 130);
        Require(world.Transfer(world.Backpack, bank.Wages!, Inventory.Coins, 60) == 60, "the bank needs 60 coins");
        var point = BadlandsTerrain.Point(9, 35);
        world.Player = point;
        world.Look();
        Require(world.Explored(point.Round()) && world.GeologicalSurveys.Price == 100, "the regular game should know the 100-coin price on explored land");
        Require(!world.GeologicalSurveys.Order(point, 100) && world.GeologicalSurveys.Pending == null
            && world.WageCoins == 60 && world.Coins == 70, "without a visit to deliver the report, the survey must leave both balances intact");
    }

    private static void CheckAnUnownedSurveyZoneCanBeOrderedUsingTheBankFirst(GameData data) {
        var world = EmptyWorld(data);
        var point = BadlandsTerrain.Point(9, 35);
        const int fee = 100;
        Require(world.GeologicalSurveys.Price == fee, "the regular geological survey quote must be 100 coins");
        int zone = SurveyZone.At(point)!.Value.Id;
        Require(LandClaims.At(point) is LandClaim claim && !world.LandClaims.Owns(claim), "the survey point must be on State property");
        var bank = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(2, 2));
        SetCoins(world, 55);
        Require(world.Transfer(world.Backpack, bank.Wages!, Inventory.Coins, 40) == 40, "the bank needs 40 coins");
        Require(!world.GeologicalSurveys.Order(point, fee), "unexplored ground cannot be ordered");
        world.Player = point;
        world.Look();
        Require(!world.GeologicalSurveys.Order(point, fee) && world.WageCoins == 40 && world.Coins == 15 && world.GeologicalSurveys.Pending == null,
            "when the bank and backpack cannot cover the order, no coin is spent");
        Give(world, Inventory.Coins, 60);
        Require(!world.GeologicalSurveys.Order(point, fee - 1), "the displayed price must match the authoritative quote");
        Require(world.GeologicalSurveys.Order(point, fee) && world.WageCoins == 0 && world.Coins == 15,
            "ordering State property must take 40 coins from the bank and 60 from the buyer");
        Require(!world.GeologicalSurveys.Order(point, fee) && world.Coins == 15, "a repeated order must not be charged");
        var pending = new GeologicalSurveyOrder(zone, 1, fee);
        Require(world.GeologicalSurveys.Pending == pending && world.GeologicalSurveys.Report(zone).Length == 0, "the paid order must await publication");
        world.Construction.Build(ThingKind.Chest, point.Round());
        var purchase = LandClaims.At(point)!;
        Give(world, Inventory.Coins, purchase.Price);
        Require(world.LandClaims.Buy(purchase.Id, point), "the settlement can buy the claim while its survey is pending");

        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        Require(resumed.LandClaims.Owns(purchase), "the purchased claim must survive reloading alongside its pending survey");
        Require(resumed.GeologicalSurveys.Pending == pending && resumed.Coins == 15, "the paid pending order must survive a reload");
        Require(resumed.GeologicalSurveys.Publish(pending) && resumed.GeologicalSurveys.At(zone) is { Published: true }
            && resumed.GeologicalSurveys.Report(zone).Length == 0, "a published survey can confirm a zone has no mine sites");
    }

    private static void CheckAReportPublishesTheMinesInItsZoneAndSurvivesReload(GameData data) {
        var world = EmptyWorld(data);
        var iron = GeologicalSurveyReview.InlandIronCliff;
        Vector2 point = iron.MineSpot;
        const int fee = 100;
        int zone = SurveyZone.At(point)!.Value.Id;
        world.Player = point + iron.Face * 5;
        world.Look();
        Give(world, Inventory.Coins, fee);
        Require(world.GeologicalSurveys.Order(world.Player, fee), "the player must be able to pay for the Valley zone");
        var visit = world.GeologicalSurveys.Pending!.Value;
        Require(!world.GeologicalSurveys.Publish(visit with { OrderedDay = visit.OrderedDay + 1 }), "publication must match the order");
        Require(world.GeologicalSurveys.Publish(visit) && !world.GeologicalSurveys.Publish(visit) && world.GeologicalSurveys.Pending == null,
            "the visit must publish its pending report exactly once");

        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        var report = resumed.GeologicalSurveys.Report(zone);
        Require(report.Length == 3 && report.All(site => site.Position.X < 107.5f && site.Position.Y < 107.5f),
            "Zone 1 must contain the three inland mine entrances");
        var reserve = report.Single(site => site.Position.IsEqualApprox(point)).Reserve;
        Require(reserve.Count == 2 && reserve["iron_ore"] == 804 && reserve["coal"] == 268,
            "the saved report must give the inland iron mine's measured reserves of iron ore and coal");
        Require(resumed.GeologicalSurveys.Report(SurveyZone.At(Cliff.Of(ThingKind.Iron).MineSpot)!.Value.Id).Length == 0,
            "a published report must leave other zones hidden");
    }
}
