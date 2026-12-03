using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene TargetedModeNetScene => new("targeted-mode", null, HostSeesTargetedGuest, GuestTargetsTheHost);

    private async Task HostSeesTargetedGuest(PlayerState guest) {
        var hostStart = Hosted.Player;
        var guestStart = guest.Pos;
        await Signaled("targeted-mode-ready");
        var from = Terrain.Spawn + new Vector2(-2, 2);
        var subject = Terrain.Spawn + new Vector2(2, 2);
        Warp(Hosted, subject); Warp(guest, from);
        Signal("targeted-mode-start");
        await Until(() => world.PlayerById(guest.Id)?.Pos.X > from.X + .3f &&
            view.RigOf(guest.Id) is ActorRig rig && rig.Root.GlobalBasis.Z.X > .9f,
            "the guest stepping right toward the host while facing them", 5);
        await Signaled("targeted-mode-shift");
        await Until(() => world.PlayerById(guest.Id) is { TargetedYaw: null },
            "the guest suspending targeted mode with Shift", 5);
        Signal("targeted-mode-suspended");
        await Until(() => world.PlayerById(guest.Id)?.TargetedYaw is float yaw && Mathf.Abs(yaw) < .2f,
            "the guest facing the host again after releasing Shift", 5);
        var far = Enumerable.Range(0, 8)
            .Select(i => Terrain.Spawn + Vector2.FromAngle(i * Mathf.Tau / 8) * 28)
            .First(at => Hosted.CanStand(at));
        Warp(Hosted, far);
        await Until(() => world.PlayerById(guest.Id) is { TargetedYaw: null },
            "the target clearing when the other player goes out of sight", 5);
        Warp(Hosted, subject);
        Signal("targeted-mode-visible-again");
        await Signaled("targeted-mode-still-clear");
        Warp(Hosted, hostStart); Warp(guest, guestStart);
        Signal("targeted-mode-finished");
    }

    private async Task GuestTargetsTheHost() {
        await CloseWithEsc();
        Signal("targeted-mode-ready");
        await Signaled("targeted-mode-start");
        var other = world.Players.Single(p => p != world.Me);
        await Until(() => world.Player.DistanceTo(Terrain.Spawn + new Vector2(-2, 2)) < .1f &&
            other.Pos.DistanceTo(Terrain.Spawn + new Vector2(2, 2)) < .1f && view.ShowsPlayer(other.Id),
            "the host and guest arriving at opposite sides of the clearing", 5);
        var rig = view.RigOf(other.Id)!;
        var chest = rig.Root.GlobalPosition + Vector3.Up * .95f;
        await Click(GetViewport().GetCamera3D().UnprojectPosition(chest));
        var before = world.Player;
        await Holding(Key.W, () => Until(() => world.Player.X > before.X + .4f, "W moving toward the clicked player", 2));
        await Holding(Key.Shift, async () => {
            Signal("targeted-mode-shift");
            await Signaled("targeted-mode-suspended");
        });
        await Signaled("targeted-mode-visible-again");
        await Until(() => view.ShowsPlayer(other.Id), "the previous target coming back into sight", 5);
        before = world.Player;
        await Holding(Key.W, () => Until(() => world.Player.DistanceTo(before) > .2f, "W moving with the target visible", 2));
        Require(world.Player.X < before.X && world.Me.TargetedYaw == null,
            "W must still move up the screen after the other player comes back into sight without another click.");
        Signal("targeted-mode-still-clear");
        await Signaled("targeted-mode-finished");
    }
}
