using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A tree the player never saw standing, already on its way down as it comes into view, is drawn falling and not as a trunk at rest.</summary>
    private async Task CheckATreeAlreadyFallingIsDrawnFalling() {
        await CloseWithEsc();
        var (start, home) = (Hosted.Player, Terrain.Spawn);
        await StandAtIronCliff();
        var tree = PlantTree(Hosted, home + new Vector2(3, 3), tall: true);
        int departing = view.Departing;
        var trunk = Hosted.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: true)!;
        Warp(Hosted, home + new Vector2(-2, 3));
        await Until(() => view.Departing == departing + 1 && view.PropOf(trunk.Id) is FallenTrunkProp { Shown: true, AtRest: false },
            "the tree drawn on its way down with its trunk still in it", 6);
        await Until(() => view.Departing == departing && view.PropOf(trunk.Id) is FallenTrunkProp { AtRest: true }, "the trunk coming to rest as the crown fades", 8);
        RemoveThings(Hosted, t => t.Id == trunk.Id || t.Kind == ThingKind.Stump && t.OfTree == tree.Id);
        await WarpAndWait(start);
    }
}
