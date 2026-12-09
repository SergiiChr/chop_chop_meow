using Godot;

namespace ChopChopMeow;

/// <summary>How a pellet's flight ended: it flew out its range in the air, or stopped in something solid, in a body or in the ground.</summary>
public enum PelletEnd : byte { Spent, Cover, Body, Ground }

/// <summary>
/// One pellet of a shot: the way it flew, in radians on the ground, how steeply up, in radians, how many metres it
/// got over the ground and what stopped it.
/// </summary>
public readonly record struct Pellet(float Angle, float Pitch, float Reach, PelletEnd End);

/// <summary>
/// A shot as every window draws it: who fired, from where and how high, which way and how steeply up, on the surface
/// or on a cave floor, and where each pellet went.
/// </summary>
public readonly record struct Shot(int Shooter, Vector2 From, float Height, Vector2 Aim, float Pitch, float? CaveFloor, Pellet[] Pellets);
