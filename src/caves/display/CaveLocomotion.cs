using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws cave footfalls, weight shifts and wall contacts from the ground the player actually covers.</summary>
internal sealed class CaveLocomotion {
    /// <summary>Returns the first rock face within reach along a unit direction from the shoulder.</summary>
    internal delegate Vector3? WallProbe(Vector3 fromShoulder, Vector3 toward, float reach);

    private const float PivotStepSeconds = .19f, PivotLift = .071f, StandingHips = .795f;
    private const float ToHandPad = ActorRig.Forearm + ActorRig.HandPadReach;
    private static readonly float HandReach = ActorRig.UpperArm + MathF.Sqrt(ToHandPad * ToHandPad + ActorRig.Palm * ActorRig.Palm);
    private Turning turning;
    private Vector3 position;
    private float yaw, yawRate, time, lastShown, dt, walkSeconds, bentDistance, crawlDistance, strideWeight, bend, crawl;
    private bool feetSet, stepping, leftSteps;
    private float stepAge;
    private Foot left, right, stepFrom, stepTo;
    private Vector3? wallHold;
    private float wallWeight;
    private bool leftBrace;

    private readonly record struct Foot(Vector3 Ankle, float Yaw);

    /// <summary>The visible heading, with the head leading and the body easing round behind it.</summary>
    internal float Update(Vector3 ground, float facing, float seconds, bool reset, float bendAmount, float crawlAmount) {
        dt = seconds;
        bend = bendAmount;
        crawl = crawlAmount;
        if (reset || ground.DistanceSquaredTo(position) > .9f) {
            position = ground;
            yaw = facing;
            yawRate = time = lastShown = walkSeconds = bentDistance = crawlDistance = strideWeight = wallWeight = 0;
            wallHold = null;
            feetSet = stepping = false;
            turning.Hold(yaw);
            return yaw;
        }

        var moved = (ground - position) with { Y = 0 };
        position = ground;
        float distance = moved.Length();
        float pace = distance / dt;
        time += dt;
        float lastYaw = yaw;
        turning.Step(ref yaw, facing, pace, dt, running: false, rate: Mathf.Lerp(11, 8, crawl));
        yawRate = Mathf.AngleDifference(lastYaw, yaw) / dt;
        float towards = moved.Dot(new Basis(Vector3.Up, facing).Z);
        float signed = MathF.CopySign(distance, towards);
        walkSeconds = Mathf.PosMod(walkSeconds + ActorAnimation.Advance(ActorAction.Walk, dt, signed), ActorAnimation.Duration(ActorAction.Walk));
        bentDistance = Mathf.PosMod(bentDistance + signed, CaveReviewMotion.WalkStride);
        crawlDistance = Mathf.PosMod(crawlDistance + signed, CaveReviewMotion.CrawlStride);
        strideWeight = Mathf.MoveToward(strideWeight, Mathf.SmoothStep(.018f, .23f, pace), 9 * dt);
        return yaw;
    }

    internal void Show(ActorRig rig, bool torch, bool lantern, float recoil, float kick, WallProbe? wall = null) {
        if (time - lastShown > dt * 1.5f) {
            feetSet = stepping = false;
            wallHold = null;
            wallWeight = 0;
        }
        lastShown = time;
        var basis = new Basis(Vector3.Up, yaw);
        float tuck = crawl * Mathf.SmoothStep(.38f, 2.45f, Math.Abs(yawRate));
        var root = new Transform3D(basis, position - basis.Z * (.18f * tuck));
        var idleLeg = CaveReviewMotion.BridgeLeg(StandingHips, Vector2.Zero);
        var idle = (ActorAnimation.PoseAt(ActorAction.Idle, time, moving: false) with { Hips = StandingHips }).WithLegs(idleLeg, idleLeg);
        var walk = ActorAnimation.PoseAt(ActorAction.Walk, walkSeconds, moving: true);
        var stand = Pose.Lerp(idle, walk, strideWeight);
        var low = CaveReviewMotion.PoseAt(bentDistance, crawlDistance, 1, crawl, torch, recoil, tuck);
        var still = CaveReviewMotion.PoseAt(CaveReviewMotion.WalkStride * .16f, crawlDistance, 1, 0, torch, recoil, 0);
        low = Pose.Lerp(Pose.Lerp(still, low, strideWeight), low, crawl);
        var pose = Pose.Lerp(stand, low, Math.Max(bend, crawl));
        if (crawl < 1 && (torch || lantern)) {
            var holding = pose with { RaiseL = torch ? 12 - 16 * bend : 10, OutL = 11, ElbowL = torch ? 68 - 26 * bend : 54 };
            pose = Pose.Lerp(holding, pose, crawl);
        }

        bool pivot = strideWeight <= .018f && crawl <= .0001f && kick <= 0;
        if (pivot) {
            var lean = PivotFeet(root);
            // The hips sink and move over the planted boot while the other foot steps round.
            root.Origin += basis.X * (.021f * lean);
            pose = pose with { Hips = Mathf.Lerp(StandingHips, CaveReviewMotion.BentHips, bend) - .022f * Math.Abs(lean), Sway = pose.Sway - 5 * lean };
        } else feetSet = stepping = false;
        float look = Mathf.RadToDeg(turning.Look);
        pose = pose with {
            Twist = pose.Twist + look * .19f,
            Sway = pose.Sway + Mathf.RadToDeg(turning.Bank)
        };
        pose = Brace(pose, root, torch || lantern, kick, wall);
        rig.Root.Transform = root;
        rig.Show(pose, null, false, lit: torch);
        rig.Head.Rotation += new Vector3(0, turning.Look * .84f, 0);
        if (pivot) {
            SetBoot(rig, true, left);
            SetBoot(rig, false, right);
        }
        CaveReviewMotion.ShowExtras(rig, crawl, torch, recoil, kick);
    }

    private float PivotFeet(Transform3D root) {
        var wantLeft = NextFoot(root, true, 0);
        var wantRight = NextFoot(root, false, 0);
        if (!feetSet) {
            left = wantLeft;
            right = wantRight;
            feetSet = true;
            return 0;
        }
        if (!stepping) {
            float leftGap = Math.Abs(Mathf.AngleDifference(left.Yaw, yaw));
            float rightGap = Math.Abs(Mathf.AngleDifference(right.Yaw, yaw));
            bool turningNow = Math.Abs(yawRate) > .48f;
            float threshold = turningNow ? .36f : .17f;
            if (leftGap <= threshold && rightGap <= threshold) return 0;
            bool leadLeft = yawRate > 0;
            leftSteps = Math.Abs(leftGap - rightGap) < .015f ? leadLeft : leftGap > rightGap;
            stepFrom = leftSteps ? left : right;
            stepTo = NextFoot(root, leftSteps, Math.Clamp(yawRate * PivotStepSeconds, -.45f, .45f));
            stepAge = 0;
            stepping = true;
        }

        stepAge = Math.Min(PivotStepSeconds, stepAge + dt);
        float phase = stepAge / PivotStepSeconds;
        float swing = Mathf.SmoothStep(0, 1, phase);
        float lift = Mathf.Sin(phase * Mathf.Pi);
        var outward = root.Basis.X * ((leftSteps ? 1 : -1) * .035f);
        var ankle = stepFrom.Ankle.Lerp(stepTo.Ankle, swing) + (Vector3.Up * PivotLift + outward) * lift;
        var planted = new Foot(ankle, Mathf.LerpAngle(stepFrom.Yaw, stepTo.Yaw, swing));
        if (leftSteps) left = planted;
        else right = planted;
        if (phase >= 1) stepping = false;
        return (leftSteps ? -1 : 1) * lift;
    }

    private Foot NextFoot(Transform3D root, bool isLeft, float advance) {
        float which = isLeft ? 1 : -1;
        float angle = yaw + advance;
        var basis = new Basis(Vector3.Up, angle);
        return new Foot(root.Origin + basis * new Vector3(which * .12f, ActorAnimation.AboveSole, which * .023f), angle);
    }

    private static void SetBoot(ActorRig rig, bool isLeft, Foot foot) {
        var inverse = rig.Root.Transform.AffineInverse();
        rig.PlaceBoot(isLeft, inverse * foot.Ankle, inverse.Basis * new Basis(Vector3.Up, foot.Yaw + (isLeft ? .10f : -.10f)));
    }

    private Pose Brace(Pose pose, Transform3D root, bool leftOccupied, float kick, WallProbe? wall) {
        if (wall == null || kick > 0 || leftBrace && leftOccupied) {
            wallHold = null;
            wallWeight = 0;
            return pose;
        }
        float turn = Mathf.SmoothStep(.24f, .73f, Math.Abs(yawRate));
        if (wallHold is not { } contact) {
            if (turn < .5f || crawl >= .19f) return pose;
            var rightRock = FindWall(pose, root, left: false, wall);
            var leftRock = leftOccupied ? null : FindWall(pose, root, left: true, wall);
            leftBrace = leftRock != null && (rightRock == null || leftRock.Value.Distance < rightRock.Value.Distance);
            var rock = leftBrace ? leftRock : rightRock;
            if (rock == null) return pose;
            wallHold = contact = rock.Value.Point;
        }
        var shoulder = ArmReach.Shoulder(pose, root, leftBrace);
        var toward = contact - shoulder;
        float distance = toward.Length();
        // The cave cutaway changes as the camera turns, so a held rock face can disappear.
        bool visible = distance > .001f && wall(shoulder, toward / distance, distance + .04f) is { } rockAt
            && rockAt.DistanceSquaredTo(contact) < .04f * .04f;
        float side = leftBrace ? 1 : -1;
        float outside = toward.Dot(root.Basis.X) * side;
        float usable = visible
            ? (1 - Mathf.SmoothStep(HandReach - .075f, HandReach - .009f, distance)) * Mathf.SmoothStep(.015f, .10f, outside)
                * (1 - Mathf.SmoothStep(0, .19f, crawl)) * turn
            : 0;
        wallWeight = Mathf.MoveToward(wallWeight, usable, (usable > wallWeight ? 7 : 10) * dt);
        if (usable <= 0 && wallWeight <= 0) {
            wallHold = null;
            return pose;
        }

        float weight = Mathf.SmoothStep(0, 1, wallWeight);
        pose = pose with { Sway = pose.Sway - side * 5 * weight, Twist = pose.Twist + side * 8 * weight };
        var at = ArmReach.ToTrunk(pose, root.AffineInverse() * contact);
        var relaxedPad = ArmReach.PastFist(pose, leftBrace, ActorRig.HandPadReach);
        var relaxedArm = Basis.FromEuler(new Vector3(Mathf.DegToRad(-(leftBrace ? pose.RaiseL : pose.RaiseR)), 0,
            side * Mathf.DegToRad(leftBrace ? pose.OutL : pose.OutR)));
        var elbowToward = (relaxedArm * Vector3.Down).Lerp(new Vector3(side * .20f, -.60f, -.47f), weight);
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(relaxedPad.Lerp(at, weight), leftBrace,
            elbowToward, ActorRig.Palm, forearm: ToHandPad);
        var aimed = ArmReach.WithArm(pose, leftBrace, raise, outward, elbow, 1);
        return leftBrace ? aimed with { ArmRollL = roll } : aimed with { ArmRollR = roll };
    }

    private static (Vector3 Point, float Distance)? FindWall(Pose pose, Transform3D root, bool left, WallProbe wall) {
        var shoulder = ArmReach.Shoulder(pose, root, left);
        var side = root.Basis.X * (left ? 1 : -1);
        var toward = (side + root.Basis.Z * .40f - Vector3.Up * .31f).Normalized();
        if (wall(shoulder, toward, HandReach - .085f) is not { } at) return null;
        return (at, at.DistanceTo(shoulder));
    }
}
