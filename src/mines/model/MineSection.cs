namespace ChopChopMeow;

/// <summary>A section the host has just started opening, with its depth in metres and one collapse chance.</summary>
internal readonly record struct MineSection(int StartDepth, float CollapseChance);
