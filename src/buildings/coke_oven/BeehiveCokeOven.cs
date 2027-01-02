using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Coal waits by the loading steps. An operator tips one batch into the hatch, which then runs unattended.</summary>
internal sealed class BeehiveCokeOven(World world) {
    internal const string Coke = "coke";
    internal const string Coal = "coal";
    internal const string FallCue = "fall_through_hatch", FallSound = "beehive_coke_oven_fall";
    internal const int CoalPerBatch = 4, CokePerBatch = 3;
    internal const float BatchSeconds = 24, LoadingSeconds = 6, PourAt = .56f;
    internal const float Footprint = 2.24f, HatchHeight = 1.62f;
    internal static readonly Vector2 LoadingStand = new(0, 2.47f);
    internal const float StandReach = .2f;
    internal readonly CokeOvenWindow Window = new(world);
    private const int FallOdds = 500;
    private readonly WalkSearch transfers = new(world);

    internal void RegisterWarning() => world.WorkerSafety.RegisterWarning(ThingKind.BeehiveCokeOven, new(
        "An ordinary worker can slip through the loading hatch and die.",
        "A Skilled worker loads the oven without this risk."));

    internal static Vector2 Stand(Thing oven) => oven.ToWorld(LoadingStand);
    internal static bool AtStand(Thing oven, Vector2 at) => at.DistanceSquaredTo(Stand(oven)) <= StandReach * StandReach;
    internal bool PlayerAtStand(Thing oven) => world.Near(oven, StandReach, Stand(oven)) && !world.Occupied;
    internal bool WalkToStand(Worker worker, Thing oven, float dt) => world.Walk(worker, Stand(oven), dt, StandReach / 2, exact: true);

    /// <summary>Lets a hauler reach the stock beside a loader without reaching through a solid footprint.</summary>
    internal bool WalkToCarrySlot(Worker worker, Thing oven, float dt) {
        var stand = Stand(oven);
        if (worker.Pos.DistanceSquaredTo(stand) < StandReach * StandReach
            && transfers.DirectlyOpen(worker.Pos, stand, SurfaceCrossing.LedgesFor(worker.Bag))) return true;
        world.Walk(worker, stand, dt, reach: 0, exact: true);
        return false;
    }

    private bool Ready(Thing oven) => !oven.Processing && world.Stocked(oven) && world.Data.Recipes[Coke].OutputFits(oven.Inventory);

    /// <summary>Starts a manual load from the same stand and stock the worker uses.</summary>
    internal void Load(Thing oven) {
        if (oven.Kind != ThingKind.BeehiveCokeOven || !PlayerAtStand(oven) || world.Busy()) return;
        if (world.Forwarded(Verb.LoadCokeOven, oven.Id)) return;
        if (oven.CokeOvenLoading is { OperatorId: > 0 }) { world.Say("Someone is loading the hatch."); return; }
        if (world.S.Actor.LoadingCokeOvenId != 0 || world.S.Actor.RakingCokeOvenId != 0) return;
        if (!Ready(oven)) { world.Say(Status(oven)); return; }
        CancelLoad(oven);
        world.S.Actor.LoadingCokeOvenId = oven.Id;
        oven.CokeOvenLoading = new(world.S.Actor.Id, false, 0);
    }

    /// <summary>Visits the loading steps when there is Coal to tip in and space for the Coke.</summary>
    internal bool Work(Worker worker, Thing oven, float dt) {
        if (oven.CokeOvenLoading is not { } load) {
            if (!Ready(oven)) { worker.Status = Status(oven); return false; }
        } else if (!load.Worker || load.OperatorId != worker.Id) {
            worker.Status = "Waiting for the loading hatch";
            return false;
        }
        if (!world.HandsFree(worker, dt)) return true;
        worker.Status = "Going to the loading steps";
        if (!WalkToStand(worker, oven, dt)) return true;
        worker.Status = "Loading the hatch";
        worker.WorkState = WorkerWorkState.LoadingCokeOven;
        oven.CokeOvenLoading ??= new(worker.Id, true, 0);
        return true;
    }

    internal string Status(Thing oven) {
        if (oven.CokeOvenRaking is { OperatorId: > 0 }) return "Raking out Coke at the bottom window";
        if (oven.Processing) return "Making Coke";
        if (oven.CokeOvenLoading is { OperatorId: 0 }) return "Waiting for the loader to return";
        if (oven.CokeOvenLoading != null) return "Loading the hatch";
        if (oven.Inventory[Coke] > 0) return "Coke ready at the bottom window";
        if (oven.Inventory[Coal] < CoalPerBatch) return "Needs Coal at the loading steps";
        return Ready(oven) ? "Ready to load" : "Clear the Coke output slot";
    }

    /// <summary>Completes each load after the crew and players have acted. Leaving before the pour keeps the Coal at the steps.</summary>
    internal void TickLoading(float dt) {
        foreach (var oven in world.ThingsOf(ThingKind.BeehiveCokeOven)) {
            if (oven.CokeOvenRaking is { } rake) Window.Tick(oven, rake, dt);
            if (oven.CokeOvenLoading is not { } load) continue;
            bool tipped = load.Progress >= PourAt;
            bool paused = !load.Worker && load.OperatorId == 0;
            if (!tipped && !Ready(oven)) { CancelLoad(oven); continue; }
            if (paused && !tipped) continue;
            Worker? worker = null;
            if (load.Worker) foreach (var candidate in world.Workers)
                if (candidate.Id == load.OperatorId) { worker = candidate; break; }
            bool continuing = load.Worker ? worker?.WorkState == WorkerWorkState.LoadingCokeOven
                && worker.Assignment == oven.Id && AtStand(oven, worker.Pos)
                : paused || world.PlayerById(load.OperatorId) is { } player &&
                    player.LoadingCokeOvenId == oven.Id && PlayerStillLoading(player, oven, starting: load.Progress == 0);
            if (!continuing) { CancelLoad(oven); continue; }
            float progress = load.Progress + dt * (worker?.WorkRate ?? 1) / LoadingSeconds;
            if (!tipped && progress >= PourAt && !Pour(oven, worker)) continue;
            if (progress >= 1) CancelLoad(oven);
            else oven.CokeOvenLoading = load with { Progress = progress };
        }
    }

    /// <summary>Keep a saved player's progress while they are away from the hatch or window.</summary>
    internal void PausePlayerLoad(PlayerState player) {
        if (world.Find(player.RakingCokeOvenId) is { CokeOvenRaking: { Worker: false } rake } window && rake.OperatorId == player.Id)
            window.CokeOvenRaking = rake with { OperatorId = 0 };
        if (world.Find(player.LoadingCokeOvenId) is { CokeOvenLoading: { Worker: false } load } oven && load.OperatorId == player.Id)
            oven.CokeOvenLoading = load with { OperatorId = 0 };
    }

    /// <summary>Show a returning operator using their current peer ID.</summary>
    internal void ResumePlayerLoad(PlayerState player) {
        if (world.Find(player.RakingCokeOvenId) is { CokeOvenRaking: { Worker: false, OperatorId: 0 } rake } window) {
            using var acting = world.ActAs(player);
            if (Window.PlayerAtWindow(window)) window.CokeOvenRaking = rake with { OperatorId = player.Id };
            else Window.Cancel(window);
        }
        if (world.Find(player.LoadingCokeOvenId) is not { CokeOvenLoading: { Worker: false, OperatorId: 0 } load } oven) return;
        if (PlayerStillLoading(player, oven)) oven.CokeOvenLoading = load with { OperatorId = player.Id };
        else CancelLoad(oven);
    }

    /// <summary>Clears the loader's link when loading ends or someone starts a fresh load.</summary>
    internal void CancelLoad(Thing oven) {
        if (oven.CokeOvenLoading is not { } load) return;
        oven.CokeOvenLoading = null;
        if (load.Worker) return;
        foreach (var player in world.S.Players) if (player.LoadingCokeOvenId == oven.Id) player.LoadingCokeOvenId = 0;
        foreach (var player in world.S.Absent.Values) if (player.LoadingCokeOvenId == oven.Id) player.LoadingCokeOvenId = 0;
    }

    /// <summary>Links manual loads to saved players before any of those players receive new peer IDs.</summary>
    internal static bool RestorePlayerLoads(SaveState save) {
        var owners = new Dictionary<int, PlayerState>();
        var windows = new HashSet<int>();
        foreach (var player in save.Absent.Values) {
            if (player.RakingCokeOvenId < 0 || player.LoadingCokeOvenId < 0) return false;
            if (player.RakingCokeOvenId > 0 && (player.LoadingCokeOvenId != 0 || !windows.Add(player.RakingCokeOvenId))) return false;
            if (player.LoadingCokeOvenId > 0 && !owners.TryAdd(player.LoadingCokeOvenId, player)) return false;
        }
        foreach (var oven in save.Things.Of(ThingKind.BeehiveCokeOven)) {
            if (oven.CokeOvenRaking is { Worker: false } rake) {
                if (!windows.Remove(oven.Id)) return false;
                oven.CokeOvenRaking = rake with { OperatorId = 0 };
            }
            if (oven.CokeOvenLoading is not { Worker: false } load) continue;
            if (!owners.Remove(oven.Id, out var owner)) {
                if (load.OperatorId == 0) return false;
                // Early oven saves held only the peer ID. Reuse it only when it identifies a single player at the steps.
                foreach (var player in save.Absent.Values) {
                    if (player.Id != load.OperatorId || player.RakingCokeOvenId != 0 || player.LoadingCokeOvenId != 0 || player.CaveFloor != null ||
                        player.Sheltered != 0 || player.BoatId != 0 || !AtStand(oven, player.Pos) && !AtOldSteps(oven, player.Pos)) continue;
                    if (owner != null) { owner = null; break; }
                    owner = player;
                }
            }
            if (owner != null) owner.LoadingCokeOvenId = oven.Id;
            oven.CokeOvenLoading = owner == null ? null : load with { OperatorId = 0 };
        }
        return owners.Count == 0 && windows.Count == 0;
    }

    private static bool AtOldSteps(Thing oven, Vector2 at) => at.DistanceTo(oven.ToWorld(new Vector2(0, 1.57f))) <= StandReach;

    /// <summary>Return old loaders to the new steps and clear walkers saved inside the enlarged dome.</summary>
    internal void ClearEmbeddedActors() {
        foreach (var oven in world.ThingsOf(ThingKind.BeehiveCokeOven)) {
            foreach (var player in world.S.Absent.Values) {
                if (player.CaveFloor != null || player.Sheltered != 0 || player.BoatId != 0 || player.RespawnIn > 0) continue;
                if (player.Pos.DistanceTo(oven.Pos) >= Footprint) continue;
                player.Pos = OpenEdge(oven, player.Pos);
                player.SurfaceCrossing = default;
            }
            foreach (var worker in world.Workers) {
                if (worker.Passage is not (Passage.None or Passage.ToLanding) || worker.FishingTrip != null) continue;
                if (worker.Pos.DistanceTo(oven.Pos) >= Footprint) continue;
                worker.Pos = OpenEdge(oven, worker.Pos);
                worker.SurfaceCrossing = default;
                worker.Route.Clear();
                worker.RouteRetry = 0;
            }
        }
    }

    private Vector2 OpenEdge(Thing oven, Vector2 from) {
        var stand = Stand(oven);
        if (AtOldSteps(oven, from) && world.CanStandDry(stand)) return stand;
        var outward = oven.Pos.DirectionTo(from) * LoadingStand.Y;
        var edge = oven.Pos + outward;
        if (outward != Vector2.Zero && world.CanStandDry(edge)) return edge;
        if (world.CanStandDry(stand)) return stand;
        for (int i = 1; i < 16; i++) {
            edge = oven.ToWorld(LoadingStand.Rotated(i * Mathf.Tau / 16));
            if (world.CanStandDry(edge)) return edge;
        }
        return from;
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

    private bool PlayerStillLoading(PlayerState player, Thing oven, bool starting = false) {
        using var acting = world.ActAs(player);
        // A guest's load command can deliver their arrival at the steps on the same tick.
        return PlayerAtStand(oven) && (starting || !player.Busy);
    }

    // A load's draw depends only on its oven and attempt number, so a save during loading keeps the same result.
    internal static bool Falls(int id, int attempts) => Thing.Variation(id, attempts) < 1f / FallOdds;

    internal static bool Valid(Thing oven) {
        if (oven.Kind != ThingKind.BeehiveCokeOven) return oven.CokeOvenLoading == null && oven.CokeOvenRaking == null;
        return oven.Keep == Coke && oven.Batches == 0 && oven.BatchNumber >= 0 && oven.Progress is >= 0 and <= BatchSeconds
            && (oven.Processing ? oven.Making == Coke : oven.Making == "" && oven.Progress == 0)
            && (oven.CokeOvenRaking is not { } rake || rake.OperatorId >= (rake.Worker ? 1 : 0)
                && rake.Progress is >= 0 and < 1 && rake.Count > 0 && oven.Inventory[Coke] > 0)
            && (oven.CokeOvenLoading is not { } load || load.OperatorId >= (load.Worker ? 1 : 0)
                && load.Progress is >= 0 and < 1 && oven.Processing == (load.Progress >= PourAt));
    }
}
