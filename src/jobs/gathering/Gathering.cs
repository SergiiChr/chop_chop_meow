using System;

namespace ChopChopMeow;

/// <summary>
/// The Gather job: a worker gathers at a resource spot at the player's pace and carries the load to storage.
/// A place with its own way of gathering, such as the lake, extends it.
/// </summary>
internal class Gathering {
    protected readonly World world;

    public Gathering(World world) => this.world = world;

    /// <summary>
    /// Gathers at a spot until the worker's hands are full, going on to the next known spot of the job when one runs out.
    /// Full hands, or no spot left, send the load off.
    /// </summary>
    public virtual bool Work(Worker w, Duty duty, Thing? spot, float dt) {
        if (spot == null || spot.Remaining <= 0 || TreePlanting.IsYoung(spot)) {
            if (duty.Kind is not ThingKind gone || !world.NextSpot(w, duty.Thing, gone, spot?.Pos ?? w.Pos)) return false;
            spot = world.Find(duty.Thing)!;
        }
        if (spot.Kind == ThingKind.FallenTrunk && world.TreeFalls.Find(spot.OfTree) != null) {
            w.Status = "Waiting for the tree to fall";
            return true;
        }
        string? blocked = world.GatherBlock(spot, true);
        if (blocked != null) { w.Status = blocked; return false; }
        string item = World.ResourceItem(spot);
        if (world.DepositFor(item, spot.Pos) == null) { w.Status = "Needs an accepting storage chest"; return false; }
        // A gatherer also fetches a tool that only speeds the work up, such as a rake, while a tool station has one.
        var rule = GatherRules.Of(spot.Kind);
        string? need = rule?.WorkerNeeds ?? (rule?.Helps is string helping && world.HasTool(w, helping) ? helping : null);
        if (need == null) { if (!world.HandsFree(w, dt)) return true; } else
            switch (world.Equip(w, need, spot, dt)) {
                case World.Kit.Busy: return true;
                // With no tool to be had, the nearest spot of the job that needs none, or one that is to be had, is worked instead.
                // A wrong tool with no room to go back to stays in hand, and the job waits at its spot.
                case World.Kit.Lacking: return w.Tool == "" && world.OtherSpot(w, spot);
            }
        w.Status = spot.Kind switch {
            ThingKind.FallenTrunk => "Cutting the fallen trunk into Logs",
            ThingKind.Log => "Splitting the Log into Wood",
            _ => world.Phrase("Gathering ", world.Data.Name(item))
        };
        if (spot.Kind is ThingKind.FallenTrunk or ThingKind.Log) {
            if (!world.Walk(w, world.GatherAt(spot, w.Pos), dt, FallenTrunk.WorkReach, exact: true)) return true;
        } else if (spot.MineDepositOf == 0) {
            if (!world.Walk(w, spot.Pos, dt)) return true;
        } else {
            if (world.Mines.DepositPassage(spot) is not MinePassage passage) return false;
            if (!world.Mines.ApproachDeposit(spot, passage, w, dt)) return true;
        }
        w.WorkState = WorkerWorkState.Gathering; w.Exhausted = null;
        // A tool held only to spare the worker a sting makes the work no faster.
        string? tool = w.Tool == "" || rule?.Spares == world.ToolKind(w.Tool) ? null : w.Tool;
        if (spot.IsDug) {
            // What is dug up comes out whole; what does not fit in hand waits in the hole for the next load.
            spot.Progress += dt * world.Speed(tool) * w.WorkRate;
            if (!World.DugOut(spot)) return true;
            world.Unearth(spot, w.Bag);
        } else {
            w.Timer += dt * w.WorkRate;
            bool atOnce = rule?.TakenAtOnce == true;
            if (!atOnce && w.Timer < world.GatherTime(spot.Kind, tool)) return true;
            w.Timer = 0;
            if (spot.Kind == ThingKind.Tree) {
                if (world.ChopTree(spot, w.Pos, tool) is Thing trunk) World.MoveTo(w, spot.Id, trunk);
                return true;
            }
            if (spot.Kind == ThingKind.FallenTrunk) {
                if (FallenTrunk.Cut(world, spot) is Thing log) World.MoveTo(w, spot.Id, log);
                return true;
            }
            int amount = atOnce ? spot.Remaining : Math.Min(spot.Remaining, World.GatherYield(spot.Kind));
            int took = item == Firebugs.Item ? world.Firebugs.Catch(w.Bag, amount) : w.Bag.Add(item, amount);
            spot.Remaining -= took;
            if (took > 0) { world.Got(item); world.Chip(spot, tool); }
        }
        w.Loading = w.Bag.Room(item) > 0;
        if (spot.Remaining > 0) return true;
        if (rule?.GoneWhenSpent == true) world.FinishGatheredThing(spot, -w.Id);
        if (spot.Kind == ThingKind.Log && spot.OfTree != 0) {
            foreach (var sameTrunk in world.ThingsOf(ThingKind.Log)) {
                if (sameTrunk.OfTree != spot.OfTree || sameTrunk.HeavyOrderBy != 0 && !World.HasDuty(w, sameTrunk.Id, JobKind.Gather)) continue;
                FollowTreeWork(w, spot, sameTrunk);
                return true;
            }
        }
        if (spot.Kind == ThingKind.Log && spot.OfTree != 0 && world.CanWork(w, ThingKind.Stump)) {
            foreach (var stump in world.ThingsOf(ThingKind.Stump)) {
                if (stump.OfTree != spot.OfTree || stump.Remaining <= 0) continue;
                FollowTreeWork(w, spot, stump);
                return true;
            }
        }
        if (!world.NextSpot(w, spot.Id, spot.Kind == ThingKind.Log ? ThingKind.Tree : spot.Kind, spot.Pos)) w.Loading = false;
        return true;
    }

    /// <summary>Keeps a job already in the list in its original place when work on the same tree reaches it.</summary>
    private void FollowTreeWork(Worker w, Thing spent, Thing next) {
        if (World.HasDuty(w, next.Id, JobKind.Gather)) world.TakeDuty(w, spent, JobKind.Gather);
        else World.MoveTo(w, spent.Id, next);
    }
}
