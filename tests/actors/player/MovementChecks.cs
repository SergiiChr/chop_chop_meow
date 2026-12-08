using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

/// <summary>Checks of how the player moves.</summary>
public static class MovementChecks {
    public static void Run(GameData data) {
        Test(CheckSettingOffBuildsUpPaceAndLettingGoBrakes, data);
        Test(CheckAKeyNearTheRunBendsItAtOnce, data);
        Test(CheckAKeyToTheSideBrakesAndPushesOff, data);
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

    private static void CheckAKeyNearTheRunBendsItAtOnce(GameData data) {
        var momentum = Running(Vector2.Right);
        var bent = Vector2.Right.Rotated(Mathf.DegToRad(53));
        Require(momentum.Step(bent, Frame).IsEqualApprox(bent), "a key 53 degrees off the run, as between two diagonals of a weave, should bend it at once at full pace");
    }

    private static void CheckAKeyToTheSideBrakesAndPushesOff(GameData data) {
        foreach (var (side, phase) in new[] { (BodySide.Left, MoveStep.SideLeft), (BodySide.Right, MoveStep.SideRight) }) {
            var momentum = Running(Vector2.Right);
            var aside = BodySide.Out(Vector2.Right, side);
            var step = Vector2.Zero;
            for (int i = 0; i < 3; i++) step = momentum.Step(aside, Frame);
            Require(momentum.Phase == phase && step.X is > 0 and < 1 && step.Dot(aside) == 0,
                $"0.05 s after a key to their {(side == BodySide.Left ? "left" : "right")} the player should still slide on along the run, slower, not {step}");
            for (int i = 0; i < 6; i++) step = momentum.Step(aside, Frame);
            Require(momentum.Phase == MoveStep.Start && step.Dot(aside) > 0 && step.X == 0, $"0.15 s after the key the player should be pushing off to the side, not {step}");
            for (int i = 0; i < 9; i++) step = momentum.Step(aside, Frame);
            Require(step.IsEqualApprox(aside) && momentum.Phase == MoveStep.None, "the player should be at full pace to the side 0.3 s after the key");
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
