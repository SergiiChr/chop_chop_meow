using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Coal waits by the loading steps. An operator tips one batch into the hatch, which then runs unattended.</summary>
internal sealed class BeehiveCokeOven(World world) {
    internal const string Coke = "coke";
    internal const string Coal = "coal";
    internal const string FallCue = "fall_through_hatch", FallSound = "beehive_coke_oven_fall";
    internal const int CoalPerBatch = 4, CokePerBatch = 3;
    internal const float BatchSeconds = 24, LoadingSeconds = 3.2f, PourAt = .56f;
    internal const float Footprint = 1.37f, HatchHeight = .99f;
    internal static readonly Vector2 LoadingStand = new(0, 1.57f);
    private const float StandReach = .2f;
    private const int FallOdds = 500;

    internal void RegisterWarning() => world.WorkerSafety.RegisterWarning(ThingKind.BeehiveCokeOven, new(
        "An ordinary worker can slip through the loading hatch and die.",
        "A Skilled worker loads the oven without this risk."));

    internal static Vector2 Stand(Thing oven) => oven.ToWorld(LoadingStand);
    internal static bool AtStand(Thing oven, Vector2 at) => at.DistanceSquaredTo(Stand(oven)) <= StandReach * StandReach;
    internal bool PlayerAtStand(Thing oven) => world.Near(oven, StandReach, Stand(oven)) && !world.Occupied;

    private bool Ready(Thing oven) => !oven.Processing && world.Stocked(oven) && world.Data.Recipes[Coke].OutputFits(oven.Inventory);

    /// <summary>Starts a manual load from the same stand and stock the worker uses.</summary>
    internal void Load(Thing oven) {
        if (oven.Kind != ThingKind.BeehiveCokeOven || !PlayerAtStand(oven) || world.Busy()) return;
        if (world.Forwarded(Verb.LoadCokeOven, oven.Id)) return;
        if (oven.CokeOvenLoading != null) { world.Say("Someone is loading the hatch."); return; }
        foreach (var other in world.ThingsOf(ThingKind.BeehiveCokeOven))
            if (other.CokeOvenLoading is { Worker: false } load && load.OperatorId == world.S.Actor.Id) return;
        if (!Ready(oven)) { world.Say(Status(oven)); return; }
        oven.CokeOvenLoading = new(world.S.Actor.Id, false, 0);
    }

    /// <summary>Visits the loading steps when there is Coal to tip in and space for the Coke.</summary>
    internal bool Work(Worker worker, Thing oven, float dt) {
        if (!oven.Processing && !Ready(oven) || oven.Processing && oven.CokeOvenLoading == null) { worker.Status = Status(oven); return false; }
        if (oven.CokeOvenLoading is { } load && (!load.Worker || load.OperatorId != worker.Id)) {
            worker.Status = "Waiting for the loading hatch";
            return false;
        }
        if (!world.HandsFree(worker, dt)) return true;
        worker.Status = "Going to the loading steps";
        if (!world.Walk(worker, Stand(oven), dt, StandReach / 2, exact: true)) return true;
        worker.Status = "Loading the hatch";
        worker.WorkState = WorkerWorkState.LoadingCokeOven;
        oven.CokeOvenLoading ??= new(worker.Id, true, 0);
        return true;
    }

    internal string Status(Thing oven) {
        if (oven.Processing) return "Making Coke";
        if (oven.CokeOvenLoading != null) return "Loading the hatch";
        if (oven.Inventory[Coal] < CoalPerBatch) return "Needs Coal at the loading steps";
        return Ready(oven) ? "Ready to load" : "Clear the Coke output slot";
    }

    /// <summary>Completes each load after the crew and players have acted. Walking away leaves the Coal at the steps.</summary>
    internal void TickLoading(float dt) {
        foreach (var oven in world.ThingsOf(ThingKind.BeehiveCokeOven)) {
            if (oven.CokeOvenLoading is not { } load) continue;
            Worker? worker = null;
            if (load.Worker) foreach (var candidate in world.Workers)
                if (candidate.Id == load.OperatorId) { worker = candidate; break; }
            bool continuing = load.Worker ? worker?.WorkState == WorkerWorkState.LoadingCokeOven
                && worker.Assignment == oven.Id && AtStand(oven, worker.Pos)
                : world.PlayerById(load.OperatorId) is { } player && PlayerStillLoading(player, oven);
            bool tipped = load.Progress >= PourAt;
            if (!continuing || !tipped && !Ready(oven)) { oven.CokeOvenLoading = null; continue; }
            float progress = load.Progress + dt * (worker?.WorkRate ?? 1) / LoadingSeconds;
            if (!tipped && progress >= PourAt && !Pour(oven, worker)) continue;
            oven.CokeOvenLoading = progress >= 1 ? null : load with { Progress = progress };
        }
    }

    /// <summary>Tips one load in. A worker who slips loses the load and never makes Coke.</summary>
    private bool Pour(Thing oven, Worker? worker) {
        bool falls = worker is { Tier: not WorkerTier.Skilled } && Falls(oven.Id, oven.BatchNumber);
        world.StartStationBatch(oven, world.Data.Recipes[Coke], wasBurning: false);
        if (falls && worker != null) {
            oven.CokeOvenLoading = null;
            World.EndStationBatch(oven);
            world.WorkerSafety.Report(oven, oven.Pos, worker, "The worker slipped through the loading hatch.",
                FallCue, FallSound, [WorkerSafetyInjury.Lost(worker)]);
            return false;
        }
        world.Play("wood_rocks_inventory", oven.Pos);
        world.Play("start_fire", oven.Pos);
        return true;
    }

    private bool PlayerStillLoading(PlayerState player, Thing oven) {
        using var acting = world.ActAs(player);
        return PlayerAtStand(oven) && !player.Busy;
    }

    // A load's draw depends only on its oven and attempt number, so a save during loading keeps the same result.
    internal static bool Falls(int id, int attempts) {
        uint draw = unchecked((uint)id * 0x9e3779b9u + (uint)attempts * 0x85ebca6bu);
        draw = unchecked((draw ^ (draw >> 16)) * 0x7feb352du);
        draw = unchecked((draw ^ (draw >> 15)) * 0x846ca68bu);
        return (draw ^ (draw >> 16)) % FallOdds == 0;
    }

    internal static bool Valid(Thing oven) {
        if (oven.Kind != ThingKind.BeehiveCokeOven) return oven.CokeOvenLoading == null;
        return oven.Keep == Coke && oven.Batches == 0 && oven.BatchNumber >= 0 && oven.Progress is >= 0 and <= BatchSeconds
            && (oven.Processing ? oven.Making == Coke : oven.Making == "" && oven.Progress == 0)
            && (oven.CokeOvenLoading is not { } load || load.OperatorId > 0 && load.Progress is >= 0 and < 1 && oven.Processing == (load.Progress >= PourAt));
    }
}
