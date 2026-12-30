using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private static Vector2 NetIceHole => FishingSchool.Round();
    private static Vector2 NetIceStand => NetIceHole + Vector2.Down;
    private NetScene LakeIceNetScene => new("lake ice", null, HostOpensAnIceHoleBeforeDawn, GuestSeesTheIceHoleOpenAndFreezeOver, Slow: true);

    /// <summary>The guest uses the opening before dawn and sees the host fall through that same patch once it closes.</summary>
    private async Task HostOpensAnIceHoleBeforeDawn(PlayerState guest) {
        float beforeDawn = (Hosted.Day + 2) * Hosted.Data.DaySeconds - Hosted.Data.HourSeconds;
        SkipClock(Hosted, beforeDawn - Hosted.Time);
        Require(Hosted.Season == Season.Winter, "the lake ice scene should follow the earlier winter scenes");
        int dawn = Hosted.Day + 1;
        var guestHome = guest.Pos;
        string previous = guest.InHand;
        string rod = Hosted.As(guest, () => {
            FishingRodSteps.EquipWithWorm(Hosted);
            FishingRodSteps.LoadWorms(Hosted, 1);
            return Hosted.InHand;
        });
        ResettleFishSchools(Hosted);
        Warp(guest, NetIceStand);
        Signal("lake-ice-rod", rod);
        await Signaled("guest-saw-winter-ice");
        Require(guest.FishingCast == null && Hosted.As(guest, () => Hosted.FishingRod.LoadedLure(rod).Count) == 2,
            "the host should refuse the guest's cast into ice and keep the lure in their rod");
        Warp(Hosted, NetIceHole - Vector2.Down);
        Give(Hosted, "steel_pick", 1);
        var lake = Hosted.ThingsOf(ThingKind.Water)[0];
        Hosted.Gather(lake, Hosted.Data.GatherSeconds, -(LakeIce.SiteAt(NetIceHole) + 1));
        Hosted.ResetGather();
        Require(Hosted.LakeIce.IsOpenHole(NetIceHole), "the host should open the ice hole before dawn");
        await Signaled("guest-saw-cast-through-ice");
        Require(guest.FishingCast is { Stage: FishingStage.Waiting or FishingStage.Bite } cast && cast.At.DistanceTo(NetIceHole) < .1f
            && guest.GatherTarget == 0 && Hosted.As(guest, () => Hosted.FishingRod.LoadedLure(rod).Count) == 1,
            "the host should cast one worm through the ice hole without starting a water gather");
        SkipClock(Hosted, (dawn - 1) * Hosted.Data.DaySeconds - Hosted.Time - .25f);
        RunUntilDawn(Hosted);
        Require(Hosted.Day == dawn && !Hosted.LakeIce.IsOpenHole(NetIceHole) && guest.FishingCast == null,
            "the host should close the ice hole and end the guest's cast at dawn");
        await Signaled("guest-saw-cast-end");
        SkipClock(Hosted, Hosted.Data.HourSeconds + 1);
        Warp(Hosted, NetIceHole);
        await Until(() => deathLabel.Text.Contains("Thin ice") && world.CanStand(NetIceHole), "the window warning the host on the refrozen hole", 3);
        await Until(() => Hosted.Me.IceFall.HasValue && world.Me.IceFall == Hosted.Me.IceFall && view.PlayerRig.Root.Position.Y < -.7f,
            "the host window drawing the struggle on the server clock", 5);
        await Signaled("guest-saw-struggle");
        await Until(() => Hosted.Me.Drowned && world.Me.Drowned && deathLabel.Text.Contains("You drowned"),
            "the host seeing the drowning after the struggle", 6);
        await Signaled("guest-saw-box");
        SafeTick(Hosted, Hosted.Data.RespawnSeconds + 1, step: .2f, until: () => !Hosted.Dead);
        // The host wakes in a cabin when an earlier scene left one.
        if (Hosted.Find(Hosted.S.Sheltered) is Thing cabin) Hosted.Doorways.Evacuate(cabin);
        Hosted.As(guest, () => Hosted.SelectInHand(previous));
        Drop(guest, rod);
        Warp(guest, guestHome);
    }

    private async Task GuestSeesTheIceHoleOpenAndFreezeOver() {
        string rod = await Signaled("lake-ice-rod");
        await CloseWithEsc();
        await Until(() => world.Season == Season.Winter && !world.LakeIce.IsOpenHole(NetIceHole)
            && world.Player.DistanceTo(NetIceStand) < .1f && world.FishingRod.LoadedLure(rod).Count == 2,
            "the guest to reach the frozen lake with a loaded rod before the hole opens");
        int dawn = world.Day + 1;
        world.SelectInHand(rod);
        Require(world.FishSchools.Target(NetIceHole, 6) == null, "the guest should see no fishing target in the ice");
        int posted = messages.Posted;
        await RightClick(NetIceHole, LakeIce.Level);
        await Until(() => messages.Posted > posted && messages.Last == "Cast into water within reach.",
            "the host's refusal of a normal right-button cast on the frozen lake");
        Signal("guest-saw-winter-ice");
        await Until(() => world.LakeIce.IsOpenHole(NetIceHole), "the guest to see the open ice hole");
        await RightClick(NetIceHole, LakeIce.Level);
        await Until(() => world.FishingRod.Cast is { Stage: FishingStage.Waiting or FishingStage.Bite } cast
            && cast.At.DistanceTo(NetIceHole) < .1f && world.FishingRod.LoadedLure(rod).Count == 1,
            "the guest to see their bobber in the ice hole after using one worm", 4);
        Signal("guest-saw-cast-through-ice");
        await Until(() => world.Day == dawn && !world.LakeIce.IsOpenHole(NetIceHole) && world.FishingRod.Cast == null,
            "the guest to see the ice hole freeze over and the bobber disappear at dawn", 4);
        Require(!world.CanStand(NetIceHole), "the guest should still see water inside the closing rim");
        Signal("guest-saw-cast-end");
        await Until(() => world.LakeIce.Thin(NetIceHole) && world.CanStand(NetIceHole), "the opening covered with thin ice", 4);
        var host = world.Players[0] == world.Me ? world.Players[1] : world.Players[0];
        await Until(() => host.IceFall.HasValue && world.LakeIce.IsOpenHole(NetIceHole), "the host breaking through the new ice", 5);
        Signal("guest-saw-struggle");
        await Until(() => host.Drowned && world.ThingsOf(ThingKind.Grave).Any(box => box.Pos.DistanceTo(NetIceHole) is > 1 and < 2 && box.Inventory["steel_pick"] > 0),
            "the guest seeing the drowned host's pack on safe ice", 6);
        Signal("guest-saw-box");
    }
}
