using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2 TargetedModeGuestSpot = Terrain.Spawn + new Vector2(-2, 2);
    private static readonly Vector2 TargetedModeHostSpot = Terrain.Spawn + new Vector2(2, 2);

    private NetScene TargetedModeNetScene => new("targeted-mode", null, HostSeesTargetedGuest, GuestTargetsTheHost);

    private async Task HostSeesTargetedGuest(PlayerState guest) {
        var hostStart = Hosted.Player;
        var guestStart = guest.Pos;
        await Signaled("targeted-mode-ready");
        Require(Hosted.Sheltered == 0 && guest.Sheltered == 0, "Both players must be outside before testing targeted mode.");
        Warp(Hosted, TargetedModeHostSpot); Warp(guest, TargetedModeGuestSpot);
        Signal("targeted-mode-start");
        await Until(() => world.PlayerById(guest.Id)?.Pos.X > TargetedModeGuestSpot.X + .3f &&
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
        Warp(Hosted, TargetedModeHostSpot);
        Signal("targeted-mode-visible-again");
        await Signaled("targeted-mode-still-clear");
        Warp(Hosted, hostStart); Warp(guest, guestStart);
        Signal("targeted-mode-finished", GD.VarToStr(guestStart));
        await Until(() => world.Player.DistanceTo(hostStart) < .1f && PlayerDrawnAt(guest.Id, guestStart),
            "the host and guest returning to their previous positions", 5);
    }

    private async Task GuestTargetsTheHost() {
        await CloseWithEsc();
        Signal("targeted-mode-ready");
        await Signaled("targeted-mode-start");
        var other = world.Players.Single(p => p != world.Me);
        await Until(() => world.Me.Sheltered == 0 && other.Sheltered == 0 &&
            world.Player.DistanceTo(TargetedModeGuestSpot) < .1f && PlayerDrawnAt(other.Id, TargetedModeHostSpot),
            "both players outside with the host drawn across the clearing", 5);
        await Click(PointOnTargetedPlayer(other));
        await Until(() => world.Me.TargetedYaw is float yaw && Mathf.Abs(yaw) < .2f,
            "the guest facing the clicked host", 3);
        var before = world.Player;
        await Holding(Key.W, () => Until(() => world.Player.X > before.X + .4f, "W moving toward the clicked player", 2));
        await Holding(Key.Shift, async () => {
            Signal("targeted-mode-shift");
            await Signaled("targeted-mode-suspended");
        });
        await Signaled("targeted-mode-visible-again");
        await Until(() => PlayerDrawnAt(other.Id, TargetedModeHostSpot), "the previous target coming back into sight", 5);
        before = world.Player;
        await Holding(Key.W, () => Until(() => world.Player.DistanceTo(before) > .2f, "W moving with the target visible", 2));
        Require(world.Player.X < before.X && world.Me.TargetedYaw == null,
            "W must still move up the screen after the other player comes back into sight without another click.");
        Signal("targeted-mode-still-clear");
        var restored = GD.StrToVar(await Signaled("targeted-mode-finished")).AsVector2();
        await Until(() => world.Player.DistanceTo(restored) < .1f,
            "the guest returning to the position before targeted mode", 5);
    }
}
