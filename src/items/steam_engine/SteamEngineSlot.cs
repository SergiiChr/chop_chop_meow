using System;
using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>A machine's engine fitting and the unused portions of its last Coal and water charges.</summary>
internal sealed class SteamEngineSlot {
    internal const string Coal = "coal";

    public bool Installed { get; private set; }
    public double CoalLeft { get; private set; }
    public double WaterLeft { get; private set; }

    [JsonConstructor]
    public SteamEngineSlot(bool installed = false, double coalLeft = 0, double waterLeft = 0) {
        Installed = installed;
        CoalLeft = coalLeft;
        WaterLeft = waterLeft;
    }

    internal bool Install(Inventory source) {
        if (Installed || source.Remove(SteamEngines.Item, 1) != 1) return false;
        Installed = true;
        return true;
    }

    internal bool Remove(Inventory destination) {
        if (!Installed || destination.Add(SteamEngines.Item, 1) != 1) return false;
        Installed = false;
        return true;
    }

    /// <summary>
    /// Advances only the time covered by both supplies and returns that powered time.
    /// The machine owns the supplies, calls this only while demanding power, and chooses its own rates per second.
    /// </summary>
    internal float Run(Inventory supplies, float seconds, float coalPerSecond, float waterPerSecond) =>
        (float)Run(supplies, supplies, seconds, coalPerSecond, waterPerSecond);

    internal double Run(Inventory supplies, double seconds, float coalPerSecond, float waterPerSecond) =>
        Run(supplies, supplies, seconds, coalPerSecond, waterPerSecond);

    internal double Run(Inventory coal, Inventory water, double seconds, float coalPerSecond, float waterPerSecond) {
        double powered = TimeAvailable(coal, water, seconds, coalPerSecond, waterPerSecond);
        if (powered <= 0) return 0;
        CoalLeft = Spend(coal, Coal, CoalLeft, powered * coalPerSecond);
        WaterLeft = Spend(water, Water.Liquid, WaterLeft, powered * waterPerSecond);
        return powered;
    }

    /// <summary>How much of a move the supplies cover, without spending them before the route is checked.</summary>
    internal float PoweredTime(Inventory coal, Inventory water, float seconds, float coalPerSecond, float waterPerSecond) =>
        (float)TimeAvailable(coal, water, seconds, coalPerSecond, waterPerSecond);

    private double TimeAvailable(Inventory coal, Inventory water, double seconds, float coalPerSecond, float waterPerSecond) =>
        Installed && double.IsFinite(seconds) && seconds > 0 && Positive(coalPerSecond) && Positive(waterPerSecond)
            ? Math.Min(seconds, Math.Min((CoalLeft + coal.Free(Coal)) / coalPerSecond, (WaterLeft + water.Free(Water.Liquid)) / waterPerSecond))
            : 0;

    internal bool Valid() => CoalLeft is >= 0 and <= 1 && WaterLeft is >= 0 and <= 1;

    private static bool Positive(float value) => float.IsFinite(value) && value > 0;

    private static double Spend(Inventory supplies, string item, double left, double used) {
        double needed = used - left;
        int taken = needed > 0 ? supplies.Remove(item, (int)Math.Min(Math.Ceiling(needed), supplies.Free(item))) : 0;
        return Math.Max(0, taken - needed);
    }
}
