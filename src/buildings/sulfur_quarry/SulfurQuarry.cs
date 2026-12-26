using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The open work face and repeatable Sulfur output of a staffed quarry on the volcano crater floor.</summary>
internal sealed class SulfurQuarry(World world) {
    internal const float Footprint = 1.18f, BreakSeconds = .8f, CollectSeconds = .8f, DropSeconds = .55f;
    internal const float CarryStart = BreakSeconds + CollectSeconds;
    internal const float StrikeHeight = .47f, FragmentHeight = .22f, BinHeight = .34f;
    internal const float PickupReach = .30f;
    internal const int Workers = 3;
    internal static readonly Vector2 Bin = new(.63f, .76f);
    private static readonly Vector2 BinApproach = new(.73f, 1.42f);
    private const float ApronRadius = 3.5f, FirstTreads = 2.05f, StairApproachReach = .12f;
    private static readonly Vector2[] Corners = [new(-Footprint, -Footprint), new(-Footprint, Footprint), new(Footprint, -Footprint), new(Footprint, Footprint)];
    private readonly record struct Face(Vector2 Stand, Vector2 Strike, Vector2 Fragment, Vector2 Unload);
    private static readonly Face[] Faces = [
        new(new(-1.43f, .78f), new(-1.04f, .50f), new(-1.14f, .57f), new(-.06f, 1.40f)),
        new(new(1.48f, .24f), new(1.02f, .33f), new(1.16f, .41f), new(1.40f, 1.15f)),
        new(new(-.26f, 1.51f), new(-.25f, .47f), new(-.25f, .85f), new(.65f, 1.58f))
    ];

    internal static Vector2 Pickup(Thing quarry) => quarry.ToWorld(BinApproach);
    private static Vector2 Stand(Thing quarry, int lane) => quarry.ToWorld(Faces[lane].Stand);
    private static Face FaceAt(Thing quarry, Vector2 from) => (from - quarry.Pos).Rotated(-quarry.Rotation).X switch {
        < -.84f => Faces[0],
        > .84f => Faces[1],
        _ => Faces[2]
    };
    internal static Vector2 Strike(Thing quarry, Vector2 from) => quarry.ToWorld(FaceAt(quarry, from).Strike);
    internal static Vector2 Fragment(Thing quarry, Vector2 from) => quarry.ToWorld(FaceAt(quarry, from).Fragment);

    internal static bool OnFloor(Vector2 point) {
        if (!VolcanoCrater.InBowl(point)) return false;
        foreach (var corner in Corners) if (!VolcanoCrater.InBowl(point + corner)) return false;
        return true;
    }

    internal string? PlacementBlock(Vector2 point, float rotation) {
        if (!VolcanoCrater.FloorAt(world.Player).HasValue || !OnFloor(point)) return "Build the Sulfur quarry on the open crater floor.";
        if (world.ThingsOf(ThingKind.SulfurQuarry).Count != 0) return "The crater already has a Sulfur quarry.";
        if (!Open(point + BinApproach.Rotated(rotation))) return "Leave room to reach the Sulfur bin.";
        foreach (var deposit in world.ThingsOf(ThingKind.SulfurDeposit))
            if (point.DistanceTo(deposit.Pos) < Footprint + Construction.ResourceRoom) return "Leave the hand deposits clear.";
        foreach (var face in Faces) {
            var stand = point + face.Stand.Rotated(rotation);
            if (!Open(stand) || !Open(point + face.Unload.Rotated(rotation))) return "Leave room for the quarry crew in front of the rock.";
        }
        return null;

        bool Open(Vector2 at) => VolcanoCrater.FloorAt(at).HasValue && world.CanStand(at);
    }

    internal bool ClearsWork(ThingKind kind, Vector2 point) {
        if (!World.WalkBlockers.Contains(kind)) return true;
        float clearance = World.Footprint(kind) + .25f;
        foreach (var quarry in world.ThingsOf(ThingKind.SulfurQuarry)) {
            if (point.DistanceSquaredTo(Pickup(quarry)) < clearance * clearance) return false;
            foreach (var face in Faces)
                if (point.DistanceSquaredTo(quarry.ToWorld(face.Stand)) < clearance * clearance
                    || point.DistanceSquaredTo(quarry.ToWorld(face.Unload)) < clearance * clearance) return false;
        }
        return true;
    }

    internal static bool Full(Thing quarry) => quarry.Output!.SlotRoom(SulfurDeposit.Item) == 0;

    internal static bool AtWork(Worker worker, Thing quarry) => worker.Assignment == quarry.Id
        && worker.WorkState is WorkerWorkState.Digging or WorkerWorkState.QuarryCollecting;
    internal static bool CarryingToBin(Worker worker) => worker.WorkState == WorkerWorkState.QuarryCollecting && worker.Timer == CarryStart;
    internal static bool DroppingAtBin(Worker worker) => worker.WorkState == WorkerWorkState.QuarryCollecting && worker.Timer > CarryStart;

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
            if (WalkTo(worker, Pickup(quarry), dt, PickupReach)) {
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
        if (worker.Timer >= CarryStart) return BringToBin(worker, quarry, Faces[lane], dt);
        var stand = Stand(quarry, lane);
        worker.Status = "Walking to the Sulfur quarry";
        if (!WalkTo(worker, stand, dt, .12f)) return true;
        bool breaking = worker.Timer < BreakSeconds;
        worker.Status = breaking ? "Breaking Sulfur" : "Collecting Sulfur";
        worker.WorkState = breaking ? WorkerWorkState.Digging : WorkerWorkState.QuarryCollecting;
        worker.Timer = Math.Min(CarryStart, worker.Timer + dt);
        return true;
    }

    private bool BringToBin(Worker worker, Thing quarry, Face face, float dt) {
        worker.WorkState = WorkerWorkState.QuarryCollecting;
        if (worker.Timer == CarryStart) {
            worker.Status = "Carrying Sulfur to the bin";
            if (!WalkTo(worker, quarry.ToWorld(face.Unload), dt, PickupReach)) return true;
        }
        worker.Status = "Unloading Sulfur at the quarry";
        worker.Timer += dt;
        if (worker.Timer < CarryStart + DropSeconds) return true;
        worker.Timer = 0;
        worker.WorkState = WorkerWorkState.Idle;
        quarry.Output!.Add(SulfurDeposit.Item, 1);
        quarry.Rounds++;
        world.Got(SulfurDeposit.Item);
        return true;
    }
}
