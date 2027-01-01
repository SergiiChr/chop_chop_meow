using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace ChopChopMeow;

/// <summary>Keeps a pot of steel hot between casts and measures the share poured into each mold.</summary>
internal sealed class IndustrialCokeFurnace(World world) {
    internal const string SteelBar = "steel_bar", Waste = "steel_waste", Beam = "steel_beam";
    internal const string RefillBurnCue = "coke_furnace_refill_burn", SpillCue = "coke_furnace_spill";
    internal const string RefillSound = "start_fire", PourSound = "steel_pour", OverflowSound = "steel_overflow", SplashSound = "steel_splash";
    internal const float Footprint = 2.18f, StandReach = .24f, CarryOutDistance = .95f;
    private const float MoldGap = .37f;
    internal static readonly Vector2 RefillStand = new(-1.25f, .22f), PourStand = new(1.23f, -.32f);
    internal static readonly Vector2 BodyCenter = new(0, -.62f), MoldCenter = new(0, 1.05f), SpillCenter = new(.90f, .56f);
    internal static readonly Vector2 OutputCenter = new(0, 1.62f);
    internal const int Capacity = 18, PanSize = 6;
    internal const float HeatTime = 14, MeltTime = 2, CokeTime = 60, PourSeconds = 4.8f;
    internal const float OpenTap = .13f, GreenStart = .47f, GreenEnd = .59f;
    internal const float RefillSeconds = 2.6f, FirstBar = .414f, SlideOut = .385f;
    private const float TipSeconds = 1.9f;
    // Leave the lifting path along the mold clear, including the beam's rear flange.
    private static readonly Vector2 SolidCenter = new(0, -.214f), BodyHalfSize = new(1.015f, 1.046f);
    private const float BurnRadius = 1.18f, RefillDamage = 18, SpillDamage = 28;
    private readonly List<WorkerSafetyInjury> burnInjuries = new();
    private readonly List<PlayerState> burnedPlayers = new();

    internal void RegisterWarning() => world.WorkerSafety.RegisterWarning(ThingKind.IndustrialCokeFurnace, new(
        "An ordinary operator can be burned while refilling, underfill the mold, or overfill it and burn anyone nearby.",
        "A Skilled worker prevents these incidents."));

    internal CastingPattern Pattern(Thing furnace) => world.Data.Castings[PatternId(furnace)];
    internal static string PatternId(Thing furnace) => furnace.CastingMold ?? Beam;
    internal static bool Takes(string item) => item is SteelBar or BeehiveCokeOven.Coke;
    internal static Vector2 OutputAt(Thing furnace) => furnace.ToWorld(OutputCenter);
    internal static Vector2 Stand(Thing furnace, CastingAction action) => furnace.ToWorld(action is CastingAction.Pour or CastingAction.Tip ? PourStand : RefillStand);
    internal Vector2 WorkSpot(Thing furnace, CastingAction action) =>
        action == CastingAction.Remelt && furnace.Casting?.Phase is CastingPhase.Defective or CastingPhase.Remelting
            ? CastingReturn.Stand(furnace, Pattern(furnace).SteelBars) : Stand(furnace, action);

    internal bool AtStand(Thing furnace, CastingAction action) =>
        world.Near(furnace, action == CastingAction.Remelt ? CastingReturn.Reach : StandReach, WorkSpot(furnace, action)) && !world.Occupied;

    // Route operators around the working parts. The bed itself must remain accessible to lift and carry a beam.
    private static readonly Vector2 FrameHalfSize = new(1.06f, 1.16f), FrameCenter = new(0, -.20f);
    private static readonly Vector2 PanCenter = new(-1.19f, -.24f), PanHalfSize = new(.22f, .355f);
    private static readonly Vector2 BedCenter = (MoldCenter + OutputCenter) * .5f, BedHalfSize = new(1.80f, .725f);

    internal static readonly float ApproachRadius = (BedCenter + BedHalfSize).Length();

    internal static bool Approach(Thing furnace, Vector2 from, Vector2 destination) {
        var refill = furnace.ToWorld(RefillStand);
        var pour = furnace.ToWorld(PourStand);
        if (destination == refill || destination == pour || CastingReturn.Approaching(furnace, destination))
            return !Blocks(furnace, from, working: true);
        // Leaving a stand during the melt needs the same clearance as walking to the other side to pour.
        return (from.DistanceSquaredTo(refill) < StandReach * StandReach || from.DistanceSquaredTo(pour) < StandReach * StandReach)
            && !Blocks(furnace, from, working: true) && !Blocks(furnace, destination, working: true);
    }

    internal static bool Blocks(Thing furnace, Vector2 at, bool working = false) {
        var local = (at - furnace.Pos).Rotated(-furnace.Rotation);
        return working ? Inside(local - FrameCenter, FrameHalfSize) || Inside(local - PanCenter, PanHalfSize) || Inside(local - BedCenter, BedHalfSize)
            : Inside(local - SolidCenter, BodyHalfSize);
    }

    private static bool Inside(Vector2 offset, Vector2 half) => Math.Abs(offset.X) < half.X && Math.Abs(offset.Y) < half.Y;

    internal static bool Blocks(Thing furnace, Vector2 from, Vector2 to, bool working = false) {
        var start = (from - furnace.Pos).Rotated(-furnace.Rotation);
        var step = (to - from).Rotated(-furnace.Rotation);
        return working ? Crosses(start - FrameCenter, step, FrameHalfSize) || Crosses(start - PanCenter, step, PanHalfSize) || Crosses(start - BedCenter, step, BedHalfSize)
            : Crosses(start - SolidCenter, step, BodyHalfSize);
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

    /// <summary>Releases a departing operator and closes any open tap.</summary>
    internal void ReleasePlayer(int id) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace))
            if (furnace.Casting is { Worker: false, OperatorId: > 0 } run && run.OperatorId == id)
                Interrupt(furnace, WorkingAction(run.Phase));
    }

    /// <summary>Keeps the returning local player's work and releases absent players before peer IDs can be reused.</summary>
    internal void RestoreLocalOperator(int previousLocalId) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace)) {
            if (furnace.Casting is not { Worker: false, OperatorId: > 0 } run) continue;
            if (run.OperatorId == previousLocalId) {
                furnace.Casting = run with { OperatorId = 1 };
                // A held key does not survive loading a save.
                if (run.Phase == CastingPhase.Pouring && run.StopAt == 0) CloseTap(furnace, furnace.Casting.Value);
            } else Interrupt(furnace, WorkingAction(run.Phase));
        }
    }

    internal static bool MoldFree(Thing furnace) => furnace.Casting?.Phase is not
        (CastingPhase.Pouring or CastingPhase.Tipping or CastingPhase.Defective or CastingPhase.Remelting);

    internal CastingAction NextAction(Thing furnace) => furnace.Casting?.Phase switch {
        CastingPhase.Defective => CastingAction.Remelt,
        CastingPhase.Tipping => furnace.Casting.Value.OperatorId == 0 && furnace.Progress < SlideOut ? CastingAction.Tip : CastingAction.None,
        CastingPhase.Refilling or CastingPhase.Dropping or CastingPhase.Pouring or CastingPhase.Remelting => CastingAction.None,
        CastingPhase.Molten when furnace.PotBars >= Pattern(furnace).SteelBars => CastingAction.Pour,
        _ => CastingAction.Refill
    };

    internal void SelectMold(Thing furnace, string mold) {
        if (furnace.Kind != ThingKind.IndustrialCokeFurnace || !MoldFree(furnace) || !world.Data.Castings.ContainsKey(mold)
            || !world.Reaches(furnace) || world.Busy() || world.Forwarded(Verb.SelectCastingMold, furnace.Id, item: mold)) return;
        furnace.CastingMold = mold == Beam ? null : mold;
    }

    /// <summary>Starts the requested step after the player reaches its stand.</summary>
    internal void Operate(Thing furnace, CastingAction action) {
        if (action == CastingAction.Stop) {
            if (furnace.Kind != ThingKind.IndustrialCokeFurnace || world.Forwarded(Verb.OperateCokeFurnace, furnace.Id, count: (int)action)
                || furnace.Casting is not { Worker: false } active || active.OperatorId != world.ActorId) return;
            if (active.Phase == CastingPhase.Pouring && active.StopAt == 0) CloseTap(furnace, active);
            if (active.Phase == CastingPhase.Remelting) Interrupt(furnace, CastingAction.Remelt);
            return;
        }
        if (furnace.Kind != ThingKind.IndustrialCokeFurnace || action is not (CastingAction.Refill or CastingAction.Pour or CastingAction.Remelt or CastingAction.Tip)
            || !AtStand(furnace, action) || world.Busy() || world.Forwarded(Verb.OperateCokeFurnace, furnace.Id, count: (int)action)) return;
        var next = NextAction(furnace);
        bool toppingUp = action == CastingAction.Refill && next == CastingAction.Pour;
        if (action != next && !toppingUp || Blocked(furnace, action) != null) { world.Say(Status(furnace)); return; }
        foreach (var other in world.ThingsOf(ThingKind.IndustrialCokeFurnace))
            if (other.Casting is { Worker: false, OperatorId: > 0 } run && run.OperatorId == world.ActorId) return;
        Start(furnace, action, world.ActorId, null);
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
        worker.Status = action is CastingAction.Pour or CastingAction.Tip ? "Going to the mold" : "Going to the furnace";
        float reach = action == CastingAction.Remelt ? CastingReturn.Reach / 2 : StandReach / 2;
        if (!world.Walk(worker, WorkSpot(furnace, action), dt, reach, exact: true)) {
            if (furnace.Casting?.Phase == CastingPhase.Remelting && worker.WorkState != WorkerWorkState.Blocked)
                worker.WorkState = WorkerWorkState.OperatingCokeFurnace;
            return true;
        }
        worker.WorkState = WorkerWorkState.OperatingCokeFurnace;
        worker.Status = WorkingStatus(action);
        if (furnace.Casting is not { OperatorId: > 0 }) Start(furnace, action, worker.Id, worker.Tier);
        return true;
    }

    private void Start(Thing furnace, CastingAction action, int id, WorkerTier? tier) {
        bool worker = tier != null;
        if (action is CastingAction.Tip or CastingAction.Remelt) {
            furnace.Casting = furnace.Casting!.Value with {
                Phase = action == CastingAction.Tip ? CastingPhase.Tipping : CastingPhase.Remelting,
                OperatorId = id, Worker = worker
            };
            return;
        }
        furnace.Progress = 0;
        if (action == CastingAction.Refill) {
            int bars = Math.Min(Capacity - furnace.PotBars, furnace.Inventory.Free(SteelBar));
            furnace.Casting = new(CastingPhase.Refilling, id, worker, bars);
        } else {
            float stop = 0;
            if (worker) {
                var draw = PourOutcome(furnace.Id, furnace.BatchNumber, tier);
                stop = draw switch {
                    CastingOutcome.Defective => .36f,
                    CastingOutcome.Spill when furnace.PotBars > Pattern(furnace).SteelBars => 1,
                    _ => GreenStart
                };
            }
            furnace.Casting = new(CastingPhase.Pouring, id, worker, StopAt: stop);
        }
    }

    internal string Status(Thing furnace) => furnace.Casting?.Phase switch {
        CastingPhase.Refilling or CastingPhase.Dropping => WorkingStatus(CastingAction.Refill),
        CastingPhase.Heating => "Heating the pot",
        CastingPhase.Cooling => furnace.Heat > 0 ? "Cooling · Needs Coke" : "Cold steel · Needs Coke",
        CastingPhase.Melting => "Melting steel",
        CastingPhase.Defective => "Defective casting ready to remelt",
        CastingPhase.Tipping => NextAction(furnace) == CastingAction.Tip ? "Casting ready to tip" : WorkingStatus(CastingAction.Tip),
        CastingPhase.Pouring when furnace.Casting is { StopAt: > 0 } run
            && furnace.Progress * PourSeconds >= SteelFlow.Settled(Pattern(furnace).SteelBars, run.StopAt) =>
            Outcome(run.StopAt) switch {
                CastingOutcome.Defective => "Underfilled · Defective casting",
                CastingOutcome.Spill => "Overfilled · Steel spilling",
                _ => "Mold full · Cooling"
            },
        CastingPhase.Pouring => WorkingStatus(CastingAction.Pour),
        CastingPhase.Remelting when furnace.Progress >= CastingReturn.Tilt => "Tipping the loading pan",
        CastingPhase.Remelting when furnace.Progress < CastingReturn.SecondPiece => "Returning the first piece to the loading pan",
        CastingPhase.Remelting => "Returning the second piece to the loading pan",
        _ => Blocked(furnace, NextAction(furnace)) ?? (furnace.Casting?.Phase switch {
            CastingPhase.Molten when furnace.PotBars >= Pattern(furnace).SteelBars => "Molten steel ready to pour",
            _ => "Ready to refill"
        })
    };

    private static string WorkingStatus(CastingAction action) => action switch {
        CastingAction.Refill => "Refilling the furnace",
        CastingAction.Pour => "Pouring into the mold",
        CastingAction.Tip => "Tipping the mold",
        _ => "Returning the defective casting to the furnace"
    };

    internal string? Blocked(Thing furnace, CastingAction action) {
        if (action == CastingAction.None) return null;
        var pattern = Pattern(furnace);
        if (action != CastingAction.Remelt && MoldOccupied(furnace, pattern)) return "Clear the mold and tray before casting";
        if (action == CastingAction.Refill) {
            if (furnace.PotBars >= Capacity) return "The pot is full";
            if (furnace.Inventory.Free(SteelBar) < (furnace.Casting is { Phase: CastingPhase.Refilling } run ? Math.Min(run.Bars, PanSize) : 1))
                return furnace.PotBars > 0 ? "Needs more Steel bars" : "Needs Steel bars";
        }
        if (action == CastingAction.Pour) {
            if (furnace.Casting?.Phase is not (CastingPhase.Molten or CastingPhase.Pouring)) return "Steel is not molten";
            if (furnace.PotBars < pattern.SteelBars) return "Needs more Steel bars";
            if (furnace.PotBars > pattern.SteelBars && furnace.Inventory.SlotRoom(Waste) < 1) return "Clear the Steel waste slot";
        }
        if (action == CastingAction.Pour && pattern.HeavyPart == null && furnace.Inventory.SlotRoom(PatternId(furnace)) < 1)
            return "Clear the casting output";
        return null;
    }

    private bool MoldOccupied(Thing furnace, CastingPattern pattern) {
        if (pattern.HeavyPart is not ThingKind part) return false;
        var bed = furnace.ToWorld(BedCenter);
        var load = HeavyLoad.Of(part)!.Value;
        foreach (var beam in world.ThingsOf(part)) {
            var local = (beam.Pos - bed).Rotated(-furnace.Rotation);
            float angle = beam.Rotation - furnace.Rotation;
            float along = Math.Abs(Mathf.Cos(angle)), across = Math.Abs(Mathf.Sin(angle));
            float width = load.Width / 2;
            if (Math.Abs(local.X) < load.HalfLength * (1 + along) + width * across
                && Math.Abs(local.Y) < MoldGap + (OutputCenter.Y - MoldCenter.Y) / 2 + load.HalfLength * across + width * along) return true;
        }
        return false;
    }

    private static CastingAction WorkingAction(CastingPhase phase) => phase switch {
        CastingPhase.Refilling or CastingPhase.Dropping => CastingAction.Refill,
        CastingPhase.Pouring => CastingAction.Pour,
        CastingPhase.Tipping => CastingAction.Tip,
        _ => CastingAction.Remelt
    };

    internal void Tick(float dt) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace)) {
            if (furnace.Casting == null && furnace.CokeSeconds <= 0 && furnace.Heat <= 0) continue;
            HeatPot(furnace, dt);
            if (furnace.Casting is { } run) {
                if (run.OperatorId > 0 || run.Phase is CastingPhase.Pouring or CastingPhase.Dropping or CastingPhase.Remelting
                    || run.Phase == CastingPhase.Tipping && furnace.Progress >= SlideOut) TickOperator(furnace, run, dt);
                else if (run.Phase is not (CastingPhase.Defective or CastingPhase.Tipping)) Rest(furnace);
            }
        }
    }

    private void HeatPot(Thing furnace, float dt) {
        // Finish each Coke. Only steel in the pot or a casting waiting to return can light another.
        bool needed = furnace.PotBars > 0 || furnace.Casting?.Phase is CastingPhase.Defective or CastingPhase.Remelting
            || furnace.Casting is { Phase: CastingPhase.Tipping, Bars: > 0 };
        if (furnace.Casting is { Phase: CastingPhase.Pouring } run && Remaining(furnace, Pattern(furnace).SteelBars) <= 0)
            needed = Outcome(run.StopAt) == CastingOutcome.Defective;
        float burning = Math.Min(dt, furnace.CokeSeconds);
        furnace.CokeSeconds -= burning;
        while (furnace.CokeSeconds <= 0 && needed && furnace.Inventory.Free(BeehiveCokeOven.Coke) > 0) {
            furnace.Inventory.Remove(BeehiveCokeOven.Coke, 1);
            float used = Math.Min(CokeTime, dt - burning);
            furnace.CokeSeconds = CokeTime - used;
            burning += used;
        }
        float warmup = Math.Min(burning, (World.SteelHeat - furnace.Heat) * HeatTime / World.SteelHeat);
        furnace.Heat = Mathf.MoveToward(furnace.Heat, World.SteelHeat, burning * World.SteelHeat / HeatTime);
        if (furnace.Heat >= World.SteelHeat && furnace.PotBars > 0)
            furnace.MeltSeconds = Math.Min(MeltTime, furnace.MeltSeconds + burning - warmup);
        if (furnace.MeltSeconds >= MeltTime) furnace.UnmeltedBars = 0;
        if (burning >= dt) return;
        furnace.Heat = Math.Max(0, furnace.Heat - (dt - burning) * World.SteelHeat / HeatTime);
        furnace.MeltSeconds = 0;
    }

    private static void Rest(Thing furnace) {
        furnace.Progress = 0;
        furnace.Casting = furnace.PotBars == 0 ? null
            : new(furnace.CokeSeconds <= 0 ? CastingPhase.Cooling : furnace.Heat < World.SteelHeat ? CastingPhase.Heating
                : furnace.MeltSeconds < MeltTime ? CastingPhase.Melting : CastingPhase.Molten);
    }

    private void TickOperator(Thing furnace, CastingRun run, float dt) {
        var action = WorkingAction(run.Phase);
        Worker? worker = null;
        PlayerState? player = null;
        if (run.Worker) {
            foreach (var candidate in world.Workers)
                if (candidate.Id == run.OperatorId) { worker = candidate; break; }
        } else player = world.PlayerById(run.OperatorId);
        bool assigned = worker is { WorkState: WorkerWorkState.OperatingCokeFurnace, HeavyCarryId: 0 } && worker.Assignment == furnace.Id;
        bool returning = run.Phase == CastingPhase.Remelting;
        bool walking = returning && CastingReturn.Walking(furnace.Progress);
        bool working = run.OperatorId == 0 || (run.Worker ? assigned && (walking || worker!.Pos.DistanceTo(WorkSpot(furnace, action)) <= StandReach)
            : player != null && PlayerStillWorking(player, furnace, action, walking));
        if (!working || run.Phase is (CastingPhase.Refilling or CastingPhase.Remelting) && Blocked(furnace, action) != null) { Interrupt(furnace, action); return; }
        float previous = furnace.Progress;
        if (returning) {
            if (walking && run.OperatorId != 0 && (worker?.Pos ?? player!.Pos).DistanceTo(WorkSpot(furnace, action)) > CastingReturn.Reach) return;
            CastingReturn.Advance(furnace, dt);
        } else {
            // An operator can lift faster, but steel falls at the same rate for everyone.
            furnace.Progress += action switch {
                CastingAction.Refill => dt * (run.Phase == CastingPhase.Refilling ? worker?.WorkRate ?? 1 : 1) / RefillSeconds,
                CastingAction.Pour => dt / PourSeconds,
                _ => dt / TipSeconds
            };
        }
        if (run.Phase == CastingPhase.Refilling && furnace.Progress >= FirstBar) {
            // Once the leading bar clears the rim this lift belongs to the furnace, even if the operator leaves.
            furnace.Inventory.Remove(SteelBar, Math.Min(run.Bars, PanSize));
            furnace.Casting = run with { Phase = CastingPhase.Dropping };
        }
        if (action == CastingAction.Pour) {
            if (run.StopAt == 0 && furnace.Progress > GreenEnd) CloseTap(furnace, run);
            if (previous * PourSeconds < SteelFlow.Ground && furnace.Progress * PourSeconds >= SteelFlow.Ground && furnace.Casting?.StopAt > GreenEnd)
                Burn(furnace, furnace.ToWorld(SpillCenter), worker, player, spilling: true);
        }
        if (furnace.Progress < 1) return;
        furnace.Progress = 0;
        if (action == CastingAction.Pour) Pour(furnace);
        else if (action == CastingAction.Tip) ReleaseCasting(furnace, run.Bars);
        else Refill(furnace, action, worker, player);
    }

    private void Interrupt(Thing furnace, CastingAction action) {
        var run = furnace.Casting!.Value;
        if (action == CastingAction.Pour) {
            if (furnace.Progress <= OpenTap) { Rest(furnace); return; }
            // A departing operator cannot put falling steel back. Finish the pour without holding the operator.
            if (run.StopAt == 0 || run.Worker && furnace.Progress < run.StopAt) CloseTap(furnace, run);
            furnace.Casting = furnace.Casting!.Value with { OperatorId = 0, Worker = false };
        } else if (run.Phase == CastingPhase.Dropping) {
            furnace.Casting = new(CastingPhase.Dropping, Bars: Math.Min(PanSize, run.Bars));
        } else if (action == CastingAction.Tip) {
            // Once the casting is sliding the mold returns under its own weight.
            furnace.Casting = run with { OperatorId = 0, Worker = false };
        } else if (action == CastingAction.Remelt) {
            // After the load leaves the pan it must finish falling even if the operator leaves.
            if (CastingReturn.PanStroke(furnace.Progress) >= FirstBar) {
                furnace.Casting = run with { OperatorId = 0, Worker = false };
                return;
            }
            var at = run.SetDown?.Position;
            if (CastingReturn.Carrying(furnace.Progress)) {
                if (run.Worker) {
                    foreach (var worker in world.Workers)
                        if (worker.Id == run.OperatorId) { at = worker.Pos; break; }
                } else at = world.PlayerById(run.OperatorId)?.Pos;
            }
            furnace.Progress = furnace.Progress >= CastingReturn.Tilt ? CastingReturn.Tilt
                : furnace.Progress >= CastingReturn.SecondPiece ? CastingReturn.SecondPiece : 0;
            furnace.Casting = new(CastingPhase.Defective, Bars: run.Bars, SetDown: at is Vector2 spot ? new(spot.X, spot.Y) : null);
        } else Rest(furnace);
    }

    private void CloseTap(Thing furnace, CastingRun run) {
        float at = furnace.Progress;
        if (at <= OpenTap) { Rest(furnace); return; }
        if (at > GreenEnd) at = furnace.PotBars > Pattern(furnace).SteelBars ? 1 : GreenEnd;
        furnace.Casting = run with { StopAt = at };
    }

    internal static CastingOutcome Outcome(float stop) => stop > GreenEnd ? CastingOutcome.Spill
        : stop is > 0 and < GreenStart ? CastingOutcome.Defective : CastingOutcome.Sound;

    private bool PlayerStillWorking(PlayerState player, Thing furnace, CastingAction action, bool walking) {
        using var acting = world.ActAs(player);
        // A guest's work command brings their position to the stand, so arriving may mark them as moving on the first tick.
        if (walking) return !world.Occupied && world.Sheltered == 0 && player.CaveFloor == null;
        // The host glides to a guest’s reported position for several ticks after every walk.
        return AtStand(furnace, action) && (action == CastingAction.Remelt || furnace.Progress == 0 || !player.Busy);
    }

    private void Refill(Thing furnace, CastingAction action, Worker? worker, PlayerState? player) {
        var run = furnace.Casting!.Value;
        int bars = action == CastingAction.Refill ? Math.Min(run.Bars, PanSize) : run.Bars;
        if (action == CastingAction.Refill) furnace.UnmeltedBars += bars;
        furnace.PotBars += bars;
        furnace.MeltSeconds = 0;
        HeatPot(furnace, 0);
        int left = Math.Min(run.Bars - bars, furnace.Inventory.Free(SteelBar));
        if (left > 0) furnace.Casting = run with { Phase = CastingPhase.Refilling, Bars = left };
        else Rest(furnace);
        bool burnt = run.OperatorId > 0 && left == 0 && worker?.Tier != WorkerTier.Skilled && RefillBurn(furnace.Id, furnace.BatchNumber);
        if (burnt) Burn(furnace, Stand(furnace, action), worker, player, spilling: false);
        else world.Play(RefillSound, furnace.Pos);
    }

    /// <summary>Count the bars that have left the tap. The last bar is committed on reaching the green zone.</summary>
    internal static int Poured(int full, float stop) => Outcome(stop) == CastingOutcome.Defective
        ? Math.Clamp(Mathf.CeilToInt((full - 1) * Mathf.InverseLerp(OpenTap, GreenStart, stop)), 1, full)
        : full;

    /// <summary>The surface and the pot readout both follow steel leaving the tap, including the extra bar in a spill.</summary>
    internal static float Remaining(Thing furnace, int full) {
        if (furnace.Casting is not { Phase: CastingPhase.Pouring } run) return furnace.PotBars;
        return furnace.PotBars - SteelFlow.Drawn(full, run.StopAt, furnace.Progress);
    }

    private void Pour(Thing furnace) {
        var run = furnace.Casting!.Value;
        float stop = run.StopAt;
        var outcome = Outcome(stop);
        int bars = Poured(Pattern(furnace).SteelBars, stop);
        furnace.PotBars -= bars + (outcome == CastingOutcome.Spill ? 1 : 0);
        if (furnace.PotBars == 0) furnace.MeltSeconds = 0;
        furnace.BatchNumber++;
        furnace.Casting = new(CastingPhase.Tipping, run.OperatorId, run.Worker, outcome == CastingOutcome.Defective ? bars : 0);
        if (outcome == CastingOutcome.Spill) {
            furnace.Inventory.Add(Waste, 1);
            world.Got(Waste);
            return;
        }
        if (outcome == CastingOutcome.Defective) world.SayToAll("The mold was underfilled. Remelt the defective casting.");
    }

    private void ReleaseCasting(Thing furnace, int brokenBars) {
        if (brokenBars > 0) {
            furnace.Casting = new(CastingPhase.Defective, Bars: brokenBars);
            return;
        }
        Rest(furnace);
        string id = PatternId(furnace);
        if (Pattern(furnace).HeavyPart is ThingKind part) world.Add(part, OutputAt(furnace), 1, furnace.Rotation);
        else furnace.Inventory.Add(id, 1);
        world.Got(id);
        furnace.Rounds++;
    }

    private void Burn(Thing furnace, Vector2 at, Worker? worker, PlayerState? player, bool spilling) {
        burnInjuries.Clear();
        burnedPlayers.Clear();
        if (spilling) {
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
        foreach (var victim in burnedPlayers) world.BurnByStation(victim, at, damage, braced: spilling && victim == player);
        string cause = spilling ? "The mold overflowed. The casting is intact. The spill left Steel waste." : "The operator was burned while refilling.";
        if (burnedPlayers.Count > 0 && spilling) cause += " A player nearby was burned.";
        world.WorkerSafety.Report(furnace, at, worker, cause, spilling ? SpillCue : RefillBurnCue,
            spilling ? SplashSound : "torch_out", CollectionsMarshal.AsSpan(burnInjuries));
    }

    internal static bool RefillBurn(int furnace, int attempt) => Thing.Variation(furnace, attempt * 2) < .04f;

    internal static CastingOutcome PourOutcome(int furnace, int attempt, WorkerTier? tier = null) {
        if (tier == WorkerTier.Skilled) return CastingOutcome.Sound;
        float draw = Thing.Variation(furnace, attempt * 2 + 1);
        return draw < .04f ? CastingOutcome.Spill : draw < .16f ? CastingOutcome.Defective : CastingOutcome.Sound;
    }

    internal bool Valid(Thing furnace) {
        if (furnace.Kind != ThingKind.IndustrialCokeFurnace)
            return furnace.Casting == null && furnace.CastingMold == null && furnace.PotBars == 0 && furnace.UnmeltedBars == 0 && furnace.CokeSeconds == 0 && furnace.MeltSeconds == 0;
        if (!world.Data.Castings.ContainsKey(PatternId(furnace)) || furnace.BatchNumber < 0 || furnace.Recipe != ""
            || furnace.Batches != 0 || furnace.Processing || !(furnace.Progress is >= 0 and < 1)
            || furnace.UnmeltedBars < 0 || furnace.UnmeltedBars > furnace.PotBars || furnace.UnmeltedBars != 0 && furnace.MeltSeconds == MeltTime
            || furnace.PotBars is < 0 or > Capacity || !(furnace.Heat is >= 0 and <= World.SteelHeat)
            || !(furnace.CokeSeconds is >= 0 and <= CokeTime) || !(furnace.MeltSeconds is >= 0 and <= MeltTime)) return false;
        if (furnace.Casting is not { } run) return furnace.Progress == 0 && furnace.PotBars == 0;
        if (run.Bars < 0 || run.Bars > Capacity - furnace.PotBars || (run.Phase != CastingPhase.Pouring && run.StopAt != 0)) return false;
        if (run.SetDown is { } at && (run.Phase is not (CastingPhase.Remelting or CastingPhase.Defective)
            || !at.Position.IsFinite() || furnace.Progress % CastingReturn.SecondPiece >= CastingReturn.Lift || furnace.Progress >= CastingReturn.Tilt)) return false;
        if (run.Phase == CastingPhase.Dropping)
            return furnace.Progress >= FirstBar && run.Bars > 0 && (run.OperatorId > 0 || run.OperatorId == 0 && !run.Worker && run.Bars <= PanSize);
        if (run.Phase == CastingPhase.Tipping)
            return run.OperatorId >= 0 && (run.OperatorId != 0 || !run.Worker) && run.Bars <= Pattern(furnace).SteelBars && furnace.UnmeltedBars == 0;
        if (run.Phase is (CastingPhase.Remelting or CastingPhase.Defective) && (run.Bars == 0 || run.Bars > Pattern(furnace).SteelBars)) return false;
        if (run.Phase == CastingPhase.Remelting) return run.OperatorId > 0
            || run.OperatorId == 0 && !run.Worker && CastingReturn.PanStroke(furnace.Progress) >= FirstBar;
        if (run.Phase == CastingPhase.Refilling) return run.OperatorId > 0 && run.Bars > 0;
        if (run.Phase == CastingPhase.Pouring)
            return run.Bars == 0 && furnace.UnmeltedBars == 0 && run.OperatorId >= 0 && (run.OperatorId > 0 || !run.Worker && run.StopAt > 0)
                && (run.StopAt == 0 && !run.Worker && furnace.Progress <= GreenEnd || run.StopAt is > OpenTap and <= GreenEnd or 1)
                && furnace.PotBars >= Pattern(furnace).SteelBars + (run.StopAt > GreenEnd ? 1 : 0);
        if (run.OperatorId != 0 || run.Worker) return false;
        if (run.Phase == CastingPhase.Defective) return furnace.Progress is 0 or CastingReturn.SecondPiece or CastingReturn.Tilt;
        if (furnace.Progress != 0) return false;
        if (run.Bars != 0 || furnace.PotBars == 0) return false;
        return run.Phase switch {
            CastingPhase.Heating => furnace.CokeSeconds > 0 && furnace.Heat < World.SteelHeat,
            CastingPhase.Cooling => furnace.CokeSeconds == 0,
            CastingPhase.Melting => furnace.Heat == World.SteelHeat && furnace.MeltSeconds < MeltTime,
            CastingPhase.Molten => furnace.Heat == World.SteelHeat && furnace.MeltSeconds == MeltTime,
            _ => false
        };
    }
}
