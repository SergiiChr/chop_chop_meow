using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene TunnelNetScene => new("tunnel", PrepareTunnelForGuest,
        HostChecksTheGuestsTunnelBlast, GuestFitsAndLightsTheTunnel, Slow: true);

    private void PrepareTunnelForGuest() {
        var home = Hosted.Player;
        Warp(Hosted, BadlandsTerrain.Point(0, 2));
        Hosted.Look();
        Warp(Hosted, home);
        // Put the existing site in the joining snapshot without opening the host's building panel.
        Hosted.Add(ThingKind.Tunnel, TunnelProject.Marker);
    }

    private async Task HostChecksTheGuestsTunnelBlast(PlayerState guest) {
        var site = Hosted.ThingsOf(ThingKind.Tunnel).Single();
        var home = Hosted.Player;
        var guestHome = guest.Pos;
        await Signaled("tunnel-joined");
        await HostRunsTheGuestsUtilityTunnelOrder(guest, site);
        site.Progress = Hosted.Tunnel.StageSeconds - 1.5f;
        Give(guest, "steel_pick");
        Warp(guest, Hosted.Tunnel.DigStand);
        Signal("tunnel-dig");
        await Until(() => Hosted.Tunnel.Stage == TunnelStage.RigExplosives,
            "the guest digging the last of the utility tunnel with RMB", 20);
        await Signaled("tunnel-dug");
        Require(Hosted.Tunnel.Stage == TunnelStage.RigExplosives,
            "the host's utility tunnel should be ready for its charges");
        var spots = Hosted.ThingsOf(ThingKind.TunnelSpot).ToArray();
        Require(spots.Length == Hosted.Tunnel.SpotCount && spots.Length > 1, "the whole tunnel should need charges");
        foreach (var spot in spots.SkipLast(1)) {
            Give(Hosted, Explosives.Item);
            Warp(Hosted, TunnelTerrain.At(TunnelTerrain.Along(spot.Pos), .4f));
            Require(Hosted.Tunnel.SupplySpot(spot), $"the host should fit a charge at {spot.Pos}");
        }
        Warp(Hosted, home);
        var last = spots[^1];
        int guestCharges = guest.Backpack[Explosives.Item];
        Give(guest, Explosives.Item);
        var stand = TunnelTerrain.At(TunnelTerrain.Along(last.Pos) - .8f, .4f);
        Require(Hosted.CanStand(stand), "the wall mark should have walkable tunnel floor within reach");
        Warp(guest, stand);
        Signal("tunnel-last-spot", last.Id.ToString());
        await Until(() => Hosted.ThingsOf(ThingKind.TunnelFuse).Count == 1,
            "the guest fitting the last charge", 20);
        Require(guest.Backpack[Explosives.Item] == guestCharges,
            "the last charge should come from the guest's backpack");
        await Signaled("tunnel-charge-shown");
        var fuse = Hosted.ThingsOf(ThingKind.TunnelFuse).Single();
        Warp(guest, fuse.Pos - TunnelTerrain.Inward * .8f);
        Signal("tunnel-fuse");
        await Until(() => Hosted.Tunnel.Stage == TunnelStage.Blasting, "the guest lighting the tunnel fuse", 20);
        await Signaled("tunnel-fuse-lit");
        Warp(guest, guestHome);
        // The normal fuse duration is covered by the simulation check.
        fuse.Fuse = 1;
        await Until(() => Hosted.Tunnel.Stage == TunnelStage.ClearRubble, "all of the guest's charges going off", 40);
        Require(site.TunnelBlasts == Hosted.Tunnel.SpotCount, "the server should record every blast");
        await Signaled("tunnel-blasted");
        // Join the final stretch with two masons walking to opposite walls. Real work opens the passage.
        site.TunnelStage = TunnelStage.BuildLining;
        site.Progress = Hosted.Tunnel.StageSeconds - 12;
        float time = Hosted.Time;
        SkipClock(Hosted, (.12f - Hosted.DayPhase) * Hosted.Data.DaySeconds);
        Warp(guest, TunnelTerrain.At(TunnelTerrain.Length - 4));
        var masons = new Worker[2];
        for (int i = 0; i < masons.Length; i++) {
            var brickStand = Hosted.Tunnel.WorkSpot(site.TunnelStage, Hosted.Tunnel.LiningProgress, i);
            masons[i] = AddWorker(Hosted, brickStand - TunnelTerrain.Inward * 5);
            masons[i].Tool = "steel_hammer";
            Hosted.SetDuty(masons[i], site, JobKind.TunnelWork, true);
        }
        await Signaled("tunnel-masons-seen");
        await Until(() => Hosted.Tunnel.Stage == TunnelStage.Complete, "the masons finishing the lining", 20);
        foreach (var mason in masons) { mason.Tool = ""; Hosted.Fire(mason); }
        Warp(guest, guestHome);
        SkipClock(Hosted, time - Hosted.Time);
    }

    private async Task GuestFitsAndLightsTheTunnel() {
        await CloseWithEsc();
        Require(world.Tunnel.Stage == TunnelStage.UtilityTunnel
            && world.ThingsOf(ThingKind.Tunnel).Single().Pos == TunnelProject.Marker
            && world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Active,
            "joining should bring the marked utility tunnel and its active goal to the guest");
        Signal("tunnel-joined");
        await GuestOrdersUtilityTunnelExcavation();
        await Signaled("tunnel-dig");
        await Until(() => world.Backpack["steel_pick"] > 0 && world.Tunnel.AtDigFace(world.Player),
            "the guest reaching the advancing rock face with a pickaxe", 16);
        var face = world.Tunnel.DigFace;
        Require(view.PickTunnelFace(view.Screen(face, .95f))?.Kind == ThingKind.Tunnel,
            "the rock face rather than the distant survey marker must be a usable right-click target");
        var click = RightPress(face, .95f);
        await Until(() => world.Tunnel.Stage == TunnelStage.RigExplosives, "the guest seeing the excavation break through", 20);
        RightRelease(click);
        await CloseWithEsc();
        Signal("tunnel-dug");
        await GuestFitsTheLastWallCharge();

        await Signaled("tunnel-fuse");
        await Until(() => world.ThingsOf(ThingKind.TunnelFuse).FirstOrDefault() is Thing fuse
            && world.Player.DistanceTo(fuse.Pos) is > .6f and < 1f && view.PropOf(fuse.Id) != null,
            "the guest seeing the common fuse in reach", 20);
        var commonFuse = world.ThingsOf(ThingKind.TunnelFuse).Single();
        await ClickOn(commonFuse);
        await Until(() => Named("light_fuse") is { Disabled: false },
            "the common fuse's panel offering to light it", 8);
        Require(panel.Selection.Thing == commonFuse.Id && Named("pick_up_charge")?.Visible == false,
            "a click on the fuse should select it without offering to pick it up");
        await Click("light_fuse");
        await Until(() => world.Tunnel.Stage == TunnelStage.Blasting && Explosives.IsLit(commonFuse),
            "the common fuse burning on the guest's screen", 10);
        await Until(() => view.FindChild("TunnelFuseEmber", true, false) is Node3D { Visible: true } spark
            && spark.IsVisibleInTree() && spark.GlobalPosition.DistanceTo(WorldView.To3(commonFuse.Pos)) > 1.2f,
            "the burning tip moving away from the end of the world fuse", 8);
        Signal("tunnel-fuse-lit");
        await Until(() => world.Tunnel.Stage == TunnelStage.ClearRubble,
            "the guest seeing the tunnel ready for rubble clearing", 45);
        Require(world.ThingsOf(ThingKind.Tunnel).Single().TunnelBlasts == world.Tunnel.SpotCount,
            "the guest should receive every blast count");
        await CloseWithEsc();
        Signal("tunnel-blasted");
        bool MasonsDoing(WorkerWorkState state, ActorAction action) {
            var masons = world.Workers.Where(w => w.WorkState == state && w.Tool == "steel_hammer").ToArray();
            return masons.Length == 2 && masons.All(w => view.WorkerAnimation(w.Id) == action)
                && TunnelTerrain.Across(masons[0].Pos) * TunnelTerrain.Across(masons[1].Pos) < -1;
        }
        await Until(() => MasonsDoing(WorkerWorkState.TunnelStepping, ActorAction.Walk),
            "the guest seeing both masons walk to their brick courses", 10);
        await Until(() => MasonsDoing(WorkerWorkState.Hammering, ActorAction.Hammer),
            "the guest seeing both masons hammer opposite walls", 10);
        Signal("tunnel-masons-seen");
        await Until(() => world.Tunnel.Stage == TunnelStage.Complete, "the lined tunnel reaching the guest", 18);
        RequireFinishedTunnelInWindow();
    }

    private async Task GuestFitsTheLastWallCharge() {
        int id = int.Parse(await Signaled("tunnel-last-spot"));
        await Until(() => world.Tunnel.Stage == TunnelStage.RigExplosives && world.Find(id) is Thing spot
            && world.Near(spot, 1.8f) && world.Backpack[Explosives.Item] > 0,
            "the guest seeing the last charge spot in reach", 20);
        await Until(() => view.PropOf(id)?.Root is Node3D root && root.IsVisibleInTree()
            && root.FindChild("ChargeSpotMarker", true, false) is Node3D
            && root.FindChild("PlacedCharge", true, false) is Node3D,
            "the wall marker model appearing", 8);
        var model = view.PropOf(id)!.Root;
        var mark = (Node3D)model.FindChild("ChargeSpotMarker", true, false);
        var charge = (Node3D)model.FindChild("PlacedCharge", true, false);
        Require(mark.IsVisibleInTree() && !charge.IsVisibleInTree(),
            "the empty socket should show its mark but no charge");
        var at = mark.GlobalPosition;
        var point = view.Screen(new Vector2(at.X, at.Z), at.Y);
        Require(Uncovered(point) && view.Pick(point)?.Id == id,
            "the visible mark on the wall should be a usable click target");
        await Click(point);
        await Until(() => Named("input_explosive_charge") is ItemSlot && HasLabel(panel, "Supply explosives."),
            "the explosive spot showing its single input slot", 8);
        Require(panel.Selection.Thing == id, "clicking the wall mark should select its charge spot");
        await ShowBackpack();
        await Click(await ShownBagCellOf(Explosives.Item));
        await Until(() => world.Held?.Item == Explosives.Item, "holding the charge from the backpack", 8);
        var slot = (ItemSlot)Named("input_explosive_charge")!;
        await Click(slot);
        await Until(() => charge.IsVisibleInTree() && slot.GetNode<Badge>("count").Text == "1/1",
            "the slot filling and the installed charge appearing in the wall", 8);
        var fitted = charge.GlobalPosition;
        Require(fitted.Y > .7f && TunnelTerrain.Across(new Vector2(fitted.X, fitted.Z)) > .9f
            && charge.GetChildren().OfType<MeshInstance3D>().Any(mesh => mesh.Mesh != null && mesh.IsVisibleInTree()),
            "the charge should be mounted on the right wall above the tunnel floor");
        await CloseWithEsc();
        Signal("tunnel-charge-shown");
    }

    private void RequireFinishedTunnelInWindow() {
        Require(world.Tunnel.Stage == TunnelStage.Complete
            && world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Completed,
            "the guest's world should have the completed tunnel and its completed goal");
        Require(world.ThingsOf(ThingKind.TunnelSpot).Count == 0 && world.ThingsOf(ThingKind.TunnelFuse).Count == 0,
            "the finished tunnel should have no charge spots or fuse left");
    }

}
