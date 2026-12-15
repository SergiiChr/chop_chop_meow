using System;

namespace ChopChopMeow;

/// <summary>Tracks Wetness and temperature and records a breakdown as work for Repair duty.</summary>
internal static class MachineryCondition {
    private const double HeavyRainHours = 2, LightRainHours = 4, DryingHours = 2;
    private const float RepairSeconds = 6;
    internal const int AmbientTemperature = 20, WarningTemperature = 70, MaximumTemperature = 100;
    private const float HeatingPerSecond = 8, CoolingPerSecond = 2;
    private const float MaximumRise = MaximumTemperature - AmbientTemperature;

    internal static bool AppliesTo(ThingKind kind) => kind is ThingKind.Sawmill or ThingKind.SteamPress;

    internal static bool ValidWetness(Thing machine, double wetness) => wetness is >= 0 and <= 1 && (wetness < 1 || Broken(machine));

    internal static bool ValidTemperature(Thing machine) => AppliesTo(machine.Kind)
        ? machine.TemperatureRise is >= 0 and <= MaximumRise && (machine.TemperatureRise < MaximumRise || Broken(machine))
        : machine.TemperatureRise == 0 && !machine.StoppedForCooling;

    internal static bool Broken(Thing machine) => machine.Repair is { Needed: true };

    internal static string? StopReason(Thing machine) => Broken(machine) ? "Stopped for repair"
        : machine.StoppedForCooling ? "Stopped for cooling" : null;

    internal static void SetStopped(World world, Thing machine, bool stopped) {
        if (!AppliesTo(machine.Kind) || world.Find(machine.Id) != machine || !world.Reaches(machine)
            || world.Forwarded(Verb.SetMachineStopped, machine.Id, count: stopped ? 1 : 0)) return;
        machine.StoppedForCooling = stopped;
        if (!stopped) return;
        if (machine.Sawmill != null) Sawmill.ResetCrew(machine);
        if (machine.SteamPress is { } press) press.Operator = 0;
    }

    internal static float PowerTime(Thing machine, float dt) => Math.Min(dt, (MaximumRise - machine.TemperatureRise) / HeatingPerSecond);

    /// <summary>Only powered work can reach the limit. Any time left after a cut or batch lets the machine cool.</summary>
    internal static bool UpdateTemperature(Thing machine, float powered, float dt) {
        float rise = machine.TemperatureRise + powered * HeatingPerSecond;
        if (powered > 0 && rise >= MaximumRise) {
            machine.TemperatureRise = MaximumRise;
            Break(machine);
            return true;
        }
        machine.TemperatureRise = Math.Max(0, rise - Math.Max(0, dt - powered) * CoolingPerSecond);
        return false;
    }

    internal static void Break(Thing machine) {
        if (Broken(machine)) return;
        machine.Repair ??= new RepairWork();
        machine.Repair.SecondsLeft = RepairSeconds;
    }

    internal static double UpdateWetness(double wetness, Precipitation outdoors, Precipitation atEquipment, double hours) {
        double change = atEquipment switch {
            Precipitation.Heavy => hours / HeavyRainHours,
            Precipitation.Light => hours / LightRainHours,
            _ => outdoors == Precipitation.None ? -hours / DryingHours : 0
        };
        return Math.Clamp(wetness + change, 0, 1);
    }
}
