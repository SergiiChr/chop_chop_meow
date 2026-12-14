using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>The Automaton’s fitted engine, supplies, orders and accumulated active work.</summary>
internal sealed class AutomatonState {
    internal const int SupplyStack = 12;

    public SteamEngineSlot Engine { get; init; } = new();
    public Inventory Supplies { get; init; } = new() { Slots = 2, StackSize = SupplyStack };
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double ActiveSeconds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AutomatonRestingPoint? RestingPoint { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AutomatonServiceOrder? Service { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int CarryLoad { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AutomatonExcavationOrder? Excavation { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AutomatonMove? Move { get; set; }
}

internal sealed record AutomatonMove(float X, float Z) {
    [JsonIgnore] internal Vector2 Destination => new(X, Z);
}

internal sealed record AutomatonRestingPoint(float X, float Z) {
    [JsonIgnore] internal Vector2 Position => new(X, Z);
}
