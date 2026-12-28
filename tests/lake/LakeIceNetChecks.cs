using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2 NetIceBank = Terrain.WaterPoint(Terrain.Lake + Vector2.Down);
    private static readonly Vector2 NetIceHole = (NetIceBank - Vector2.Down * 2).Round();
    private NetScene LakeIceNetScene => new("lake ice", null, HostOpensAnIceHoleBeforeDawn, GuestSeesTheIceHoleOpenAndFreezeOver);

    private async Task HostOpensAnIceHoleBeforeDawn(PlayerState guest) {
        float beforeDawn = Hosted.Day * Hosted.Data.DaySeconds - Hosted.Data.HourSeconds;
        if (beforeDawn < Hosted.Time) beforeDawn += Hosted.Data.DaySeconds;
        SkipClock(Hosted, beforeDawn - Hosted.Time);
        Require(Hosted.Season == Season.Winter, "the lake ice scene should follow the earlier winter scenes");
        int dawn = Hosted.Day + 1;
        var guestHome = guest.Pos;
        string previous = guest.InHand;
        string rod = Hosted.As(guest, () => {
            FishingRodSteps.EquipWithWorm(Hosted);
            return Hosted.InHand;
        });
        Warp(guest, FishingBank);
        Signal("lake-ice-rod", rod);
        await Signaled("guest-saw-winter-ice");
        Require(guest.FishingCast == null && Hosted.As(guest, () => Hosted.FishingRod.LoadedLure(rod).Count) == 1,
            "the host should refuse the guest's cast into ice and keep the lure in their rod");
        Hosted.As(guest, () => Hosted.SelectInHand(previous));
        Drop(guest, rod);
        Warp(guest, guestHome);
        Warp(Hosted, NetIceHole + Vector2.Down);
        Give(Hosted, "steel_pick", 1);
        var lake = Hosted.ThingsOf(ThingKind.Water)[0];
        Hosted.Gather(lake, Hosted.Data.GatherSeconds, -(LakeIce.SiteAt(NetIceHole) + 1));
        Hosted.ResetGather();
        Require(Hosted.LakeIce.IsOpenHole(NetIceHole), "the host should open the ice hole before dawn");
        await Signaled("guest-saw-open-ice-hole");
        RunUntilDawn(Hosted);
        Require(Hosted.Day == dawn && !Hosted.LakeIce.IsOpenHole(NetIceHole), "the host should close the ice hole at dawn");
    }

    private async Task GuestSeesTheIceHoleOpenAndFreezeOver() {
        string rod = await Signaled("lake-ice-rod");
        await CloseWithEsc();
        await Until(() => world.Season == Season.Winter && !world.LakeIce.IsOpenHole(NetIceHole)
            && world.Player.DistanceTo(FishingBank) < .1f && world.FishingRod.LoadedLure(rod).Count == 1,
            "the guest to reach the frozen lake with a loaded rod before the hole opens");
        int dawn = world.Day + 1;
        world.SelectInHand(rod);
        Require(world.FishSchools.Target(FishingSchool, 6) == null, "the guest should see no fishing target in the ice");
        int posted = messages.Posted;
        await RightClick(FishingSchool, Terrain.LakeLevel);
        await Until(() => messages.Posted > posted && messages.Last == "Cast into water within reach.",
            "the host's refusal of a normal right-button cast on the frozen lake");
        Signal("guest-saw-winter-ice");
        await Until(() => world.LakeIce.IsOpenHole(NetIceHole), "the guest to see the open ice hole");
        Signal("guest-saw-open-ice-hole");
        await Until(() => world.Day == dawn && !world.LakeIce.IsOpenHole(NetIceHole), "the guest to see the ice hole freeze over at dawn");
    }
}
