using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Works at the tunnel face and carries shattered rock to settlement storage.</summary>
internal sealed class TunnelJobs(World world) {
    public const int RubbleStack = 64;
    internal const int SecondPileCapacity = 28;
    internal const float ShovelStrokeSeconds = 1.6f, PickUpSeconds = .85f;
    private static readonly float PickStrokeSeconds = ActorAnimation.Duration(ActorAction.SteelMine),
        HammerStrokeSeconds = ActorAnimation.Duration(ActorAction.Hammer);
    private const float StrikeStep = .18f, StrikeArrival = .055f;
    private const float PickupStagger = .08f, PickupReach = .77f;
    private const float ShovelRecovered = 1.39f, ShovelStepAt = .22f, ShovelReachLimit = .35f, ShovelArrival = .09f;

    internal static bool ValidWorker(Worker worker, int pileLimit) => worker.TunnelPile >= 0
        && worker.TunnelPile <= (worker.TunnelPickup ? pileLimit : 2)
        && (worker.TunnelPickup ? worker.TunnelPile != 0
            && worker.TunnelWorkClock >= -2 * PickupStagger && worker.TunnelWorkClock < PickUpSeconds
            : worker.TunnelWorkClock is >= 0 and < ShovelStrokeSeconds)
        && (worker.TunnelPile != 0 || worker.TunnelWorkClock <= PickStrokeSeconds);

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
        if (stage == TunnelStage.ClearRubble) return Clear(w, site, dt);
        if (w.TunnelPile != 0) ResetPose(w);
        switch (world.Equip(w, tool, site, dt, tier: stage == TunnelStage.BuildLining ? 2 : 0)) {
            case World.Kit.Busy: ResetPose(w); return true;
            case World.Kit.Lacking: ResetPose(w); return false;
        }
        float progress = stage switch {
            TunnelStage.UtilityTunnel => project.ExcavationProgress,
            _ => project.LiningProgress
        };
        w.Status = stage switch {
            TunnelStage.UtilityTunnel => "Digging the utility tunnel",
            _ => "Building the tunnel lining"
        };
        int index = 0;
        foreach (var other in world.Workers) {
            if (other == w) break;
            if (World.HasDuty(other, site.Id, JobKind.TunnelWork)) index++;
        }
        Vector2 spot = project.WorkSpot(stage, progress, index);
        bool lining = stage == TunnelStage.BuildLining;
        float stroke = lining ? HammerStrokeSeconds : PickStrokeSeconds;
        float distance = w.Pos.DistanceTo(spot);
        // A mason stays planted until the hammer recovers, even when the next brick is a full step away.
        if (w.TunnelWorkClock >= stroke || distance > (lining ? 1.2f : .6f)) w.TunnelWorkClock = 0;
        if (w.TunnelWorkClock == 0 && distance > StrikeStep) w.TunnelRepositioning = true;
        if (w.TunnelRepositioning) {
            // Close the last step slowly enough to shift weight onto the leading foot.
            float step = distance < .55f ? dt * .38f : dt;
            if (!world.Walk(w, spot, step, StrikeArrival, exact: true)) {
                if (w.WorkState != WorkerWorkState.Blocked) w.WorkState = WorkerWorkState.TunnelStepping;
                return true;
            }
            w.TunnelRepositioning = false;
        }
        w.WorkState = lining ? WorkerWorkState.Hammering : WorkerWorkState.Digging;
        float worked = dt * w.WorkRate;
        w.TunnelWorkClock = Math.Min(w.TunnelWorkClock + worked, stroke);
        project.Work(site, worked);
        return true;
    }

    private bool Clear(Worker w, Thing site, float dt) {
        var project = world.Tunnel;
        var (crew, index, shovel, crewHasShovel) = ClearingCrew(w, site);
        w.TunnelBox = 0;
        bool finished = site.Progress >= project.StageSeconds;
        if (finished && FinishShovelStroke(w, site, ref dt)) return true;
        if (crew == 1 || !shovel || finished || w.TunnelPickup) {
            if (site.TunnelRubble > 0 && CollectFromPile(w, site, index, dt)) return true;
            if (RecoverStone(w, site, dt)) return true;
        }
        if (finished) {
            ResetPose(w);
            w.Status = "Waiting for the last rubble load to reach storage";
            return false;
        }
        switch (world.Equip(w, "shovel", site, dt)) {
            case World.Kit.Busy: ResetPose(w); return true;
            case World.Kit.Lacking:
                if (site.TunnelRubble > 0 && CollectFromPile(w, site, index, dt)) return true;
                ResetPose(w);
                // Without a shovel in the crew no rubble comes, so keep the missing tool as the worker's status.
                if (w.Jobs.Count > 1 || crew == 1 || shovel || !crewHasShovel) return false;
                w.Status = "Waiting for tunnel rubble to carry";
                world.Walk(w, project.GrowingPile(index % 2 + 1) - TunnelTerrain.Inward * .8f, dt, .25f, exact: true);
                return true;
        }
        if (w.TunnelPickup) ResetPose(w);
        var spot = project.WorkSpot(TunnelStage.ClearRubble, project.ClearingProgress, index);
        bool starting = w.TunnelPile == 0 || w.TunnelPickup;
        // A shoveller plants their feet for the stroke. Once recovered, take the whole step instead of nudging
        // forward every time the growing face is just outside the arrival radius. Pause the stroke while stepping.
        float distance = w.Pos.DistanceSquaredTo(spot);
        if (starting || w.TunnelRepositioning || distance > ShovelReachLimit * ShovelReachLimit
            || w.TunnelWorkClock >= ShovelRecovered && distance > ShovelStepAt * ShovelStepAt) {
            w.TunnelRepositioning = true;
            w.Status = "Moving up to the tunnel face";
            if (!world.Walk(w, spot, dt, ShovelArrival, exact: true)) {
                if (w.WorkState != WorkerWorkState.Blocked) w.WorkState = WorkerWorkState.TunnelStepping;
                return true;
            }
            w.TunnelRepositioning = false;
        }
        int pile = index % 2 + 1;
        if (starting) w.TunnelWorkClock = index % 3 * ShovelStrokeSeconds / 3;
        w.TunnelPile = pile;
        w.TunnelPickup = false;
        float worked = Math.Min(dt * w.WorkRate, project.StageSeconds - site.Progress);
        w.TunnelWorkClock = (w.TunnelWorkClock + worked) % ShovelStrokeSeconds;
        Shovel(w, site, worked);
        dt -= worked / w.WorkRate;
        if (dt > 0) FinishShovelStroke(w, site, ref dt);
        return true;
    }

    private void Shovel(Worker w, Thing site, float dt) {
        w.Status = "Shovelling at the tunnel face";
        w.WorkState = WorkerWorkState.TunnelShoveling;
        if (site.Progress >= world.Tunnel.StageSeconds) return;
        if (world.Tunnel.Work(site, dt)) world.Got("stone");
    }

    /// <summary>A saved stroke is still underway only while the worker holds their shovel at the face.</summary>
    private bool ShovellingAtFace(Worker w) {
        if (w.TunnelPickup || w.TunnelPile == 0 || w.Tool != "steel_shovel" || w.TunnelWorkClock <= 0) return false;
        var face = world.Tunnel.WorkSpot(TunnelStage.ClearRubble, world.Tunnel.ClearingProgress, 0);
        return TunnelTerrain.OnBed(w.Pos, TunnelTerrain.WideHalfWidth)
            && Math.Abs((w.Pos - face).Dot(TunnelTerrain.Inward)) <= ShovelReachLimit;
    }

    /// <summary>Finishes a planted stroke and leaves the rest of the tick for the next action.</summary>
    private bool FinishShovelStroke(Worker w, Thing site, ref float dt) {
        if (!ShovellingAtFace(w)) return false;
        float left = ShovelStrokeSeconds - w.TunnelWorkClock;
        float worked = Math.Min(dt * w.WorkRate, left);
        w.TunnelWorkClock = worked == left ? 0 : (w.TunnelWorkClock + worked) % ShovelStrokeSeconds;
        Shovel(w, site, worked);
        dt -= worked / w.WorkRate;
        if (dt > 0) w.WorkState = WorkerWorkState.Idle;
        return dt <= 0;
    }

    /// <summary>Gives shovel-equipped workers first choice of face work while the rest have stone to carry.</summary>
    private (int Count, int Index, bool Shovel, bool CrewHasShovel) ClearingCrew(Worker w, Thing site) {
        int crew = 0, index = 0, equipped = 0, equippedBefore = 0;
        bool before = true, crewHasShovel = false;
        foreach (var other in world.Workers) {
            if (other == w) before = false;
            if (other != w && !CanClearNow(other, site)) continue;
            crew++;
            if (before) index++;
            if (other.Tool != "steel_shovel") continue;
            crewHasShovel = true;
            if (other.Bag.Count > 0) continue;
            equipped++;
            if (before) equippedBefore++;
        }
        int shovels = site.TunnelRubble > RubbleStack ? 1 : (crew + 1) / 2;
        return (crew, index, w.Tool == "steel_shovel" ? equippedBefore < shovels : equipped == 0 && index == 0, crewHasShovel);
    }

    private bool CanClearNow(Worker worker, Thing site) => world.OnDuty(worker) && worker.WageDebt <= 0 && !world.Rescue.IsRescuing(worker)
        && worker.Passage == Passage.None && World.HasDuty(worker, site.Id, JobKind.TunnelWork)
        && worker.InHand is not (HaulGroup or Duty { Job: not JobKind.TunnelWork });

    /// <summary>Reserves a worker-sized load. Different stands let several carriers lift from the same heap.</summary>
    private bool CollectFromPile(Worker w, Thing site, int index, float dt) {
        int count = site.TunnelPiles?.Length ?? 2;
        int pile = w.TunnelPickup && w.TunnelPile <= count ? w.TunnelPile : 0;
        Vector2 spot = default;
        int load = pile == 0 ? 0 : PickupSize(w, site, pile, index, out spot, out _);
        if (load == 0) {
            float best = float.MaxValue;
            for (int i = 1; i <= count; i++) {
                int available = PickupSize(w, site, i, index, out var stand, out int others);
                if (available == 0 || available < load) continue;
                float score = w.Pos.DistanceSquaredTo(stand) + others * 16;
                if (available == load && score >= best) continue;
                (load, best, pile, spot) = (available, score, i, stand);
            }
            if (load == 0) return false;
        }
        if (FinishShovelStroke(w, site, ref dt)) return true;
        w.TunnelRepositioning = false;
        float stagger = -PickupStagger * Math.Abs(w.Id % 3);
        if (!w.TunnelPickup || w.TunnelPile != pile) w.TunnelWorkClock = stagger;
        w.TunnelPile = pile;
        w.TunnelPickup = true;
        w.Status = "Picking up tunnel rubble";
        // A nearby carrier can nudge someone off their approach stand while their hands can still reach the stones.
        var at = world.Tunnel.RubblePile(site, pile);
        if (w.Pos.DistanceSquaredTo(at) > PickupReach * PickupReach && !world.Walk(w, spot, dt, .12f, exact: true)) {
            if (w.WorkState == WorkerWorkState.Blocked) ResetPose(w);
            else w.TunnelWorkClock = stagger;
            return true;
        }
        w.TunnelWorkClock += dt * w.WorkRate;
        if (w.TunnelWorkClock < 0) return true;
        w.WorkState = WorkerWorkState.TunnelPicking;
        if (w.TunnelWorkClock < PickUpSeconds) return true;
        int taken = w.Bag.Add("stone", load);
        TunnelProject.TakeRubble(site, pile, taken);
        if (taken > 0) StartStoneLoad(w);
        ResetPose(w);
        return true;
    }

    private int PickupSize(Worker w, Thing site, int pile, int index, out Vector2 stand, out int others) {
        stand = default;
        others = 0;
        int ready = TunnelProject.RubbleInPile(site, pile);
        if (ready == 0) return 0;
        bool claimed = w.TunnelPickup && w.TunnelPile == pile;
        foreach (var other in world.Workers) {
            if (other == w && claimed) break;
            if (other != w && other.TunnelPickup && other.TunnelPile == pile && other.Bag.Count == 0 && CanClearNow(other, site))
                others++;
        }
        int load = Math.Min(Worker.BagStack, ready - others * Worker.BagStack);
        if (load <= 0) return 0;
        var at = world.Tunnel.RubblePile(site, pile);
        // Spread the approaches around the heap so carriers can lift from different sides.
        for (int step = 0; step < 5; step++) {
            var offset = (-TunnelTerrain.Inward).Rotated((index + step) * Mathf.Tau / 5) * .60f;
            stand = at + offset;
            if (world.CanStand(stand)) return load;
        }
        return 0;
    }

    private static void ResetPose(Worker w) {
        w.TunnelWorkClock = 0;
        w.TunnelPile = 0;
        w.TunnelPickup = false;
        w.TunnelRepositioning = false;
    }

    /// <summary>Delivers rubble only to a chest, pile or placed crate, even if the worker's jobs have changed.</summary>
    public bool DeliverStone(Worker w, float dt) {
        if (!w.TunnelStone) return false;
        if (w.Bag["stone"] > 0) {
            var dest = world.Find(w.Destination);
            if (dest == null || Array.IndexOf(World.Stores, dest.Kind) < 0 || !TakesRubble(w, dest)) {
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

    /// <summary>
    /// A worker dismissed while hauling leaves their rubble for another tunnel worker to pick up.
    /// One worker at a time goes for each box.
    /// </summary>
    private bool RecoverStone(Worker w, Thing site, float dt) {
        foreach (var box in world.ThingsOf(ThingKind.Grave)) {
            if (!box.TunnelStone || box.Inventory.Free("stone") == 0 || Claimed(box, w, site)) continue;
            if (FinishShovelStroke(w, site, ref dt)) return true;
            ResetPose(w);
            w.TunnelBox = box.Id;
            w.Status = "Picking up a dropped tunnel rubble load";
            if (world.Walk(w, box.Pos, dt) && box.Inventory.TransferTo(w.Bag, "stone", Worker.BagStack, true) > 0) {
                if (box.Inventory["stone"] == 0) box.TunnelStone = false;
                StartStoneLoad(w);
            }
            return true;
        }
        return false;
    }

    private bool Claimed(Thing box, Worker w, Thing site) {
        foreach (var other in world.Workers)
            if (other != w && other.TunnelBox == box.Id && !other.TunnelStone && CanClearNow(other, site)) return true;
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
                if (!TakesRubble(w, store)) continue;
                float next = w.Pos.DistanceSquaredTo(store.Pos);
                if (best == null || next < distance) { best = store; distance = next; }
            }
        return best;
    }

    private bool TakesRubble(Worker worker, Thing store) => store.CaveFloor == null
        && world.Intake(store, "stone", false, null) != null && !world.Tunnel.RubbleSeparates(worker.Pos, store.Pos);

    public void FinishClearing() {
        var project = world.Tunnel;
        if (project.Site is not { TunnelStage: TunnelStage.ClearRubble, TunnelRubble: 0 } site || site.Progress < project.StageSeconds) return;
        foreach (var worker in world.Workers)
            if (worker.TunnelStone || worker.Assignment == site.Id && worker.Bag.Count == 0
                && CanClearNow(worker, site) && ShovellingAtFace(worker)) return;
        foreach (var box in world.ThingsOf(ThingKind.Grave)) if (box.TunnelStone && box.Inventory["stone"] > 0) return;
        project.FinishClearing(site);
    }
}
