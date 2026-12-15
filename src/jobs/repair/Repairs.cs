using Godot;

namespace ChopChopMeow;

/// <summary>Workers collect a hammer and finish the work supplied by a repairable target.</summary>
public sealed class Repairs(World world) {
    internal const string Tool = "hammer";

    internal bool Work(Worker worker, Thing place, float dt) {
        if (place.Repair is not { Needed: true } work) return false;
        bool sawmill = place.Kind == ThingKind.Sawmill;
        var at = sawmill ? place.ToWorld(SawmillSite.RepairStand) : place.Pos;
        float reach = sawmill ? Sawmill.StandReach : Mathf.Max(World.WalkReach, World.Footprint(place.Kind) + .45f);
        bool working = WorkAt(worker, at, reach, world.Lower(world.Data.Name(place.Kind)), work, dt, exact: sawmill);
        if (!work.Needed) {
            if (place.Sawmill is { Wetness: 1 } mill) mill.Wetness = 0;
            if (place.SteamPress is { Wetness: 1 } press) press.Wetness = 0;
        }
        return working;
    }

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
            work.Advance(dt);
        }
        return true;
    }
}
