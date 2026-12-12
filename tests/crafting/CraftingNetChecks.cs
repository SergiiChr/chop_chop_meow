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
        Require(anvil.Processing, "The host must still be hammering a batch when the guest opens the anvil.");
        await ClickOn(anvil);
        // Give an unwanted walk time to start.
        await Seconds(.8f);
        Require(world.Player.DistanceTo(home) < .05f, "The anvil must leave the guest where they are while the host is hammering.");
        await CloseWithEsc();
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
        await Click(Named("cancel_batch")!);
        await Until(() => !anvil.Processing && (Named("cancel_batch") is not Control button || !button.IsVisibleInTree()),
            "the host's answer clearing the batch and hiding its cancel button");
        await CloseWithEsc();
        Signal("cancel-page-closed");
        await Until(() => !world.Things.Any(t => t.Pos == NetPausedAnvil), "the host taking the anvil away");
    }
}
