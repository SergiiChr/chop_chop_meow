using System;

namespace ChopChopMeow;

/// <summary>Habitat regions in save order, measured along and across the valley's axes. New regions go at the end.</summary>
internal static class BatHabitats {
    public const int Valley = 0;
    private static readonly BatHabitat[] regions = [new(new(12, -55, 240, 110), 4, 28, 10, 3)];
    public static ReadOnlySpan<BatHabitat> Regions => regions;
}
