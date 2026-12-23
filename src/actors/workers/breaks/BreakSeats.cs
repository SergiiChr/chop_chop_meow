using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Reserves a seat for each worker on a break, around a campfire or in a small circle on open ground.
/// A break is the lunch hour for the whole crew, or any time for a worker with no job that can be done.
/// A campfire with a worker sitting at it burns even with no wood left.
/// </summary>
internal sealed class BreakSeats(World world) {
    internal const int FireSeats = 6;
    private const int GroupSeats = 3;
    internal const float FireRadius = 1.4f;
    private const float GroupRadius = .8f, SeatGap = .9f;
    private const int GroundSearch = 8;

    private readonly record struct Seat(Vector2 Position, Vector2 Center, Thing? Fire = null);
    private readonly Dictionary<Worker, Seat> reserved = new();
    private readonly List<Worker> waiting = new();
    private readonly List<Seat> fires = new();
    private readonly HashSet<(int Worker, Vector2 Seat)> unreachable = new();
    private readonly HashSet<Worker> cutOffFromGroup = new();
    private readonly List<Worker> leaving = new();
    private int fireCount;
    /// <summary>How many buildings that block walking stood when seats were last given out; a change can open or shut the way to a seat.</summary>
    private int blockerCount;
    // Workers who sat or looked for a seat in the last tick, and those doing so in this one.
    // Out of the lunch hour, only they are on a break, so a crew sitting at the end of lunch keeps its seats while it has nothing to do.
    private HashSet<Worker> resting = new(), restingNext = new();

    public void Reset() { ClearSeats(); resting.Clear(); restingNext.Clear(); }

    /// <summary>Gives up every seat, for a world with nobody on a break.</summary>
    private void ClearSeats() { reserved.Clear(); unreachable.Clear(); cutOffFromGroup.Clear(); fireCount = 0; blockerCount = 0; }

    /// <summary>How many buildings that block walking stand now.</summary>
    private int Blockers() {
        int count = 0;
        foreach (var kind in World.WalkBlockers) count += world.ThingsOf(kind).Count;
        return count;
    }

    private bool OnBreak(Worker w) => w.Passage == Passage.None && !w.OnMedicalLeave && w.WageDebt <= 0 && (world.Lunch || resting.Contains(w));

    /// <summary>Keeps each worker's seat until their break ends, they lose the seat or take a place by a fire.</summary>
    public void Prepare() {
        (resting, restingNext) = (restingNext, resting); restingNext.Clear();
        if (!world.Lunch && resting.Count == 0) { ClearSeats(); return; }
        var campfires = world.ThingsOf(ThingKind.Campfire);
        var crew = world.Workers;
        int count = 0, assigned = 0;
        foreach (var w in crew) {
            if (!OnBreak(w)) continue;
            count++;
            if (reserved.TryGetValue(w, out var seat) && FireStillThere(seat)) assigned++;
        }
        // A building put up or taken down may open or shut the way to a seat, so seats out of reach are tried again.
        int blockers = Blockers();
        bool moved = blockers != blockerCount;
        if (moved) { blockerCount = blockers; unreachable.Clear(); cutOffFromGroup.Clear(); }
        if (assigned == count && assigned == reserved.Count && fireCount == campfires.Count && !moved) return;
        if (assigned != reserved.Count) {
            leaving.Clear();
            foreach (var (worker, seat) in reserved)
                if (!OnBreak(worker) || !crew.Contains(worker) || !FireStillThere(seat)) leaving.Add(worker);
            foreach (var worker in leaving) reserved.Remove(worker);
        }
        fireCount = campfires.Count;
        waiting.Clear();
        foreach (var w in crew) if (OnBreak(w) && !reserved.ContainsKey(w)) waiting.Add(w);
        fires.Clear();
        foreach (var fire in campfires) {
            // No worker goes down to a campfire in the caves.
            if (fire.CaveFloor != null) continue;
            for (int i = 0; i < FireSeats; i++) {
                var position = Around(fire.Pos, FireRadius, i, FireSeats);
                if (world.CanStand(position)) fires.Add(new Seat(position, fire.Pos, fire));
            }
        }
        if (fires.Count > 0) {
            // Keep ground reservations until a worker actually takes a fire seat.
            foreach (var w in crew) if (reserved.TryGetValue(w, out var seat) && seat.Fire == null) waiting.Add(w);
            ReserveFires();
            for (int i = waiting.Count - 1; i >= 0; i--) if (reserved.ContainsKey(waiting[i])) waiting.RemoveAt(i);
        }
        for (int i = waiting.Count - 1; i >= 0; i--) {
            var w = waiting[i];
            if (!cutOffFromGroup.Contains(w)) continue;
            ReserveWhereStanding(w);
            waiting.RemoveAt(i);
        }
        while (waiting.Count > 0) ReserveGroup();
    }

    private bool FireStillThere(Seat seat) => seat.Fire == null || world.Find(seat.Fire.Id) == seat.Fire;

    private void ReserveFires() {
        while (waiting.Count > 0 && fires.Count > 0) {
            int worker = -1, seat = 0;
            float nearestFire = float.MaxValue, nearestSeat = float.MaxValue;
            for (int j = 0; j < fires.Count; j++) {
                var option = fires[j];
                if (!AvailableFireSeat(option, out var only)) continue;
                for (int i = 0; i < waiting.Count; i++) {
                    var candidate = waiting[i];
                    if (only != null && candidate != only || unreachable.Contains((candidate.Id, option.Position))) continue;
                    float fireDistance = candidate.Pos.DistanceSquaredTo(option.Center);
                    float seatDistance = candidate.Pos.DistanceSquaredTo(option.Position);
                    if (fireDistance > nearestFire || fireDistance == nearestFire && seatDistance >= nearestSeat) continue;
                    worker = i; seat = j; nearestFire = fireDistance; nearestSeat = seatDistance;
                }
            }
            if (worker < 0) return;
            var chosen = fires[seat];
            Reserve(worker, chosen);
            for (int j = fires.Count - 1; j >= 0; j--)
                if (fires[j].Position.DistanceSquaredTo(chosen.Position) < SeatGap * SeatGap) fires.RemoveAt(j);
        }
    }

    // A ground worker can take a fire seat that overlaps only their own seat.
    // Their old spot is freed as soon as the new reservation replaces it.
    private bool AvailableFireSeat(Seat candidate, out Worker? only) {
        only = null;
        foreach (var (worker, seat) in reserved) {
            if (seat.Position.DistanceSquaredTo(candidate.Position) >= SeatGap * SeatGap) continue;
            if (seat.Fire != null || only != null) return false;
            only = worker;
        }
        return true;
    }

    private void ReserveGroup() {
        var anchor = Anchor(waiting[0]);
        int count = Math.Min(GroupSeats, waiting.Count);
        for (int radius = 0; radius <= GroundSearch; radius++) {
            for (int y = -radius; y <= radius; y++) {
                for (int x = -radius; x <= radius; x++) {
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) != radius) continue;
                    var center = anchor + new Vector2(x, y);
                    if (!RoomForGroup(center, count)) continue;
                    Reserve(0, new Seat(Around(center, GroupRadius, 0, count), center));
                    for (int i = 1; i < count; i++) {
                        int nearest = 0;
                        for (int j = 1; j < waiting.Count; j++)
                            if (waiting[j].Pos.DistanceSquaredTo(anchor) < waiting[nearest].Pos.DistanceSquaredTo(anchor)) nearest = j;
                        Reserve(nearest, new Seat(Around(center, GroupRadius, i, count), center));
                    }
                    return;
                }
            }
        }
        if (!ReserveWhereStanding(waiting[0])) cutOffFromGroup.Add(waiting[0]);
        waiting.RemoveAt(0);
    }

    /// <summary>Where a ground group gathers: around the worker at lunch, near the nearest campfire for a worker with nothing to do.</summary>
    private Vector2 Anchor(Worker w) => !world.Lunch && world.Nearest(ThingKind.Campfire, w.Pos) is Thing fire ? fire.Pos : w.Pos;

    private bool ReserveWhereStanding(Worker w) {
        if (!RoomForSeat(w.Pos)) return false;
        reserved.Add(w, new Seat(w.Pos, w.Pos));
        return true;
    }

    private bool RoomForGroup(Vector2 center, int count) {
        if (!world.CanStand(center)) return false;
        foreach (var fire in world.ThingsOf(ThingKind.Campfire))
            if (center.DistanceSquaredTo(fire.Pos) < 2.8f * 2.8f) return false;
        for (int i = 0; i < count; i++) if (!RoomForSeat(Around(center, GroupRadius, i, count))) return false;
        return true;
    }

    private bool RoomForSeat(Vector2 position) {
        if (!world.CanStand(position)) return false;
        foreach (var seat in reserved.Values)
            if (position.DistanceSquaredTo(seat.Position) < SeatGap * SeatGap) return false;
        return true;
    }

    private static Vector2 Around(Vector2 center, float radius, int i, int count) =>
        center + Vector2.FromAngle(i * Mathf.Tau / count) * radius;

    private void Reserve(int index, Seat seat) {
        reserved[waiting[index]] = seat;
        waiting.RemoveAt(index);
    }

    /// <summary>
    /// Seats a worker with no job that can be done for this tick, like lunch: false when there is no campfire to gather at.
    /// The status is the caller's to set.
    /// </summary>
    public bool Rest(Worker w, float dt) {
        if (world.Nearest(ThingKind.Campfire, w.Pos) == null) return false;
        Sit(w, dt);
        return true;
    }

    /// <summary>Walks a worker on a break to their seat and sits them down; at lunch the status says so.</summary>
    public void Sit(Worker w, float dt) {
        restingNext.Add(w);
        if (!reserved.TryGetValue(w, out var seat)) { WaitForSpace(w, dt); return; }
        if (!world.CanStand(seat.Position)) { reserved.Remove(w); return; }
        LunchStatus(w, seat.Fire);
        if (!world.Walk(w, seat.Position, dt, .08f, exact: true)) {
            if (w.WorkState != WorkerWorkState.Blocked) return;
            reserved.Remove(w);
            if (seat.Fire != null) { unreachable.Add((w.Id, seat.Position)); return; }
            cutOffFromGroup.Add(w);
            if (!ReserveWhereStanding(w)) { WaitForSpace(w, dt); return; }
            seat = reserved[w];
            LunchStatus(w);
        }
        w.Pos = seat.Position;
        if (seat.Fire != null) {
            Kindle(seat.Fire);
            if (!world.Lunch) world.CampfireMusic.Sit(w, seat.Fire);
        }
        w.LunchHeading = (seat.Center - seat.Position).Angle();
        w.WorkState = seat.Fire != null && w.Id % 2 == 0 ? WorkerWorkState.Perching : WorkerWorkState.Resting;
    }

    // Step only where there is more room, so a trapped worker does not sway between two seats.
    private void WaitForSpace(Worker w, float dt) {
        LunchStatus(w);
        float best = Clearance(w.Pos);
        if (best >= SeatGap * SeatGap || dt <= 0) return;
        var next = w.Pos;
        float step = Math.Min(dt, .08f);
        for (int i = 0; i < 8; i++) {
            var option = Around(w.Pos, step, i, 8);
            if (!world.CanStand(option)) continue;
            float room = Clearance(option);
            if (room <= best) continue;
            best = room;
            next = option;
        }
        w.Pos = next;
    }

    /// <summary>At lunch, says the worker is on their lunch break, by the campfire when their seat is at one.</summary>
    private void LunchStatus(Worker w, Thing? fire = null) { if (world.Lunch) w.Status = fire != null ? "Lunch break by the campfire" : "Lunch break"; }

    private float Clearance(Vector2 position) {
        float nearest = float.MaxValue;
        foreach (var seat in reserved.Values) nearest = Math.Min(nearest, position.DistanceSquaredTo(seat.Position));
        return nearest;
    }

    /// <summary>Seconds of burning a campfire with no wood is kept at while workers sit at it, so it goes out soon after they leave.</summary>
    private const float KindledBurn = 1;

    /// <summary>Keeps a campfire a worker sits at on their break burning even with no wood left; one with wood burns it as usual.</summary>
    private void Kindle(Thing fire) {
        if (fire.Burn >= KindledBurn || world.Weather.KeepsFireOut(fire)) return;
        if (fire.Burn <= 0) world.Play("start_fire", fire.Pos);
        fire.Burn = KindledBurn;
    }
}
