using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Builds the first Steam engine in the Workshop and leaves it at the end of the apron.</summary>
internal sealed class SteamEngines(World world) {
    internal const string Item = "steam_engine", Cylinder = "steam_cylinder", Flywheel = "steam_flywheel";
    internal static readonly Vector3 CylinderAt = new(-.04f, .776f, -.16f), FlywheelAt = new(-.343f, .616f, .324f);
    internal static readonly WorkshopProject Project = new("Steam engine", Item, [
        new("Assemble the base", 4, new() { ["steel_sheet"] = 2 }, "steel_sheet", new(0, .11f, 0)),
        new("Fit the Steam cylinder", 5, new() { [Cylinder] = 1 }, Cylinder, CylinderAt),
        new("Fit the Steam flywheel", 5, new() { [Flywheel] = 1 }, Flywheel, FlywheelAt),
        new("Connect the Steel fittings", 4, new() { ["steel_parts"] = 2 }, "steel_parts", new(-.175f, .807f, .13f))
    ], new(0, .69f, -.833f)) {
        WorkStand = new(-.86f, .04f),
        Use = static (game, shop) => game.SteamEngines.Toggle(shop)
    };

    private readonly Dictionary<int, PlayerState> players = new();

    internal bool Known => world.Schematics.HasRead(Schematics.SteamTechnologyBook);
    internal static bool Active(Thing workshop) => workshop.WorkshopWork?.Project == Item;
    internal Vector2 Stand(Thing workshop) => Active(workshop) ? world.Workshops.BuilderStand(workshop) : workshop.ToWorld(Project.WorkStand);

    internal void Toggle(Thing workshop) {
        if (workshop.Kind != ThingKind.Workshop || !Known || !world.Reaches(workshop)
            || !Active(workshop) && workshop.WorkshopWork != null || world.Forwarded(Verb.AssembleSteamEngine, workshop.Id)) return;
        if (world.PlayerById(world.ActorId) is not { } player) return;
        if (players.GetValueOrDefault(workshop.Id) == player) {
            players.Remove(workshop.Id);
            world.Workshops.Stop(workshop, player);
            return;
        }
        if (world.Busy() || world.Player.DistanceSquaredTo(Stand(workshop)) > .25f * .25f
            || workshop.WorkshopWork is { Builder: not 0 }) return;
        if (workshop.WorkshopWork == null && !world.Workshops.Start(workshop, Item)) return;
        if (Blocked(workshop) is string reason) { world.Say(reason); return; }
        players.TryAdd(workshop.Id, player);
    }

    internal string? Blocked(Thing workshop) {
        if (world.Workshops.Step(workshop) is { } step) {
            if (workshop.WorkshopWork!.Progress > 0) return null;
            foreach (var (item, count) in step.Materials)
                if (workshop.Inventory.Free(item) < count) return "Waiting for materials.";
            return null;
        }
        var exit = workshop.ToWorld(WorkshopSite.Checkout);
        foreach (var item in world.ThingsOf(ThingKind.SteamEngine))
            if (item.Pos.DistanceSquaredTo(exit) < .5f * .5f) return "Pick up the Steam engine at the exit.";
        return world.Workshops.ExitClear(workshop) ? null : "Clear the Workshop’s exit.";
    }

    internal void ResetOperators() => players.Clear();

    internal void Tick(float dt) {
        if (dt <= 0) return;
        foreach (var (id, player) in players) {
            if (world.Find(id) is not Thing workshop || !Active(workshop) || world.PlayerById(player.Id) != player) {
                players.Remove(id);
                continue;
            }
            var work = workshop.WorkshopWork!;
            int step = work.Step;
            if (Blocked(workshop) == null && world.Workshops.Work(workshop, player, dt)) {
                Finish(workshop, work, step);
                if (workshop.WorkshopWork != null) continue;
            }
            players.Remove(id);
            world.Workshops.Stop(workshop, player);
        }
    }

    internal bool Work(Worker worker, Thing workshop, float dt) {
        if (!Known || worker.Tier != WorkerTier.Skilled) return false;
        if (!Active(workshop)) { worker.Status = "Waiting for a Steam engine order"; return false; }
        var work = workshop.WorkshopWork!;
        if (players.ContainsKey(workshop.Id) || work.Builder != 0 && work.Builder != -worker.Id) {
            worker.Status = "Waiting for the Workshop builder";
            return false;
        }
        if (Blocked(workshop) is string reason) { worker.Status = reason; return false; }
        if (!world.HandsFree(worker, dt)) return true;
        worker.Status = "Going to the Workshop bay";
        if (!world.Walk(worker, Stand(workshop), dt, .16f, exact: true)) return true;
        int step = work.Step;
        if (!world.Workshops.Work(workshop, worker, dt * worker.WorkRate)) return false;
        worker.Status = "Assembling a Steam engine";
        Finish(workshop, work, step);
        return true;
    }

    private void Finish(Thing workshop, WorkshopWork work, int step) {
        if (work.Progress == 1) Release(workshop);
        if (work.Step != step || workshop.WorkshopWork == null) workshop.Rounds++;
    }

    private void Release(Thing workshop) {
        world.Workshops.Release(workshop, at => {
            world.Add(ThingKind.SteamEngine, at, 1, workshop.Rotation);
            world.S.Milestones.Add(Item);
            world.SayToAll("A Steam engine is ready outside the Workshop.");
            return true;
        });
    }
}
