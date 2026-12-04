using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Works at the tunnel face and carries shattered rock to settlement storage.</summary>
internal sealed class TunnelJobs(World world) {
    public const int RubbleStack = 64;
    internal const int SecondPileCapacity = 28;
    internal const float ShovelStrokeSeconds = 1.6f, PickUpSeconds = .85f;
    private static readonly float PickStrokeSeconds = ActorAnimation.Duration(ActorAction.SteelMine);
    private const float PickStep = .18f, PickArrival = .055f;
    private const float PickupStagger = .08f;
    private const float ShovelRecovered = 1.39f, ShovelStepAt = .22f, ShovelReachLimit = .35f, ShovelArrival = .09f;

    internal static bool ValidWorker(Worker worker) => worker.TunnelPile is >= 0 and <= 2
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
        if (stage == TunnelStage.BuildLining || w.TunnelPile != 0) ResetPose(w);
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
        if (stage == TunnelStage.UtilityTunnel) return Dig(w, site, spot, dt);
        if (!world.Walk(w, spot, dt, .45f, exact: true)) return true;
        w.WorkState = WorkerWorkState.Hammering;
        project.Work(site, dt);
        return true;
    }

    private bool Dig(Worker w, Thing site, Vector2 stand, float dt) {
        float distance = w.Pos.DistanceTo(stand);
        if (w.TunnelWorkClock >= PickStrokeSeconds || distance > .6f) w.TunnelWorkClock = 0;
        if (w.TunnelWorkClock == 0 && distance > PickStep) w.TunnelRepositioning = true;
        if (w.TunnelRepositioning) {
            // Close the last step slowly enough to shift weight onto the leading foot.
            float step = distance < .55f ? dt * .38f : dt;
            if (!world.Walk(w, stand, step, PickArrival, exact: true)) {
                if (w.WorkState != WorkerWorkState.Blocked) w.WorkState = WorkerWorkState.TunnelStepping;
                return true;
            }
            w.TunnelRepositioning = false;
        }
        w.WorkState = WorkerWorkState.Digging;
        w.TunnelWorkClock = Math.Min(w.TunnelWorkClock + dt, PickStrokeSeconds);
        world.Tunnel.Work(site, dt);
        return true;
    }

    private bool Clear(Worker w, Thing site, float dt) {
        var project = world.Tunnel;
        var (crew, index, rank, shovel) = ClearingCrew(w, site);
        float work = site.Progress >= project.StageSeconds ? 0 : ShovelTime(site, dt);
        if (site.TunnelRubble > 0 && (crew <= 1 || !shovel || work <= 0 || w.TunnelPickup))
            return CollectFromPile(w, site, crew <= 1 ? 1 : rank % 2 + 1, index, dt);
        if ((crew <= 1 || !shovel || work <= 0) && RecoverStone(w, dt)) { ResetPose(w); return true; }
        if (site.Progress >= project.StageSeconds) {
            w.Status = "Waiting for the last rubble load to reach storage";
            ResetPose(w);
            return false;
        }
        if (!shovel && crew > 1) {
            ResetPose(w);
            w.Status = "Waiting by a tunnel rubble pile";
            world.Walk(w, PickupStand(site, rank % 2 + 1), dt, .25f, exact: true);
            return true;
        }
        switch (world.Equip(w, "shovel", site, dt)) {
            case World.Kit.Busy: ResetPose(w); return true;
            case World.Kit.Lacking: ResetPose(w); return false;
        }
        var spot = project.WorkSpot(TunnelStage.ClearRubble, project.ClearingProgress, rank);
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
        w.Status = "Shovelling at the tunnel face";
        w.WorkState = WorkerWorkState.TunnelShoveling;
        int pile = rank % 2 + 1;
        if (starting) w.TunnelWorkClock = rank % 3 * ShovelStrokeSeconds / 3;
        w.TunnelPile = pile;
        w.TunnelPickup = false;
        w.TunnelWorkClock = (w.TunnelWorkClock + work) % ShovelStrokeSeconds;
        if (project.Work(site, work)) {
            site.TunnelRubble = RubbleStack;
            site.TunnelRubbleSecond = SecondPileCapacity;
            site.TunnelRubbleAt = project.ClearingProgress;
            world.Got("stone");
        }
        return true;
    }

    /// <summary>Leaves room for the next hourly batch before allowing that hour to finish.</summary>
    private float ShovelTime(Thing site, float dt) {
        if (site.TunnelRubble == 0) return dt;
        float hour = world.Data.HourSeconds;
        float next = (MathF.Floor(site.Progress / hour) + 1) * hour;
        return Math.Clamp(next - .01f - site.Progress, 0, dt);
    }

    /// <summary>Shares the work among the workers who can clear now, with equipped shovelers first.</summary>
    private (int Count, int Index, int Rank, bool Shovel) ClearingCrew(Worker w, Thing site) {
        int crew = 0, equipped = 0, crewBefore = 0, equippedBefore = 0, readyBefore = 0;
        bool before = true;
        foreach (var other in world.Workers) {
            if (other == w) before = false;
            if (other != w && !CanClearNow(other, site)) continue;
            crew++;
            if (before) crewBefore++;
            if (other.Bag.Count > 0) continue;
            if (before) readyBefore++;
            if (other.Tool != "steel_shovel") continue;
            equipped++;
            if (before) equippedBefore++;
        }
        int shovelSlots = (crew + 1) / 2;
        if (w.Tool == "steel_shovel" && equippedBefore < shovelSlots) return (crew, crewBefore, equippedBefore, true);
        int unequippedBefore = readyBefore - equippedBefore;
        bool fetching = equipped < shovelSlots && world.StationsHold("shovel");
        if (w.Tool != "steel_shovel" && fetching && equipped + unequippedBefore < shovelSlots)
            return (crew, crewBefore, equipped + unequippedBefore, true);
        bool needsFirstShovel = equipped == 0 && readyBefore == 0 && site.TunnelRubble == 0;
        int fetchingBefore = fetching ? Math.Min(unequippedBefore, shovelSlots - equipped) : 0;
        return (crew, crewBefore, crewBefore - Math.Min(equippedBefore, shovelSlots) - fetchingBefore, needsFirstShovel);
    }

    private bool CanClearNow(Worker worker, Thing site) => world.OnDuty(worker) && worker.WageDebt <= 0
        && worker.Away == 0 && worker.Commute == 0 && World.HasDuty(worker, site.Id, JobKind.TunnelWork)
        && worker.InHand is not (HaulGroup or Duty { Job: not JobKind.TunnelWork });

    /// <summary>Walks to an unclaimed pile and picks up at most one worker load.</summary>
    private bool CollectFromPile(Worker w, Thing site, int preferred, int index, float dt) {
        w.TunnelRepositioning = false;
        int pile = w.TunnelPickup ? w.TunnelPile : preferred;
        if (!CanPickUp(w, site, pile, out var spot)) {
            pile = 3 - pile;
            if (!CanPickUp(w, site, pile, out spot)) return WaitForPickup(w, site, preferred, index, dt);
        }
        float stagger = -PickupStagger * Math.Abs(w.Id % 3);
        if (!w.TunnelPickup || w.TunnelPile != pile) w.TunnelWorkClock = stagger;
        w.TunnelPile = pile;
        w.TunnelPickup = true;
        w.Status = "Picking up tunnel rubble";
        if (!world.Walk(w, spot, dt, .25f, exact: true)) {
            if (w.WorkState == WorkerWorkState.Blocked) ResetPose(w);
            else w.TunnelWorkClock = stagger;
            return true;
        }
        w.TunnelWorkClock += dt;
        if (w.TunnelWorkClock < 0) return true;
        w.WorkState = WorkerWorkState.TunnelPicking;
        if (w.TunnelWorkClock < PickUpSeconds) return true;
        int taken = w.Bag.Add("stone", Math.Min(TunnelProject.RubbleInPile(site, pile), Worker.BagStack));
        site.TunnelRubble -= taken;
        if (pile == 2) site.TunnelRubbleSecond -= taken;
        if (site.TunnelRubble == 0) site.TunnelRubbleAt = 0;
        if (taken > 0) StartStoneLoad(w);
        ResetPose(w);
        return true;
    }

    /// <summary>Only one worker may approach a pile at a time, including while they walk to it.</summary>
    private bool CanPickUp(Worker w, Thing site, int pile, out Vector2 spot) {
        spot = default;
        if (TunnelProject.RubbleInPile(site, pile) <= 0) return false;
        foreach (var other in world.Workers) {
            if (!other.TunnelPickup || other.TunnelPile != pile || !CanClearNow(other, site) || other.Bag.Count > 0) continue;
            // The first claimant also wins when an older save contains more than one.
            if (other != w) return false;
            break;
        }
        spot = PickupStand(site, pile);
        if (world.CanStand(spot)) return true;
        var at = world.Tunnel.RubblePile(site, pile);
        var inwardSide = pile == 1 ? TunnelTerrain.Side : -TunnelTerrain.Side;
        spot = at + inwardSide * .55f;
        if (world.CanStand(spot)) return true;
        spot = at - (TunnelTerrain.Inward - inwardSide) * .44f;
        return world.CanStand(spot);
    }

    /// <summary>Leaves the picking worker room to plant their feet, even when everyone is waiting on one pile.</summary>
    private bool WaitForPickup(Worker w, Thing site, int preferred, int index, float dt) {
        ResetPose(w);
        w.Status = "Waiting for room to pick up tunnel rubble";
        var pile = world.Tunnel.RubblePile(site, preferred);
        float along = Math.Max(-3.65f, TunnelTerrain.Along(pile) - 1.9f - index / 2 * .88f);
        var spot = TunnelTerrain.At(along, index % 2 == 0 ? -.67f : .67f);
        world.Walk(w, spot, dt, .25f, exact: true);
        return true;
    }

    private Vector2 PickupStand(Thing site, int pile) => world.Tunnel.RubblePile(site, pile) - TunnelTerrain.Inward * .5f;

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
