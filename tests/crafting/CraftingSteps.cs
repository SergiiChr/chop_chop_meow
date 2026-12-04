using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Station setup for checks that start with a batch already under way.</summary>
internal static class CraftingSteps {
    /// <summary>A smith starts a batch of Steel parts for the hard hat and leaves before finishing it.</summary>
    public static Thing PausedMarkedAnvilBatch(World world, Vector2 at) {
        var anvil = world.Add(ThingKind.Anvil, at);
        SlotPlainestTools(world, anvil);
        anvil.Inventory.Add("steel_bar", 2);
        var smith = AddWorker(world, at + Vector2.One);
        world.Assign(smith, anvil);
        Work(world, 10, () => anvil.Progress > 0);
        Require(anvil.Processing && anvil.Progress > 0 && anvil.Inventory["steel_bar"] == 1,
            $"the smith should start a hard-hat batch and spend its bar: {smith.Status}");
        world.Assign(smith, null);
        return anvil;
    }
}
