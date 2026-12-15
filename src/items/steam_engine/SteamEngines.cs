using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Reserves the Workshop bay, gives one operator each fitting step, and releases the engine outside.</summary>
internal sealed class SteamEngines(World world) {
    internal const string Item = "steam_engine", Cylinder = "steam_cylinder", Flywheel = "steam_flywheel";
    internal const float StandReach = .32f;
    internal const float FootWidth = .16f, FootOffset = .31f, FootLength = 1.34f;
    internal const float HalfFootprintWidth = FootOffset + FootWidth / 2, HalfFootprintLength = FootLength / 2;
    internal static readonly Vector3 CylinderAt = new(0, .34f, -.30f), FlywheelAt = new(.22f, .14f, .29f);
    private readonly Dictionary<int, PlayerWork> players = new();
    private readonly HashSet<int> worked = new();
    private readonly record struct PlayerWork(PlayerState Player, int Step, bool Started = false);

    internal bool Known => world.Reached(Schematics.SteamTechnologyRead);
    internal static bool Active(Thing workshop) => workshop.WorkshopWork?.Project == Item;
    internal static Vector2 Stand(Thing workshop) => workshop.ToWorld(WorkshopSite.WorkStand);
    internal bool AtStand(Thing workshop) => world.Near(workshop, StandReach, Stand(workshop)) && !world.Occupied;

    internal void Start(Thing workshop) {
        if (workshop.Kind != ThingKind.Workshop || !Known || !world.Reaches(workshop) || world.Busy()
            || world.Forwarded(Verb.StartSteamEngine, workshop.Id)) return;
        world.Workshops.Start(workshop, Item);
    }

    internal void Operate(Thing workshop, int step) {
        if (workshop.Kind != ThingKind.Workshop || !Known || !Active(workshop) || workshop.WorkshopWork?.Step != step
            || !AtStand(workshop) || world.Busy() || world.Forwarded(Verb.AssembleSteamEngine, workshop.Id, count: step)) return;
        if (Blocked(workshop) is string reason) { world.Say(reason); return; }
        if (players.ContainsKey(workshop.Id) || world.PlayerById(world.ActorId) is not PlayerState player) return;
        players.Add(workshop.Id, new(player, step));
    }

    internal string? Blocked(Thing workshop) {
        if (!Active(workshop)) return "Waiting for a Steam engine order";
        if (world.Workshops.Step(workshop) is { } step) {
            if (workshop.WorkshopWork!.Progress > 0) return null;
            foreach (var (item, count) in step.Materials)
                if (workshop.Inventory.Free(item) < count) return "Waiting for components on the receiving shelf";
            return null;
        }
        var exit = workshop.ToWorld(WorkshopSite.Checkout);
        foreach (var item in world.ThingsOf(ThingKind.SteamEngine))
            if (item.Pos.DistanceSquaredTo(exit) < .5f * .5f) return "Pick up the Steam engine at the exit";
        return world.Workshops.ExitClear(workshop) ? null : "Clear the Workshop’s exit";
    }

    internal void ResetOperators() {
        players.Clear();
        worked.Clear();
    }

    internal void BeginTick(float dt) {
        worked.Clear();
        if (players.Count == 0) return;
        foreach (var (id, order) in players) {
            if (world.Find(id) is not Thing workshop || !Active(workshop) || workshop.WorkshopWork!.Step != order.Step
                || world.PlayerById(order.Player.Id) != order.Player) { players.Remove(id); continue; }
            using var acting = world.ActAs(order.Player);
            if (!AtStand(workshop) || (order.Started && order.Player.Busy) || Blocked(workshop) != null) { players.Remove(id); continue; }
            if (!order.Started) players[id] = order with { Started = true };
            Advance(workshop, dt);
            if (workshop.WorkshopWork?.Step != order.Step) players.Remove(id);
        }
    }

    internal bool Work(Worker worker, Thing workshop, float dt) {
        if (!Known || worker.Tier != WorkerTier.Skilled) return false;
        if (players.ContainsKey(workshop.Id) || worked.Contains(workshop.Id)) { worker.Status = "Waiting for the Workshop operator"; return false; }
        if (Blocked(workshop) is string reason) { worker.Status = reason; return false; }
        if (!world.HandsFree(worker, dt)) return true;
        worker.Status = "Going to the Workshop bay";
        if (!world.Walk(worker, Stand(workshop), dt, StandReach / 2, exact: true)) return true;
        worker.Status = "Assembling a Steam engine";
        return Advance(workshop, dt * worker.WorkRate);
    }

    private bool Advance(Thing workshop, float seconds) {
        var work = workshop.WorkshopWork!;
        int step = work.Step;
        if (work.Progress < 1 && !world.Workshops.Work(workshop, seconds)) return false;
        worked.Add(workshop.Id);
        if (work.Progress == 1) Release(workshop);
        if (work.Step != step || workshop.WorkshopWork == null) workshop.Rounds++;
        return true;
    }

    private void Release(Thing workshop) {
        world.Workshops.Release(workshop, at => {
            world.Add(ThingKind.SteamEngine, at, 1, workshop.Rotation);
            world.Got(Item);
            world.SayToAll("A Steam engine is ready outside the Workshop.");
            return true;
        });
    }
}
