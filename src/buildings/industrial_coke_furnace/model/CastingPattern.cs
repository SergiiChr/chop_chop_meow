namespace ChopChopMeow;

/// <summary>One mold, with the full charge it melts and the part it releases once poured.</summary>
internal sealed record CastingPattern(int SteelBars, int Coke, float MeltSeconds, ThingKind? HeavyPart = null, string? Schematic = null);
