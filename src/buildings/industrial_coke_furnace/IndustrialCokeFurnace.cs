using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace ChopChopMeow;

/// <summary>Melts a charge of Steel bars with Coke, then lets an operator pour it into a mold.</summary>
internal sealed class IndustrialCokeFurnace(World world) {
    internal const string SteelBar = "steel_bar", Waste = "steel_waste", Beam = "steel_beam";
    internal const string RefillBurnCue = "coke_furnace_refill_burn", SpillCue = "coke_furnace_spill";
    internal const string RefillSound = "start_fire", PourSound = "torch_out", IncidentSound = "torch_out";
    internal const float Footprint = 2.18f, StandReach = .24f, CarryOutDistance = .95f;
    private const float MoldGap = .37f;
    internal static readonly Vector2 RefillStand = new(-1.25f, .22f), PourStand = new(1.23f, -.32f);
    internal static readonly Vector2 BodyCenter = new(0, -.62f), MoldCenter = new(0, 1.05f), SpillCenter = new(.90f, .56f);
    internal const float PourSeconds = 2.15f;
    private const float RefillSeconds = 2.6f, RemeltSeconds = 2.8f;
    private static readonly Vector2 BodyHalfSize = new(.85f, .64f);
    private const float BurnRadius = 1.18f, RefillDamage = 18, SpillDamage = 28;
    private readonly List<WorkerSafetyInjury> burnInjuries = new();
    private readonly List<PlayerState> burnedPlayers = new();

    internal void RegisterWarning() => world.WorkerSafety.RegisterWarning(ThingKind.IndustrialCokeFurnace, new(
        "An ordinary operator can be burned while refilling, leave a defective casting, or spill hot steel and burn anyone nearby.",
        "A Skilled worker prevents these incidents."));

    internal CastingPattern Pattern(Thing furnace) => world.Data.Castings[PatternId(furnace)];
    internal static string PatternId(Thing furnace) => furnace.CastingMold ?? Beam;
    internal static bool Takes(string item) => item is SteelBar or BeehiveCokeOven.Coke;
    internal static Vector2 MoldAt(Thing furnace) => furnace.ToWorld(MoldCenter);
    internal static Vector2 Stand(Thing furnace, CastingAction action) => furnace.ToWorld(action == CastingAction.Pour ? PourStand : RefillStand);
    internal bool AtStand(Thing furnace, CastingAction action) =>
        world.Near(furnace, StandReach, Stand(furnace, action)) && !world.Occupied;

    // Route operators around the working parts. The bed itself must remain accessible to lift and carry a beam.
    private static readonly Vector2 FrameHalfSize = new(1.06f, 1.16f), FrameCenter = new(0, -.20f);
    private static readonly Vector2 MoldHalfSize = new(1.80f, .46f);

    internal static readonly float ApproachRadius = (MoldCenter + MoldHalfSize).Length();

    internal static bool Approach(Thing furnace, Vector2 from, Vector2 destination) {
        var refill = furnace.ToWorld(RefillStand);
        var pour = furnace.ToWorld(PourStand);
        if (destination == refill || destination == pour) return !Blocks(furnace, from, working: true);
        // Leaving a stand during the melt needs the same clearance as walking to the other side to pour.
        return (from.DistanceSquaredTo(refill) < StandReach * StandReach || from.DistanceSquaredTo(pour) < StandReach * StandReach)
            && !Blocks(furnace, from, working: true) && !Blocks(furnace, destination, working: true);
    }

    internal static bool Blocks(Thing furnace, Vector2 at, bool working = false) {
        var local = (at - furnace.Pos).Rotated(-furnace.Rotation);
        return working ? Inside(local - FrameCenter, FrameHalfSize) || Inside(local - MoldCenter, MoldHalfSize)
            : Inside(local - BodyCenter, BodyHalfSize);
    }

    private static bool Inside(Vector2 offset, Vector2 half) => Math.Abs(offset.X) < half.X && Math.Abs(offset.Y) < half.Y;

    internal static bool Blocks(Thing furnace, Vector2 from, Vector2 to, bool working = false) {
        var start = (from - furnace.Pos).Rotated(-furnace.Rotation);
        var step = (to - from).Rotated(-furnace.Rotation);
        return working ? Crosses(start - FrameCenter, step, FrameHalfSize) || Crosses(start - MoldCenter, step, MoldHalfSize)
            : Crosses(start - BodyCenter, step, BodyHalfSize);
    }

    private static bool Crosses(Vector2 start, Vector2 step, Vector2 half) {
        float enter = 0, leave = 1;
        return OverlapsBody(start.X, step.X, half.X, ref enter, ref leave) && OverlapsBody(start.Y, step.Y, half.Y, ref enter, ref leave);
    }

    private static bool OverlapsBody(float from, float step, float half, ref float enter, ref float leave) {
        if (Math.Abs(step) < .00001f) return Math.Abs(from) < half;
        float a = (-half - from) / step, b = (half - from) / step;
        enter = Math.Max(enter, Math.Min(a, b));
        leave = Math.Min(leave, Math.Max(a, b));
        return enter < leave;
    }

    /// <summary>Releases a departing operator's claim and leaves the charge at the stage before their work.</summary>
    internal void ReleasePlayer(int id) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace))
            if (furnace.Casting is { Worker: false, OperatorId: > 0 } run && run.OperatorId == id)
                Interrupt(furnace, WorkingAction(run.Phase));
    }

    /// <summary>Keeps the returning local player's work and releases absent players before peer IDs can be reused.</summary>
    internal void RestoreLocalOperator(int previousLocalId) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace)) {
            if (furnace.Casting is not { Worker: false, OperatorId: > 0 } run) continue;
            if (run.OperatorId == previousLocalId) furnace.Casting = run with { OperatorId = 1 };
            else Interrupt(furnace, WorkingAction(run.Phase));
        }
    }

    /// <summary>Which hands-on step is available at the current mold.</summary>
    internal static CastingAction NextAction(Thing furnace) => furnace.Casting?.Phase switch {
        null => CastingAction.Refill,
        CastingPhase.Molten => CastingAction.Pour,
        CastingPhase.Defective => CastingAction.Remelt,
        _ => CastingAction.None
    };

    internal void SelectMold(Thing furnace, string mold) {
        if (furnace.Kind != ThingKind.IndustrialCokeFurnace || furnace.Casting != null || !world.Data.Castings.ContainsKey(mold)
            || !world.Reaches(furnace) || world.Busy() || world.Forwarded(Verb.SelectCastingMold, furnace.Id, item: mold)) return;
        furnace.CastingMold = mold == Beam ? null : mold;
    }

    /// <summary>Starts the requested step after the player reaches its stand.</summary>
    internal void Operate(Thing furnace, CastingAction action) {
        if (furnace.Kind != ThingKind.IndustrialCokeFurnace || action is not (CastingAction.Refill or CastingAction.Pour or CastingAction.Remelt)
            || !AtStand(furnace, action) || world.Busy() || world.Forwarded(Verb.OperateCokeFurnace, furnace.Id, count: (int)action)) return;
        if (action != NextAction(furnace) || Blocked(furnace, action) is string) { world.Say(Status(furnace)); return; }
        foreach (var other in world.ThingsOf(ThingKind.IndustrialCokeFurnace))
            if (other.Casting is { Worker: false, OperatorId: > 0 } run && run.OperatorId == world.ActorId) return;
        Start(furnace, action, world.ActorId, false);
    }

    internal bool Work(Worker worker, Thing furnace, float dt) {
        var action = NextAction(furnace);
        if (furnace.Casting is { OperatorId: > 0 } run) {
            if (!run.Worker || run.OperatorId != worker.Id) { worker.Status = "Waiting for the furnace operator"; return false; }
            action = WorkingAction(run.Phase);
        } else if (action == CastingAction.None || Blocked(furnace, action) != null) {
            worker.Status = Status(furnace);
            return false;
        }
        if (!world.HandsFree(worker, dt)) return true;
        worker.Status = action == CastingAction.Pour ? "Going to the mold" : "Going to the furnace";
        if (!world.Walk(worker, Stand(furnace, action), dt, StandReach / 2, exact: true)) return true;
        worker.WorkState = WorkerWorkState.OperatingCokeFurnace;
        worker.Status = WorkingStatus(action);
        if (furnace.Casting is not { OperatorId: > 0 }) Start(furnace, action, worker.Id, true);
        return true;
    }

    private static void Start(Thing furnace, CastingAction action, int id, bool worker) {
        furnace.Progress = 0;
        furnace.Casting = new(action switch {
            CastingAction.Refill => CastingPhase.Refilling,
            CastingAction.Pour => CastingPhase.Pouring,
            _ => CastingPhase.Remelting
        }, OperatorId: id, Worker: worker);
    }

    internal string Status(Thing furnace) => furnace.Casting?.Phase switch {
        CastingPhase.Refilling => WorkingStatus(CastingAction.Refill),
        CastingPhase.Melting => "Melting steel",
        CastingPhase.Defective => furnace.Inventory.Free(BeehiveCokeOven.Coke) < Pattern(furnace).Coke
            ? "Defective casting in the mold · Needs Coke" : "Defective casting in the mold",
        CastingPhase.Pouring => WorkingStatus(CastingAction.Pour),
        CastingPhase.Remelting => WorkingStatus(CastingAction.Remelt),
        _ => Blocked(furnace, NextAction(furnace)) ?? (furnace.Casting?.Phase switch {
            CastingPhase.Molten => "Molten steel ready to pour",
            _ => "Ready to refill"
        })
    };

    private static string WorkingStatus(CastingAction action) => action switch {
        CastingAction.Refill => "Refilling the furnace",
        CastingAction.Pour => "Pouring into the mold",
        _ => "Returning the defective casting to the furnace"
    };

    internal string? Blocked(Thing furnace, CastingAction action) {
        if (action == CastingAction.None) return null;
        var pattern = Pattern(furnace);
        bool refilling = action is CastingAction.Refill or CastingAction.Remelt;
        if (action != CastingAction.Remelt && MoldOccupied(furnace, pattern)) return "Clear the mold before casting";
        if (refilling && furnace.Inventory.Free(BeehiveCokeOven.Coke) < pattern.Coke) return "Needs Coke";
        if (action == CastingAction.Refill && furnace.Inventory.Free(SteelBar) < pattern.SteelBars) return "Needs Steel bars";
        if (action == CastingAction.Pour && furnace.Inventory.SlotRoom(Waste) < 1) return "Clear the Steel waste slot";
        if (action == CastingAction.Pour && pattern.HeavyPart == null && furnace.Inventory.SlotRoom(PatternId(furnace)) < 1)
            return "Clear the casting output";
        return null;
    }

    private bool MoldOccupied(Thing furnace, CastingPattern pattern) {
        if (pattern.HeavyPart is not ThingKind part) return false;
        var mold = MoldAt(furnace);
        var load = HeavyLoad.Of(part)!.Value;
        foreach (var beam in world.ThingsOf(part)) {
            var local = (beam.Pos - mold).Rotated(-furnace.Rotation);
            float angle = beam.Rotation - furnace.Rotation;
            float along = Math.Abs(Mathf.Cos(angle)), across = Math.Abs(Mathf.Sin(angle));
            float width = load.Width / 2;
            if (Math.Abs(local.X) < load.HalfLength * (1 + along) + width * across
                && Math.Abs(local.Y) < MoldGap + load.HalfLength * across + width * along) return true;
        }
        return false;
    }

    private static CastingAction WorkingAction(CastingPhase phase) => phase switch {
        CastingPhase.Refilling => CastingAction.Refill,
        CastingPhase.Pouring => CastingAction.Pour,
        _ => CastingAction.Remelt
    };

    internal void Tick(float dt) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace)) {
            if (furnace.Casting is not { } run) continue;
            if (run.Phase == CastingPhase.Melting) {
                furnace.Progress += dt / Pattern(furnace).MeltSeconds;
                if (furnace.Progress >= 1) {
                    furnace.Progress = 0;
                    furnace.Casting = new(CastingPhase.Molten);
                }
            } else if (run.OperatorId > 0) TickOperator(furnace, run, dt);
        }
    }

    private void TickOperator(Thing furnace, CastingRun run, float dt) {
        var action = WorkingAction(run.Phase);
        Worker? worker = null;
        PlayerState? player = null;
        if (run.Worker) {
            foreach (var candidate in world.Workers)
                if (candidate.Id == run.OperatorId) { worker = candidate; break; }
        } else player = world.PlayerById(run.OperatorId);
        bool working = run.Worker ? worker is { WorkState: WorkerWorkState.OperatingCokeFurnace, HeavyCarryId: 0 } && worker.Assignment == furnace.Id
            && worker.Pos.DistanceSquaredTo(Stand(furnace, action)) <= StandReach * StandReach
            : player != null && PlayerStillWorking(player, furnace, action);
        if (!working || Blocked(furnace, action) != null) { Interrupt(furnace, action); return; }
        float seconds = action == CastingAction.Refill ? RefillSeconds : action == CastingAction.Pour ? PourSeconds : RemeltSeconds;
        furnace.Progress += dt * (worker?.WorkRate ?? 1) / seconds;
        if (furnace.Progress < 1) return;
        furnace.Progress = 0;
        if (action == CastingAction.Pour) Pour(furnace, worker, player);
        else Refill(furnace, action, worker, player);
    }

    private static void Interrupt(Thing furnace, CastingAction action) {
        furnace.Progress = 0;
        furnace.Casting = action switch {
            CastingAction.Pour => new(CastingPhase.Molten),
            CastingAction.Remelt => new(CastingPhase.Defective),
            _ => null
        };
    }

    private bool PlayerStillWorking(PlayerState player, Thing furnace, CastingAction action) {
        using var acting = world.ActAs(player);
        // A guest's work command brings their position to the stand, so arriving may mark them as moving on the first tick.
        return AtStand(furnace, action) && (furnace.Progress == 0 || !player.Busy);
    }

    private void Refill(Thing furnace, CastingAction action, Worker? worker, PlayerState? player) {
        var pattern = Pattern(furnace);
        furnace.Inventory.Remove(BeehiveCokeOven.Coke, pattern.Coke);
        if (action == CastingAction.Refill) furnace.Inventory.Remove(SteelBar, pattern.SteelBars);
        furnace.Casting = new(CastingPhase.Melting);
        bool burnt = worker?.Tier != WorkerTier.Skilled && RefillBurn(furnace.Id, furnace.BatchNumber);
        if (burnt) Burn(furnace, Stand(furnace, action), worker, player, spilling: false);
        else world.Play(RefillSound, furnace.Pos);
    }

    private void Pour(Thing furnace, Worker? worker, PlayerState? player) {
        var outcome = PourOutcome(furnace.Id, furnace.BatchNumber, worker?.Tier);
        furnace.BatchNumber++;
        furnace.Casting = outcome == CastingOutcome.Defective ? new(CastingPhase.Defective) : null;
        if (outcome == CastingOutcome.Spill) {
            furnace.Inventory.Add(Waste, 1);
            world.Got(Waste);
            Burn(furnace, furnace.ToWorld(SpillCenter), worker, player, spilling: true);
        } else {
            world.Play(PourSound, MoldAt(furnace));
            if (outcome == CastingOutcome.Defective) {
                world.SayToAll("The mold left a defective casting. It can be remelted.");
                return;
            }
            string id = PatternId(furnace);
            if (Pattern(furnace).HeavyPart is ThingKind part) world.Add(part, MoldAt(furnace), 1, furnace.Rotation);
            else furnace.Inventory.Add(id, 1);
            world.Got(id);
            furnace.Rounds++;
        }
    }

    private void Burn(Thing furnace, Vector2 at, Worker? worker, PlayerState? player, bool spilling) {
        burnInjuries.Clear();
        burnedPlayers.Clear();
        if (spilling) {
            world.Play("anvil_work", at);
            foreach (var nearby in world.Workers)
                if (nearby.Passage == Passage.None && nearby.Pos.DistanceSquaredTo(at) <= BurnRadius * BurnRadius
                    && world.Mines.PassageAt(nearby.Pos) == null) burnInjuries.Add(new(nearby, SpillDamage));
            foreach (var nearby in world.Players)
                if (nearby.CaveFloor == null && nearby.Sheltered == 0 && nearby.BoatId == 0 && nearby.Health > 0
                    && world.BodyOf(nearby).DistanceSquaredTo(at) <= BurnRadius * BurnRadius
                    && world.Mines.PassageAt(nearby.Pos) == null) burnedPlayers.Add(nearby);
        } else {
            if (worker != null) burnInjuries.Add(new(worker, RefillDamage));
            if (player != null) burnedPlayers.Add(player);
        }
        float damage = spilling ? SpillDamage : RefillDamage;
        foreach (var victim in burnedPlayers) world.BurnByStation(victim, at, damage);
        string cause = spilling ? "Hot steel spilled from the mold and left Steel waste." : "The operator was burned while refilling.";
        if (burnedPlayers.Count > 0 && spilling) cause += " A player nearby was burned.";
        world.WorkerSafety.Report(furnace, at, worker, cause, spilling ? SpillCue : RefillBurnCue,
            IncidentSound, CollectionsMarshal.AsSpan(burnInjuries));
    }

    internal static bool RefillBurn(int furnace, int attempt) => Thing.Variation(furnace, attempt * 2) < .04f;

    internal static CastingOutcome PourOutcome(int furnace, int attempt, WorkerTier? tier = null) {
        if (tier == WorkerTier.Skilled) return CastingOutcome.Sound;
        float draw = Thing.Variation(furnace, attempt * 2 + 1);
        return draw < .04f ? CastingOutcome.Spill : draw < .16f ? CastingOutcome.Defective : CastingOutcome.Sound;
    }

    internal bool Valid(Thing furnace) {
        if (furnace.Kind != ThingKind.IndustrialCokeFurnace) return furnace.Casting == null && furnace.CastingMold == null;
        if (!world.Data.Castings.ContainsKey(PatternId(furnace)) || furnace.BatchNumber < 0 || furnace.Recipe != ""
            || furnace.Batches != 0 || furnace.Processing || !(furnace.Progress is >= 0 and < 1)) return false;
        if (furnace.Casting is not { } run) return furnace.Progress == 0;
        return run.Phase switch {
            CastingPhase.Refilling or CastingPhase.Pouring or CastingPhase.Remelting => run.OperatorId > 0,
            CastingPhase.Melting => run is { OperatorId: 0, Worker: false },
            CastingPhase.Defective or CastingPhase.Molten => run is { OperatorId: 0, Worker: false } && furnace.Progress == 0,
            _ => false
        };
    }
}
