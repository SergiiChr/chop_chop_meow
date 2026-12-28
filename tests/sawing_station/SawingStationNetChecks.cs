using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SawingStationNetScene => new("Sawing station", null, HostSeesJointSawing, GuestDeliversAndSaws, Slow: true);

    private async Task HostSeesJointSawing(PlayerState guest) {
        var home = guest.Pos;
        if (Hosted.Lunch || Hosted.Dusk) SkipClock(Hosted, Hosted.Data.DaySeconds * ((Hosted.Dusk ? 1 : 0) + .31f - Hosted.DayPhase));
        var center = Terrain.Spawn + new Vector2(1, -4);
        var station = Hosted.Add(ThingKind.SawingStation, center);
        var log = Hosted.Add(ThingKind.Log, center + Vector2.Right * 4.5f, 21, Mathf.Pi / 2);
        Warp(guest, log.Pos + Vector2.Up * 1.8f);
        var worker = AddWorker(Hosted, log.Pos + Vector2.Down * 1.8f);
        Hosted.SetDuty(worker, station, JobKind.Saw, true);
        int planks = guest.Backpack["planks"];
        Signal("sawing-station-log", log.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => log.HeavyCarried && guest.HeavyCarryId == log.Id && worker.HeavyCarryId == log.Id,
            "the host seeing the guest and worker lift the delivery Log", 12);
        await Until(() => Hosted.Find(log.Id) == null && station.Sawing.LogWood == 21, "the Log mounted by its two carriers", 15);
        await Until(() => station.Sawing.Cutting && station.Sawing.End(guest.Id) >= 0 && station.Sawing.End(-worker.Id) >= 0,
            "the server counting a joint cut with the guest and a worker", 15);
        await Signaled("sawing-station-collected");
        Require(guest.Backpack["planks"] == planks + 20 && station.Sawing.LogWood == 0,
            "the server should give the guest the planks from one completed joint cut");
        Drop(guest, "planks", 20);
        Warp(guest, home);
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == station || t == log);
    }

    private async Task GuestDeliversAndSaws() {
        await CloseWithEsc();
        int id = int.Parse(await Signaled("sawing-station-log"), CultureInfo.InvariantCulture);
        await Until(() => view.PropOf(id) is { Shown: true } && world.ThingsOf(ThingKind.SawingStation).Count == 1,
            "the guest seeing the station and the grounded Log", 12);
        var station = world.ThingsOf(ThingKind.SawingStation)[0];
        await ClickOn(world.Find(id)!);
        await Click("heavy_carry_with_worker");
        await ClickOn(station);
        await Until(() => world.Find(id) == null && station.Sawing.LogWood == 21, "the guest seeing the delivered Log", 18);
        await ClickOn(station);
        await Click("join_sawing_station");
        await Until(() => view.PlayerAnimation == ActorAction.SawAtStation && station.Sawing.Cutting,
            "the guest seeing their own joint-saw stroke", 15);
        await Until(() => BothOperatorsHoldTheJointSaw(station), "both people reaching the shared moving grips", 4);
        var drop = station.ToWorld(SawingStation.OutputOffset);
        var planks = await Until(() => world.ThingsOf(ThingKind.LoosePlanks).FirstOrDefault(x => x.Pos == drop),
            x => x != null && x.Remaining == 20, "the guest seeing one stack of twenty Wood planks", 6);
        int original = world.Backpack["planks"];
        int active = world.ActiveHotbar;
        await KeyStroke(Key.Key1);
        await Until(() => view.PropOf(planks!.Id) is LooseProp { Shown: true } stack &&
            stack.Body.GlobalPosition.DistanceTo(view.RestsAt(planks)) < .01f, "the boards settling at the pickup spot", 4);
        var point = await SpotOn(planks!);
        await Hover(point);
        await RightClickAt(GetViewport().GetFinalTransform() * point);
        await Until(() => world.Backpack["planks"] == original + 20, "the guest picking up the boards", 8);
        await KeyStroke(Key.Key1 + active);
        await CloseWithEsc();
        Signal("sawing-station-collected");
    }
}
