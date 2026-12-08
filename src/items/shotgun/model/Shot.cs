using Godot;

namespace ChopChopMeow;

/// <summary>How a pellet's flight ended: it flew out its range, or stopped in something solid or in a body.</summary>
public enum PelletEnd : byte { Spent, Cover, Body }

/// <summary>
/// One pellet of a shot: the way it flew, in radians on the ground, how many metres it got and what stopped it.
/// </summary>
public readonly record struct Pellet(float Angle, float Reach, PelletEnd End);

/// <summary>
/// A shot as every window draws it: who fired, from where and which way, on the surface or on a cave floor, and where
/// each pellet went.
/// </summary>
public readonly record struct Shot(int Shooter, Vector2 From, Vector2 Aim, float? CaveFloor, Pellet[] Pellets);
