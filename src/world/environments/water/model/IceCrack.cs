using System;

namespace ChopChopMeow;

/// <summary>Time already under load and when someone last stepped onto this patch of ice.</summary>
public readonly record struct IceCrack(float Load, float Since) {
    internal const float Seconds = 3;
    internal float Pressure(float time) => Load + (Since > 0 ? Math.Max(0, time - Since) : 0);
}
