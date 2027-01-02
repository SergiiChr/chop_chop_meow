namespace ChopChopMeow;

/// <summary>The fitted engine, its load of Coal and water, and the operator powered on the last tick.</summary>
internal sealed class SteamPressState {
    internal const int SupplyStack = 12;

    public SteamEngineSlot Engine { get; init; } = new();
    public Inventory Supplies { get; init; } = new() { Slots = 2, StackSize = SupplyStack };
    public int Operator { get; set; }

    /// <summary>Once older stock fits in one stack, free the other slot without moving a stack anyone is holding.</summary>
    internal void StackSupplies() {
        if (Supplies.Count == 0 || Supplies.Count > SupplyStack || Supplies.Holding) return;
        var slots = Supplies.Layout;
        if (slots[0].Item != "" && slots[0].Item == slots[1].Item) Supplies.MoveSlotTo(1, Supplies, 0);
    }

    internal bool Valid() => Engine is not null && Engine.Valid()
        && Supplies is { Slots: 2, StackSize: SupplyStack, Capacity: 0, UnlimitedSlots: false }
        && Supplies[SteamEngineSlot.Coal] + Supplies[Water.Liquid] == Supplies.Count;
}
