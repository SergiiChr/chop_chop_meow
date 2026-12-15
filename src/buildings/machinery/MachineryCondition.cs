using System;

namespace ChopChopMeow;

/// <summary>Changes a machine's Wetness and records a breakdown as work for Repair duty.</summary>
internal static class MachineryCondition {
    private const double HeavyRainHours = 2, LightRainHours = 4, DryingHours = 2;
    private const float RepairSeconds = 6;

    internal static bool CanGetWet(ThingKind kind) => kind == ThingKind.Sawmill;

    internal static bool ValidWetness(Thing machine) => CanGetWet(machine.Kind)
        ? machine.Wetness is >= 0 and <= 1 && (machine.Wetness < 1 || Broken(machine))
        : machine.Wetness == 0;

    internal static bool Broken(Thing machine) => machine.Repair is { Needed: true };

    internal static void Break(Thing machine) {
        if (Broken(machine)) return;
        machine.Repair ??= new RepairWork();
        machine.Repair.SecondsLeft = RepairSeconds;
    }

    internal static void UpdateWetness(Thing machine, Precipitation outdoors, Precipitation atEquipment, double hours) {
        double change = atEquipment switch {
            Precipitation.Heavy => hours / HeavyRainHours,
            Precipitation.Light => hours / LightRainHours,
            _ => outdoors == Precipitation.None ? -hours / DryingHours : 0
        };
        machine.Wetness = Math.Clamp(machine.Wetness + change, 0, 1);
        if (machine.Wetness == 1) Break(machine);
    }
}
