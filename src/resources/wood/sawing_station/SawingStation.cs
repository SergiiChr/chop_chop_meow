using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The two ends of a joint saw share one cut. The cut advances only while both operators are at their grips.</summary>
public sealed class SawingStation(World world) {
    internal const string PreviewFlag = "--sawing-station-preview";
    internal bool Preview { get; set; } = Launch.Has(PreviewFlag);
    internal const float Seconds = 1.8f, StrokeSeconds = .6f;
    internal const float StandDistance = 1.98f, StandReach = .19f;
    internal const float FrameHalfWidth = .44f, FrameHalfLength = 1.18f, GripEnd = 1.63f;
    internal static readonly Vector2 WalkHalfSize = new(FrameHalfWidth + .16f, GripEnd + .16f);
    internal static readonly Vector2 DeliveryOffset = new(2.05f, 0);
    internal static readonly Vector2 OutputOffset = new(-2.05f, 0);

    internal static Vector2 Stand(Thing station, int end) => station.ToWorld(Vector2.Down * (end == 0 ? -StandDistance : StandDistance));
    internal static Vector2 Drop(Thing station) => station.ToWorld(DeliveryOffset);
    internal static float LogAngle(float stationAngle) => stationAngle + Mathf.Pi / 2;

    /// <summary>Leave room for the handles beyond the frame. A player already inside can step out.</summary>
    internal static bool Blocks(Thing station, Vector2 at, Vector2? leaving) {
        float depth = Depth(at);
        return depth > 0 && (leaving is not Vector2 from || depth >= Depth(from));

        float Depth(Vector2 spot) {
            var local = (spot - station.Pos).Rotated(-station.Rotation).Abs();
            return Math.Min(WalkHalfSize.X - local.X, WalkHalfSize.Y - local.Y);
        }
    }

    /// <summary>A straight leg must clear the frame and both handles, even when its endpoints are open.</summary>
    internal static bool BlocksSegment(Thing station, Vector2 from, Vector2 to) {
        var a = (from - station.Pos).Rotated(-station.Rotation);
        var b = (to - station.Pos).Rotated(-station.Rotation);
        var normal = (b - a).Orthogonal();
        var min = a.Min(b);
        var max = a.Max(b);
        return min.X < WalkHalfSize.X && max.X > -WalkHalfSize.X && min.Y < WalkHalfSize.Y && max.Y > -WalkHalfSize.Y &&
            Math.Abs(a.Dot(normal)) < WalkHalfSize.Dot(normal.Abs());
    }

    internal int OpenEnd(Thing station, Vector2 from) {
        var first = Stand(station, 0);
        var second = Stand(station, 1);
        bool firstFree = station.Sawing.First == 0 && DryStand(first);
        bool secondFree = station.Sawing.Second == 0 && DryStand(second);
        if (!firstFree) return secondFree ? 1 : -1;
        return !secondFree || from.DistanceSquaredTo(first) <= from.DistanceSquaredTo(second) ? 0 : 1;
    }

    /// <summary>Whether a player has taken a grip and can still hold it, even while waiting for a partner.</summary>
    internal bool HoldingEnd(PlayerState player) {
        foreach (var station in world.ThingsOf(ThingKind.SawingStation))
            if (station.Sawing.End(player.Id) is int end && end >= 0) return At(station, end, player);
        return false;
    }

    internal bool DeliveryReady(Thing station) => station.Kind == ThingKind.SawingStation && station.Sawing.LogWood == 0;
    internal void Receive(Thing station, Thing log) {
        if (!DeliveryReady(station) || !world.S.Things.Remove(log)) return;
        station.Sawing = new(log.Remaining, HandheldSaw.Yield(log), 0, 0, 0, false);
        world.Play("place_building", station.Pos);
    }

    internal void Join(Thing station, int end) {
        if ((uint)end > 1 || station.Kind != ThingKind.SawingStation || world.Find(station.Id) != station ||
            world.Busy() || world.Forwarded(Verb.JoinSawingStation, station.Id, count: end)) return;
        var player = world.S.Actor;
        if (!At(station, end, player)) { world.Say("Stand at an end of the joint saw."); return; }
        if (station.Sawing.LogWood == 0) { world.Say("Deliver a Log to the Sawing station first."); return; }
        int other = station.Sawing.Operator(end);
        if (other != 0 && other != player.Id) {
            world.Say("Someone is already using that end of the joint saw."); return;
        }
        Leave(player);
        world.ResetGather();
        world.Release();
        station.Sawing = station.Sawing.At(end, player.Id);
    }

    internal void Leave(Thing station) {
        if (world.Forwarded(Verb.LeaveSawingStation, station.Id)) return;
        Release(station, world.S.Actor.Id);
    }

    internal void Leave(PlayerState player) {
        foreach (var station in world.ThingsOf(ThingKind.SawingStation)) Release(station, player.Id);
    }

    private static void Release(Thing station, int id) {
        int end = station.Sawing.End(id);
        if (end >= 0) station.Sawing = station.Sawing.At(end, 0) with { Cutting = false };
    }

    private bool Available(PlayerState player) =>
        player.Health > 0 && player.RespawnIn <= 0 && player.CaveFloor == null && !player.Mauled && !player.TemperatureCollapsed &&
        !player.BoarHit.HasValue && player.DiaryFinding == DiaryFind.None && player.Sheltered == 0 && !world.Workshops.Building(player) &&
        player.FishingCast == null && player.HeavyCarryId == 0 && world.Rescue.PatientOf(player) == null && player.BoatId == 0 && player.PierShed == 0 && player.SleepingAt == 0 && player.Door == Doorway.None &&
        player.SurfaceCrossing.Crossing == null && !player.Sprinting && player.GatherTarget == 0 && player.Swing == null &&
        player.DigAttempt == 0 && player.PourAttempt == 0 && player.TorchKindling <= 0 && player.FuseKindling <= 0 && Barrel.In(player.Backpack) == null;

    private bool At(Thing station, int end, PlayerState player) => Available(player) && At(station, end, player.Pos);

    private bool At(Thing station, int end, Vector2 pos) {
        var stand = Stand(station, end);
        return pos.DistanceSquaredTo(stand) <= StandReach * StandReach && DryStand(stand) && HandheldSaw.DryFooting(world, pos);
    }

    private bool DryStand(Vector2 stand) => HandheldSaw.DryFooting(world, stand) && world.CanStandDry(stand);

    internal bool Work(Worker worker, Thing station, float dt) {
        if (station.Sawing.LogWood == 0) { worker.Status = "Waiting for a Log"; return false; }
        if (!world.HandsFree(worker, dt)) return true;
        int end = station.Sawing.End(-worker.Id);
        if (end >= 0 && !DryStand(Stand(station, end))) {
            Release(station, -worker.Id);
            end = -1;
        }
        if (end < 0) {
            end = OpenEnd(station, worker.Pos);
            if (end < 0) { worker.Status = "Waiting for a free, dry end of the joint saw"; return false; }
            station.Sawing = station.Sawing.At(end, -worker.Id);
        }
        worker.Status = "Walking to the joint saw";
        if (!world.Walk(worker, Stand(station, end), dt, .04f, exact: true)) {
            if (worker.WorkState != WorkerWorkState.Blocked) return true;
            Release(station, -worker.Id);
            return false;
        }
        worker.WorkState = WorkerWorkState.Sawing;
        worker.Status = "Waiting for the other operator";
        return true;
    }

    internal void Tick(float dt) {
        foreach (var station in world.ThingsOf(ThingKind.SawingStation)) {
            if (station.Sawing.LogWood == 0) continue;
            var state = station.Sawing;
            bool near = AtEnd(station, 0, ref state, out var first);
            bool far = AtEnd(station, 1, ref state, out var second);
            if (!near || !far) {
                station.Sawing = state with { Cutting = false };
                continue;
            }
            if (first != null) first.Status = "Sawing Wood planks";
            if (second != null) second.Status = "Sawing Wood planks";
            float cut = state.Seconds + dt;
            if (cut < Seconds) { station.Sawing = state with { Seconds = cut, Cutting = true }; continue; }
            var at = station.ToWorld(OutputOffset);
            var angle = LogAngle(station.Rotation);
            Thing? boards = null;
            foreach (var stack in world.ThingsOf(ThingKind.LoosePlanks))
                if (stack.Pos == at && stack.Rotation == angle) { boards = stack; break; }
            if (boards == null) world.Add(ThingKind.LoosePlanks, at, state.Planks, angle);
            else boards.Remaining += state.Planks;
            station.Sawing = default;
            world.Play("place_building", at);
        }
    }

    private bool AtEnd(Thing station, int end, ref SawingState state, out Worker? worker) {
        worker = null;
        int id = state.Operator(end);
        if (id == 0) return false;
        if (id > 0) {
            if (world.PlayerById(id) is PlayerState player && At(station, end, player)) return true;
        } else if (FindWorker(-id) is Worker operatorWorker && operatorWorker.Health > 0 && operatorWorker.HeavyCarryId == 0 &&
            world.OnDuty(operatorWorker) && operatorWorker.Passage == Passage.None && operatorWorker.WageDebt <= 0 &&
            operatorWorker.Assignment == station.Id && operatorWorker.Doing == JobKind.Saw && World.HasDuty(operatorWorker, station.Id, JobKind.Saw)) {
            worker = operatorWorker;
            return worker.WorkState == WorkerWorkState.Sawing && At(station, end, worker.Pos);
        }
        state = state.At(end, 0);
        return false;
    }

    private Worker? FindWorker(int id) {
        foreach (var worker in world.Workers) if (worker.Id == id) return worker;
        return null;
    }

    internal void Salvage(Thing station) {
        if (station.Sawing.LogWood > 0)
            world.Add(ThingKind.Log, Drop(station), station.Sawing.LogWood, LogAngle(station.Rotation));
    }

    internal static bool Valid(Thing thing) {
        var saw = thing.Sawing;
        if (thing.Kind != ThingKind.SawingStation) return saw == default;
        if (thing.CaveFloor != null || !thing.Pos.IsFinite()) return false;
        if (saw.LogWood == 0) return saw == default;
        return saw.LogWood > 0 && saw.Planks is >= 1 and <= 20 &&
            saw.Seconds is >= 0 and < Seconds && (saw.First == 0 || saw.First != saw.Second) &&
            (!saw.Cutting || saw.First != 0 && saw.Second != 0);
    }

    internal static void ResetCrew(Thing station) => station.Sawing = station.Sawing with { First = 0, Second = 0, Cutting = false };
}
