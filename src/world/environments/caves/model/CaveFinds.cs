namespace ChopChopMeow;

/// <summary>The tools the dead left at the rock-ended passages.</summary>
internal static class CaveFinds {
    /// <summary>The inventory item picked up from a find that left a tool.</summary>
    public static string? Item(CaveFindKind kind) => kind switch {
        CaveFindKind.Pickaxe => "steel_pick",
        CaveFindKind.Torch => World.TorchItem,
        _ => null,
    };
}
