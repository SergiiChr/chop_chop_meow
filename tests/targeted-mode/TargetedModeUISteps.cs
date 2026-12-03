using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Whether the other player and their visible model have both reached their assigned position.</summary>
    private bool PlayerDrawnAt(int id, Vector2 at) {
        if (world.PlayerById(id) is not PlayerState other || other.Pos.DistanceTo(at) >= .1f ||
            view.RigOf(id) is not ActorRig rig || !rig.Root.IsVisibleInTree()) return false;
        var feet = rig.Root.GlobalPosition;
        return new Vector2(feet.X, feet.Z).DistanceTo(at) < .1f;
    }

    /// <summary>A point on the other player's visible body, clear of the interface and other world objects.</summary>
    private Vector2 PointOnTargetedPlayer(PlayerState other) {
        var root = view.RigOf(other.Id)!.Root;
        foreach (float height in (ReadOnlySpan<float>)[.95f, 1.25f, 1.55f, .65f]) {
            var body = root.ToGlobal(Vector3.Up * height);
            var screen = view.Screen(new Vector2(body.X, body.Z), body.Y);
            if (!GetViewport().GetVisibleRect().HasPoint(screen) || !Uncovered(screen)) continue;
            view.Pick(screen, out float thingDistance);
            view.PickWorker(screen, thingDistance, out float workerDistance);
            if (view.PickTargetedActor(screen, Math.Min(thingDistance, workerDistance)) is TargetedActor.OtherPlayer(var picked) &&
                picked.Id == other.Id) return screen;
        }
        Require(false, "The host must have a visible, unobstructed point on their body to click.");
        return default;
    }

    /// <summary>Clicks the middle of the wolf's body where the window draws it.</summary>
    private async Task ClickWolf(Wolf wolf) {
        var body = await ShownWolfPoint(wolf);
        await Click(view.Screen(new Vector2(body.X, body.Z), body.Y));
    }

    private async Task<Vector3> ShownWolfPoint(Wolf wolf) {
        WolfModel? model = null;
        await Until(() => world.Wolves.FirstOrDefault(w => w.Id == wolf.Id) is Wolf copy &&
            (model = view.ModelOf(copy)) is { Root.Visible: true }, "the wolf in sight", 2);
        return WolfClickPoint(model!);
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

    /// <summary>Uses captured mouse motion to bring the wolf's body under the first-person pointer.</summary>
    private async Task LookAtWolfInFirstPerson(Vector3 body) {
        var direction = world.Player.DirectionTo(new Vector2(body.X, body.Z));
        await TurnFirstPersonView(new Vector2(Mathf.AngleDifference(view.FirstPersonForward.Angle(), direction.Angle()), 0));
        var camera = GetViewport().GetCamera3D();
        var toWolf = body - camera.GlobalPosition;
        float pitch = Mathf.Atan2(toWolf.Y, new Vector2(toWolf.X, toWolf.Z).Length());
        await TurnFirstPersonView(new Vector2(0, camera.Rotation.X - pitch));
    }

    /// <summary>Turns right and pitches down by the given angles, using captured mouse motion.</summary>
    private async Task TurnFirstPersonView(Vector2 angles) {
        const float radiansPerPixel = .0025f;
        var viewport = GetViewport();
        var window = viewport.GetFinalTransform();
        var center = window * viewport.GetVisibleRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion {
            Position = center,
            GlobalPosition = center,
            Relative = window.BasisXform(angles / radiansPerPixel)
        });
        await Frames();
    }
}
