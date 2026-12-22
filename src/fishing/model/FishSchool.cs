using Godot;

namespace ChopChopMeow;

/// <summary>The patch of water occupied by one fish school.</summary>
public readonly record struct FishSchool(FishingWater Water, Vector2 Center, float Radius);
