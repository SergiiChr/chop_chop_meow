using System;

namespace ChopChopMeow;

/// <summary>How much a person contributes to a lift or push, in units of one ordinary person's Strength.</summary>
public readonly record struct Strength(int Units) {
    public static readonly Strength Ordinary = new(1);

    /// <summary>Whether the crew can meet a load's weight when lifting or its resistance when pushing.</summary>
    public static bool Meets(int required, ReadOnlySpan<Strength> crew) {
        if (required <= 0) return false;
        foreach (var person in crew) {
            if (person.Units <= 0) continue;
            if (person.Units >= required) return true;
            required -= person.Units;
        }
        return false;
    }
}
