using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The human rig dropping onto its back after a fatal hit and staying where it landed.</summary>
internal sealed class HumanCorpseProp : Prop {
    private const int FallFrames = 49;
    internal const float FallSeconds = FallFrames / 60f;
    private const int LandingFrame = 28;
    internal const float RecoveryBoxSeconds = LandingFrame / 60f;
    private static float AtFrame(int frame) => frame / (float)FallFrames;

    private static readonly Pose Resting = new(Lean: 2, Twist: -4, Head: 5,
        RaiseL: -1, OutL: 34, ElbowL: 13, RaiseR: 6, OutR: 16, ElbowR: 19,
        SwingL: 8, KneeL: 15, FootL: -17, SplayL: 12, TurnL: 13,
        SwingR: 2, KneeR: 5, FootR: -12, SplayR: 6, TurnR: 8);
    private static readonly Pose Impaled = new(Lean: -13, Twist: 7, Head: 14,
        RaiseL: 26, OutL: 35, ElbowL: 31, RaiseR: -6, OutR: 31, ElbowR: 19,
        SwingL: 15, KneeL: 36, SwingR: -17, KneeR: 21, SplayL: 9, SplayR: 14);

    // The shoulder gives before the knees do, and the hands and head trail the body down.
    // The pelvis lands before the back, and the limbs go still a few frames after that.
    private static readonly (float At, Pose Pose)[] FallKeys = [
        (0, new Pose()),
        (AtFrame(4), new(Lean: -8, Twist: 7, Head: 2, Sway: 2,
            RaiseL: 3, OutL: 14, ElbowL: 8, RaiseR: 3, OutR: 6, ElbowR: 8)),
        (AtFrame(10), new(Lean: -14, Twist: 12, Head: 10, Sway: 4,
            RaiseL: 19, OutL: 22, ElbowL: 28, RaiseR: 8, OutR: 9, ElbowR: 12)),
        (AtFrame(17), new(Lean: -9, Twist: 10, Head: 16, Sway: 6,
            RaiseL: 31, OutL: 37, ElbowL: 35, RaiseR: 13, OutR: 15, ElbowR: 17)),
        (AtFrame(27), new(Lean: 8, Twist: 7, Head: 16, Sway: 2,
            RaiseL: 9, OutL: 41, ElbowL: 20, RaiseR: 6, OutR: 18, ElbowR: 27,
            SwingL: 25, KneeL: 50, FootL: -20, SplayL: 6, TurnL: 7,
            SwingR: 12, KneeR: 18, FootR: -5, SplayR: 4, TurnR: 4)),
        (AtFrame(32), new(Lean: 4, Twist: -1, Head: 17, Sway: -2,
            RaiseL: 0, OutL: 48, ElbowL: 11, RaiseR: 12, OutR: 22, ElbowR: 32,
            SwingL: 18, KneeL: 28, FootL: -28, SplayL: 11, TurnL: 12,
            SwingR: 5, KneeR: 8, FootR: -9, SplayR: 7, TurnR: 8)),
        (AtFrame(36), new(Lean: 3, Twist: -7, Head: 14, Sway: -3,
            RaiseL: -5, OutL: 49, ElbowL: 8, RaiseR: 17, OutR: 16, ElbowR: 28,
            SwingL: 12, KneeL: 20, FootL: -29, SplayL: 14, TurnL: 16,
            SwingR: 1, KneeR: 3, FootR: -12, SplayR: 8, TurnR: 10)),
        (AtFrame(42), Resting with {
            Twist = -5, Head = 7, Sway = -1, RaiseL = -3, OutL = 39, ElbowL = 12,
            RaiseR = 8, OutR = 17, ElbowR = 22, FootL = -20
        }),
        (1, Resting),
    ];
    private readonly ActorRig rig;
    private readonly Pose? lowStart;
    private readonly bool startsProne, lostHands, impaled;
    private readonly float yaw;
    private Vector3 landingOffset;
    private Vector3? lastTine, releasedTine;
    private readonly SeveredLimb? severed;
    /// <summary>The limb a close shot took off, lying apart, or null.</summary>
    internal SeveredLimb? Severed => severed;
    private Handoff? handoff;
    internal readonly record struct Handoff(Pose Pose, Transform3D Frame);
    private float posed = -1;
    internal bool Settled => posed >= 1;
    internal ActorRig Rig => rig;

    /// <summary>Where the drawn body has its feet, and the way from there to its throat, for wolves eating it.</summary>
    internal (Vector2 Feet, Vector2 Length) BodyLine() {
        var frame = rig.Root.GlobalTransform;
        var feet = frame * ((rig.BootSole(true).Heel + rig.BootSole(false).Heel) * .5f);
        var throat = rig.Head.GlobalPosition;
        return (new Vector2(feet.X, feet.Z), new Vector2(throat.X - feet.X, throat.Z - feet.Z));
    }

    internal HumanCorpseProp(Thing thing) {
        var corpse = thing.HumanCorpse;
        string? shirt = corpse is { Kind: HumanCorpseKind.Player } player ? WorldView.Shirts[player.Shirt] : null;
        var skin = shirt != null ? ActorSkin.Player : ActorSkin.Worker;
        lostHands = corpse?.Wound == Wound.BothHands;
        impaled = corpse is { ImpalingStag: > 0 };
        rig = new ActorRig(skin, shirt, lostHands);
        // The victim's belongings are in their recovery box, not on the body.
        rig.Pack?.Hide();
        Body.AddChild(rig.Root);
        var forward = -Vector2.FromAngle(corpse?.FallYaw ?? 0);
        yaw = ActorAnimation.Yaw(forward, 0);
        startsProne = corpse?.Start == HumanCorpseStart.Prone;
        if (corpse?.Start == HumanCorpseStart.Seated)
            lowStart = ActorAnimation.PoseAt(ActorAction.Sit, 0, false, eating: 0);
        else if (thing.CaveFloor is float floor && ValleyCaves.Map.Spot(thing.Pos, floor, out var spot) &&
            spot.Stance != CaveStance.Standing)
            lowStart = CavePoses.PoseAt(0, 0, 1, spot.Stance == CaveStance.Crawling ? 1 : 0, false, false, 0, 0);
        if (lostHands) rig.ShowWristCuts(WoundView.Flesh);
        else if (corpse is { Wound: not Wound.None } wounded) {
            var spare = new ActorRig(skin, shirt);
            // The limb leaves the joint it hung from as the body stood, and flies the way the shot threw the body.
            bool arm = wounded.Wound is Wound.LeftArm or Wound.RightArm, left = wounded.Wound is Wound.LeftArm or Wound.LeftLeg;
            var joint = new Basis(Vector3.Up, yaw) * new Vector3((left ? 1 : -1) * (arm ? ActorRig.ShoulderOut : ActorAnimation.LegSide), arm ? 1.25f : .8f, 0);
            if (WoundView.Mark(rig, spare, wounded.Wound) is Node3D limb)
                severed = new SeveredLimb(Root, limb, joint, Vector2.FromAngle(wounded.FallYaw), thing.Id);
            spare.Root.Free();
        }
        ShowAge(impaled ? DeerDefense.ImpaleSeconds : FallSeconds, 0);
        posed = -1;
    }

    /// <summary>The visual landing, relative to the saved death spot and separate from the recovery box.</summary>
    internal void LandAt(Vector3 offset) => landingOffset = offset;

    internal void StartFrom(Handoff start, Vector3 anchor) =>
        handoff = start with { Frame = new Transform3D(start.Frame.Basis, start.Frame.Origin - anchor) };

    /// <summary>The body falls once, or appears already down when the previous mauling pose has finished.</summary>
    internal void ShowAge(float age, float visibleAfter, (Vector3 Current, Vector3 Release)? tine = null) {
        bool visible = age >= visibleAfter;
        if (Body.Visible != visible) Body.Visible = visible;
        severed?.Show(visibleAfter > 0 ? WoundView.FlightSeconds : age);
        if (!visible) return;
        float progress = visibleAfter > 0 ? 1 : Math.Clamp(age / (impaled ? DeerDefense.ImpaleSeconds : FallSeconds), 0, 1);
        if (progress == posed && !impaled) return;
        posed = progress;
        float u = startsProne || impaled ? 1 : progress;
        var limbs = ActorAnimation.Flow(u, FallKeys);
        var (pose, tip, hips) = FallBackView.FallingBack(limbs, u, Knockdown.KnockDownSlide - Knockdown.FallHips);
        if (lowStart is Pose low) {
            float blend = Mathf.SmoothStep(AtFrame(4), AtFrame(28), u);
            pose = Pose.Lerp(low, pose, blend);
            hips.Y = Math.Min(low.HipHeight, Mathf.Lerp(low.HipHeight, hips.Y, blend));
        }
        // A body that has room to fall away leaves the ground before the root moves.
        // Once it touches down it stays there, and a prone victim only rolls instead of standing up again.
        float takeoff = startsProne ? 0 : AtFrame(8), landing = AtFrame(startsProne ? 18 : LandingFrame);
        float air = impaled ? 1 : Math.Clamp((progress - takeoff) / (landing - takeoff), 0, 1);
        float flight = (landing - takeoff) * FallSeconds;
        float lift = landingOffset != Vector3.Zero ? Movement.Rise(air * flight, flight) : 0;
        float roll = startsProne && landingOffset != Vector3.Zero ? 13 * Mathf.Sin(Mathf.Pi * air) : 0;
        float facing = yaw;
        if (!impaled && !startsProne && handoff is Handoff initial) {
            var forward = initial.Frame.Basis.Z;
            float from = ActorAnimation.Yaw(new Vector2(forward.X, forward.Z), yaw);
            facing = Mathf.LerpAngle(from, yaw, Mathf.SmoothStep(AtFrame(5), AtFrame(24), progress));
        }
        var basis = Basis.FromEuler(new Vector3(-Mathf.DegToRad(tip), facing, Mathf.DegToRad(roll)));
        float fromShown = impaled ? 1 : Mathf.SmoothStep(0, AtFrame(12), progress);
        if (handoff is Handoff start && fromShown < 1) {
            pose = Pose.Lerp(start.Pose, pose, fromShown);
            basis = start.Frame.Basis.Slerp(basis, fromShown);
        }
        var hip = new Vector3(0, pose.HipHeight, pose.HipShift);
        rig.Show(pose, null, false);
        var groundUp = basis.Transposed() * Vector3.Up;
        float contact = -LowestSupport(hip, groundUp);
        float inAir = hips.Y - hip.Dot(groundUp);
        float height = Mathf.Lerp(Math.Max(inAir, contact), contact, Mathf.SmoothStep(AtFrame(31), AtFrame(46), u));
        var offset = (basis * hip) with { Y = 0 };
        var along = WorldView.To3(ActorAnimation.Forward(yaw) * hips.X, height);
        var root = along - offset + landingOffset * air + Vector3.Up * lift;
        if (handoff is Handoff shown && fromShown < 1) root = shown.Frame.Origin.Lerp(root, fromShown);
        rig.Root.Transform = new Transform3D(basis, root);
        if (impaled && progress < 1) ShowImpale(age, tine, pose, rig.Root.Transform);
    }

    private void ShowImpale(float age, (Vector3 Current, Vector3 Release)? tine, Pose resting, Transform3D ground) {
        const float release = DeerDefense.ImpaleRelease;
        float heldFor = Math.Min(age, release);
        float raised = Mathf.SmoothStep(.04f, DeerPose.ImpaleLift, heldFor);
        var lag = DeerPose.ImpaleShake(heldFor - .08f);
        var limbs = DeerPose.ImpaleShake(heldFor - .14f);
        float swing = 0.31f * MathF.Sin(11.5f * (heldFor - .08f)) * raised * MathF.Exp(-2.1f * heldFor);
        var hanging = Basis.FromEuler(new Vector3(-.09f + .55f * raised + swing - .35f * lag.X,
            yaw - .48f * lag.Y, -.12f * raised - .72f * lag.Y));
        var loose = Impaled with {
            Lean = Impaled.Lean - 27 * swing - 19 * lag.X,
            Head = Impaled.Head + 42 * swing + 28 * limbs.X,
            Twist = Impaled.Twist + 25 * lag.Y,
            Sway = 24 * lag.Y,
            RaiseL = Impaled.RaiseL + 34 * limbs.Y - 20 * swing,
            RaiseR = Impaled.RaiseR - 29 * lag.Y + 24 * swing,
            ElbowL = Impaled.ElbowL + 28 * limbs.X,
            ElbowR = Impaled.ElbowR - 20 * limbs.Y,
            SwingL = Impaled.SwingL + 43 * swing - 41 * limbs.X,
            SwingR = Impaled.SwingR + 42 * swing - 23 * lag.X,
            KneeL = Impaled.KneeL + 31 * limbs.Y,
            KneeR = Impaled.KneeR - 29 * limbs.Y
        };
        var attached = Pose.Lerp(handoff?.Pose ?? new Pose(), loose, Mathf.SmoothStep(0, .23f, heldFor));
        rig.Show(attached, null, false);
        var hips = new Vector3(0, attached.HipHeight, attached.HipShift);
        // The tine catches the same point on the posed torso. The rest of the body can swing around that point.
        var chest = new Transform3D(Basis.Identity, hips) * rig.Torso.Transform * rig.Chest.Transform;
        var caught = chest * new Vector3(0, .21f, .09f);
        if (age < release) {
            if (tine is { } visible) lastTine = visible.Current;
            var onTine = lastTine ?? Vector3.Up * Mathf.Lerp(1.03f, 1.83f, raised);
            float catchUp = Mathf.SmoothStep(0, .065f, age);
            if (handoff is Handoff shown) hanging = shown.Frame.Basis.Slerp(hanging, catchUp);
            rig.Root.Transform = new Transform3D(hanging, (handoff?.Frame.Origin ?? Vector3.Zero).Lerp(onTine - hanging * caught, catchUp));
            return;
        }

        // Sample the tine at the flick once. The released body follows its own path as the rack swings back.
        releasedTine ??= tine?.Release ?? lastTine ?? Vector3.Up * 1.83f;
        float flight = Mathf.Clamp((age - release) / (DeerDefense.ImpaleSeconds - release), 0, 1);
        var releasedHip = releasedTine.Value - hanging * (caught - hips);
        var pose = Pose.Lerp(attached, resting, Mathf.SmoothStep(.52f, 1, flight));
        var landedHip = ground * new Vector3(0, resting.HipHeight, resting.HipShift);
        var center = releasedHip.Lerp(landedHip, flight) + Vector3.Up * (2.35f * flight * (1 - flight));
        var basis = hanging.Slerp(ground.Basis, Mathf.SmoothStep(.02f, .9f, flight));
        rig.Show(pose, null, false);
        rig.Root.Transform = new Transform3D(basis, center - basis * new Vector3(0, pose.HipHeight, pose.HipShift));
    }

    /// <summary>The floor under the boots, hips, back of the body, head and relaxed arms as those parts turn down.</summary>
    private float LowestSupport(Vector3 hip, Vector3 up) {
        var pelvis = new Transform3D(Basis.Identity, hip);
        var chest = pelvis * rig.Torso.Transform * rig.Chest.Transform;
        var head = chest * rig.Head.Transform;
        float lowest = Math.Min(ProfileFloor(pelvis, new(0, .055f, 0), new(.155f, .075f, .1f), up),
            ProfileFloor(chest, new(0, .34f, 0), new(.175f, .17f, .105f), up));
        lowest = Math.Min(lowest, ProfileFloor(head, new(0, .15f, -.025f), new(.125f, .14f, .12f), up));
        for (int i = 0; i < 2; i++) {
            bool left = i == 0;
            var (toe, heel) = rig.BootSole(left);
            var knee = rig.KneeJoint(left);
            lowest = Math.Min(lowest, Math.Min(toe.Dot(up), heel.Dot(up)));
            lowest = Math.Min(lowest, knee.Dot(up) - .073f);
            lowest = Math.Min(lowest, rig.Elbow(left).Dot(up) - .057f);
            lowest = Math.Min(lowest, lostHands ? rig.WristCut(left).Dot(up) - .037f : rig.Fist(left).Dot(up) - .041f);
        }
        return lowest;
    }

    private static float ProfileFloor(Transform3D transform, Vector3 center, Vector3 radius, Vector3 up) =>
        (transform * center).Dot(up) - ((transform.Basis.Transposed() * up) * radius).Length();
}
