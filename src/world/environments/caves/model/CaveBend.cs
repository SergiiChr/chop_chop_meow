using Godot;

namespace ChopChopMeow;

/// <summary>
/// One point along a tunnel's middle line: the floor there, half the floor's width and the ceiling above it.
/// <paramref name="Roof"/> is 1 where the rock closes over the passage and 0 where the passage is drawn cut open from above.
/// </summary>
internal readonly record struct CaveBend(Vector3 Floor, float HalfWidth, float Ceiling, float Roof = 0);
