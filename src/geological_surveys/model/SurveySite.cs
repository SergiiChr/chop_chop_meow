using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>A mine entrance the report marks, with the full recoverable reserve behind it.</summary>
public sealed record SurveySite(Vector2 Position, IReadOnlyDictionary<string, int> Reserve);
