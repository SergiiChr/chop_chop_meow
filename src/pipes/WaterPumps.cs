using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Runs the hand lever and Steam engine, then supplies water according to the resulting pressure.</summary>
internal static class WaterPumps {
    internal const float StrokeSeconds = 1;
    private const float StrokePressure = 10, LossPerSecond = 10;
    private const float SteamPressurePerSecond = 10, CoalPerSecond = 1f / 16, WaterPerSecond = 1f / 8;

    internal static bool HasIntake(Thing pump) => Terrain.InLake(pump.Pos);
    internal static bool UnderSteam(Thing pump) => pump.PumpEngine is { Installed: true } engine
        && (engine.CoalLeft > 0 || pump.Inventory.Free(SteamEngineSlot.Coal) > 0) && HasIntake(pump);

    internal static bool ValidEngine(Thing thing) => thing.PumpEngine is not { } engine || thing.Kind == ThingKind.Pump && engine.Valid();

    internal static bool InstallEngine(World world, Thing pump) {
        if (!world.Reaches(pump)) { world.Say("Walk closer to the Water pump."); return false; }
        if (pump.PumpEngine is { Installed: true }) { world.Say("The Steam engine slot is taken."); return false; }
        if (world.Busy() || world.Forwarded(Verb.SlotTool, pump.Id, item: SteamEngines.Item)) return false;
        var slot = pump.PumpEngine ?? new SteamEngineSlot();
        if (!slot.Install(world.S.Backpack)) { world.Say("You need a Steam engine."); return false; }
        pump.PumpEngine = slot;
        return true;
    }

    internal static void RemoveEngine(World world, Thing pump) {
        if (!world.Reaches(pump)) { world.Say("Walk closer to the Water pump."); return; }
        if (pump.PumpEngine is not { Installed: true } slot || world.Busy()
            || world.Forwarded(Verb.UnslotTool, pump.Id, item: SteamEngines.Item)) return;
        if (!slot.Remove(world.S.Backpack)) world.Say("Backpack full.");
    }

    /// <summary>A single operator works the handle from the pump's bank side.</summary>
    internal static bool Work(World world, Worker w, Thing pump, float dt) {
        foreach (var other in world.Workers)
            if (other != w && other.Assignment == pump.Id && other.WorkState == WorkerWorkState.Pumping) {
                w.Status = "The pump is in use";
                return false;
            }
        if (!world.HandsFree(w, dt)) return true;
        w.Status = "Pumping water";
        if (world.Walk(w, pump.ToWorld(World.BellowsStand), dt, .1f, exact: true)) {
            w.WorkState = WorkerWorkState.Pumping;
            if (pump.PumpStrokeLeft == 0) Stroke(pump, w.WorkRate);
        }
        return true;
    }

    internal static void Stroke(Thing pump, float rate = 1) {
        pump.Pressure = Math.Min(100, pump.Pressure + StrokePressure);
        pump.PumpStrokeLeft = StrokeSeconds / rate;
    }

    /// <summary>Liters delivered as steam builds pressure, a hand stroke holds it, and pressure falls once both stop.</summary>
    internal static float Advance(Thing pump, float dt) {
        float stroke = Math.Min(dt, pump.PumpStrokeLeft);
        pump.PumpStrokeLeft -= stroke;
        if (stroke > 0 && Mathf.IsZeroApprox(pump.PumpStrokeLeft)) {
            pump.PumpStrokeLeft = 0;
            pump.Rounds++;
        }
        float powered = UnderSteam(pump)
            ? pump.PumpEngine!.Run(pump.Inventory, dt, CoalPerSecond, WaterPerSecond, waterFromIntake: true) : 0;
        float rising = Math.Min(powered, (100 - pump.Pressure) / SteamPressurePerSecond);
        float startRate = pump.FlowRate;
        pump.Pressure = Math.Min(100, pump.Pressure + powered * SteamPressurePerSecond);
        float working = Math.Max(powered, stroke);
        float peakRate = pump.FlowRate;
        float falling = Math.Min(dt - working, pump.Pressure / LossPerSecond);
        pump.Pressure = Math.Max(0, pump.Pressure - falling * LossPerSecond);
        return rising * (startRate + peakRate) / 2 + (working - rising) * peakRate + falling * (peakRate + pump.FlowRate) / 2;
    }
}
