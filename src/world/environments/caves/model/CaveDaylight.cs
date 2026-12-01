using System;

namespace ChopChopMeow;

/// <summary>Daylight at the two cave mouths, read from the shared clock and the far deposit's saved progress.</summary>
public static class CaveDaylight {
    public const int OpeningThreshold = 30;

    /// <summary>Sunlight fades in after dawn and out before sunset, with none while the sun is down.</summary>
    public static float Sunlight(float dayPhase, float sunset) => dayPhase <= 0 || dayPhase >= sunset ? 0
        : Math.Clamp(MathF.Sin(MathF.PI * dayPhase / sunset) * 3, 0, 1);

    /// <summary>The share of the far mouth opened during its final thirty units of stone.</summary>
    public static float FarOpening(int remaining) => remaining > OpeningThreshold ? 0
        : .04f + .96f * Math.Clamp(1 - (float)remaining / OpeningThreshold, 0, 1);

    /// <summary>One shaft opens at thirty, twenty or ten remaining stone, then brightens toward collapse.</summary>
    public static float ShaftOpening(float opening, int index) {
        float threshold = FarOpening(OpeningThreshold - index * 10);
        if (opening < threshold) return 0;
        return .04f + .96f * Math.Clamp((opening - threshold) / (1 - threshold), 0, 1);
    }

    /// <summary>How much daylight fills the local passage as its final stones settle.</summary>
    public static float FarFill(int remaining, float collapseAge, float collapseSeconds) {
        if (remaining > 0) return 0;
        float t = Math.Clamp(collapseAge / collapseSeconds, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
