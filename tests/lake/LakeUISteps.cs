using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

/// <summary>Steps of the UI checks of the lake.</summary>
public partial class Game {
    /// <summary>
    /// A wolf pins the player at a spot until they lie on their back, which gives how high the player's rig and the wolf's model
    /// are drawn and where the wolf stands; then the wolf goes and the player is let up.
    /// </summary>
    private async Task<(float Player, float Wolf, Vector2 WolfAt)> PinnedAt(Vector2 at) {
        await WarpAndWait(at);
        SetMauled(Hosted, true);
        var pinning = PlaceWolf(Hosted, new Wolf { Pos = at + Vector2.Right * .8f, Feeding = true, Pinning = true });
        await Until(() => view.PlayerAnimation == ActorAction.Mauled && world.Wolves.Where(w => w.Pinning).Select(view.ModelOf).SingleOrDefault() is { Motion: WolfMotion.Pin, Pinned: > ActorAnimation.FallBackSeconds },
            "the player and wolf finishing the fall into the pinned pose", 3);
        Require(view.PlayerAnimation == ActorAction.Mauled, $"A pinned player must be down on their back: {view.PlayerAnimation}.");
        var shown = world.Wolves.Where(w => w.Pinning).Select(view.ModelOf).SingleOrDefault();
        Require(shown != null, "The window must draw the one wolf pinning the player.");
        var player = view.PlayerRig.Root.Position;
        var wolf = shown!.Root.Position;
        RemoveWolves(Hosted, w => w == pinning);
        SetMauled(Hosted, false);
        await Until(() => !world.Mauled && world.Wolves.All(w => w.Id != pinning.Id)
            && view.PlayerAnimation is not (ActorAction.FallBack or ActorAction.Mauled), "the player released and the wolf gone", 2);
        return (player.Y, wolf.Y, new Vector2(wolf.X, wolf.Z));
    }
}
