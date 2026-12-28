using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene TentNetScene => new("tent", null, HostTentAndRepair, GuestSeesTentAndAssignsRepair);

    private async Task HostTentAndRepair(PlayerState guest) {
        var restore = RestoreWeatherFor(Hosted);
        var center = Terrain.Spawn + new Vector2(4, -3);
        var tent = Hosted.Add(ThingKind.Tent, center);
        var anvil = Hosted.Add(ThingKind.Anvil, center + Vector2.Right);
        var fire = Hosted.Add(ThingKind.Campfire, center - Vector2.Right);
        fire.Burn = Hosted.Data.CampfireSeconds;
        var worker = AddWorker(Hosted, anvil.Pos + Vector2.Down);
        worker.Tool = "steel_hammer";
        anvil.Repair = new RepairWork { SecondsLeft = 3 };
        StartRainToday(Hosted, Precipitation.Heavy);
        Signal("tent-fixture", FormattableString.Invariant($"{tent.Id},{anvil.Id},{fire.Id},{worker.Id}"));
        await Until(() => World.HasDuty(worker, anvil.Id, JobKind.Repair), "the guest's Repair duty reaching the host", 6);
        await Signaled("tent-repair-seen");
        Require(anvil.Repair.SecondsLeft == 0 && fire.Burn > 0, "the host should finish the repair and keep the covered fire lit");
        worker.Tool = "";
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == tent || t == anvil || t == fire);
        restore();
    }

    private async Task GuestSeesTentAndAssignsRepair() {
        int[] ids = Array.ConvertAll((await Signaled("tent-fixture")).Split(','), value => int.Parse(value, CultureInfo.InvariantCulture));
        await Until(() => world.Find(ids[0]) is { Kind: ThingKind.Tent }
            && world.Find(ids[1]) is { Repair.SecondsLeft: > 0 } && world.Find(ids[2]) is { Burn: > 0 }
            && world.Workers.Any(w => w.Id == ids[3]) && world.Weather.Rain == Precipitation.Heavy,
            "the tent, rain and repair fixture reaching the guest", 6);
        var anvil = world.Find(ids[1])!;
        var fire = world.Find(ids[2])!;
        var worker = world.Workers.Single(w => w.Id == ids[3]);
        Require(world.Weather.RainAt(anvil) == Precipitation.None && world.Weather.RainAt(fire) == Precipitation.None
            && world.Weather.RainAt(fire.Pos - Vector2.Right * 1.1f) == Precipitation.Heavy,
            "the guest should see both covered places dry and rain past the roof edge");
        world.SetDuty(worker, anvil, JobKind.Repair, true);
        await Until(() => world.Find(ids[1])?.Repair?.SecondsLeft == 0
            && world.Workers.Any(w => w.Id == ids[3] && World.HasDuty(w, ids[1], JobKind.Repair)),
            "Repair completion and the worker's assignment reaching the guest", 8);
        Signal("tent-repair-seen");
    }
}
