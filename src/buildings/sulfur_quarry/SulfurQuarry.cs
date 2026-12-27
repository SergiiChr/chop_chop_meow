using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The round cut and repeatable Sulfur output of a staffed quarry on the volcano crater floor.</summary>
internal sealed class SulfurQuarry(World world) {
    internal const float RockRadius = .65f, BankRadius = 2.12f, BankSweep = 150f, BinRadius = .39f;
    internal const float Footprint = BankRadius + RockRadius;
    internal const float Depth = .97f, Rim = 3;
    internal const float BreakSeconds = .8f, CollectSeconds = .8f, DropSeconds = .55f;
    internal const float CarryStart = BreakSeconds + CollectSeconds;
    internal const float StrikeRadius = 1.57f, StrikeHeight = .47f, FragmentHeight = .22f, BinHeight = .34f;
    internal const float PickupReach = .30f;
    internal const int Workers = 3;
    internal static readonly Vector2 Bin = new(.59f, 1.05f);
    private static readonly Vector2 BinApproach = new(.47f, 1.77f), Entrance = new(0, 2.85f);
    private const float ApronRadius = 3.5f, FirstTreads = 2.05f, StairApproachReach = .12f;
    // Saved sites use the minimum clear area on the crater floor. Placement also checks the outer rim.
    private static readonly Vector2[] Corners = [new(-1.18f, -1.18f), new(-1.18f, 1.18f), new(1.18f, -1.18f), new(1.18f, 1.18f)];
    private static readonly Vector2[] rockCenters = BuildRockCenters();
    internal static ReadOnlySpan<Vector2> RockCenters => rockCenters;
    private readonly record struct Face(Vector2 Stand, Vector2 Strike, Vector2 Fragment, Vector2 Unload);
    private static readonly Face[] Faces = [
        WorkFace(-80, new(-.08f, 1.42f)), WorkFace(62, new(.86f, .52f)), WorkFace(0, new(.19f, .61f))
    ];

    internal static Vector2 AroundBank(float degrees) => Vector2.Up.Rotated(Mathf.DegToRad(degrees));

    private static Vector2[] BuildRockCenters() {
        // Overlapping circles follow the rock but leave the working floor and entrance open.
        const int sections = 20;
        var centers = new Vector2[sections + 1];
        for (int i = 0; i <= sections; i++) centers[i] = AroundBank(Mathf.Lerp(-136, 136, i / (float)sections)) * BankRadius;
        return centers;
    }

    private static Face WorkFace(float angle, Vector2 unload) {
        var direction = AroundBank(angle);
        return new Face(direction * .91f, direction * StrikeRadius, direction * 1.34f, unload);
    }

    internal static bool Blocks(Thing quarry, Vector2 at, Vector2? leaving) {
        var offset = at - quarry.Pos;
        if (offset.LengthSquared() >= Footprint * Footprint) return false;
        float depth = BlockDepth(offset.Rotated(-quarry.Rotation));
        return depth > 0 && (leaving is not Vector2 from || depth >= BlockDepth((from - quarry.Pos).Rotated(-quarry.Rotation)));
    }

    private static float BlockDepth(Vector2 local) {
        float nearest = RockRadius * RockRadius;
        foreach (var rock in RockCenters) nearest = Math.Min(nearest, local.DistanceSquaredTo(rock));
        return Math.Max(BinRadius - local.DistanceTo(Bin), RockRadius - MathF.Sqrt(nearest));
    }

    internal Vector2? Center => world.ThingsOf(ThingKind.SulfurQuarry) is { Count: > 0 } quarries ? quarries[0].Pos : null;

    /// <summary>The floor is level under the miners and rises to meet the crater through the gap between the terraces.</summary>
    internal static float CutHeight(Vector2 at, Vector2 center, float original) {
        var delta = at - center;
        if (Mathf.Abs(delta.X) >= Rim || Mathf.Abs(delta.Y) >= Rim) return original;
        // Interpolate the cut on the same diagonal as Terrain3D so a loaded worker's boots follow the ramp.
        var tile = at.Floor();
        var fraction = at - tile;
        var corner = tile - center;
        float lower = Cut(corner), upper = Cut(corner + Vector2.One);
        float weight = fraction.X >= fraction.Y
            ? lower * (1 - fraction.X) + Cut(corner + Vector2.Right) * (fraction.X - fraction.Y) + upper * fraction.Y
            : lower * (1 - fraction.Y) + Cut(corner + Vector2.Down) * (fraction.Y - fraction.X) + upper * fraction.X;
        return Mathf.Lerp(original, VolcanoCrater.FloorAt(center)!.Value - Depth, weight);

        static float Cut(Vector2 offset) => Math.Clamp(Rim - offset.Length(), 0, 1);
    }

    internal static Vector2 Pickup(Thing quarry) => quarry.ToWorld(BinApproach);
    private static Vector2 Stand(Thing quarry, int lane) => quarry.ToWorld(Faces[lane].Stand);
    private static Face FaceAt(Thing quarry, Vector2 from) {
        var local = (from - quarry.Pos).Rotated(-quarry.Rotation);
        var nearest = Faces[0];
        foreach (var face in Faces)
            if (local.DistanceSquaredTo(face.Stand) < local.DistanceSquaredTo(nearest.Stand)) nearest = face;
        return nearest;
    }
    internal static Vector2 Strike(Thing quarry, Vector2 from) => quarry.ToWorld(FaceAt(quarry, from).Strike);
    internal static Vector2 Fragment(Thing quarry, Vector2 from) => quarry.ToWorld(FaceAt(quarry, from).Fragment);

    internal static bool OnFloor(Vector2 point) {
        if (!VolcanoCrater.InBowl(point)) return false;
        foreach (var corner in Corners) if (!VolcanoCrater.InBowl(point + corner)) return false;
        return true;
    }

    internal string? PlacementBlock(Vector2 point, float rotation) {
        if (!VolcanoCrater.FloorAt(world.Player).HasValue || !VolcanoCrater.InBowl(point, Rim))
            return "Build the Sulfur quarry on the open crater floor.";
        if (world.ThingsOf(ThingKind.SulfurQuarry).Count != 0) return "The crater already has a Sulfur quarry.";
        foreach (var player in world.Players)
            if (player.CaveFloor == null && player.Pos.DistanceTo(point) < Footprint) return "Leave room for everyone to step clear of the quarry.";
        foreach (var worker in world.Workers)
            if (worker.Pos.DistanceTo(point) < Footprint) return "Leave room for everyone to step clear of the quarry.";
        if (!Open(point + BinApproach.Rotated(rotation))) return "Leave room to reach the Sulfur bin.";
        if (!Open(point + Entrance.Rotated(rotation))) return "Leave the quarry entrance clear.";
        foreach (var deposit in world.ThingsOf(ThingKind.SulfurDeposit))
            if (point.DistanceTo(deposit.Pos) < Footprint + Construction.ResourceRoom) return "Leave the hand deposits clear.";
        foreach (var face in Faces) {
            var stand = point + face.Stand.Rotated(rotation);
            if (!Open(stand) || !Open(point + face.Unload.Rotated(rotation))) return "Leave room for the quarry crew inside the cut.";
        }
        return null;

        bool Open(Vector2 at) => VolcanoCrater.FloorAt(at).HasValue && world.CanStand(at);
    }

    internal bool ClearsWork(ThingKind kind, Vector2 point) {
        if (!World.WalkBlockers.Contains(kind)) return true;
        float clearance = World.Footprint(kind) + .25f;
        foreach (var quarry in world.ThingsOf(ThingKind.SulfurQuarry)) {
            if (point.DistanceSquaredTo(Pickup(quarry)) < clearance * clearance
                || point.DistanceSquaredTo(quarry.ToWorld(Entrance)) < clearance * clearance) return false;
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

    /// <summary>Resume the saved strike, lift or carry before the job list starts another round and resets the timer.</summary>
    internal void Resume(Worker worker) {
        if (worker.Timer <= 0 || worker.Bag.Count != 0 || world.Find(worker.Assignment) is not { Kind: ThingKind.SulfurQuarry } quarry) return;
        foreach (var duty in worker.Duties) {
            if (duty.Thing != quarry.Id || duty.Job != JobKind.Mine) continue;
            worker.InHand = duty;
            worker.Doing = JobKind.Mine;
            worker.Mark = quarry.Rounds;
            return;
        }
    }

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
            if (!WalkTo(worker, quarry.ToWorld(face.Unload), dt, .16f)) return true;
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
