using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public sealed class RatBurrow {
    public int Id { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public Rat? Rat { get; set; }
    public float EmptiedAt { get; set; }

    [JsonIgnore] public Vector2 Pos => new(X, Y);

    internal bool Valid() => Id > 0 && X > 0 && X < Terrain.Size && Y > 0 && Y < Terrain.Size
        && float.IsFinite(EmptiedAt) && (Rat == null ? EmptiedAt > 0 : EmptiedAt == 0 && Rat.Valid());
}
