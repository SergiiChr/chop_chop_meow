using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The crew, berths and movement of wooden boats. The server moves the hull and everyone aboard together.</summary>
public sealed class Boats(World world) {
    internal const int Berths = 3;
    private const float BoardReach = 2.65f, MoorReach = 2.3f;
    private static readonly Vector2[] BerthOffsets = [new(2.35f, 2.15f), new(2.35f, 6.55f), new(-.15f, 10.65f)];

    public Vector2 DockPoint(Thing pier, int berth) => pier.ToWorld(BerthOffsets[berth]);
    public Thing? Docked(Thing pier, int berth) {
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (boat.Boat is { } state && state.PierId == pier.Id && state.Berth == berth) return boat;
        return null;
    }

    public int OpenBerth(Thing pier) {
        for (int i = 0; i < Berths; i++)
            if (pier.BoatBerth != i + 1 && BerthClear(pier, i)) return i;
        return -1;
    }

    /// <summary>A boat may have cast off without clearing its berth yet.</summary>
    public bool BerthClear(Thing pier, int berth, Thing? arriving = null) {
        var point = DockPoint(pier, berth);
        var forward = Vector2.FromAngle(pier.Rotation + MathF.PI / 2);
        foreach (var other in world.ThingsOf(ThingKind.Boat))
            if (other != arriving && HullTouches(point, forward, other)) return false;
        return true;
    }

    // Each hull is a short line between two rounded ends, so boats can lie side by side along a dock.
    private static bool HullTouches(Vector2 point, Vector2 forward, Thing other) {
        if (point.DistanceSquaredTo(other.Pos) > 15) return false;
        var alongOther = Vector2.FromAngle(other.Boat!.Heading) * 1.17f;
        var a = other.Pos - alongOther;
        var b = other.Pos + alongOther;
        var bow = point + forward * 1.17f;
        var stern = point - forward * 1.17f;
        var axis = bow - stern;
        var otherAxis = b - a;
        bool crosses = axis.Cross(a - stern) * axis.Cross(b - stern) < 0 &&
            otherAxis.Cross(stern - a) * otherAxis.Cross(bow - a) < 0;
        return crosses || NearSegment(bow, a, b) || NearSegment(stern, a, b) || NearSegment(a, stern, bow) || NearSegment(b, stern, bow);
    }

    private static bool NearSegment(Vector2 p, Vector2 a, Vector2 b) {
        var axis = b - a;
        var nearest = a + axis * Math.Clamp((p - a).Dot(axis) / axis.LengthSquared(), 0, 1);
        return p.DistanceSquaredTo(nearest) < .85f * .85f;
    }

    internal Thing Launch(Thing pier, int berth) {
        var boat = world.Add(ThingKind.Boat, DockPoint(pier, berth));
        Moor(boat, pier, berth);
        return boat;
    }

    private void Moor(Thing boat, Thing pier, int berth) {
        var state = boat.Boat!;
        boat.Pos = DockPoint(pier, berth);
        state.Heading = pier.Rotation + MathF.PI / 2;
        state.PierId = pier.Id;
        state.Berth = berth;
        Stop(state);
        PlaceCrew(boat);
    }

    private static void Stop(BoatState state) {
        state.Thrust = state.Helm = 0;
        state.Speed = state.TurnSpeed = 0;
    }

    public static Vector2 SeatPoint(Thing boat, int seat) => boat.Pos + Vector2.FromAngle(boat.Boat!.Heading) * (seat == 0 ? -.25f : .75f);

    private PlayerState? Rider(Thing boat, int seat) {
        foreach (var p in world.Players)
            if (p.BoatId == boat.Id && p.BoatSeat == seat) return p;
        return null;
    }

    internal bool InReach(Thing boat) => boat.Pos.DistanceSquaredTo(world.Player) <= BoardReach * BoardReach;

    public bool Board(Thing boat) {
        if (boat.Boat == null || world.Busy() || world.Sheltered != 0) return false;
        if (!InReach(boat)) { world.Say("Walk closer to the boat."); return false; }
        int seat = Rider(boat, 0) == null ? 0 : 1;
        if (Rider(boat, seat) != null) { world.Say("Both seats are taken."); return false; }
        if (world.Forwarded(Verb.BoardBoat, boat.Id)) return true;
        var p = world.S.Actor;
        p.BoatId = boat.Id; p.BoatSeat = seat;
        p.LastLandingX = p.Pos.X; p.LastLandingY = p.Pos.Y;
        p.Sprinting = p.Braking = false; p.GatherTarget = 0;
        p.Pos = SeatPoint(boat, seat); p.Warp++;
        return true;
    }

    public void Row(int thrust, int helm) {
        var p = world.S.Actor;
        if (p.BoatSeat != 0 || thrust is < -1 or > 1 || helm is < -1 or > 1 || world.Find(p.BoatId)?.Boat is not BoatState state) return;
        if (world.Forwarded(Verb.RowBoat, p.BoatId, other: helm, count: thrust)) return;
        state.Thrust = thrust; state.Helm = helm;
        if (helm != 0 || thrust != 0) { state.PierId = 0; state.Berth = 0; }
    }

    public bool Leave() {
        var p = world.S.Actor;
        if (world.Find(p.BoatId) is not { Boat: not null } boat) return false;
        if (world.Forwarded(Verb.LeaveBoat)) return true;
        if (p.BoatSeat == 0) {
            var (pier, berth) = LandingBerth(boat);
            if (pier != null) Moor(boat, pier, berth);
        }
        if (LandingPoint(boat) is not Vector2 landing) { world.Say("Row alongside a dock or a sandy shore to get out."); return false; }
        StepOut(p, boat);
        p.Pos = landing; p.Warp++;
        return true;
    }

    private (Thing? Pier, int Berth) LandingBerth(Thing boat) {
        var state = boat.Boat!;
        if (world.Find(state.PierId) is { Kind: ThingKind.Pier } home) return (home, state.Berth);
        float nearest = MoorReach * MoorReach;
        Thing? pier = null;
        int berth = -1;
        foreach (var site in world.ThingsOf(ThingKind.Pier)) {
            if (site.PierStage != PierStage.Open) continue;
            for (int i = 0; i < Berths; i++) {
                float gap = boat.Pos.DistanceSquaredTo(DockPoint(site, i));
                if (gap > nearest || site.BoatBerth == i + 1 || !BerthClear(site, i, boat)) continue;
                nearest = gap; pier = site; berth = i;
            }
        }
        return (pier, berth);
    }

    private bool CanFloat(Thing boat, Vector2 at, Vector2 forward) {
        var bow = forward * 1.09f;
        if (!Navigable(at - bow) || !Navigable(at + bow) || world.Piers.Walkable(at - bow) || world.Piers.Walkable(at + bow)) return false;
        foreach (var other in world.ThingsOf(ThingKind.Boat))
            if (other != boat && HullTouches(at, forward, other)) return false;
        return true;
    }

    internal Vector2? LandingPoint(Thing boat) {
        for (float radius = .4f; radius <= BoardReach; radius += .24f)
            for (int i = 0; i < 24; i++) {
                var point = boat.Pos + Vector2.FromAngle(MathF.Tau * i / 24) * radius;
                if (world.CanStand(point)) return point;
            }
        return null;
    }

    private void StepOut(PlayerState p, Thing boat) {
        bool rower = p.BoatSeat == 0;
        p.BoatSeat = p.BoatId = 0;
        if (!rower) return;
        Stop(boat.Boat!);
        if (Rider(boat, 1) is PlayerState passenger) {
            passenger.BoatSeat = 0;
            passenger.Pos = SeatPoint(boat, 0); passenger.Warp++;
        }
    }

    /// <summary>A lone player resumes their voyage. If another player takes the oars, the returning player can use the other seat.</summary>
    internal void Disconnect(PlayerState p) {
        if (world.Find(p.BoatId) is not { Boat: not null } boat || p.BoatSeat != 0) return;
        Stop(boat.Boat);
        if (Rider(boat, 1) is not PlayerState passenger) return;
        passenger.BoatSeat = 0; passenger.Warp++;
        p.BoatSeat = 1;
        PlaceCrew(boat);
    }

    internal void Rejoin(PlayerState p) {
        if (p.BoatId == 0) return;
        if (world.Find(p.BoatId) is { Boat: not null } boat) {
            p.BoatSeat = Rider(boat, 0) == null ? 0 : 1;
            if (Rider(boat, p.BoatSeat) == null) {
                if (p.BoatSeat == 0) Stop(boat.Boat);
                p.Pos = SeatPoint(boat, p.BoatSeat);
                return;
            }
        }
        p.BoatSeat = p.BoatId = 0;
        p.Pos = new Vector2(p.LastLandingX, p.LastLandingY);
    }

    internal void FellOverboard(PlayerState p) {
        if (world.Find(p.BoatId) is not { Boat: not null } boat) return;
        StepOut(p, boat);
        p.Pos = new Vector2(p.LastLandingX, p.LastLandingY);
        p.Warp++;
    }

    internal void Tick(float dt) {
        foreach (var boat in world.ThingsOf(ThingKind.Boat)) {
            var state = boat.Boat!;
            if (state.PierId != 0 || Rider(boat, 0) == null) continue;
            float left = dt;
            // A long simulation tick still checks every stretch of shoreline the hull crosses.
            while (left > 0) {
                float step = Math.Min(left, .05f);
                Step(boat, state, step);
                left -= step;
                if (state.Speed == 0 && state.TurnSpeed == 0 && state.Thrust == 0 && state.Helm == 0) break;
            }
            PlaceCrew(boat);
        }
    }

    private void Step(Thing boat, BoatState state, float dt) {
        state.Speed = Mathf.MoveToward(state.Speed, state.Thrust * (state.Thrust < 0 ? 1.45f : 3.1f), dt * 2.2f);
        state.TurnSpeed = Mathf.MoveToward(state.TurnSpeed, state.Helm * 1.35f, dt * 3.2f);
        float heading = Mathf.Wrap(state.Heading + state.TurnSpeed * dt, -MathF.PI, MathF.PI);
        var forward = Vector2.FromAngle(heading);
        var next = boat.Pos + forward * (state.Speed * dt);
        if (CanFloat(boat, next, forward)) {
            state.Heading = heading;
            boat.Pos = next;
            return;
        }
        // A bow against the sand can still swing out, and a hull alongside another can back away.
        if (CanFloat(boat, boat.Pos, forward)) state.Heading = heading;
        else state.TurnSpeed = 0;
        forward = Vector2.FromAngle(state.Heading);
        next = boat.Pos + forward * (state.Speed * dt);
        if (CanFloat(boat, next, forward)) boat.Pos = next;
        else state.Speed = 0;
    }

    private static bool Navigable(Vector2 p) {
        float along = Terrain.Along(p), across = Terrain.Across(p);
        if (along > 302 || Math.Abs(across) > 72 || !Terrain.Sea(p) || SandIsland.Dry(p)) return false;
        // The mountains taper into the sea at the ends of the beach. Beyond their toes the water is open again.
        return Terrain.FromMountains(p) >= 0 || along >= Terrain.Coast(across) + MountainShape.HeadlandLength ||
            MountainShape.Surface(p) < Terrain.FloorDepth(p);
    }

    private void PlaceCrew(Thing boat) {
        foreach (var p in world.Players) if (p.BoatId == boat.Id) p.Pos = SeatPoint(boat, p.BoatSeat);
    }

    internal static bool Valid(SaveState save) {
        var occupied = new HashSet<(int, int)>();
        foreach (var thing in save.Things) {
            if (thing.Kind != ThingKind.Boat) { if (thing.Boat != null) return false; continue; }
            if (thing.Boat is not BoatState state || !thing.Pos.IsFinite() || !float.IsFinite(state.Heading) ||
                !float.IsFinite(state.Speed) || !float.IsFinite(state.TurnSpeed) || state.Helm is < -1 or > 1 || state.Thrust is < -1 or > 1) return false;
            if (state.PierId == 0) continue;
            if (state.Berth is < 0 or >= Berths || save.Things.Find(state.PierId) is not { Kind: ThingKind.Pier, PierStage: PierStage.Open } ||
                !occupied.Add((state.PierId, state.Berth))) return false;
        }
        foreach (var p in save.Absent.Values)
            if (p.BoatId != 0 && (p.BoatSeat is < 0 or > 1 || save.Things.Find(p.BoatId)?.Boat == null)) return false;
        return true;
    }
}
