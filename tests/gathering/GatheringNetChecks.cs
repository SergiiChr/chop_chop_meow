using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A guest orders a worker to gather berries from the resource menu and can take the order away again.</summary>
    private NetScene GatheringNetScene => new("gathering", null, HostReceivesTheGuestsGatherOrder, GuestOrdersGatheringFromTheResourceMenu);
    // Three held axe actions and a visible tree fall take real time before their results travel over the lossy line.
    private NetScene FallenTrunkNetScene => new("fallen trunk", null, HostSeesTheGuestsWood, GuestFellsCutsAndSplitsWood, Slow: true);
    private static readonly Vector2 TrunkTreeAt = Terrain.Spawn + new Vector2(4, -4);

    private async Task HostSeesTheGuestsWood(PlayerState guest) {
        var original = guest.Pos;
        int wood = guest.Backpack["wood"], hostsWood = Hosted.Backpack["wood"];
        var tree = Hosted.Add(ThingKind.Tree, TrunkTreeAt, 4);
        Warp(guest, TrunkTreeAt + Vector2.Left * 1.2f);
        Signal("trunk-tree", tree.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => Hosted.ThingsOf(ThingKind.FallenTrunk).Any(t => t.OfTree == tree.Id), "the server seeing the guest fell a tree", 6);
        Require(guest.Backpack["wood"] == wood && !Hosted.ThingsOf(ThingKind.Log).Any(t => t.OfTree == tree.Id),
            "felling on the server should leave the Wood in the fallen trunk");
        await Until(() => Hosted.ThingsOf(ThingKind.Log).Any(t => t.OfTree == tree.Id), "the server seeing the guest cut the trunk", 8);
        Require(guest.Backpack["wood"] == wood, "cutting a fallen trunk should leave its Wood in a grounded Log");
        await Signaled("trunk-split");
        Require(guest.Backpack["wood"] == wood + 4 && Hosted.Backpack["wood"] == hostsWood
            && !Hosted.ThingsOf(ThingKind.Log).Any(t => t.OfTree == tree.Id), "only the guest receives the Wood, and the Log leaves the shared world");
        RemoveThings(Hosted, t => t.Kind == ThingKind.Stump && t.OfTree == tree.Id);
        Warp(guest, original);
    }

    private async Task GuestFellsCutsAndSplitsWood() {
        int id = int.Parse(await Signaled("trunk-tree"), CultureInfo.InvariantCulture);
        await Until(() => world.Player.DistanceTo(TrunkTreeAt + Vector2.Left * 1.2f) < .2f && view.PropOf(id) is { Shown: true },
            "the guest seeing the tree from the felling spot", 5);
        int wood = world.Backpack["wood"];
        var held = RightPress(TrunkTreeAt, .65f);
        await Until(() => world.Find(id) == null && world.ThingsOf(ThingKind.FallenTrunk).Any(t => t.OfTree == id),
            "the guest seeing the fallen trunk arrive from the host", 5);
        await ReleaseGather(held);
        var log = await CutSmallFallenTrunk(id);
        var logModel = (await Until(() => view.PropOf(log.Id) as HeavyCarryProp, prop => prop is { Shown: true },
            "the grounded Log being drawn on the guest", 3))!;
        held = RightPress(log.Pos, .18f);
        await Until(() => world.Find(log.Id) == null && world.Backpack["wood"] == wood + 4,
            "the guest seeing the Log disappear and the Wood enter their backpack", 5);
        bool sawSplit = false;
        foreach (var split in world.RecentLogSplits)
            if (split.Log == log.Id && split.Cutter == world.Me.Id) { sawSplit = true; break; }
        Require(sawSplit, "the final axe stroke must reach the guest alongside the removed Log");
        await Until(() => logModel.Splitting is { ShowingPieces: true }, "the guest seeing the Log break apart", 2);
        await ReleaseGather(held);
        Signal("trunk-split");
    }

    private async Task HostReceivesTheGuestsGatherOrder(PlayerState guest) {
        var worker = AddWorker(Hosted, guest.Pos + Vector2.Left * 2);
        Signal("gathering-worker", worker.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => worker.Jobs is [Duty { Job: JobKind.Gather, Kind: ThingKind.Berries }],
            "the host receiving the guest's berry-gathering order", 12);
        await Until(() => worker.Jobs.Count == 0, "the host removing the order the guest took away", 8);
        await Signaled("gathering-order-cleared");
        Hosted.Fire(worker);
    }

    private async Task GuestOrdersGatheringFromTheResourceMenu() {
        await CloseWithEsc();
        int worker = int.Parse(await Signaled("gathering-worker"), CultureInfo.InvariantCulture);
        await Until(() => world.Workers.Any(w => w.Id == worker), "the guest receiving the worker's crew card", 10);
        await KeyStroke(Key.H);
        await Click($"crew_{worker}");
        await Click(FindButton(panel, "Gather…")!);
        await Click(await ShownResourceChoice("gather_berries"));
        await Until(() => world.Workers.Single(w => w.Id == worker).Jobs is [Duty { Job: JobKind.Gather, Kind: ThingKind.Berries }],
            "the guest seeing the host's berry-gathering order", 8);
        // The order names no bush until the worker picks one, and its row is built again under the bush's name then.
        int berries = await Until(() => ((Duty)world.Workers.Single(w => w.Id == worker).Jobs[0]).Thing, bush => bush > 0,
            "the guest seeing the worker pick a bush for the order", 8);
        await Click($"drop_gather_{berries}");
        await Until(() => world.Workers.Single(w => w.Id == worker).Jobs.Count == 0, "the guest seeing the order removed", 8);
        await CloseWithEsc();
        Signal("gathering-order-cleared");
    }
}
