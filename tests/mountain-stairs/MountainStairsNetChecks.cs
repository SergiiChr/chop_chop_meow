using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MountainStairsNetScene => new("mountain-stairs", null,
        HostSeesGuestBuildMountainStairs, GuestBuildsMountainStairs, Slow: true);

    private async Task HostSeesGuestBuildMountainStairs(PlayerState guest) {
        var foot = MountainStairsSteps.Foot;
        var home = guest.Pos;
        int picks = guest.Backpack["steel_pick"];
        // Clear procedural shrubs from the short test approach. The test uses the original rock face.
        RemoveThings(Hosted, t => t.IsResource && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(foot) < 16);
        Give(guest, "steel_pick");
        Warp(guest, foot + Vector2.Right * .6f);
        string? blocked = Hosted.As(guest, () => Hosted.Construction.PlacementBlock(ThingKind.MountainStairs, foot, rotation: MountainStairsSteps.FirstHeading));
        Require(blocked == null, $"the guest should be able to mark the stairs from the fixture position: {blocked}");
        Signal("mountain-stairs-ready");
        await Until(() => Hosted.ThingsOf(ThingKind.MountainStairs).Count == 1, "the guest marking the mountain stairs", 20);
        var site = Hosted.ThingsOf(ThingKind.MountainStairs).Single();
        Require(site.Pos == foot && site.Rotation == MountainStairsSteps.FirstHeading, "the server must place the site where the guest aimed it");
        var landing = MountainStairsSteps.FirstTop;
        Require(!Hosted.CanStand(landing), "a survey marker should not open a route");
        await Until(() => site.MountainStairStage == MountainStairStage.Carved, "the guest carving the rock face", 20);
        Require(!Hosted.CanStand(landing), "the cut should stay closed until the steps are built");
        await Until(() => site.MountainStairStage == MountainStairStage.Built, "the guest building the steps", 20);
        Require(Hosted.CanStand(landing) && Mathf.IsEqualApprox(Hosted.WalkingHeight(landing), 2.2f), "the server should open the new landing at the top of the steps");
        await Signaled("mountain-stairs-built");
        Warp(guest, home);
        if (guest.Backpack["steel_pick"] > picks) Drop(guest, "steel_pick", 1);
        RemoveThings(Hosted, t => t == site);
    }

    private async Task GuestBuildsMountainStairs() {
        await CloseWithEsc();
        await Signaled("mountain-stairs-ready");
        var foot = MountainStairsSteps.Foot;
        await Until(() => world.Player.DistanceTo(foot + Vector2.Right * .6f) < .04f && world.Backpack["steel_pick"] > 0,
            "the guest ready to mark the foothill with a pickaxe", 16);
        await KeyStroke(Key.B);
        await DoubleClick("build_mountain_stairs");
        for (int i = 0; i < 9; i++) await KeyStroke(Key.C);
        await Click(view.Screen(foot));
        await Until(() => world.ThingsOf(ThingKind.MountainStairs).Count == 1, "the new mountain stair marker on the guest", 20);
        var site = world.ThingsOf(ThingKind.MountainStairs).Single();
        await CloseWithEsc();
        var held = RightPress(foot, .60f);
        try {
            await Until(() => site.MountainStairStage == MountainStairStage.Carved, "the cut mountain rock shown to the guest", 20);
        } finally { RightRelease(held); }
        await ClickOn(site);
        await Click("build_mountain_steps");
        await Until(() => site.MountainStairStage == MountainStairStage.Built && world.CanStand(MountainStairsSteps.FirstTop),
            "the guest receiving the completed segment and its walking surface", 20);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(MountainStairsSteps.FirstTop), 2.2f), "the guest must have the same landing height as the host");
        await CloseWithEsc();
        Signal("mountain-stairs-built");
    }
}
