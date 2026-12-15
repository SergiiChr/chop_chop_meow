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
    private NetScene SawmillWeatherNetScene =>
        new("Sawmill weather", null, HostRainsOnTheSawmill, GuestSeesWetnessAndAssignsRepair, Slow: true);

    private async Task HostRainsOnTheSawmill(PlayerState guest) {
        Require(guest.Sheltered == 0, "The guest should start the Sawmill scene outdoors.");
        var home = guest.Pos;
        var restore = RestoreWeatherFor(Hosted);
        var at = SawmillSteps.Clearing;
        var mill = Hosted.Add(ThingKind.Sawmill, at);
        var post = Hosted.Add(ThingKind.Signpost, at + new Vector2(-3, -3));
        var rack = Hosted.Add(ThingKind.Toolstation, mill.ToWorld(SawmillSite.RepairStand) + new Vector2(-1, -1.6f));
        rack.Inventory.Add("steel_hammer", 1);
        Warp(guest, at + Vector2.Down * 3);
        StartRain(Hosted, Precipitation.Heavy, MorningHeavySeed);
        SafeTick(Hosted, 35, step: .5f);
        var worker = AddWorker(Hosted, rack.Pos + Vector2.Right * .7f);
        Signal("wet-sawmill", FormattableString.Invariant($"{mill.Id},{worker.Id}"));
        await Signaled("sawmill-wetness-seen");
        SafeTick(Hosted, 38, step: .5f);
        await Until(() => World.HasDuty(worker, mill.Id, JobKind.Repair), "the guest's Repair duty reaching the host", 15);
        await Signaled("sawmill-repair-seen");
        Require(mill.Repair is { Needed: false } && mill.Wetness < .25, "The host should finish the repair and clear saturation.");
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == mill || t == post || t == rack);
        restore();
        Warp(guest, home);
        Signal("wet-sawmill-return", GD.VarToStr(home));
    }

    private async Task GuestSeesWetnessAndAssignsRepair() {
        await CloseWithEsc();
        int[] ids = Array.ConvertAll((await Signaled("wet-sawmill")).Split(','), value => int.Parse(value, CultureInfo.InvariantCulture));
        var mill = await Until(() => world.Find(ids[0]), t => t is { Wetness: > .48 and < .85 } && world.Reaches(t),
            "the reachable, wet Sawmill on the guest", 12);
        await ClickOn(mill!);
        await Until(() => OnPage("sawmill_wetness") is Label wet && wet.Text != "Wetness 0%"
            && OnPage("sawmill_blade_cover") is Label { Text: "Saw blade exposed" }, "the Sawmill page showing Wetness and exposure", 10);
        Signal("sawmill-wetness-seen");
        await Until(() => OnPage("sawmill_wetness") is Label { Text: "Wetness 100%" }
            && OnPage("repair_status") is Label { Text: "Needs repair" } status && status.IsVisibleInTree(), "the breakdown visible on the open page", 12);
        await OpenWorkers();
        await Click("job_repair");
        await Click($"duty_{ids[1]}");
        await Until(() => world.Find(ids[0]) is { Repair.Needed: false, Wetness: < .25 }
            && world.Workers.Any(w => w.Id == ids[1] && World.HasDuty(w, ids[0], JobKind.Repair)),
            "the Sawmill's repair and lower Wetness reaching the guest", 18);
        await CloseWithEsc();
        Signal("sawmill-repair-seen");
        var home = GD.StrToVar(await Signaled("wet-sawmill-return")).AsVector2();
        await Until(() => world.Find(ids[0]) == null && world.Player.DistanceTo(home) < .05f,
            "the Sawmill gone and the guest back at their starting position", 15);
    }
}
