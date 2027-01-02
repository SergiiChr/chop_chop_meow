using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2 NetPausedAnvil = Terrain.Spawn + new Vector2(-2.5f, .6f);

    private NetScene OccupiedWorkSpotNetScene => new("occupied-work-spot", null, _ => Task.CompletedTask, GuestStaysPutAtTheHostsAnvil);

    /// <summary>Opening the anvil's page leaves the guest in place while the host hammers there.</summary>
    private async Task GuestStaysPutAtTheHostsAnvil() {
        var anvil = world.Things.Single(t => t.Kind == ThingKind.Anvil && t.Pos == NetAnvil);
        var home = world.Player;
        // Nothing is in process for the instant between one batch and the next, and an update can show the guest that instant.
        await Until(() => anvil.Processing, "the host hammering a batch when the guest opens the anvil", 5);
        await ClickOn(anvil);
        // Give an unwanted walk time to start.
        await Seconds(.8f);
        Require(world.Player.DistanceTo(home) < .05f, "The anvil must leave the guest where they are while the host is hammering.");
        await CloseWithEsc();
    }

    private NetScene PickRecipeNetScene => new("pick-recipe", null, HostSeesTheGuestQueueTheirPickedRecipe, GuestPicksARecipeAndCrafts);

    /// <summary>The host refuses the guest's pick while the furnace holds wood and accepts it after clearing the input.</summary>
    private async Task HostSeesTheGuestQueueTheirPickedRecipe(PlayerState guest) {
        // The preceding scene clears its anvil and smith from this spot.
        var furnace = Hosted.Add(ThingKind.Furnace, NetPausedAnvil);
        Give(guest, "iron_ore", 2);
        Signal("crafting-furnace", furnace.Id.ToString());
        await Signaled("crafting-empty-seen");
        Give(Hosted, "wood", 1);
        Require(Hosted.LoadInput(furnace, "wood", 1) == 1, "The host must put one wood in the Charcoal input.");
        Signal("crafting-input-loaded");
        await Signaled("crafting-blocked-seen");
        Require(Hosted.Selected(furnace) == "charcoal" && furnace.Inventory["wood"] == 1 && furnace.Batches == 0,
            "The host must keep Charcoal selected and leave its wood in the input.");
        Require(Hosted.Transfer(furnace.Inventory, Hosted.Backpack, "wood", 1) == 1, "The host must clear the Charcoal input.");
        Drop(Hosted, "wood", 1);
        int wood = guest.Backpack["wood"];
        Give(Hosted, "wood", 3);
        Require(Hosted.LoadFuel(furnace, "wood", 3) == 3, "The host should stock three logs.");
        Signal("crafting-input-cleared");
        await Signaled("crafting-fuel-returned");
        Require(Hosted.Selected(furnace) == "charcoal" && furnace.Burner!.Count == 0 && guest.Backpack["wood"] == wood + 2,
            "The host should return only the two spare logs to the guest and keep Charcoal selected.");
        guest.Backpack.Remove("wood", 2);

        await Until(() => Hosted.Waiting(furnace, "iron_bar") == 1, "the guest queueing one Iron bar on the host", 15);
        Require(furnace.Inventory["iron_ore"] == 2 && furnace.Inventory.Count == 2 && guest.Backpack["iron_ore"] == 0
            && Hosted.Waiting(furnace, "charcoal") == 0,
            "Craft must load two ore from the guest and queue only the selected Iron bar.");
        await Signaled("crafting-page-closed");
        RemoveThings(Hosted, t => t == furnace);
    }

    /// <summary>The guest sees a blocked Iron bar pick, then picks it and presses Craft once the furnace is empty.</summary>
    private async Task GuestPicksARecipeAndCrafts() {
        int id = int.Parse(await Signaled("crafting-furnace"));
        await Until(() => world.Find(id) is Thing ready && world.Reaches(ready) && world.Backpack["iron_ore"] == 2,
            "the guest in reach of the furnace with its iron ore", 15);
        var furnace = world.Find(id)!;
        await ClickOn(furnace);
        Require(Named("output_charcoal") != null && furnace.Inventory.Count == 0, "The guest must first see the empty Charcoal recipe.");
        Signal("crafting-empty-seen");
        await Signaled("crafting-input-loaded");
        int shakes = ProcessRow.ShakesBegun;
        await Click("craft_iron_bar");
        await Until(() => panel.Details.Shown?.FindChild("tooltip_title", true, false) is Label { Text: "Iron bar" }
            && world.Selected(furnace) == "charcoal" && Named("output_charcoal") != null && furnace.Inventory["wood"] == 1
            && Named("input_wood") is ItemSlot input && input.GetThemeColor(ItemSlot.IconNormal) == Colors.White && ProcessRow.ShakesBegun > shakes,
            "the guest seeing the Iron bar details and shake while the Charcoal slots show their wood", 15);
        Signal("crafting-blocked-seen");
        await Signaled("crafting-input-cleared");
        int wood = world.Backpack["wood"];
        await Until(() => furnace.Inventory.Count == 0 && furnace.BurningFuel == "wood" && furnace.Burner!.Count == 2
            && OnPage("fuel_remaining") is ProgressBar { Value: > 0 }, "the guest seeing one log burning and two waiting", 15);
        await Click("craft_iron_bar");
        await Until(() => Named("fuel") is ItemSlot { Shakes: > 0 } && world.Backpack["wood"] == wood + 2,
            "the guest seeing the fuel slot shake and getting the spare wood", 15);
        Signal("crafting-fuel-returned");
        await Until(() => furnace.BurningFuel == null && furnace.Burn == 0, "the guest seeing the last log burn out", 15);

        await Click("craft_iron_bar");
        Require(world.Selected(furnace) == "iron_bar" && Named("output_iron_bar") != null && panel.Details.Visible,
            "The recipe click must show the Iron bar slots and details before the next click.");
        await Click("craft_button");
        await Until(() => world.Waiting(furnace, "iron_bar") == 1 && CraftButtonQueueCount() == "1",
            "the guest seeing one Iron bar waiting on the Craft button", 15);
        await CloseWithEsc();
        Signal("crafting-page-closed");
        await Until(() => world.Find(id) == null, "the host taking the furnace away", 15);
    }

    private NetScene CancelBatchNetScene => new("cancel-batch",
        () => CraftingSteps.PausedMarkedAnvilBatch(Hosted, NetPausedAnvil),
        HostSeesTheGuestDiscardABatch, GuestDiscardsTheHostsBatch);

    /// <summary>The host sees the guest discard a paused batch, and no player gets its materials back, then takes the anvil away.</summary>
    private async Task HostSeesTheGuestDiscardABatch(PlayerState guest) {
        var anvil = Hosted.Things.Single(t => t.Kind == ThingKind.Anvil && t.Pos == NetPausedAnvil);
        var home = guest.Pos;
        await Until(() => !anvil.Processing, "the guest cancelling a batch on the host's anvil", 15);
        Require(anvil.Inventory["steel_bar"] == 1 && anvil.Inventory["steel_parts"] == 0
            && guest.Backpack["steel_bar"] == 0 && Hosted.Backpack["steel_bar"] == 0,
            "the spent bar should stay lost, and the other bar should stay in the host's anvil");
        // The anvil and its smith stand where the guest sprints and swings in later scenes, so both go once the guest
        // has closed its page.
        await Signaled("cancel-page-closed");
        RemoveThings(Hosted, t => t == anvil);
        Hosted.Fire(Hosted.Workers.Single());
        // The open page pulled the guest toward the anvil, away from where later scenes expect them.
        Warp(guest, home);
    }

    /// <summary>The guest cancels the batch begun on the host's anvil using the X on its process row.</summary>
    private async Task GuestDiscardsTheHostsBatch() {
        var anvil = world.Things.Single(t => t.Kind == ThingKind.Anvil && t.Pos == NetPausedAnvil);
        Require(anvil.Processing && anvil.Progress > 0, "joining should bring over the host's paused batch");
        await ClickOn(anvil);
        await Until(() => Named("cancel_batch") is Control button && button.IsVisibleInTree(), "the guest seeing the cancel batch button");
        await Click("cancel_batch");
        await Until(() => !anvil.Processing && (Named("cancel_batch") is not Control button || !button.IsVisibleInTree()),
            "the host's answer clearing the batch and hiding its cancel button");
        await CloseWithEsc();
        Signal("cancel-page-closed");
        await Until(() => !world.Things.Any(t => t.Pos == NetPausedAnvil), "the host taking the anvil away");
    }
}
