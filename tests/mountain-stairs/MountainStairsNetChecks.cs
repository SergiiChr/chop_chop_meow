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
        int hammers = guest.Backpack["wood_hammer"];
        // Clear procedural shrubs from the short test approach. The test uses the original rock face.
        RemoveThings(Hosted, t => t.IsResource && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(foot) < 16);
        Give(guest, "steel_pick");
        Give(guest, "wood_hammer");
        foreach (var (item, amount) in Hosted.Data.MountainStairMaterials) Give(guest, item, amount);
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
        await Until(() => site.MountainStairStage == MountainStairStage.Supplied, "the guest delivering the stone", 20);
        Require(!Hosted.CanStand(landing), "delivery alone must leave the stairs closed");
        await Until(() => site.MountainStairStage == MountainStairStage.Built, "the guest building the steps", 20);
        Require(Hosted.CanStand(landing) && Mathf.IsEqualApprox(Hosted.WalkingHeight(landing), 2.2f), "the server should open the new landing at the top of the steps");
        await Signaled("mountain-stairs-built");
        Warp(guest, home);
        if (guest.Backpack["steel_pick"] > picks) Drop(guest, "steel_pick", 1);
        if (guest.Backpack["wood_hammer"] > hammers) Drop(guest, "wood_hammer", 1);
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
        await Hover(view.Screen(foot));
        var preview = (await Until(() => MountainStairsSteps.VisibleTreads(view.PlacementGhost), mesh => mesh?.MaterialOverlay != null,
            "the stair treads visible in the placement preview", 3))!;
        var previewFaces = preview.Mesh.GetFaces();
        var previewTransform = preview.GlobalTransform;
        await Click(view.Screen(foot));
        await Until(() => world.ThingsOf(ThingKind.MountainStairs).Count == 1, "the new mountain stair marker on the guest", 20);
        var site = world.ThingsOf(ThingKind.MountainStairs).Single();
        var marked = (await Until(() => MountainStairsSteps.VisibleTreads(view.PropOf(site.Id)?.Root), mesh => mesh?.MaterialOverlay != null,
            "the marked site's stair preview", 3))!;
        Require(marked.GlobalTransform.IsEqualApprox(previewTransform) && marked.Mesh.GetFaces().SequenceEqual(previewFaces),
            "the survey marker should keep the same stair treads at the planned position and heading");
        await CloseWithEsc();
        var held = RightPress(foot, .60f);
        try {
            await Until(() => site.MountainStairStage == MountainStairStage.Carved, "the cut mountain rock shown to the guest", 20);
        } finally { RightRelease(held); }
        await ClickOn(site);
        Require(ShowsChild(panel, "stage_1") && ShowsChild(panel, "stage_2") && ShowsChild(panel, "stage_3"), "the marked site should show all three construction stages");
        await Until(() => ShowsChild(panel, "supply_stone"), "the material slot appearing on the delivery stage", 3);
        await ShowBackpack();
        Require(world.Backpack["stone"] >= 16, "the guest should have enough stone to supply the segment");
        await PickUp(BagCell(cell => cell.Icon == Icons.Of("stone")));
        await Click("supply_stone");
        await Until(() => site.MountainStairStage == MountainStairStage.Supplied, "the guest advancing to fitting after supplying stone", 20);
        await CloseWithEsc();
        held = RightPress(foot, .60f);
        try { await Until(() => site.MountainStairStage == MountainStairStage.Built, "the guest fitting the steps with a hammer", 20); } finally { RightRelease(held); }
        await Until(() => site.MountainStairStage == MountainStairStage.Built && world.CanStand(MountainStairsSteps.FirstTop),
            "the guest receiving the completed segment and its walking surface", 20);
        Require(Mathf.IsEqualApprox(world.WalkingHeight(MountainStairsSteps.FirstTop), 2.2f), "the guest must have the same landing height as the host");
        await Until(() => marked.MaterialOverlay == null, "the preview becoming solid stairs in place", 3);
        Require(marked.IsVisibleInTree() && marked.GlobalTransform.IsEqualApprox(previewTransform), "the finished stairs should stay where the preview stood");
        await CloseWithEsc();
        Signal("mountain-stairs-built");
    }
}
