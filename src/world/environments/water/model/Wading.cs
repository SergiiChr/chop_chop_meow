using System;

namespace ChopChopMeow;

/// <summary>How water over the ground slows whoever walks through it: players, workers and wolves alike.</summary>
public static class Wading {
    /// <summary>Metres of water that slow a walker the most, about knee-deep; deeper water slows no further.</summary>
    public const float KneeDeep = .5f;
    /// <summary>The share of their pace a walker keeps in knee-deep water.</summary>
    public const float SlowestPace = .5f;

    /// <summary>How far toward knee-deep the water is, from 0 on dry ground to 1.</summary>
    public static float Share(float depth) => Math.Clamp(depth / KneeDeep, 0, 1);

    /// <summary>The share of their pace a walker keeps in water this deep: all of it at the edge, less the deeper it gets.</summary>
    public static float Pace(float depth) => 1 - (1 - SlowestPace) * Share(depth);
}
