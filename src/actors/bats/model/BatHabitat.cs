using Godot;

namespace ChopChopMeow;

/// <summary>The trees that support a colony and how fast its size can follow changes to the forest.</summary>
internal readonly record struct BatHabitat(Rect2 Bounds, int Minimum, int Maximum, int TreesPerBat, int ChangePerNight) {
    public bool Contains(Vector2 at) => Bounds.HasPoint(new Vector2(Terrain.Along(at), Terrain.Across(at)));
}
