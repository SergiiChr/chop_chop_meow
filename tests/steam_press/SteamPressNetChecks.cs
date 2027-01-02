using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SteamPressNetScene => new("steam_press", null, HostSeesTheGuestCompleteAPressBatch, GuestFitsAndRunsThePress, Slow: true);

    private async Task HostSeesTheGuestCompleteAPressBatch(PlayerState guest) {
        Vector2 home = guest.Pos;
        var press = Hosted.Add(ThingKind.SteamPress, new Vector2(26, 26));
        var approach = press.ToWorld(Vector2.Down * 2.5f);
        Warp(guest, approach);
        Require(guest.Backpack[SteamEngines.Item] == 1 && Hosted.Reached(SteamEngines.Item),
            "Use the engine the guest assembled and collected at the Workshop.");
        int coalBefore = guest.Backpack[SteamEngineSlot.Coal];
        Give(guest, SteamEngineSlot.Coal, 24);
        Give(guest, "steel_bar");
        string bottle = GiveVessel(Hosted, guest, Water.Empty, Water.Liquid, 1);
        Signal("steam-press-ready", $"{press.Id}:{bottle}");
        await Until(() => press.SteamPress!.Supplies[SteamEngineSlot.Coal] == 12
            && guest.Backpack[SteamEngineSlot.Coal] == coalBefore + 12, "the host accepting only one slot of the guest's bulk Coal load", 20);
        await Until(() => press.SteamPress!.Operator == guest.Id, "the host seeing the guest power the press", 20);
        await Until(() => press.Inventory["steel_pipe"] == 1 && Hosted.Reached(SteamPresses.FirstBatch), "one powered Steel pipe and its milestone on the host", 15);
        await Signaled("steam-press-seen");
        Drop(guest, SteamEngineSlot.Coal, 12);
        RemoveThings(Hosted, t => t == press);
        Warp(guest, home);
        Signal("steam-press-return", GD.VarToStr(home));
    }

    private async Task GuestFitsAndRunsThePress() {
        var start = (await Signaled("steam-press-ready")).Split(':');
        int id = int.Parse(start[0]);
        var press = (await Until(() => world.Find(id), t => t?.SteamPress != null && world.Player.DistanceTo(t.ToWorld(Vector2.Down * 2.5f)) < .05f
            && world.Backpack[SteamEngines.Item] > 0 && world.Backpack[start[1]] > 0, "the guest receiving the press and supplies", 20))!;
        var state = press.SteamPress!;
        await ClickOn(press);
        await Click("steam_press_engine");
        await ShowBackpack();
        int coalBefore = world.Backpack[SteamEngineSlot.Coal];
        await Holding(Key.Ctrl, async () => await Click(await ShownBagCellOf(SteamEngineSlot.Coal)));
        await Until(() => state.Engine.Installed && state.Supplies[SteamEngineSlot.Coal] == 12
            && world.Backpack[SteamEngineSlot.Coal] == coalBefore - 12, "the guest seeing the excess Coal remain in the backpack", 15);
        await Click("craft_steel_pipe");
        await Click("craft_button");
        await Until(() => press.Batches == 1 && !press.Processing, "the queued press waiting for water", 10);
        await PickUp(await ShownBagCellOf(start[1]));
        await Click($"steam_supply_{Water.Liquid}");
        await Until(() => cursor.Empty && state.Supplies[Water.Liquid] == 1, "the held bottle pouring into the water slot", 10);
        await Click("operate_steam_press");
        await Until(() => state.Operator == world.Me.Id && press.Progress > 0, "the guest seeing their own operator and progress", 15);
        await Until(() => press.Inventory["steel_pipe"] == 1 && world.Reached(SteamPresses.FirstBatch), "one powered Steel pipe and its milestone on the guest", 15);
        Require(state.Engine.CoalLeft > 0 && state.Engine.WaterLeft > 0 && state.Supplies[SteamEngineSlot.Coal] == 11 && state.Supplies[Water.Liquid] == 0,
            "The guest should see both charged fractions and the two units spent loading them.");
        await CloseWithEsc();
        Signal("steam-press-seen");
        var home = GD.StrToVar(await Signaled("steam-press-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Player.DistanceTo(home) < .05f,
            "the press removed and the guest back at their original position", 20);
    }
}
