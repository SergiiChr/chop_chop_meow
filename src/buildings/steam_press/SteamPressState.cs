using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>The fitted engine, its load of Coal and water, and the operator powered on the last tick.</summary>
internal sealed class SteamPressState {
    internal const int SupplyStack = 12;

    public SteamEngineSlot Engine { get; init; } = new();
    public Inventory Supplies { get; init; } = new() { Slots = 2, StackSize = SupplyStack };
    public int Operator { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Wetness { get; set; }

    internal bool Valid(Thing press) => Engine is not null && Engine.Valid()
        && Supplies is { Slots: 2, StackSize: SupplyStack, Capacity: 0, UnlimitedSlots: false }
        && Supplies[SteamEngineSlot.Coal] + Supplies[Water.Liquid] == Supplies.Count
        && MachineryCondition.ValidWetness(press, Wetness)
        && (Operator == 0 || Engine.Installed && MachineryCondition.StopReason(press) == null);
}
