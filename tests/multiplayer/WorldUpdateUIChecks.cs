using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>A window glides what the server moves, and an update that changes one number must not leave the other where the glide had got to.</summary>
    private async Task CheckOthersGlideAndStopWhereTheServerPutThem() {
        var worker = AddWorker(Hosted, world.Player + new Vector2(3, 0));
        // With every menu open the world stands still, so nothing but this check moves the worker.
        await KeyStroke(Key.Escape);
        var copy = world.Workers.Single(w => w.Id == worker.Id);
        var from = copy.Pos;
        worker.Pos += new Vector2(2, 0);
        await Until(() => copy.Pos.DistanceTo(from) > .01f, "the worker starting to glide", 3);
        Require(copy.Pos.DistanceTo(worker.Pos) > .1f, "What the server moves must glide there, not jump.");
        worker.Pos += new Vector2(0, 1);
        await Until(() => copy.Pos.DistanceTo(worker.Pos) < .01f, "the worker stopping where the server put it", 5);
        await KeyStroke(Key.Escape);
        Hosted.Fire(worker); RemoveThings(Hosted, t => t.Kind == ThingKind.Grave);
        Settle();
    }
}
