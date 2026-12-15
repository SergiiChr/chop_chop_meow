using System.Threading.Tasks;
using Godot;
using static Checks;
using static MachineryTemperatureSteps;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MachineryTemperatureNetScene =>
        new("Machinery temperature", null, HostSeesTheSteamPressStopAndResume, GuestStopsTheHotSteamPress, Slow: true);

    private async Task HostSeesTheSteamPressStopAndResume(PlayerState guest) {
        var home = guest.Pos;
        var hostHome = Hosted.Player;
        var restoreWeather = RestoreWeatherFor(Hosted);
        SetWeather(Hosted, DrySeed, Hosted.Data.DaySeconds * .18f);
        var press = QueuePipes(Hosted);
        var stand = SteamPresses.Stand(press);
        Warp(guest, press.Pos + Vector2.Down * 3);
        Signal("temperature-press", press.Id.ToString());
        await Signaled("temperature-page-open");
        var worker = AddWorker(Hosted, stand);
        Hosted.SetDuty(worker, press, JobKind.Produce, true);
        await Until(() => press.StoppedForCooling, "the guest stopping the hot press on the host", 16);
        float stoppedAt = press.Temperature;
        var held = (press.Progress, press.SteamPress!.Engine.CoalLeft, press.SteamPress.Engine.WaterLeft);
        await Until(() => press.Temperature <= stoppedAt - 3, "the stopped press cooling on the host", 6);
        Require(press.StoppedForCooling && press.Repair == null
            && held == (press.Progress, press.SteamPress.Engine.CoalLeft, press.SteamPress.Engine.WaterLeft),
            "The stop from the guest's panel should hold both work and supplies on the host.");
        Signal("temperature-cooled");
        await Until(() => !press.StoppedForCooling, "the guest resuming the press on the host", 9);
        await Until(() => press.Repair is { Needed: true }, "the resumed press overheating on the host", 12);
        await Signaled("temperature-damage-seen");
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == press);
        Hosted.Player = hostHome;
        restoreWeather();
        Warp(guest, home);
        Signal("temperature-return", GD.VarToStr(home));
    }

    private async Task GuestStopsTheHotSteamPress() {
        await CloseWithEsc();
        int id = int.Parse(await Signaled("temperature-press"));
        var press = (await Until(() => world.Find(id), t => t?.SteamPress != null && world.Reaches(t), "a reachable Steam press on the guest", 15))!;
        await ClickOn(press);
        await Until(() => OnPage("machine_temperature") is Label { Text: "Temperature 20 °C · Max 100 °C" },
            "the current temperature and its limit on the Steam press page", 5);
        Signal("temperature-page-open");
        await Until(() => OnPage("machine_temperature_warning") is Label warning && warning.IsVisibleInTree(), "the working press's warning on the guest", 15);
        await Click("machine_stop");
        await Until(() => OnPage("machine_stop") is Button { Text: "Resume" }
            && OnPage("steam_press_status") is Label { Text: "Stopped for cooling" }, "the stopped press on the guest", 8);
        await Signaled("temperature-cooled");
        await Click("machine_stop");
        await Until(() => OnPage("repair_status") is Label repair && repair.IsVisibleInTree()
            && OnPage("steam_press_status") is Label { Text: "Stopped for repair" }, "real heat damage seen by the guest", 16);
        await CloseWithEsc();
        Signal("temperature-damage-seen");
        var home = GD.StrToVar(await Signaled("temperature-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Player.DistanceTo(home) < .05f, "the press removed and the guest back at their starting position", 15);
    }
}
