using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Loads a full Log onto the carriage by hand, then powers one cut when the operator, Coal and water are present.</summary>
internal sealed class Sawmill(World world) {
    internal const string Coal = SteamEngineSlot.Coal, Planks = HandheldSaw.Planks;
    internal const string CutSound = "sawmill_cut";
    internal const string KickbackCue = "sawmill_kickback", KickbackSound = "anvil_work";
    internal const float FeedSeconds = 1.4f, SawSeconds = 4f, HaltSeconds = .95f;
    private const float CoalRate = .25f, WaterRate = .5f, CatchAt = .27f, Injury = 30;
    internal const float StandReach = .10f;

    internal void RegisterWarning() => world.WorkerSafety.RegisterWarning(ThingKind.Sawmill, new(
        "A Log can kick back when it catches the saw and injure an ordinary worker at the feed lever.",
        "A Skilled operator secures the Log and prevents kickback."));

    internal static bool Takes(string item) => item is Coal or Water.Liquid;
    internal static bool ReadyForLog(Thing mill) => mill.Sawmill is { LogWood: 0 };

    internal void Receive(Thing mill, Thing log) {
        if (mill.Sawmill is not { LogWood: 0 } state || !world.S.Things.Remove(log)) return;
        state.LogWood = log.Remaining;
        mill.BatchNumber++;
        world.Play("place_building", mill.ToWorld(SawmillSite.Intake));
    }

    internal void FitEngine(Thing mill, bool install) {
        if (mill.Sawmill is not { } state || world.Find(mill.Id) != mill || world.Busy()) return;
        if (!world.Reaches(mill)) { world.Say("Walk closer to the Sawmill first."); return; }
        if (world.Forwarded(Verb.FitSawmillEngine, mill.Id, count: install ? 1 : 0)) return;
        if (install == state.Engine.Installed) return;
        if (state.Motion != SawmillMotion.Idle) { world.Say("Wait for the Sawmill to stop."); return; }
        bool moved = install ? state.Engine.Install(world.S.Backpack) : state.Engine.Remove(world.S.Backpack);
        if (moved) world.Play("place_building", mill.ToWorld(SawmillSite.Engine));
        else world.Say(install ? "Bring a Steam engine in your backpack." : "Make room for the Steam engine in your backpack.");
    }

    internal bool Work(Worker worker, Thing mill, float dt) {
        var state = mill.Sawmill!;
        if (state.AtHandle != null) { worker.Status = "Waiting for the Sawmill operator"; return false; }
        if (Blocked(mill) is string wait) { worker.Status = wait; return false; }
        if (!world.HandsFree(worker, dt)) return true;
        worker.Status = "Going to the Sawmill feed lever";
        if (!world.Walk(worker, mill.ToWorld(SawmillSite.Stand), dt, StandReach, exact: true)) return true;
        worker.WorkState = WorkerWorkState.OperatingSawmill;
        worker.Status = state.Fed < 1 ? "Feeding the Log" : "Sawing Wood planks";
        state.AtHandle = worker;
        return true;
    }

    internal static string Status(Thing mill) => mill.Sawmill!.Motion switch {
        SawmillMotion.Feeding => "Feeding the Log",
        SawmillMotion.Sawing => "Sawing Wood planks",
        _ => Blocked(mill) ?? "Waiting for the Sawmill operator"
    };

    private static string? Blocked(Thing mill) {
        var state = mill.Sawmill!;
        if (MachineryCondition.StopReason(mill) is string stop) return stop;
        if (state.KickbackLeft > 0) return "Stopped after Log kickback";
        if (state.LogWood == 0) return "Waiting for a Log";
        if (mill.Inventory.SlotRoom(Planks) < state.Planks) return "Clear the Wood planks from the outfeed";
        if (state.Fed < 1) return null;
        if (!state.Engine.Installed) return "Fit a Steam engine";
        if (state.Engine.CoalLeft <= 0 && mill.Inventory.Free(Coal) == 0) return "Needs Coal";
        if (state.Engine.WaterLeft <= 0 && mill.Inventory.Free(Water.Liquid) == 0) return "Needs water";
        return null;
    }

    internal void TickWeather(float dt) {
        var mills = world.ThingsOf(ThingKind.Sawmill);
        if (mills.Count == 0 || dt <= 0) return;
        var rain = world.Weather.Rain;
        double hours = dt / (double)world.Data.HourSeconds;
        foreach (var mill in mills) {
            var state = mill.Sawmill!;
            if (rain == Precipitation.None && state.Wetness == 0) continue;
            var atEquipment = world.Weather.RainAt(mill, SawmillSite.Blade);
            if (atEquipment == Precipitation.None && state.Engine.Installed)
                atEquipment = world.Weather.RainAt(mill, SawmillSite.Drive);
            state.Wetness = MachineryCondition.UpdateWetness(state.Wetness, rain, atEquipment, hours);
            if (state.Wetness == 1) MachineryCondition.Break(mill);
        }
    }

    internal void Tick(float dt) {
        foreach (var mill in world.ThingsOf(ThingKind.Sawmill)) {
            var state = mill.Sawmill!;
            var worker = state.AtHandle;
            state.AtHandle = null;
            state.Motion = SawmillMotion.Idle;
            state.Operator = 0;
            if (state.KickbackLeft > 0) state.KickbackLeft = Math.Max(0, state.KickbackLeft - dt);
            float powered = worker is { Health: > 0 } && Blocked(mill) == null ? Run(mill, state, worker, dt) : 0;
            if (MachineryCondition.UpdateTemperature(mill, powered, dt)) ResetCrew(mill);
        }
    }

    private float Run(Thing mill, SawmillState state, Worker worker, float dt) {
        if (state.Fed < 1) {
            state.Fed = Math.Min(1, state.Fed + dt * worker.WorkRate / FeedSeconds);
            state.Motion = SawmillMotion.Feeding;
            state.Operator = worker.Id;
            return 0;
        }

        bool kickback = worker.Tier != WorkerTier.Skilled && state.Sawed < CatchAt && RisksKickback(mill.Id, mill.BatchNumber);
        float limit = kickback ? CatchAt : 1;
        float remaining = (float)((limit - state.Sawed) * SawSeconds);
        float requested = Math.Min(MachineryCondition.PowerTime(mill, dt) * worker.WorkRate, remaining);
        float powered = state.Engine.Run(mill.Inventory, requested, CoalRate, WaterRate);
        if (powered <= 0) return 0;
        float seconds = powered / worker.WorkRate;
        state.Motion = SawmillMotion.Sawing;
        state.Operator = worker.Id;
        state.Sawed = remaining - powered < .00001f ? limit : state.Sawed + powered / SawSeconds;
        if (state.Sawed < limit) return seconds;
        if (kickback) {
            state.KickbackLeft = HaltSeconds;
            state.Motion = SawmillMotion.Idle;
            state.Operator = 0;
            world.WorkerSafety.Report(mill, mill.Pos, worker, "The Log caught on the blade and kicked the feed lever back.",
                KickbackCue, KickbackSound, [new(worker, Injury, WorkerSafetyReaction.Blood, Wound.Torso)]);
            return seconds;
        }
        mill.Inventory.Add(Planks, state.Planks);
        world.Got(Planks);
        world.Play("place_building", mill.ToWorld(SawmillSite.Output));
        state.LogWood = state.Operator = 0;
        state.Fed = 0;
        state.Sawed = 0;
        state.Motion = SawmillMotion.Idle;
        mill.Rounds++;
        return seconds;
    }

    internal static bool RisksKickback(int id, int load) => Thing.Variation(id, load) < .04f;

    internal static bool Valid(Thing mill) {
        if (mill.Kind != ThingKind.Sawmill) return mill.Sawmill == null;
        return mill.CaveFloor == null && mill.Pos.IsFinite() && mill.BatchNumber >= 0 && mill.Sawmill is { Engine: { } } state && state.Engine.Valid()
            && MachineryCondition.ValidWetness(mill, state.Wetness)
            && state.Fed is >= 0 and <= 1 && state.Sawed is >= 0 and < 1 && state.KickbackLeft is >= 0 and <= HaltSeconds
            && Enum.IsDefined(state.Motion) && (state.Motion == SawmillMotion.Idle ? state.Operator == 0 : state.Operator > 0)
            && (state.Sawed == 0 || state.Fed == 1) && (state.KickbackLeft == 0 || state.Sawed == CatchAt && state.Motion == SawmillMotion.Idle)
            && (state.LogWood > 0 || state.LogWood == 0 && state.Fed == 0 && state.Sawed == 0 && state.Motion == SawmillMotion.Idle)
            && (MachineryCondition.StopReason(mill) == null || state.Motion == SawmillMotion.Idle)
            && (state.Motion != SawmillMotion.Sawing || state.Engine.Installed && state.Fed == 1 && state.Sawed > 0);
    }

    internal static void ResetCrew(Thing mill) {
        mill.Sawmill!.Motion = SawmillMotion.Idle;
        mill.Sawmill.Operator = 0;
    }
}
