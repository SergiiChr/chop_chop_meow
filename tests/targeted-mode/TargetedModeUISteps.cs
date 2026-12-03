using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Clicks the middle of the wolf's body where the window draws it.</summary>
    private async Task ClickWolf(Wolf wolf) {
        WolfModel? model = null;
        await Until(() => world.Wolves.FirstOrDefault(w => w.Id == wolf.Id) is Wolf copy &&
            (model = view.ModelOf(copy)) is { Root.Visible: true }, "the wolf in sight", 2);
        var body = WolfClickPoint(model!);
        await Click(view.Screen(new Vector2(body.X, body.Z), body.Y));
    }

    private static Vector3 WolfClickPoint(WolfModel model) {
        Span<(Vector3 At, float Radius)> volumes = stackalloc (Vector3, float)[WolfModel.VolumeCount];
        model.Volumes(volumes);
        return model.Root.ToGlobal(volumes[2].At);
    }

    /// <summary>Holds movement keys for a short step and returns its direction on the ground.</summary>
    private async Task<Vector2> StepInTargetedMode(int right = 0, int down = 0, bool sprint = false) {
        var keys = new WalkKeys();
        var start = world.Player;
        keys.Hold(right, down, sprint);
        try {
            await Until(() => world.Player.DistanceTo(start) > .15f && (!sprint || world.Me.Sprinting),
                "the held movement keys moving the player", 2);
        } finally { keys.Hold(); }
        await Frames();
        return start.DirectionTo(world.Player);
    }

    private bool Facing(Vector2 at) {
        var forward = view.PlayerRig.Root.GlobalBasis.Z;
        return new Vector2(forward.X, forward.Z).Dot(world.Player.DirectionTo(at)) > .96f;
    }

    private bool ShowingAxeSwing() =>
        view.PlayerAnimation is ActorAction.SteelAxeSwing or ActorAction.SteelAxeSweep;

    /// <summary>Open ground in a different direction from the target, reached by a right-click.</summary>
    private Vector2 ClearGroundAwayFrom(Vector2 target) {
        var toTarget = world.Player.DirectionTo(target);
        foreach (var at in SpotsNearby()) {
            if (world.Player.DirectionTo(at).Dot(toTarget) > 0) continue;
            var screen = view.Screen(at);
            if (Uncovered(screen) && view.Pick(screen) == null && view.PickWorker(screen) == null) return at;
        }
        Require(false, "There must be open ground away from the selected wolf to click.");
        return default;
    }
}
