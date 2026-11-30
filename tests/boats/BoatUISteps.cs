using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    private async Task<Thing> OpenBoatAndBoard() {
        var boat = world.ThingsOf(ThingKind.Boat).Single(t => t.Pos.DistanceTo(world.Player) < 2.65f);
        var bow = boat.Pos + Vector2.FromAngle(boat.Boat!.Heading) * .72f;
        await Click(view.Screen(bow, .28f));
        await Until(() => FindButton(panel, "Board boat") != null, "clicking the hull opening its boarding control");
        await Click(FindButton(panel, "Board boat")!);
        await Until(() => world.Me.BoatId == boat.Id && world.Me.BoatStep == BoatStep.Boarding, "the server starting this player across the gunwale");
        await Until(() => world.Me.BoatStep == BoatStep.None, "the server settling this player onto the seat");
        return boat;
    }
}
