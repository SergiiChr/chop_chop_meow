using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>One body a blast tore apart: where it stood, and for a player who it was.</summary>
public sealed class BlastVictim {
    public BlastVictimKind Kind { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>The player's id, or zero for a worker or a wolf.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Player { get; set; }
    [JsonIgnore] public Vector2 Pos => new(X, Y);
}
