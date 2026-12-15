using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class HiringSteps {
    /// <summary>Hires a smith and puts them on a clear inland route to a stocked anvil, past the ferry trip.</summary>
    internal static (World World, Thing Anvil, Worker Worker) AtAnvil(GameData data, WorkerTier tier) {
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, new Vector2(20, 16));
        world.Player = post.Pos;
        var worker = world.Hire(post, data.HireOffers[0], tier);
        Require(worker != null, $"The trading post should hire a {tier} worker.");
        var anvil = world.Add(ThingKind.Anvil, new Vector2(10, 10));
        SlotPlainestTools(world, anvil);
        world.SetRecipe(anvil, "steel_parts");
        anvil.Inventory.Add("steel_bar", 2);
        worker!.Passage = Passage.None;
        worker.Pos = anvil.Pos + new Vector2(5, 0);
        world.SetDuty(worker, anvil, JobKind.Produce, true);
        return (world, anvil, worker);
    }
}
