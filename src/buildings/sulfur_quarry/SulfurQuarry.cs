using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The open work face and repeatable Sulfur output of a staffed quarry on the volcano crater floor.</summary>
internal sealed class SulfurQuarry(World world) {
    internal const float Footprint = 1.18f, BreakSeconds = .8f, CollectSeconds = .8f;
    internal const float StrikeHeight = .48f, FragmentHeight = .23f, BinHeight = .28f;
    internal const int Workers = 3;
    internal static readonly Vector2 Bin = new(0, -.72f);
    private static readonly Vector2 BinApproach = new(0, -1.45f);
    internal const float LaneSpacing = .86f;
    private const float StandAhead = 1.4f, StrikeAhead = .38f, FragmentAhead = .82f;
    private const float ApronRadius = 3.5f, FirstTreads = 2.05f, StairApproachReach = .12f;
    private static readonly Vector2[] Corners = [new(-Footprint, -Footprint), new(-Footprint, Footprint), new(Footprint, -Footprint), new(Footprint, Footprint)];
    private static readonly float[] Lanes = [-LaneSpacing, LaneSpacing, 0];

    internal static Vector2 Pickup(Thing quarry) => quarry.ToWorld(BinApproach);
    private static Vector2 Stand(Thing quarry, int lane) => quarry.ToWorld(new Vector2(Lanes[lane], StandAhead));
    private static float Across(Thing quarry, Vector2 from) => (from - quarry.Pos).Rotated(-quarry.Rotation).X;
    private static float LaneAt(Thing quarry, Vector2 from) => Math.Clamp(MathF.Round(Across(quarry, from) / LaneSpacing), -1, 1) * LaneSpacing;
    internal static Vector2 Strike(Thing quarry, Vector2 from) => quarry.ToWorld(new Vector2(LaneAt(quarry, from), StrikeAhead));
    internal static Vector2 Fragment(Thing quarry, Vector2 from) => quarry.ToWorld(new Vector2(LaneAt(quarry, from), FragmentAhead));

    internal static bool OnFloor(Vector2 point, float rotation) {
        if (!VolcanoCrater.InBowl(point)) return false;
        foreach (var corner in Corners) if (!VolcanoCrater.InBowl(point + corner)) return false;
        foreach (float lane in Lanes)
            if (!VolcanoCrater.FloorAt(point + new Vector2(lane, StandAhead).Rotated(rotation)).HasValue) return false;
        return VolcanoCrater.InBowl(point + BinApproach.Rotated(rotation));
    }

    internal string? PlacementBlock(Vector2 point, float rotation) {
        if (!VolcanoCrater.FloorAt(world.Player).HasValue || !OnFloor(point, rotation)) return "Build the Sulfur quarry on the open crater floor.";
        if (world.ThingsOf(ThingKind.SulfurQuarry).Count != 0) return "The crater already has a Sulfur quarry.";
        if (!world.CanStand(point + BinApproach.Rotated(rotation))) return "Leave room to reach the Sulfur bin.";
        foreach (var deposit in world.ThingsOf(ThingKind.SulfurDeposit))
            if (point.DistanceTo(deposit.Pos) < Footprint + Construction.ResourceRoom) return "Leave the hand deposits clear.";
        foreach (float lane in Lanes) {
            var stand = point + new Vector2(lane, StandAhead).Rotated(rotation);
            if (!world.CanStand(stand)) return "Leave room for the quarry crew in front of the rock.";
        }
        return null;
    }

    internal bool ClearsWork(ThingKind kind, Vector2 point) {
        if (!World.WalkBlockers.Contains(kind)) return true;
        float clearance = World.Footprint(kind) + .25f;
        foreach (var quarry in world.ThingsOf(ThingKind.SulfurQuarry)) {
            if (point.DistanceSquaredTo(Pickup(quarry)) < clearance * clearance) return false;
            for (int lane = 0; lane < Workers; lane++)
                if (point.DistanceSquaredTo(Stand(quarry, lane)) < clearance * clearance) return false;
        }
        return true;
    }

    internal static bool Full(Thing quarry) => quarry.Output!.SlotRoom(SulfurDeposit.Item) == 0;

    internal static bool AtWork(Worker worker, Thing quarry) => worker.Assignment == quarry.Id
        && worker.WorkState is WorkerWorkState.Digging or WorkerWorkState.QuarryCollecting;

    internal bool WalkTo(Worker worker, Vector2 destination, float dt, float reach) {
        var first = VolcanoCrater.Approach[0];
        var offset = worker.Pos - first.Base;
        if (offset.LengthSquared() < ApronRadius * ApronRadius && offset.Dot(first.Up) < FirstTreads - .15f) {
            foreach (var stairs in world.ThingsOf(ThingKind.MountainStairs)) {
                if (stairs.Pos != first.Base || stairs.Rotation != first.Rotation || stairs.MountainStairStage != MountainStairStage.Built) continue;
                // Approach the center of the treads from the apron. The cut beside the first stair is too steep to enter from the side.
                float across = MathF.Abs(offset.Dot(first.Up.Orthogonal()));
                var next = across > MountainStairSegment.HalfWidth / 2 ? first.At(-1) : first.At(FirstTreads);
                if (!world.CanStand(next)) break;
                world.Walk(worker, next, dt, StairApproachReach, exact: true);
                return false;
            }
        }
        return world.Walk(worker, destination, dt, reach, exact: true);
    }

    internal bool Mine(Worker worker, Thing quarry, float dt) {
        var output = quarry.Output!;
        if (Full(quarry)) {
            worker.Timer = 0;
            var destination = world.DepositFor(SulfurDeposit.Item, quarry.Pos, quarry.Id);
            if (destination == null) { worker.Status = "Sulfur needs accepting storage"; return false; }
            worker.Status = "Picking up Sulfur at the quarry";
            if (WalkTo(worker, Pickup(quarry), dt, .18f)) {
                int count = Hauling.Takes(world, destination, SulfurDeposit.Item, Worker.BagStack, null);
                if (output.TransferTo(worker.Bag, SulfurDeposit.Item, count, true) > 0) worker.Destination = destination.Id;
            }
            return true;
        }
        switch (world.Equip(worker, Mines.DiggingTool, quarry, dt)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: worker.Timer = 0; return false;
        }
        int lane = 0;
        foreach (var other in world.Workers) {
            if (other == worker) break;
            if (World.HasDuty(other, quarry.Id, JobKind.Mine)) lane++;
        }
        var stand = Stand(quarry, lane);
        worker.Status = "Walking to the Sulfur quarry";
        if (!WalkTo(worker, stand, dt, .12f)) return true;
        bool breaking = worker.Timer < BreakSeconds;
        worker.Status = breaking ? "Breaking Sulfur" : "Collecting Sulfur";
        worker.WorkState = breaking ? WorkerWorkState.Digging : WorkerWorkState.QuarryCollecting;
        worker.Timer += dt;
        if (worker.Timer < BreakSeconds + CollectSeconds) return true;
        worker.Timer = 0;
        worker.WorkState = WorkerWorkState.Digging;
        output.Add(SulfurDeposit.Item, 1);
        quarry.Rounds++;
        world.Got(SulfurDeposit.Item);
        return true;
    }
}
