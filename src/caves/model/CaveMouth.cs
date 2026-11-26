using Godot;

namespace ChopChopMeow;

/// <summary>A surface mouth and the point it opens into behind the cliff wall.</summary>
internal readonly record struct CaveMouth(Vector2 Surface, int Inside);
