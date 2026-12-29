using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The settlement's paid survey orders and the reports a successful visit publishes on its map.</summary>
public sealed class GeologicalSurveys(World world) {
    internal const string InsufficientCoins = "There are not enough coins in the bank and your backpack.";
    internal const string NoDelivery = "Survey delivery is unavailable.";
    public int Price => world.Data.GeologicalSurveyPrice;
    public bool DeliveryAvailable => world.Data.GeologicalSurveyDeliveryAvailable;

    public GeologicalSurveyOrder? Pending {
        get {
            foreach (var order in world.S.GeologicalSurveyOrders) if (!order.Published) return order;
            return null;
        }
    }

    public GeologicalSurveyOrder? At(int zoneId) {
        foreach (var order in world.S.GeologicalSurveyOrders) if (order.ZoneId == zoneId) return order;
        return null;
    }

    /// <summary>Orders the zone under an explored point, spending the confirmed price only when the order can be placed.</summary>
    public bool Order(Vector2 point, int price) {
        if (world.Busy()) return false;
        if (world.Forwarded(Verb.OrderSurvey, count: price, at: point)) return false;
        if (!DeliveryAvailable) { world.Say(NoDelivery); return false; }
        if (SurveyZone.At(point) is not SurveyZone zone || !world.Explored(point.Round())) {
            world.Say("Choose a survey zone on explored ground.");
            return false;
        }
        int fee = Price;
        if (price != fee) { world.Say("The geological survey price has changed."); return false; }
        if (At(zone.Id) is { Published: true }) { world.Say("This zone already has a geological survey report."); return false; }
        if (Pending != null) { world.Say("A geological survey is already pending."); return false; }
        if (!world.PayFromBankAndBackpack(fee)) { world.Say(InsufficientCoins); return false; }
        world.S.GeologicalSurveyOrders.Add(new GeologicalSurveyOrder(zone.Id, world.Day, fee));
        world.Say("Geological survey ordered.");
        return true;
    }

    /// <summary>Publishes the matching paid survey after a successful visit, once. Only the server can publish it.</summary>
    public bool Publish(GeologicalSurveyOrder visit) {
        if (world.Remote || visit.Published) return false;
        int index = world.S.GeologicalSurveyOrders.IndexOf(visit);
        if (index < 0) return false;
        world.S.GeologicalSurveyOrders[index] = visit with { Published = true };
        world.SayToAll("A geological survey report is ready.");
        return true;
    }

    /// <summary>The mine entrances and their full recoverable reserves, visible only after publication.</summary>
    public SurveySite[] Report(int zoneId) {
        if (At(zoneId) is not { Published: true }) return [];
        var sites = new List<SurveySite>();
        foreach (var cliff in Cliff.All)
            if (SurveyZone.At(cliff.MineSpot) is SurveyZone zone && zone.Id == zoneId)
                sites.Add(new SurveySite(cliff.MineSpot, MineOre.MaximumRecoverableAt(world, cliff)));
        return sites.ToArray();
    }

    internal static bool Valid(List<GeologicalSurveyOrder>? orders, int day) {
        if (orders == null || orders.Count > LandClaims.All.Length * SurveyZone.PerClaim) return false;
        var seen = new HashSet<int>();
        bool pending = false;
        foreach (var order in orders) {
            if (SurveyZone.Find(order.ZoneId) == null || !seen.Add(order.ZoneId) || order.Paid <= 0
                || order.OrderedDay < 1 || order.OrderedDay > day || pending && !order.Published) return false;
            pending |= !order.Published;
        }
        return true;
    }
}
