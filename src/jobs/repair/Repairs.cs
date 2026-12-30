using Godot;

namespace ChopChopMeow;

/// <summary>Workers collect a hammer and finish the work supplied by a repairable target.</summary>
public sealed class Repairs(World world) {
    internal const string Tool = "hammer";

    internal bool Work(Worker worker, Thing place, float dt) => place.Repair is { Needed: true } work &&
        WorkAt(worker, place.Pos, Mathf.Max(World.WalkReach, World.Footprint(place.Kind) + .45f), world.Lower(world.Data.Name(place.Kind)), work, dt);

    /// <summary>Does one tick of work at the repair site. The target supplies the work and decides how to respond to its completion.</summary>
    internal bool WorkAt(Worker worker, Vector2 at, float reach, string targetName, RepairWork work, float dt, bool exact = false) {
        if (!work.Needed) return false;
        switch (world.Equip(worker, Tool, world.Phrase("repair the ", targetName), dt)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: return false;
        }
        worker.Status = world.Phrase("Repairing ", targetName);
        if (world.Walk(worker, at, dt, reach, exact: exact)) {
            worker.WorkState = WorkerWorkState.Repairing;
            work.Advance(dt * worker.WorkRate);
        }
        return true;
    }
}
