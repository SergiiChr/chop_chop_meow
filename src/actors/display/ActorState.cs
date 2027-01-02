using System;
using Godot;

namespace ChopChopMeow;

/// <summary>How an actor, a player or worker, is drawn: where, facing which way, doing what and how far into it.</summary>
public sealed class ActorState {
    internal AimGait? HeavyCarryFeet;
    internal int CarriedLog, CarriedBeam;
    internal Vector3 BeamStep;
    internal bool FarEnd;
    internal RescueCarryView? RescueCarry;
    public Vector2 Position;
    /// <summary>How high the ground under the actor lies against the valley floor: a cave's floor, or zero on the surface.</summary>
    public float Ground;
    public float Yaw;
    /// <summary>
    /// How the body is turning: the head turns toward a new heading first and the body follows with weight, easing into
    /// and out of the turn and leaning into it.
    /// </summary>
    public Turning Turning;

    /// <summary>The doorway stage drawn last frame, where the actor stood when it began, and the stage before it.</summary>
    public Doorway Stage;
    public Vector2 StageFrom;
    public Doorway StageBefore;
    /// <summary>How high the steps of a cabin's door lift the actor as last drawn, and how fast, in metres a second, that height is changing.</summary>
    public float Lift, LiftSpeed;
    /// <summary>Whether the actor was drawn on a cabin's steps last frame; one that was not starts where it stands on them.</summary>
    public bool OnSteps;
    /// <summary>How high the actor's hips stand above the ground it is posed on, as last drawn.</summary>
    public float HipHeight;
    internal SurfaceStep Surface;
    internal BoarHitView? BoarHit;
    internal IceFallView? IceFall;
    public ActorAction Action;
    public float Time;
    public float PreviousTime = -1;
    public bool Moving;
    // The action blended out of after a change, where it was, and how far the blend into the new one has gone.
    public ActorAction From;
    public float FromTime;
    public bool FromMoving;
    // A pose fitted to the work site supplies the actual starting point of the next blend.
    private Pose? workPose, fromWorkPose;
    private float eatingWeight = 1, fromEatingWeight = 1;
    private float? lastPlayedTime;
    public float Blend = 1;
    /// <summary>Where a blow lands its tool's working end, a point in the world, or null when the action strikes nothing.</summary>
    public Vector3? Mark;
    internal bool PickingWall { set => aim.PickingWall = value; }
    /// <summary>That point in the rig's own frame as the rig was last placed, which the pose aims at.</summary>
    public Vector3? MarkInRig { get => aim.Mark; set => aim.Mark = value; }
    /// <summary>
    /// How the action's blows are aimed at <see cref="MarkInRig"/>, and how the action blended out of aimed its own,
    /// which its pose keeps through the blend.
    /// </summary>
    private ActorAnimation.BlowAim aim = new(), fromAim = new();
    // Six frames bring the new swing in without rewinding its predecessor's follow-through.
    private const float SwingBlendSeconds = .1f, StepBlendSeconds = .07f;
    /// <summary>Degrees the trunk tips forward as the actor speeds up, or back as they slow down.</summary>
    public float SurgeLean;
    /// <summary>How the halt being played began, and how far the actor has come since its braking boot came down.</summary>
    private ActorAnimation.HaltStep halt;
    private float haltTravel;
    /// <summary>
    /// A swing made on the move leaves the legs going the way the body travels and turns the trunk to its aim over them:
    /// how far the trunk is turned from the legs, in degrees, whether the legs go backwards, with the aim behind, and how
    /// far into a jog's cycle they are, which follows the ground covered so no boot slides.
    /// </summary>
    private float trunkTurn, stride;
    /// <summary>Where the legs paced from on the last frame, or null before the first.</summary>
    private Vector2? lastStride;
    private bool backsAway, strides;
    // How fast the legs turn to the way travelled and the trunk to the aim, as shares of the way a second, and how far
    // behind the travel the aim lies, as a cosine, before the legs go backwards and before they go forwards again.
    private const float LegsTurnRate = 26, TrunkTurnRate = 25, BacksBeyond = -.2f, FrontWithin = .2f;
    /// <summary>The pace from which a body turns to face the way it goes, in metres a second; slower, it keeps the way it last turned to.</summary>
    private const float FacesItsWayFrom = .6f;
    /// <summary>The way the body last turned to, in radians, and where that left it facing after the last frame.</summary>
    private float heading, settled;
    private float pace;
    private float blendSeconds = ActorAnimation.BlendSeconds;
    private bool restartSwing;

    internal void RestartSwing() => restartSwing = true;

    /// <summary>
    /// Moves and poses the actor for a frame. It faces where it moves, or <paramref name="facingTarget"/> while
    /// standing or backing away from it. A one-off action with a <paramref name="playedTime"/> follows that clock.
    /// Its legs pace from <paramref name="paced"/> where that is not where it is: an even walk through a crossing
    /// (<see cref="SurfaceStep.Paced"/>), so its gait, lean and turn go as they do on open ground.
    /// </summary>
    public void Update(Vector2 position, ActorAction action, Vector2 facingTarget, float dt, bool backing = false,
        Vector2? swingAim = null, bool eating = true, float? playedTime = null, Vector2? paced = null) {
        var strideAt = paced ?? position;
        var step = strideAt - (lastStride ?? Position);
        lastStride = strideAt;
        float moved = step.Length();
        bool moving = moved > .001f;
        // Something else turned the body since the last frame, as the first-person view does: that is where it faces now.
        if (Yaw != settled) heading = Yaw;
        // Standing with nothing to face, it finishes turning the way it last went or faced, so a short step turns it all the way.
        bool travels = moving && !backing;
        var toward = travels ? step : facingTarget - position;
        // A move is judged by its pace, not by how far one frame took it, so the body turns alike at any frame rate.
        bool nowhere = travels ? moved < FacesItsWayFrom * dt : toward.LengthSquared() < 0.0001f;
        float yaw = nowhere ? heading : MathF.Atan2(toward.X, toward.Y);
        // A jump such as a respawn is no speed to lean into.
        float turned = 0;
        strides = false;
        if (swingAim is Vector2 aimDirection) {
            float aimYaw = ActorAnimation.Yaw(aimDirection, Yaw);
            if (moving && !backing && !Swings.Roots(action)) {
                // The legs keep going the way the body travels, backwards when the aim is behind, and the trunk turns to the aim.
                var way = step.Normalized();
                backsAway = way.Dot(aimDirection.Normalized()) < (backsAway ? FrontWithin : BacksBeyond);
                float legs = ActorAnimation.Yaw(backsAway ? -way : way, Yaw);
                Yaw += Mathf.AngleDifference(Yaw, legs) * (1 - MathF.Exp(-dt * LegsTurnRate));
                stride = Mathf.PosMod(stride + ActorAnimation.Advance(ActorAction.Jog, 0, moved * ActorAnimation.Forward(Yaw).Dot(way)), ActorAnimation.Duration(ActorAction.Jog));
                turned = Mathf.RadToDeg(Mathf.AngleDifference(Yaw, aimYaw));
                strides = true;
            } else {
                Yaw = aimYaw; backsAway = false;
            }
            Turning.Hold(Yaw);
            heading = Yaw;
        } else {
            backsAway = false;
            heading = yaw;
            Turning.Step(ref Yaw, yaw, dt > 0 ? Math.Min(moved / dt, 8) : 0, dt, action == ActorAction.Run);
        }
        settled = Yaw;
        trunkTurn = Mathf.Lerp(trunkTurn, turned, 1 - MathF.Exp(-dt * TrunkTurnRate));
        // The trunk tips by about half the angle the change of pace makes with gravity, as far as a runner's does.
        float paceNow = dt > 0 ? Math.Min(moved / dt, 8) : pace, surge = dt > 0 ? (paceNow - pace) / dt : 0;
        pace = paceNow;
        SurgeLean = Mathf.Lerp(SurgeLean, Math.Clamp(Mathf.RadToDeg(MathF.Atan(surge / Movement.Gravity)) * .5f, -12, 28), 1 - MathF.Exp(-dt * 14));
        Position = position;
        float wantsEating = eating ? 1 : 0;
        // Only a pose fitted on the frame before is where the actor stands now.
        var fitted = workPose;
        workPose = null;
        // A halt plays on to a stand after the body has stopped, unless something else begins.
        if (Action == ActorAction.Halt && action == ActorAction.Idle && Time < ActorAnimation.HaltSeconds) action = ActorAction.Halt;
        if (Action != action || restartSwing) {
            restartSwing = false;
            // A swing begun on the move takes up the stride where the gait had it, and the gait after it where the swing left it.
            bool wasGait = Action is ActorAction.Walk or ActorAction.Jog or ActorAction.Run, gait = action is ActorAction.Walk or ActorAction.Jog or ActorAction.Run;
            if (wasGait && ActorAnimation.SwingsOnTheMove(action)) stride = ActorAnimation.Phase(Action, Time) * ActorAnimation.Duration(ActorAction.Jog);
            float? carried = gait && strides && ActorAnimation.SwingsOnTheMove(Action) ? ActorAnimation.Phase(ActorAction.Jog, stride) * ActorAnimation.Duration(action) : null;
            if (action == ActorAction.Halt) {
                // The boot further forward in the run brakes, as far ahead as the body still has to go.
                var leaving = ActorAnimation.PoseAt(Action, Time, Moving, aim, eatingWeight);
                halt = new(Math.Clamp(paceNow * Momentum.StopSeconds / 2, .1f, ActorAnimation.HaltReach), leaving.SwingL >= leaving.SwingR);
                haltTravel = 0;
            }
            fromWorkPose = fitted;
            From = Action; FromTime = Time; FromMoving = Moving; Blend = 0;
            blendSeconds = Swings.IsSwing(action) ? SwingBlendSeconds
                : ActorAnimation.IsStep(action) || ActorAnimation.IsStep(From) ? StepBlendSeconds : ActorAnimation.BlendSeconds;
            fromEatingWeight = eatingWeight; eatingWeight = wantsEating;
            (aim, fromAim) = (fromAim, aim);
            aim.Mark = fromAim.Mark;
            Action = action; Time = playedTime ?? carried ?? 0; PreviousTime = -1;
        } else {
            PreviousTime = Time;
            if (action == ActorAction.Halt) haltTravel += moved;
            if (playedTime is not float now) Time += ActorAnimation.Advance(action, dt, moved);
            else if (now < lastPlayedTime) { Time = now; PreviousTime = -1; } else {
                // Play ahead by at most one frame, without rewinding when the frame rate changes.
                float next = Math.Max(Time, Math.Clamp(Time + dt, now, now + dt));
                Time = Math.Min(next, MathF.BitDecrement(ActorAnimation.Duration(action)));
            }
            eatingWeight = Mathf.MoveToward(eatingWeight, wantsEating, dt / ActorAnimation.BlendSeconds);
        }
        lastPlayedTime = playedTime;
        FromTime += ActorAnimation.Advance(From, dt, moved);
        Blend = Math.Min(1, Blend + dt / blendSeconds);
        Moving = moving;
    }
    /// <summary>How far toward knee-deep the water the actor walks through is, eased so the wading comes on and goes over a few steps.</summary>
    public float Wading { get; private set; }

    /// <summary>Eases <see cref="Wading"/> toward the water at the actor's feet, <paramref name="share"/> of the way to knee-deep.</summary>
    public void Wade(float share, float dt) => Wading = Mathf.MoveToward(Wading, share, dt * 2.5f);

    public Pose Pose => ActorAnimation.Waded(Turned(Posed), Action, Wading);

    /// <summary>The pose with the trunk turned over the legs to a swing's aim, on the legs' own stride when the swing is made on the move.</summary>
    private Pose Turned(Pose pose) {
        if (strides) pose = ActorAnimation.Striding(Action, pose, stride);
        return MathF.Abs(trunkTurn) < .01f ? pose : pose with { Twist = pose.Twist + trunkTurn };
    }

    private Pose Posed => Action == ActorAction.Halt ? AtWork(ActorAnimation.Halting(Time, haltTravel, halt))
        : fromWorkPose is Pose from && Blend < 1
        ? Pose.Lerp(from, ActorAnimation.PoseAt(Action, Time, Moving, aim, eatingWeight), Mathf.SmoothStep(0, 1, Blend))
        : ActorAnimation.Blended(From, FromTime, FromMoving, Action, Time, Moving, Blend, aim, fromAim, eatingWeight, fromEatingWeight);

    /// <summary>Blends a pose fitted to the scene and remembers how the actor stood when leaving it.</summary>
    internal Pose AtWork(Pose target) {
        if (Blend < 1) {
            var from = fromWorkPose ?? ActorAnimation.PoseAt(From, FromTime, FromMoving, fromAim, fromEatingWeight);
            target = Pose.Lerp(from, target, Mathf.SmoothStep(0, 1, Blend));
        }
        workPose = target;
        return target;
    }

    /// <summary>True on the frame an action loop passes its impact moment.</summary>
    public bool Struck(float at) {
        if (PreviousTime < 0) return false;
        float before = ActorAnimation.Phase(Action, PreviousTime), now = ActorAnimation.Phase(Action, Time);
        return before <= now ? before < at && at <= now : at > before || at <= now;
    }
}
