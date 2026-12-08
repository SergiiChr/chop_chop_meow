using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

/// <summary>Checks of how the player moves.</summary>
public static class MovementChecks {
    public static void Run(GameData data) {
        Test(CheckSettingOffBuildsUpPaceAndLettingGoBrakes, data);
        Test(CheckAKeyForAnotherWaySwingsTheRunRoundWithoutSlowing, data);
        Test(CheckARunnerCanRunInCircles, data);
        Test(CheckPressingTheOppositeWayBrakesBeforeRunningBack, data);
    }

    private const float Frame = 1 / 60f;

    /// <summary>A momentum running at full pace along <paramref name="way"/>.</summary>
    private static Momentum Running(Vector2 way) {
        var momentum = new Momentum();
        for (int i = 0; i < 12; i++) momentum.Step(way, Frame);
        Require(momentum.Step(way, Frame) == way && momentum.Phase == MoveStep.None, "a player should be at full pace 0.2 s after setting off");
        return momentum;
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
}
