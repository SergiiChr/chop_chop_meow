using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene EagleNetScene => new("eagle", null, HostWalksIntoEagleReach, GuestWatchesEagle);

    private async Task HostWalksIntoEagleReach(PlayerState guest) {
        var start = Hosted.Player;
        var guestStart = guest.Pos;
        var mouth = BadlandsTerrain.Mouth;
        Warp(Hosted, BadlandsTerrain.Point(0, 6));
        Warp(guest, BadlandsTerrain.Point(1, 4));
        await Until(() => world.Player.DistanceTo(mouth) < 6.5f, "standing outside the far cave");
        await Signaled("watching-steppe");
        await Holding(Key.W, () => Until(() => world.Me.EagleStage == EagleStage.Startled, "the scream stopping a walking player"));
        await Until(() => world.Dead, "the carried player seeing the impact and their recovery box", 15);
        await Signaled("saw-eagle-drop");
        var box = Hosted.ThingsOf(ThingKind.Grave).Last(t => t.Pos.DistanceTo(Hosted.Player) < .1f);
        Hosted.Tick(Hosted.Data.RespawnSeconds + 1);
        if (Hosted.Sheltered != 0) { Hosted.Doorways.Leave(); Hosted.Tick(2); }
        Warp(Hosted, box.Pos);
        foreach (var item in box.Inventory.Items.Keys.ToArray()) Hosted.Transfer(box.Inventory, Hosted.Backpack, item, int.MaxValue);
        Warp(Hosted, start); Warp(guest, guestStart);
    }

    private async Task GuestWatchesEagle() {
        await Until(() => world.Player.DistanceTo(BadlandsTerrain.Mouth) < 6, "the observer reaching the steppe");
        var other = world.Players.Single(p => p != world.Me);
        Signal("watching-steppe");
        await Until(() => other.EagleStage == EagleStage.Lift, "the observer seeing the other player lifted", 15);
        Require(!world.Occupied, "someone watching the pickup must keep control");
        await Until(() => other.RespawnIn > 0 && world.ThingsOf(ThingKind.Grave).Any(t => t.Pos.DistanceTo(other.Pos) < .1f),
            "the observer receiving the drop and the recovery box at the same position", 15);
        Signal("saw-eagle-drop");
    }
}
