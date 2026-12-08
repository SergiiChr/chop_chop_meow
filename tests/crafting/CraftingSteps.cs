using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Station setup for checks that start with a batch already under way.</summary>
internal static class CraftingSteps {
    /// <summary>A smith starts a hard-hat batch of Steel parts, then leaves before finishing it and the hammer comes out.</summary>
    public static Thing PausedMarkedAnvilBatch(World world, Vector2 at) {
        var anvil = world.Add(ThingKind.Anvil, at);
        world.SetRecipe(anvil, "steel_parts");
        SlotPlainestTools(world, anvil);
        anvil.Inventory.Add("steel_bar", 2);
        var smith = AddWorker(world, at + Vector2.One);
        world.Assign(smith, anvil);
        Work(world, 10, () => anvil.Progress > 0);
        Require(anvil.Processing && anvil.Progress > 0 && anvil.Inventory["steel_bar"] == 1,
            $"the smith should start a hard-hat batch and spend its bar: {smith.Status}");
        world.Assign(smith, null);
        Require(anvil.Tools!.Remove("steel_hammer", 1) == 1, "the anvil's hammer should come out after the smith leaves");
        return anvil;
    }
}
