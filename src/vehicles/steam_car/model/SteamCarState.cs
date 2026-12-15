using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>The frame, engine fitting and supplies belong to the car independently of its cargo.</summary>
public sealed class SteamCarState {
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public SteamCarFrame Frame { get; set; } = SteamCarFrame.Workshop;
    [JsonInclude] internal SteamEngineSlot Engine { get; set; } = new();
    public Inventory CoalBunker { get; set; } = new() { Slots = 1, StackSize = SteamCars.CoalCapacity };
    public Inventory WaterTank { get; set; } = new() { Slots = 1, StackSize = SteamCars.WaterCapacity };
}
