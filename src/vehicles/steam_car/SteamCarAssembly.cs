using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Turns the Workshop's frame, running gear and fitted engine into a road vehicle.</summary>
internal sealed class SteamCarAssembly(World world) {
    internal const string Project = "steam_car";
    internal const int FrameFitted = 1, EquipmentFitted = 2, EngineFitted = 3;
    internal static readonly Vector3 EngineMount = new(0, .54f, .83f);
    private readonly Dictionary<int, PlayerWork> operators = new();
    private readonly record struct PlayerWork(PlayerState Player, int Step, bool Started = false);

    internal static bool Active(Thing workshop) => workshop.WorkshopWork?.Project == Project;

    internal void Reset() => operators.Clear();

    internal void Start(Thing workshop) {
        if (workshop.Kind != ThingKind.Workshop || !world.SteamEngines.Known || !world.Reaches(workshop) || world.Busy()
            || world.Forwarded(Verb.StartSteamCar, workshop.Id)) return;
        world.Workshops.Start(workshop, Project);
    }

    internal void Operate(Thing workshop, int step) {
        if (!Active(workshop) || workshop.WorkshopWork!.Step != step || !world.SteamEngines.AtStand(workshop) || world.Busy()
            || world.Forwarded(Verb.AssembleSteamCar, workshop.Id, count: step)) return;
        if (Blocked(workshop) is string reason) { world.Say(reason); return; }
        if (world.PlayerById(world.ActorId) is PlayerState player) operators.TryAdd(workshop.Id, new(player, step));
    }

    internal string? Blocked(Thing workshop) {
        if (!Active(workshop)) return "Start a Steam car in this bay.";
        if (world.Workshops.Step(workshop) is { } step) {
            if (workshop.WorkshopWork!.Progress > 0) return null;
            foreach (var (item, count) in step.Materials)
                if (workshop.Inventory.Free(item) < count) return "Waiting for parts on the receiving shelf.";
            return null;
        }
        return world.Workshops.ExitClear(workshop) && ExitUnoccupied(workshop) ? null : "Clear the Workshop’s exit.";
    }

    internal void Tick(float dt) {
        foreach (var (id, work) in operators) {
            if (world.Find(id) is not Thing workshop || !Active(workshop) || workshop.WorkshopWork!.Step != work.Step
                || world.PlayerById(work.Player.Id) != work.Player) { operators.Remove(id); continue; }
            using var acting = world.ActAs(work.Player);
            if (!world.SteamEngines.AtStand(workshop) || work.Started && work.Player.Busy || Blocked(workshop) != null) { operators.Remove(id); continue; }
            if (!work.Started) operators[id] = work with { Started = true };
            if (workshop.WorkshopWork.Progress < 1) world.Workshops.Work(workshop, dt);
            if (workshop.WorkshopWork.Progress == 1) world.Workshops.Release(workshop, at => Release(workshop, at));
            if (workshop.WorkshopWork?.Step != work.Step) { operators.Remove(id); workshop.Rounds++; }
        }
    }

    private bool ExitUnoccupied(Thing workshop) {
        // The person fitting the car stands off the lane. Anyone else can step aside before it rolls past.
        foreach (var player in world.Players)
            if (player.CaveFloor == null && InLane(workshop, player.Pos)) return false;
        foreach (var worker in world.Workers)
            if (worker.WorkState != WorkerWorkState.Underground && !world.Ferries.Hides(worker) && InLane(workshop, worker.Pos)) return false;
        return true;
    }

    private static bool InLane(Thing workshop, Vector2 point) {
        var at = (point - workshop.Pos).Rotated(-workshop.Rotation);
        return Mathf.Abs(at.X) < SteamCars.HalfWidth + CaveMap.BodyRadius &&
            at.Y > -SteamCars.HalfLength - CaveMap.BodyRadius &&
            at.Y < WorkshopSite.CheckoutDepth + SteamCars.HalfLength + CaveMap.BodyRadius;
    }

    private bool Release(Thing workshop, Vector2 at) {
        var car = world.Add(ThingKind.SteamCar, at, rotation: Mathf.AngleDifference(0, workshop.Rotation));
        // The last fitting stage already spent one engine on the shelf, including when that stage was saved.
        car.SteamCar!.Engine = new SteamEngineSlot(installed: true);
        world.SayToAll("A Steam car is ready outside the Workshop.");
        return true;
    }
}
