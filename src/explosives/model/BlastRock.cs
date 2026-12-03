using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A rock or a deposit a blast broke: where its rubble rolls from, and the cave floor's height there for one underground.</summary>
public sealed class BlastRock {
    public float X { get; set; }
    public float Y { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float? CaveFloor { get; set; }
    [JsonIgnore] public Vector2 Pos => new(X, Y);
}
