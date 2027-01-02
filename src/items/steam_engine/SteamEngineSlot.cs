using System;
using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>A machine's engine fitting and the unused portions of its last Coal and water charges.</summary>
internal sealed class SteamEngineSlot {
    internal const string Coal = "coal";
    internal const string Tool = "engine";
    internal Inventory Fitting { get; } = new() { Slots = 1, StackSize = 1 };

    // One interchangeable engine fits here. Saves and snapshots only need to record whether it is present.
    public bool Installed {
        get => Fitting[SteamEngines.Item] == 1;
        private set {
            if (value == Installed) return;
            if (value) Fitting.Add(SteamEngines.Item, 1); else Fitting.Clear();
        }
    }
    public double CoalLeft { get; private set; }
    public double WaterLeft { get; private set; }

    [JsonConstructor]
    public SteamEngineSlot(bool installed = false, double coalLeft = 0, double waterLeft = 0) {
        Installed = installed;
        CoalLeft = coalLeft;
        WaterLeft = waterLeft;
    }

    internal bool Install(Inventory source) => source.TransferTo(Fitting, SteamEngines.Item, 1) == 1;

    internal bool Remove(Inventory destination) => Fitting.TransferTo(destination, SteamEngines.Item, 1) == 1;

    /// <summary>
    /// Advances only the time covered by both supplies and returns that powered time.
    /// The machine owns the supplies, calls this only while demanding power, and chooses its own rates per second.
    /// An intake covers any water the machine cannot draw from its reserve.
    /// </summary>
    internal float Run(Inventory supplies, float seconds, float coalPerSecond, float waterPerSecond, bool waterFromIntake = false) =>
        (float)Run(supplies, (double)seconds, coalPerSecond, waterPerSecond, waterFromIntake);

    internal double Run(Inventory supplies, double seconds, float coalPerSecond, float waterPerSecond, bool waterFromIntake = false) {
        if (!Installed || !(seconds > 0 && double.IsFinite(seconds)) || !Positive(coalPerSecond) || !Positive(waterPerSecond)) return 0;
        double powered = Math.Min(seconds, (CoalLeft + supplies.Free(Coal)) / coalPerSecond);
        if (!waterFromIntake) powered = Math.Min(powered, (WaterLeft + supplies.Free(Water.Liquid)) / waterPerSecond);
        if (powered <= 0) return 0;
        CoalLeft = Spend(supplies, Coal, CoalLeft, powered * coalPerSecond);
        WaterLeft = Spend(supplies, Water.Liquid, WaterLeft, powered * waterPerSecond);
        return powered;
    }

    internal bool Valid() => CoalLeft is >= 0 and <= 1 && WaterLeft is >= 0 and <= 1;

    private static bool Positive(float value) => float.IsFinite(value) && value > 0;

    private static double Spend(Inventory supplies, string item, double left, double used) {
        double needed = used - left;
        int taken = needed > 0 ? supplies.Remove(item, (int)Math.Min(Math.Ceiling(needed), supplies.Free(item))) : 0;
        return Math.Max(0, taken - needed);
    }
}
