using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>One weapon to put in, one being serviced and one to pick up from a Weapon station.</summary>
public sealed class WeaponServiceState {
    public Inventory Input { get; set; } = NewSlot();
    public Inventory Output { get; set; } = NewSlot();
    [JsonInclude] internal Inventory Working { get; set; } = NewSlot();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Progress { get; set; }
    [JsonIgnore] public bool Queued => Working.Count != 0;

    private static Inventory NewSlot() => new() { Slots = 1, StackSize = 1, Capacity = 1 };
}
