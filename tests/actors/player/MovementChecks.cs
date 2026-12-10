using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static MovementSteps;
using static WorldSteps;

/// <summary>Checks of how the player moves.</summary>
public static class MovementChecks {
    public static void Run(GameData data) {
        Test(CheckSettingOffBuildsUpPaceAndLettingGoBrakes, data);
        Test(CheckAKeyForAnotherWaySwingsTheRunRoundWithoutSlowing, data);
        Test(CheckARunnerCanRunInCircles, data);
        Test(CheckPressingTheOppositeWayBrakesBeforeRunningBack, data);
        Test(CheckAHaltingRunnersBootsStayWhereTheyLand);
        Test(CheckATorchSwungOnTheMoveLeavesTheLegsGoingTheWayTravelled);
    }

    private static void CheckSettingOffBuildsUpPaceAndLettingGoBrakes(GameData data) {
        var momentum = new Momentum();
        var step = momentum.Step(Vector2.Right, Frame);
        Require(momentum.Phase == MoveStep.Start && step.X is > 0 and < .2f, $"a player setting off from a stand should build up pace, not start at {step}");
        momentum = Running(Vector2.Right);
        for (int i = 0; i < 3; i++) step = momentum.Step(Vector2.Zero, Frame);
        Require(momentum.Phase == MoveStep.Stop && step.X is > 0 and < 1, $"0.05 s after letting go the player should still slide on, slower, not {step}");
        for (int i = 0; i < 6; i++) step = momentum.Step(Vector2.Zero, Frame);
        Require(momentum.Phase == MoveStep.None && step == Vector2.Zero, "the player should stand 0.15 s after letting go");
    }

    private static void CheckAKeyForAnotherWaySwingsTheRunRoundWithoutSlowing(GameData data) {
        foreach (int side in new[] { BodySide.Left, BodySide.Right }) {
            var momentum = Running(Vector2.Right);
            var aside = BodySide.Out(Vector2.Right, side);
            var step = Vector2.Zero;
            for (int i = 0; i < 4; i++) {
                step = momentum.Step(aside, Frame);
                Require(Math.Abs(step.Length() - 1) < 1e-4f && momentum.Phase == MoveStep.None, $"a run swinging round to another way should keep its full pace, not {step.Length()}");
            }
            Require(step.X > .5f && step.Dot(aside) > .5f, $"0.07 s after a key a quarter turn off, the run should be part way round to it, not along {step}");
            for (int i = 0; i < 6; i++) step = momentum.Step(aside, Frame);
            Require(step.IsEqualApprox(aside), $"the run should have swung a quarter turn round within 0.17 s, not be along {step}");
        }
    }

    /// <summary>Eight keys in turn, each held a moment, take a runner round in a circle without ever braking.</summary>
    private static void CheckARunnerCanRunInCircles(GameData data) {
        var momentum = Running(Vector2.Right);
        for (int key = 1; key <= 16; key++) {
            var wanted = Vector2.Right.Rotated(key * Mathf.Pi / 4);
            for (int i = 0; i < 12; i++) {
                var step = momentum.Step(wanted, Frame);
                Require(Math.Abs(step.Length() - 1) < 1e-4f && momentum.Phase == MoveStep.None, "a runner going round in a circle should keep their full pace");
            }
        }
    }

    private static void CheckPressingTheOppositeWayBrakesBeforeRunningBack(GameData data) {
        var momentum = Running(Vector2.Down);
        var step = Vector2.Zero;
        for (int i = 0; i < 6; i++) step = momentum.Step(Vector2.Up, Frame);
        Require(momentum.Phase == MoveStep.Back && step.Dot(Vector2.Down) is > 0 and < 1, $"0.1 s after pressing the opposite way the player should still slide on, slower, not {step}");
        for (int i = 0; i < 6; i++) step = momentum.Step(Vector2.Up, Frame);
        Require(momentum.Phase == MoveStep.Back && step == Vector2.Zero, $"0.2 s after pressing the opposite way the player should stand turning round, not {step}");
        for (int i = 0; i < 6; i++) step = momentum.Step(Vector2.Up, Frame);
        Require(momentum.Phase == MoveStep.Start && step.Dot(Vector2.Up) > 0, $"0.3 s after pressing the opposite way the player should be running back, not {step}");
        for (int i = 0; i < 12; i++) step = momentum.Step(Vector2.Up, Frame);
        Require(step == Vector2.Up, "the player should be back to full pace soon after turning round");
    }

    /// <summary>
    /// A runner who lets go of the keys comes to a stand on boots that stay where they come down: the braking boot
    /// under the hips as they pass over it, and the trailing boot lifted through the air to land beside it.
    /// </summary>
    private static void CheckAHaltingRunnersBootsStayWhereTheyLand() {
        foreach (var (gait, speed) in new[] { (ActorAction.Run, 6.72f), (ActorAction.Jog, 4.2f) }) {
            var actor = new ActorState();
            var momentum = new Momentum();
            var boots = new Boots(.004f);
            bool halted = false;
            for (int frame = 0; frame < 120; frame++) {
                var step = momentum.Step(frame < 48 ? Vector2.Right : Vector2.Zero, Frame) * speed * Frame;
                var shown = ActorAnimation.InStep(step == Vector2.Zero ? ActorAction.Idle : gait, momentum.Phase, gait == ActorAction.Run);
                actor.Update(actor.Position + step, shown, actor.Position + Vector2.Right, Frame);
                var pose = actor.Pose;
                // The first frames carry the stride over into the braking step.
                if (actor.Action != ActorAction.Halt || actor.Blend < 1) { if (halted) break; continue; }
                halted = true;
                boots.See(pose, actor.Position.X);
            }
            Require(halted && actor.Action == ActorAction.Idle, $"a {gait} let go of should play its halt and then stand, not end in {actor.Action}");
            Require(boots.Slid < .012f, $"a boot on the ground should stay where it is as a {gait} halts, not slide {boots.Slid:0.000} m");
            Require(boots.Sunk < .006f, $"no boot should sink into the ground as a {gait} halts: {boots.Sunk:0.000} m");
            Require(boots.Lifted > .05f, $"the trailing boot should come through the air as a {gait} halts, not along the ground: it lifted {boots.Lifted:0.000} m");
        }
    }

    /// <summary>
    /// A torch swung while jogging turns the trunk to its aim and leaves the legs going the way the body travels,
    /// backwards when the aim is behind, so the boots on the ground stay where they are whichever way it is swung.
    /// </summary>
    private static void CheckATorchSwungOnTheMoveLeavesTheLegsGoingTheWayTravelled() {
        const float speed = 4.2f;
        var way = Vector2.Right;
        foreach (var (degrees, name, backs) in new[] { (0f, "ahead", false), (90f, "to the side", false), (-90f, "to the other side", false), (180f, "behind", true), (140f, "behind and to the side", true) }) {
            var actor = new ActorState();
            var aim = way.Rotated(Mathf.DegToRad(degrees));
            var boots = new Boots(.002f);
            for (int frame = 0; frame < 96; frame++) {
                bool swinging = frame >= 60;
                actor.Update(actor.Position + way * (speed * Frame), swinging ? ActorAction.TorchSwing : ActorAction.Jog, actor.Position + way, Frame, swingAim: swinging ? aim : null);
                var pose = actor.Pose;
                // The legs take a moment to turn round when the aim is behind.
                if (frame < 60 + (backs ? 12 : 0)) continue;
                float along = ActorAnimation.Forward(actor.Yaw).Dot(way);
                Require(backs ? along < -.97f : along > .97f,
                    $"the legs of a torch swung {name} on the move should go {(backs ? "backwards" : "forwards")} along the way travelled, frame {frame}: {along:0.00}");
                if (frame >= 72) {
                    var trunk = ActorAnimation.Forward(actor.Yaw).Rotated(-Mathf.DegToRad(pose.Twist - ActorAnimation.PoseAt(ActorAction.TorchSwing, actor.Time, false).Twist));
                    Require(trunk.Dot(aim) > .97f, $"the trunk of a torch swung {name} on the move should be turned to its aim, frame {frame}: {trunk.Dot(aim):0.00}");
                }
                boots.See(pose, actor.Position.Dot(way), along);
            }
            Require(boots.Slid < .02f, $"a boot on the ground should stay where it is under a torch swung {name} on the move, not slide {boots.Slid:0.000} m");
        }
    }
}
