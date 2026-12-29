using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.GeologistVisit;

namespace ChopChopMeow;

/// <summary>The settlement's paid survey orders and the reports a successful visit publishes on its map.</summary>
public sealed class GeologicalSurveys(World world) {
    internal const string InsufficientCoins = "There are not enough coins in the bank and your backpack.";
    public int Price => world.Data.GeologicalSurveyPrice + (Surcharge?.Coins ?? 0);
    public (int Coins, long UntilDay)? Surcharge => Visit.LastFailureDay > 0 && world.Data.GeologicalSurveySurcharge is { } terms
        && world.Day < (long)Visit.LastFailureDay + terms.Days ? (terms.Coins, (long)Visit.LastFailureDay + terms.Days) : null;

    public GeologistVisit Visit => world.S.GeologistVisit;
    internal Worker? Outside => Visit.Cabin == 0 ? Visit.Geologist : null;
    internal Vector2? Tent => Outside?.Pos - Vector2.Down * TentDoor;

    public GeologicalSurveyOrder? Pending {
        get {
            foreach (var order in world.S.GeologicalSurveyOrders) if (!order.Published && !order.Failed) return order;
            return null;
        }
    }

    internal bool HasReport {
        get {
            foreach (var order in world.S.GeologicalSurveyOrders) if (order.Published) return true;
            return false;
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
        if (SurveyZone.At(point) is not SurveyZone zone || !world.Explored(point.Round())) {
            world.Say("Choose a survey zone on explored ground.");
            return false;
        }
        int fee = Price;
        if (price != fee) { world.Say("The geological survey price has changed."); return false; }
        if (At(zone.Id) is { Published: true }) { world.Say("This zone already has a geological survey report."); return false; }
        if (Pending != null) { world.Say("A geological survey is already pending."); return false; }
        if (!world.PayFromBankAndBackpack(fee)) { world.Say(InsufficientCoins); return false; }
        var orders = world.S.GeologicalSurveyOrders;
        int index = orders.FindIndex(order => order.ZoneId == zone.Id);
        var next = new GeologicalSurveyOrder(zone.Id, world.Day, fee);
        if (index < 0) orders.Add(next); else orders[index] = next;
        world.SayToAll($"Geological survey ordered. The geologist arrives on day {(long)world.Day + 1}.");
        return true;
    }

    internal bool CanOffer(Thing cabin) => cabin.Kind == ThingKind.Hut && !cabin.Locked
        && world.Doorways.HasPlace(cabin.Id, null) && world.CanStandDry(Doorways.DoorPoint(cabin));

    /// <summary>Offers a cabin with room to the visiting geologist.</summary>
    public bool OfferCabin(Thing cabin) {
        if (world.Busy() || world.Forwarded(Verb.OfferGeologistCabin, cabin.Id)) return false;
        if (Pending == null || world.Find(cabin.Id) != cabin || !world.Sees(cabin.Pos)
            || Visit.Cabin != 0 || !CanOffer(cabin)) return false;
        if (Visit.Geologist is Worker geologist) Lodge(geologist, cabin);
        else world.S.GeologistVisit = Visit with { OfferedCabin = cabin.Id };
        world.SayToAll("A cabin was offered to the geologist.");
        return true;
    }

    internal void Tick() {
        if (Pending is not GeologicalSurveyOrder order || world.Day <= order.OrderedDay) return;
        if (Visit.Geologist is not Worker geologist) {
            geologist = new Worker { Id = world.S.NextId++, Name = "Geologist" };
            var offered = world.Find(Visit.OfferedCabin);
            if (offered != null && CanOffer(offered)) {
                Lodge(geologist, offered);
                world.SayToAll("The geologist arrived and is staying in the offered cabin.");
            } else {
                Camp(geologist);
                world.SayToAll("The geologist arrived and pitched a tent near the starting camp.");
            }
            return;
        }
        if ((long)world.Day >= (long)order.OrderedDay + 2) Publish(order);
    }

    private void Lodge(Worker geologist, Thing cabin) {
        geologist.Pos = cabin.Pos;
        world.S.GeologistVisit = new(0, cabin.Id, geologist, Visit.LastFailureDay);
    }

    internal void CabinRemoved(int cabin) {
        if (Visit.Cabin == cabin && Visit.Geologist is Worker geologist) Camp(geologist);
        else if (Visit.OfferedCabin == cabin) world.S.GeologistVisit = Visit with { OfferedCabin = 0 };
    }

    private void Camp(Worker geologist) {
        geologist.Pos = Campsite() + Vector2.Down * TentDoor;
        world.S.GeologistVisit = new(0, 0, geologist, Visit.LastFailureDay);
    }

    private Vector2 Campsite() {
        var origin = Terrain.Spawn.Round();
        for (int distance = 3; distance < Terrain.Size; distance++) {
            for (int offset = -distance; offset < distance; offset++) {
                if (Fits(origin + new Vector2(offset, -distance))) return origin + new Vector2(offset, -distance);
                if (Fits(origin + new Vector2(distance, offset))) return origin + new Vector2(distance, offset);
                if (Fits(origin + new Vector2(-offset, distance))) return origin + new Vector2(-offset, distance);
                if (Fits(origin + new Vector2(-distance, -offset))) return origin + new Vector2(-distance, -offset);
            }
        }
        return origin;
    }

    private bool Fits(Vector2 at) {
        var entrance = at + Vector2.Down * TentDoor;
        if (!Terrain.LevelGroundAround(at) || !world.CanStandDry(at) || !world.CanStandDry(entrance)
            || !world.CanStandDry(at + new Vector2(-TentHalfWidth, -TentHalfLength)) || !world.CanStandDry(at + new Vector2(TentHalfWidth, -TentHalfLength))
            || !world.CanStandDry(at + new Vector2(-TentHalfWidth, TentHalfLength)) || !world.CanStandDry(at + new Vector2(TentHalfWidth, TentHalfLength))) return false;
        // Campfires are walkable but the geologist stays at the entrance for the visit.
        float clearance = World.Footprint(ThingKind.Campfire) + CaveMap.BodyRadius;
        foreach (var fire in world.ThingsOf(ThingKind.Campfire))
            if (fire.CaveFloor == null && fire.Pos.DistanceSquaredTo(entrance) < clearance * clearance) return false;
        return true;
    }

    internal void Died(Worker geologist) {
        if (Visit.Geologist != geologist || Pending is not GeologicalSurveyOrder order) return;
        var orders = world.S.GeologicalSurveyOrders;
        orders[orders.IndexOf(order)] = order with { Status = GeologicalSurveyStatus.Failed };
        EndVisit(world.Day);
        world.SayToAll("The geologist died. The geological survey failed.");
    }

    private void EndVisit(int lastFailureDay) {
        int cabin = Visit.Cabin;
        world.S.GeologistVisit = new(0, 0, null, lastFailureDay);
        if (cabin != 0) world.Doorways.UnlockEmpty(cabin);
    }

    /// <summary>Publishes the matching paid survey after a successful visit, once. Only the server can publish it.</summary>
    public bool Publish(GeologicalSurveyOrder visit) {
        if (world.Remote || visit.Published || visit.Failed || Visit.Geologist is not { Health: > 0 }
            || (long)world.Day < (long)visit.OrderedDay + 2) return false;
        int index = world.S.GeologicalSurveyOrders.IndexOf(visit);
        if (index < 0) return false;
        world.S.GeologicalSurveyOrders[index] = visit with { Status = GeologicalSurveyStatus.Published };
        EndVisit(Visit.LastFailureDay);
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

    internal static bool Valid(List<GeologicalSurveyOrder>? orders, GeologistVisit visit, int day, ThingList things) {
        if (orders == null || orders.Count > LandClaims.All.Length * SurveyZone.PerClaim) return false;
        var seen = new HashSet<int>();
        GeologicalSurveyOrder? pending = null;
        foreach (var order in orders) {
            if (SurveyZone.Find(order.ZoneId) == null || !seen.Add(order.ZoneId) || order.Paid <= 0
                || order.OrderedDay < 1 || order.OrderedDay > day || !Enum.IsDefined(order.Status)) return false;
            if (order.Published || order.Failed) continue;
            if (pending != null) return false;
            pending = order;
        }
        if (visit.LastFailureDay < 0 || visit.LastFailureDay > day) return false;
        if (visit.Geologist is not Worker geologist)
            return visit.Cabin == 0 && (visit.OfferedCabin == 0 || pending != null && CabinExists(visit.OfferedCabin))
                && (pending == null || pending.Value.OrderedDay == day);
        return pending is { OrderedDay: int ordered } && (long)ordered + 1 == day && visit.OfferedCabin == 0
            && (visit.Cabin == 0 || CabinExists(visit.Cabin)) && geologist.Id > 0 && geologist.Health is > 0 and <= Worker.FullHealth
            && float.IsFinite(geologist.X) && float.IsFinite(geologist.Y);

        bool CabinExists(int id) => things.Find(id)?.Kind == ThingKind.Hut;
    }
}
