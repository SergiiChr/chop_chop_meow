using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckCampfirePlacementUsesTheCraterFloor() {
        var home = world.Player;
        var spot = new Vector2(59, 161);
        Give(Hosted, world.Data.Buildings[ThingKind.Campfire].Cost);
        await WarpAndWait(new Vector2(58, 160));
        await KeyStroke(Key.B);
        await DoubleClick("build_campfire");
        var pointer = view.Screen(spot, world.WalkingHeight(spot));
        Require(view.TryGroundPoint(pointer, out var valley, height: 0) && valley.DistanceTo(spot) > 8,
            "an explicit valley-height projection should still meet the plane below the crater");
        await Click(pointer);
        var campfire = await Until(() => world.ThingsOf(ThingKind.Campfire).FirstOrDefault(fire => fire.Pos == spot), fire => fire != null,
            "the click building a campfire on the visible crater tile");
        RemoveThings(Hosted, t => t.Id == campfire!.Id);
        await CloseWithEsc();
        await WarpAndWait(home);
    }
}
