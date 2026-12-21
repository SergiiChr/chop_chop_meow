using Godot;

namespace ChopChopMeow;

/// <summary>A claim's stable number, name, surface bounds and price in coins.</summary>
public sealed record LandClaim(int Id, string Name, Rect2 Bounds, int Price);
