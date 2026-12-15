using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>The fitted engine and a pending move, attached to the Automaton's world identity.</summary>
internal sealed class AutomatonState {
    public SteamEngineSlot Engine { get; init; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AutomatonMove? Move { get; set; }
}

internal sealed record AutomatonMove(float X, float Z) {
    [JsonIgnore] internal Vector2 Destination => new(X, Z);
}
