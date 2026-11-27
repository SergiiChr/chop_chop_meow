using System;

namespace ChopChopMeow;

/// <summary>The remains and loose tools left at the rock-ended passages.</summary>
internal static class CaveFinds {
    public static (CaveRemains Remains, CaveFindKind? Loot) DeadEnd(int index) => index switch {
        0 => (CaveRemains.Bones, CaveFindKind.Pickaxe),
        1 => (CaveRemains.Skeleton, null),
        2 => (CaveRemains.Skull, CaveFindKind.Torch),
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    /// <summary>The inventory item picked up from a find that left a tool.</summary>
    public static string? Item(CaveFindKind kind) => kind switch {
        CaveFindKind.Pickaxe => "steel_pick",
        CaveFindKind.Torch => World.TorchItem,
        _ => null,
    };
}
