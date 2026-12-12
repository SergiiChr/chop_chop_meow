using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Draws wolves tugging players out of cabin doorways, and the takedown that can end it. <paramref name="world"/> gives the
/// world drawn, <paramref name="stateOf"/> how a player is drawn, or null for one not drawn yet,
/// and <paramref name="drawsAt"/> whether to show a wolf at that spot.
/// </summary>
public sealed class TugView(Func<World> world, Func<int, ActorState?> stateOf, Func<Vector2, bool> drawsAt) {
    /// <summary>The player a tugging wolf tugs as drawn, and how far through the tug they are, 0 to 1; null once they are not being tugged.</summary>
    private (ActorState Held, float Progress)? TuggedBy(Wolf wolf) =>
        world().PlayerById(wolf.Target) is { Door: Doorway.Tugged or Doorway.TuggedOff } p && stateOf(p.Id) is ActorState held ? (held, Math.Clamp(p.DoorTime / DoorTug.TugSeconds, 0, 1)) : null;

    /// <summary>The height of a drawn player's waist, where a wolf takes hold of them.</summary>
    private static float Waist(ActorState held) => held.HipHeight + held.Lift;

    /// <summary>Seconds to lunge to the waist, or to catch a forearm and draw it out to the side.</summary>
    private const float TugLunge = .2f;

    /// <summary>A wolf catching a forearm draws the elbow out and down. A free hand still reaches for the door.</summary>
    public Pose PulledArms(Pose pose, PlayerState player, ref (float PullL, float PullR) pull, float dt) {
        bool tugged = player.Door is Doorway.Tugged or Doorway.TuggedOff;
        if (!tugged && pull == default) return pose;
        float heldL = 0, heldR = 0;
        if (tugged)
            foreach (var wolf in world().Wolves) {
                if (wolf.Target != player.Id) continue;
                if (wolf.Side == BodySide.Left) heldL = 1;
                if (wolf.Side == BodySide.Right) heldR = 1;
            }
        pull.PullL = Mathf.MoveToward(pull.PullL, heldL, dt / TugLunge);
        pull.PullR = Mathf.MoveToward(pull.PullR, heldR, dt / TugLunge);
        float left = Mathf.SmoothStep(.25f, 1, pull.PullL), right = Mathf.SmoothStep(.25f, 1, pull.PullR);
        float both = Math.Min(left, right);
        pose = pose with { Lean = pose.Lean - 19 * both, Twist = pose.Twist + 13 * (left - right) };
        pose = ArmReach.WithArm(pose, true, 48, 55, 55, left);
        return ArmReach.WithArm(pose, false, 48, 55, 55, right);
    }

    /// <summary>
    /// Shows a wolf tugging a player out of a cabin's doorway where the game has it, behind them with its jaws at their
    /// waist (<see cref="DoorTug.TugBite"/>); returns false while the player it tugs is not drawn as tugged.
    /// </summary>
    public bool ShowTugging(Wolf wolf, WolfModel model, float elapsed, float dt) {
        if (TuggedBy(wolf) is not var (held, through)) return false;
        // Taking hold, it turns from the way it faced as it lunges in.
        if (model.Motion != WolfMotion.Tug) model.FromYaw = model.Yaw;
        float lunge = WorldView.Ease(Math.Min(1, through * DoorTug.TugSeconds / TugLunge));
        model.Yaw = Mathf.LerpAngle(model.FromYaw, ActorAnimation.Yaw(Vector2.FromAngle(wolf.Facing), model.Yaw), lunge);
        model.Pinned = 0;
        model.StandPlaced(wolf.Stagger);
        model.Root.Visible = drawsAt(wolf.Pos);
        // A wolf taking a player out of their cabin starts in its doorway, with its paws on the step and the floor.
        model.Steps = wolf.DoorCheck == DoorCheckStage.TakingOut && world().Find(wolf.DoorCheckCabin) is Thing cabin ? (Doorways.DoorPoint(cabin), cabin.Rotation) : null;
        model.Tug(through, elapsed, dt, Waist(held));
        model.Root.Position = WorldView.To3(wolf.Pos);
        return true;
    }

    /// <summary>How far along a forearm, from the elbow to the fist, a wolf at a tugged player's side closes its jaws.</summary>
    private const float ArmHold = .35f;
    /// <summary>Where on the trunk, from the hips, the forepaws of a wolf at a player's left stand: on their side, one above and behind the other.</summary>
    private static readonly Vector3 LowPaw = new(.19f, .1f, .07f), HighPaw = new(.19f, .24f, -.07f);

    /// <summary>
    /// Shows a wolf holding the arm of a player another wolf tugs: reared up at their side with its forepaws on their flank
    /// and its jaws on their forearm as <paramref name="rig"/> draws it; returns false while the player is not drawn as tugged.
    /// </summary>
    public bool ShowHolding(Wolf wolf, WolfModel model, ActorRig? rig, float elapsed, float dt) {
        if (rig == null || TuggedBy(wolf) is not var (held, _)) return false;
        // Taking hold, it turns from the way it faced as it lunges in to the arm, to face in from the side it holds.
        if (model.Motion != WolfMotion.Rear) { model.FromYaw = model.Yaw; model.Settled = 0; }
        model.Settled = Math.Min(1, model.Settled + dt / TugLunge);
        float lunge = WorldView.Ease(model.Settled);
        bool left = wolf.Side == BodySide.Left;
        var root = rig.Root.GlobalTransform;
        var arm = root * rig.Elbow(left).Lerp(rig.Fist(left), ArmHold);
        model.Yaw = Mathf.LerpAngle(model.FromYaw, ActorAnimation.Yaw(Vector2.FromAngle(wolf.Facing), model.Yaw), lunge);
        model.Pinned = 0;
        model.StandPlaced(wolf.Stagger);
        model.Root.Visible = drawsAt(wolf.Pos);
        model.Steps = world().PlayerById(wolf.Target) is { DoorCabin: not 0 } p && world().Find(p.DoorCabin) is Thing cabin ? (Doorways.DoorPoint(cabin), cabin.Rotation) : null;
        var body = WolfModel.Rearing(arm.Y, elapsed + wolf.Id % 7);
        model.Root.Position = WorldView.To3(wolf.Pos);
        var toModel = model.Root.Transform.AffineInverse();
        var torso = rig.Torso.GlobalTransform;
        Vector3 low = toModel * (torso * (LowPaw with { X = LowPaw.X * wolf.Side })), high = toModel * (torso * (HighPaw with { X = HighPaw.X * wolf.Side }));
        model.Glance = 0;
        model.Rear(body, WolfModel.Uncrossed(low, high), dt, arm.Y);
        model.Plant();
        return true;
    }

    /// <summary>
    /// Shows a wolf that tugged its player out lunging onto them as they fall, where the game has it (<see cref="WolfHunt.PinReach"/>);
    /// returns false while the player is not drawn.
    /// </summary>
    public bool ShowLunging(Wolf wolf, WolfModel model, float elapsed, float dt) {
        if (stateOf(wolf.Target) is not ActorState fallen) return false;
        // Having tugged its player out, it lets go as they fall back toward it, steps round to their side and lunges onto the throat as they land.
        model.Pinned += dt;
        float fell = model.Pinned / ActorAnimation.FallBackSeconds;
        var throat = Knockdown.Throat(WorldView.StandsAt(fallen.Position), ActorAnimation.Forward(fallen.Yaw), float.MaxValue);
        model.Yaw = Mathf.LerpAngle(model.Yaw, ActorAnimation.Yaw(-wolf.LungeFrom, model.Yaw), Math.Min(1, dt * 8));
        model.StandPlaced(wolf.Stagger);
        model.Root.Visible = drawsAt(wolf.Pos);
        var at = model.StandsAt(wolf.Pos);
        if (fell < WolfHunt.LungeStart) {
            // It backs off the falling body rather than walking forward while it goes back.
            model.Move((at - model.Root.Position).Dot(model.Root.Basis.Z), dt, false, false);
            model.Root.Position = at;
            model.Plant();
            return true;
        }
        // Once planted, reach with the neck.
        bool holding = model.Motion == WolfMotion.Pin && fell - dt / ActorAnimation.FallBackSeconds >= WolfHunt.LungeEnd;
        model.Root.Position = at;
        model.Feed(elapsed + wolf.Id % 7, dt, true, 1, lunged: true,
            jawsUp: holding ? null : throat.Y, jaws: holding ? model.Root.Transform.AffineInverse() * throat : null);
        model.Plant();
        return true;
    }
}
