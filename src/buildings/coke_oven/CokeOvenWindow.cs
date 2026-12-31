using System;
using Godot;
using static ChopChopMeow.BeehiveCokeOven;

namespace ChopChopMeow;

/// <summary>The bottom window has its own operator, independent of the loading steps and the batch cooking inside.</summary>
internal sealed class CokeOvenWindow(World world) {
    internal const float Seconds = 3;
    internal static readonly Vector2 Stand = new(2.55f, .309f);
    private readonly WalkSearch approach = new(world);

    internal static Vector2 At(Thing oven) => oven.ToWorld(Stand);
    private bool AtWindow(Thing oven) => world.Near(oven, StandReach, At(oven)) && !world.Occupied;
    internal bool PlayerAtWindow(Thing oven) => AtWindow(oven)
        && approach.DirectlyOpen(world.Player, At(oven), SurfaceCrossing.LedgesFor(world.S.Backpack));

    internal void Collect(Thing oven, int count) {
        if (count <= 0 || !PlayerAtWindow(oven) || world.Busy() || world.Forwarded(Verb.Collect, oven.Id, count: count)) return;
        if (oven.CokeOvenRaking is { OperatorId: > 0 }) { world.Say("Someone is raking out Coke."); return; }
        var player = world.S.Actor;
        if (player.RakingCokeOvenId != 0 || player.LoadingCokeOvenId != 0) return;
        count = Math.Min(count, oven.Inventory.Free(Coke));
        if (count == 0) { world.Say("There is no Coke ready."); return; }
        if (world.S.Backpack.Room(Coke) == 0) { world.Say("Your backpack is full."); return; }
        Cancel(oven);
        player.RakingCokeOvenId = oven.Id;
        oven.CokeOvenRaking = new(player.Id, false, 0, count);
    }

    internal bool WalkToWindow(Worker worker, Thing oven, float dt) {
        var window = At(oven);
        if (worker.Pos.DistanceSquaredTo(window) <= StandReach * StandReach
            && approach.DirectlyOpen(worker.Pos, window, SurfaceCrossing.LedgesFor(worker.Bag))) return true;
        world.Walk(worker, window, dt, reach: 0, exact: true);
        return false;
    }

    /// <summary>Hands the hauler back to the usual pickup checks only after the stroke, while their carry still stands.</summary>
    internal bool Rake(Worker worker, Thing oven, int count, float dt) {
        if (oven.CokeOvenRaking is { OperatorId: > 0 } other && (!other.Worker || other.OperatorId != worker.Id)) {
            worker.Status = "Waiting for the bottom window";
            return false;
        }
        worker.Status = "Going to the bottom window";
        if (oven.CokeOvenRaking is not { Worker: true } && !WalkToWindow(worker, oven, dt)) return false;
        if (worker.Pos.DistanceSquaredTo(At(oven)) > StandReach * StandReach) return false;
        if (oven.CokeOvenRaking is { OperatorId: 0 }) Cancel(oven);
        var rake = oven.CokeOvenRaking ?? new CokeOvenRaking(worker.Id, true, 0, count);
        worker.Status = "Raking out Coke";
        worker.WorkState = WorkerWorkState.RakingCoke;
        float progress = rake.Progress + dt / Seconds;
        oven.CokeOvenRaking = progress >= 1 ? null : rake with { Progress = progress };
        return progress >= 1;
    }

    /// <summary>After the crew acts, release an interrupted hauler and advance a player who stayed at the window.</summary>
    internal void Tick(Thing oven, CokeOvenRaking rake, float dt) {
        if (rake.Worker) {
            foreach (var worker in world.Workers)
                if (worker.Id == rake.OperatorId && worker.WorkState == WorkerWorkState.RakingCoke && worker.Pos.DistanceTo(At(oven)) <= StandReach) return;
            Cancel(oven);
            return;
        }
        if (rake.OperatorId == 0) return;
        var player = world.PlayerById(rake.OperatorId);
        if (player == null || player.RakingCokeOvenId != oven.Id) { Cancel(oven); return; }
        using var acting = world.ActAs(player);
        // The guest can send the last step and the pickup together. Movement after that interrupts the stroke.
        if (!AtWindow(oven) || rake.Progress > 0 && player.Busy) { Cancel(oven); return; }
        float progress = rake.Progress + dt / Seconds;
        if (progress < 1) { oven.CokeOvenRaking = rake with { Progress = progress }; return; }
        Cancel(oven);
        if (oven.Inventory.TransferTo(world.S.Backpack, Coke, rake.Count) == 0) world.Say("Your backpack is full.");
    }

    internal void Cancel(Thing oven) {
        if (oven.CokeOvenRaking is not { } rake) return;
        oven.CokeOvenRaking = null;
        if (rake.Worker) return;
        foreach (var player in world.S.Players) if (player.RakingCokeOvenId == oven.Id) player.RakingCokeOvenId = 0;
        foreach (var player in world.S.Absent.Values) if (player.RakingCokeOvenId == oven.Id) player.RakingCokeOvenId = 0;
    }
}
