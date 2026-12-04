using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private Task RunTorchUIChecks() => TestClean(CheckSprintingCancelsTorchLightingEvenWithoutMovementReports);

    private async Task CheckSprintingCancelsTorchLightingEvenWithoutMovementReports() {
        await CloseWithEsc();
        var home = Hosted.Player;
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        Give(Hosted, World.TorchItem);
        SetHotbarSlot(Hosted, 8, World.TorchItem);
        await Until(() => world.HotbarItem(8) == World.TorchItem, "the torch on the hotbar", 2);
        await KeyStroke(Key.Key9);
        // Hold back the window's periodic movement reports while real key and mouse input can still reach the server.
        net.SetProcess(false);
        try {
            await Frames(4);
            await ClickGround(MouseButton.Right);
            await Until(() => HostedMe.TorchKindling > 0 && view.PlayerAnimation == ActorAction.Kindle,
                "the player starting to light the torch", 1);
            var from = world.Player;
            await Holding(Key.Shift, () => Holding(Key.D, () =>
                Until(() => world.Me.Sprinting && world.Player.DistanceTo(from) > .02f, "a brief sprint in the window", 1)));
            await Until(() => !world.Me.Sprinting && HostedMe.TorchKindling == 0 && !HostedMe.TorchLit
                && world.TorchKindling == 0 && view.PlayerAnimation != ActorAction.Kindle,
                "the brief sprint canceling the torch on the server and in the window", 1);

            // A delayed report can still leave the server thinking the player sprints after the window has stopped.
            HostedMe.Sprinting = true;
            await ClickGround(MouseButton.Right);
            await Until(() => HostedMe.TorchKindling > 0 && view.PlayerAnimation == ActorAction.Kindle,
                "lighting the torch again before the next movement report", 1);
            await Until(() => world.TorchLit, "the retried torch catching after the player slows down", 3);
        } finally {
            HostedMe.Sprinting = false;
            net.SetProcess(true);
            Drop(Hosted, World.TorchItem, 1);
            SetHotbarSlot(Hosted, 8, previous);
            world.SelectHotbar(active);
            Warp(Hosted, home);
        }
        await Until(() => !world.TorchLit && world.Player.DistanceTo(home) < .01f,
            "the player back without the torch", 2);
    }
}
