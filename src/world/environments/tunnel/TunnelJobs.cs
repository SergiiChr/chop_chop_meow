using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Works at the tunnel face and carries shattered rock to settlement storage.</summary>
internal sealed class TunnelJobs(World world) {
    public const int RubbleStack = 64;

    public static int WorkerLimit(TunnelStage stage) => stage switch {
        TunnelStage.UtilityTunnel => 2,
        TunnelStage.ClearRubble or TunnelStage.BuildLining => 5,
        _ => 0
    };

    public static string Task(TunnelStage stage) => stage switch {
        TunnelStage.UtilityTunnel => "dig the utility tunnel",
        TunnelStage.ClearRubble => "clear the tunnel rubble",
        TunnelStage.BuildLining => "build the tunnel lining",
        _ => "work at the tunnel"
    };

    public static string? Tool(TunnelStage stage) => stage switch {
        TunnelStage.UtilityTunnel => "pickaxe",
        TunnelStage.ClearRubble => "shovel",
        TunnelStage.BuildLining => "hammer",
        _ => null
    };

    public bool Work(Worker w, Thing site, float dt) {
        var project = world.Tunnel;
        var stage = project.Stage;
        string? tool = Tool(stage);
        if (tool == null) { w.Status = "Waiting for the next tunnel stage"; return false; }
        if (stage == TunnelStage.ClearRubble) {
            if (RecoverStone(w, dt)) return true;
            if (site.TunnelRubble > 0) return CollectAtFace(w, site, dt);
            if (project.ClearingProgress >= 1) {
                w.Status = "Waiting for the last rubble load to reach storage";
                return false;
            }
        }
        switch (world.Equip(w, tool, site, dt, tier: stage == TunnelStage.BuildLining ? 2 : 0)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: return false;
        }
        float progress = stage switch {
            TunnelStage.UtilityTunnel => project.ExcavationProgress,
            TunnelStage.ClearRubble => project.ClearingProgress,
            _ => project.LiningProgress
        };
        w.Status = stage switch {
            TunnelStage.UtilityTunnel => "Digging the utility tunnel",
            TunnelStage.ClearRubble => "Clearing the tunnel rubble",
            _ => "Building the tunnel lining"
        };
        int index = 0;
        foreach (var other in world.Workers) {
            if (other == w) break;
            if (World.HasDuty(other, site.Id, JobKind.TunnelWork)) index++;
        }
        Vector2 spot = project.WorkSpot(stage, progress, index);
        if (!world.Walk(w, spot, dt, .45f, exact: true)) return true;
        w.WorkState = stage == TunnelStage.BuildLining ? WorkerWorkState.Hammering : WorkerWorkState.Digging;
        if (project.Work(site, dt)) {
            site.TunnelRubble = RubbleStack;
            site.TunnelRubbleAt = project.ClearingProgress;
            world.Got("stone");
        }
        return true;
    }

    /// <summary>Takes a worker load from the stack at the face, allowing another worker to pick up the next load.</summary>
    private bool CollectAtFace(Worker w, Thing site, float dt) {
        w.Status = "Picking up tunnel rubble at the face";
        var spot = world.Tunnel.WorkSpot(TunnelStage.ClearRubble, site.TunnelRubbleAt, 0);
        if (!world.Walk(w, spot, dt, .45f, exact: true)) return true;
        site.TunnelRubble -= w.Bag.Add("stone", Math.Min(site.TunnelRubble, Worker.BagStack));
        if (site.TunnelRubble == 0) site.TunnelRubbleAt = 0;
        StartStoneLoad(w);
        return true;
    }

    /// <summary>Delivers rubble only to a chest, pile or placed crate, even if the worker's jobs have changed.</summary>
    public bool DeliverStone(Worker w, float dt) {
        if (!w.TunnelStone) return false;
        if (w.Bag["stone"] > 0) {
            var dest = world.Find(w.Destination);
            if (dest == null || dest.CaveFloor != null || Array.IndexOf(World.Stores, dest.Kind) < 0 || world.Intake(dest, "stone", false, null) == null) {
                dest = world.Time >= w.LookAgain ? Storage(w) : null;
                if (dest == null) {
                    if (world.Time >= w.LookAgain) w.LookAgain = world.Time + .25f;
                    w.Status = "Tunnel rubble needs accepting storage";
                    w.Destination = 0;
                    return true;
                }
            }
            w.Destination = dest.Id;
            w.Status = "Carrying tunnel rubble to storage";
            if (!world.Walk(w, dest.Pos, dt)) return true;
            w.Bag.TransferTo(dest.Inventory, "stone", w.Bag["stone"], true);
            if (w.Bag["stone"] > 0) return true;
            World.Emptied(w);
        }
        w.TunnelStone = false;
        w.Destination = 0;
        FinishClearing();
        return true;
    }

    /// <summary>A worker dismissed while hauling leaves their rubble for another tunnel worker to pick up.</summary>
    private bool RecoverStone(Worker w, float dt) {
        foreach (var box in world.ThingsOf(ThingKind.Grave)) {
            if (!box.TunnelStone || box.Inventory.Free("stone") == 0) continue;
            w.Status = "Picking up a dropped tunnel rubble load";
            if (world.Walk(w, box.Pos, dt) && box.Inventory.TransferTo(w.Bag, "stone", Worker.BagStack, true) > 0) {
                if (box.Inventory["stone"] == 0) box.TunnelStone = false;
                StartStoneLoad(w);
            }
            return true;
        }
        return false;
    }

    private static void StartStoneLoad(Worker w) {
        w.TunnelStone = true;
        w.Destination = 0;
    }

    private Thing? Storage(Worker w) {
        Thing? best = null;
        float distance = 0;
        foreach (var kind in World.Stores)
            foreach (var store in world.ThingsOf(kind)) {
                if (store.CaveFloor != null || world.Intake(store, "stone", false, null) == null) continue;
                float next = w.Pos.DistanceSquaredTo(store.Pos);
                if (best == null || next < distance) { best = store; distance = next; }
            }
        return best;
    }

    public void FinishClearing() {
        var project = world.Tunnel;
        if (project.Site is not { TunnelStage: TunnelStage.ClearRubble, TunnelRubble: 0 } site || site.Progress < project.StageSeconds) return;
        foreach (var worker in world.Workers) if (worker.TunnelStone) return;
        foreach (var box in world.ThingsOf(ThingKind.Grave)) if (box.TunnelStone && box.Inventory["stone"] > 0) return;
        project.FinishClearing(site);
    }
}
