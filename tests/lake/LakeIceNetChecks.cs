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
        float beforeDawn = 91 * Hosted.Data.DaySeconds - Hosted.Data.HourSeconds;
        SkipClock(Hosted, beforeDawn - Hosted.Time);
        await Signaled("guest-saw-winter-ice");
        Warp(Hosted, NetIceHole + Vector2.Down);
        Give(Hosted, "steel_pick", 1);
        var lake = Hosted.ThingsOf(ThingKind.Water)[0];
        Hosted.Gather(lake, Hosted.Data.GatherSeconds, -(LakeIce.SiteAt(NetIceHole) + 1));
        Hosted.ResetGather();
        Require(Hosted.LakeIce.IsOpenHole(NetIceHole), "the host should open the ice hole before dawn");
        await Signaled("guest-saw-open-ice-hole");
        RunUntilDawn(Hosted);
        Require(Hosted.Day == 92 && !Hosted.LakeIce.IsOpenHole(NetIceHole), "the host should close the ice hole at dawn");
    }

    private async Task GuestSeesTheIceHoleOpenAndFreezeOver() {
        await Until(() => world is { Day: 91, Season: Season.Winter } && !world.LakeIce.IsOpenHole(NetIceHole),
            "the guest to see the lake before the hole opens");
        Signal("guest-saw-winter-ice");
        await Until(() => world.LakeIce.IsOpenHole(NetIceHole), "the guest to see the open ice hole");
        Signal("guest-saw-open-ice-hole");
        await Until(() => world.Day == 92 && !world.LakeIce.IsOpenHole(NetIceHole), "the guest to see the ice hole freeze over at dawn");
    }
}
