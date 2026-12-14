using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene HandheldSawNetScene => new("handheld saw", null, HostSeesTheGuestSawALog, GuestSawsALog, Slow: true);

    private async Task HostSeesTheGuestSawALog(PlayerState guest) {
        var original = guest.Pos;
        string slot = guest.HotbarSlots[8];
        int wood = guest.Backpack["wood"], planks = guest.Backpack["planks"];
        var log = Hosted.Add(ThingKind.Log, Terrain.Spawn + Vector2.Right * 4, 21);
        Give(guest, HandheldSaw.Item);
        SetHotbarSlot(guest, 8, HandheldSaw.Item);
        Warp(guest, HandheldSaw.Stand(Hosted, log, log.Pos + Vector2.Left)!.Value);
        Signal("saw-log", log.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => view.OtherAnimation(guest.Id) == ActorAction.SawLog && view.RigOf(guest.Id)?.ToolShown == HandheldSaw.Item, "the host seeing the guest saw with the correct tool", 12);
        await Until(() => Hosted.Find(log.Id) == null, "the host replacing the Log with the guest's planks", 18);
        var boards = Hosted.ThingsOf(ThingKind.LoosePlanks).Single(t => t.Pos == log.Pos);
        Require(boards.Remaining == 20 && guest.Backpack["wood"] == wood && guest.Backpack["planks"] == planks,
            "the cut should make one stack of planks where the Log lay");
        Signal("saw-boards-checked");
        await Signaled("saw-cut");
        Require(Hosted.Find(boards.Id) == null && guest.Backpack["planks"] == planks + 20, "the guest should pick up the boards from the shared world");
        Drop(guest, "planks", 20);
        Drop(guest, HandheldSaw.Item);
        SetHotbarSlot(guest, 8, slot);
        Warp(guest, original);
    }

    private async Task GuestSawsALog() {
        await CloseWithEsc();
        int id = int.Parse(await Signaled("saw-log"), CultureInfo.InvariantCulture);
        await Until(() => world.HotbarItem(8) == HandheldSaw.Item && world.Find(id) is Thing log && view.PropOf(id) is { Shown: true }
            && HandheldSaw.Stand(world, log, world.Player) is Vector2 stand && world.Player.DistanceTo(stand) < .15f,
            "the guest seeing the grounded Log and the saw in the hotbar", 10);
        var at = world.Find(id)!.Pos;
        int active = world.ActiveHotbar;
        await KeyStroke(Key.Key9);
        var held = RightPress(at, .19f);
        await Until(() => view.PlayerAnimation == ActorAction.SawLog, "the guest seeing their own sawing stroke", 5);
        await Until(() => world.Find(id) == null && world.ThingsOf(ThingKind.LoosePlanks).Any(t => t.Pos == at && t.Remaining == 20),
            "the guest seeing the planks arrive from the host", 18);
        await ReleaseGather(held);
        await Signaled("saw-boards-checked");
        int planks = world.Backpack["planks"];
        await RightClick(at + Vector2.Right * 1.05f, .10f);
        await Until(() => world.Backpack["planks"] == planks + 20, "picking up the planks by their visible end", 6);
        await KeyStroke(Key.Key1 + active);
        Signal("saw-cut");
    }
}
