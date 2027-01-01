namespace ChopChopMeow;

/// <summary>The steel needed to fill one mold and the part it releases.</summary>
internal sealed record CastingPattern(int SteelBars, ThingKind? HeavyPart = null);
