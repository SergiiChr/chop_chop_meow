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
    internal void SetEscape(GeologistEscape? escape) => world.S.GeologistVisit = Visit with { Escape = escape };
    internal float NextMaulingImpact { get; set; }
    internal Vector2 Course { get; private set; }
    internal float DryRunSpeed => world.Data.MoveSpeed(true) * world.GravelPaths.SpeedAt(Outside!.Pos);
    internal float RunSpeed => DryRunSpeed * world.WadingPace(Outside!.Pos);
    internal Worker? Outside => Visit.Cabin == 0 ? Visit.Geologist : null;
    internal Vector2? Tent => Visit.Camp is { } camp ? new Vector2(camp.X, camp.Y) : Outside?.Pos - Vector2.Down * TentDoor;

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

    internal void Tick(float before) {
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
        else if (Tent is Vector2 center) Walk(geologist, center, before);
    }

    private void Lodge(Worker geologist, Thing cabin) {
        ReleaseWolves();
        geologist.Pos = cabin.Pos;
        world.S.GeologistVisit = new(0, cabin.Id, geologist, Visit.LastFailureDay);
    }

    internal void CabinRemoved(int cabin) {
        if (Visit.Cabin == cabin && Visit.Geologist is Worker geologist) Camp(geologist);
        else if (Visit.OfferedCabin == cabin) world.S.GeologistVisit = Visit with { OfferedCabin = 0 };
    }

    private void Camp(Worker geologist) {
        var center = Campsite();
        world.S.GeologistVisit = new(0, 0, geologist, Visit.LastFailureDay);
        Walk(geologist, center, world.Time);
    }

    private void Walk(Worker geologist, Vector2 center, float before) {
        float time = GeologistWalk.Clock(world);
        var entrance = center + Vector2.Down * TentDoor;
        Course = Vector2.Zero;
        if (World.MoveFromShove(geologist, world.Time - before)) return;
        if (Visit.Camp != null && (EscapeTree(geologist, world.Time - before) || EscapeWolves(geologist, entrance, world.Time - before))) return;
        // A new building or fire can block a later circuit. Choose a clear side before setting out.
        float last = before % world.Data.DaySeconds % GeologistWalk.Period;
        if (Visit.Camp == null || last < 3 && time >= 3 && !world.Dusk) {
            int first = (int)(world.Time % world.Data.DaySeconds / GeologistWalk.Period) % 2 == 0 ? 1 : -1;
            int side = RoomToWalk(entrance, first) ? first : RoomToWalk(entrance, -first) ? -first : 0;
            world.S.GeologistVisit = Visit with { Camp = new GeologistCamp((int)center.X, (int)center.Y, side) };
        }
        geologist.Pos = world.Dusk ? entrance : entrance + GeologistWalk.At(time, Visit.Camp!.Value.Side).Offset;
    }

    /// <summary>
    /// Takes the geologist off their timed round after a fall: they walk back to the tent and join the next one.
    /// False while a wolf holds them down.
    /// </summary>
    internal bool LeaveRound() {
        if (Visit.Camp == null || Visit.Escape?.PinYaw != null) return false;
        if (Visit.Escape == null) SetEscape(new GeologistEscape(false));
        return true;
    }

    private bool RoomToWalk(Vector2 entrance, int side) {
        for (int i = 1; i <= 5; i++) {
            var at = entrance + GeologistWalk.At(4 + i * GeologistWalk.Step, side).Offset;
            if (!world.CanStandDry(at) || OverlapsFire(at)) return false;
        }
        return true;
    }

    /// <summary>Run clear of a falling tree and wait there. Afterwards they walk back to the tent and join the next round.</summary>
    private bool EscapeTree(Worker visitor, float dt) {
        if (Visit.Escape?.PinYaw != null || world.TreeFalls.Escape.WayOut(visitor, visitor.Id, visitor.Pos) is not { } way) return false;
        visitor.Route.Clear();
        SetEscape(new GeologistEscape(way != Vector2.Zero));
        if (way == Vector2.Zero) return true;
        var from = visitor.Pos;
        // Anyone caught inside the tent has to run out through its opening first.
        if (InTent(from) && Tent is Vector2 tent) way = (tent + Vector2.Down * TentDoor - from).Normalized();
        visitor.Pos = world.TreeFalls.Escape.RunGeologist(from, way, RunSpeed, dt);
        Course = (visitor.Pos - from).Normalized();
        return true;
    }

    /// <summary>Whether a spot is inside the geologist's tent.</summary>
    internal bool InTent(Vector2 at) => Visit.Camp is { } camp && InsideTent(at, new Vector2(camp.X, camp.Y) + Vector2.Down * TentDoor);

    /// <summary>Run away from a visible wolf, staying in protective firelight. Walk back when it is gone.</summary>
    private bool EscapeWolves(Worker visitor, Vector2 entrance, float dt) {
        if (Visit.Escape?.PinYaw != null) return true;
        Wolf? nearest = null;
        bool sheltered = false;
        float range = world.Data.SightRadius * world.Data.SightRadius;
        foreach (var wolf in world.Wolves) {
            if (wolf.CaveFloor != null || wolf.Health <= 0 || wolf.Mode == WolfMode.Home) continue;
            float distance = visitor.Pos.DistanceSquaredTo(wolf.Pos);
            if (distance > range) continue;
            if (world.FireDeters(wolf, visitor.Pos)) { sheltered = true; continue; }
            nearest = wolf;
            range = distance;
        }
        if (nearest != null) {
            visitor.Route.Clear();
            SetEscape(new GeologistEscape(true));
            var away = visitor.Pos - nearest.Pos;
            if (away == Vector2.Zero) away = Vector2.FromAngle(nearest.Heading);
            var from = visitor.Pos;
            // Anyone caught inside the tent has to run out through its opening first.
            bool inTent = InsideTent(from, entrance);
            if (inTent) away = entrance - from;
            var step = away.Normalized() * (RunSpeed * dt);
            // Try each side if the way straight back is blocked.
            for (int i = 0; i <= 4; i++) {
                int turn = (i % 2 == 0 ? -1 : 1) * ((i + 1) / 2);
                var next = world.Slide(from, step.Rotated(turn * Mathf.Pi / 4));
                if (next.DistanceSquaredTo(from) < step.LengthSquared() * .25f || SurfaceLip.HasSharpChange(world, from, next)) continue;
                if (!inTent && InsideTent(next, entrance)) continue;
                visitor.Pos = next;
                Course = (next - from).Normalized();
                break;
            }
            return true;
        }
        if (Visit.Escape == null && !sheltered) return false;
        SetEscape(new GeologistEscape(false));
        if (sheltered) return true;
        if (visitor.Pos != entrance) {
            float step = dt * visitor.WalkSpeed * world.WadingPace(visitor.Pos);
            world.Travel(visitor, entrance, step, step, exact: true, walkingSeconds: dt);
            return true;
        }
        // Join the next circuit at the entrance, never halfway through a walk or inside the tent.
        if (!world.Dusk && GeologistWalk.Clock(world) > 3) return true;
        SetEscape(null);
        return false;
    }

    private static bool InsideTent(Vector2 point, Vector2 entrance) =>
        Math.Abs(point.X - entrance.X) < TentHalfWidth && Math.Abs(point.Y - entrance.Y + TentDoor) < TentHalfLength;

    private void ReleaseWolves() {
        foreach (var wolf in world.Wolves)
            if (wolf.Mode == WolfMode.Geologist) WolfPatrols.Patrol(wolf, wolf.Heading);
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
        return !OverlapsFire(entrance) && !OverlapsFire(at) && !OverlapsFire(at + Vector2.Down);
    }

    private bool OverlapsFire(Vector2 point) {
        float clearance = World.Footprint(ThingKind.Campfire) + CaveMap.BodyRadius;
        foreach (var fire in world.ThingsOf(ThingKind.Campfire))
            if (fire.CaveFloor == null && fire.Pos.DistanceSquaredTo(point) < clearance * clearance) return true;
        return false;
    }

    internal void Died(Worker geologist) {
        if (Visit.Geologist != geologist || Pending is not GeologicalSurveyOrder order) return;
        var orders = world.S.GeologicalSurveyOrders;
        orders[orders.IndexOf(order)] = order with { Status = GeologicalSurveyStatus.Failed };
        EndVisit(world.Day);
        world.SayToAll("The geologist died. The geological survey failed.");
    }

    private void EndVisit(int lastFailureDay) {
        ReleaseWolves();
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
        if (visit.Camp is { } camp && (visit.Cabin != 0 || visit.Geologist == null || camp.Side is < -1 or > 1
            || !Terrain.OnMap(new Vector2I(camp.X, camp.Y)) || !Terrain.OnMap((Vector2I)visit.Geologist.Pos)
            || visit.Escape == null && visit.Geologist.Pos.DistanceSquaredTo(new Vector2(camp.X, camp.Y)) > 9)) return false;
        if (visit.Escape is { } escape && (visit.Camp == null || escape.DownedFor < 0 || !float.IsFinite(escape.DownedFor)
            || (escape.PinYaw is float yaw ? escape.Running || !float.IsFinite(yaw) : escape.DownedFor != 0))) return false;
        if (visit.Geologist is not Worker geologist)
            return visit.Cabin == 0 && (visit.OfferedCabin == 0 || pending != null && CabinExists(visit.OfferedCabin))
                && (pending == null || pending.Value.OrderedDay == day);
        return pending is { OrderedDay: int ordered } && (long)ordered + 1 == day && visit.OfferedCabin == 0
            && (visit.Cabin == 0 || CabinExists(visit.Cabin)) && geologist.Id > 0 && geologist.Health is > 0 and <= Worker.FullHealth
            && geologist.Shove is not { Valid: false }
            && float.IsFinite(geologist.X) && float.IsFinite(geologist.Y);

        bool CabinExists(int id) => things.Find(id)?.Kind == ThingKind.Hut;
    }
}
