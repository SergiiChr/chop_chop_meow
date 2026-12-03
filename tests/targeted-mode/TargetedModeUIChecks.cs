using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunTargetedModeUIChecks() {
        RunUntilNight(Hosted);
        ShutDens(Hosted);
        try {
            await TestClean(CheckTargetedMovementFollowsAWolfAndShiftTemporarilyRestoresFreeMovement);
            await TestClean(CheckSpaceAimsAtTheTargetWhileRightClickAimsAtThePointer);
        } finally { RunUntilMorning(Hosted); await Frames(); }
    }

    /// <summary>One click keeps the same wolf targeted while moving around it, sprinting and letting go of Shift.</summary>
    private async Task CheckTargetedMovementFollowsAWolfAndShiftTemporarilyRestoresFreeMovement() {
        var home = world.Player;
        var spot = ClearSpotNearby(.65f);
        var wolf = WolfSteps.StillWolf(Hosted, spot - Hosted.Player);
        await ClickWolf(wolf);
        await Until(() => Facing(spot), "the player turning to face the wolf", 2);
        var toward = world.Player.DirectionTo(spot);
        var step = await StepInTargetedMode(down: -1);
        Require(step.Dot(toward) > .97f, $"W must approach the clicked wolf. Moved {step}, toward {toward}.");

        toward = world.Player.DirectionTo(spot);
        step = await StepInTargetedMode(down: 1);
        Require(step.Dot(toward) < -.97f && Facing(spot),
            $"S must back away from the clicked wolf while facing it. Moved {step}, toward {toward}.");

        toward = world.Player.DirectionTo(spot);
        step = await StepInTargetedMode(right: 1);
        Require(Mathf.Abs(step.Dot(toward)) < .18f && toward.Cross(step) > .97f,
            $"D must circle right around the clicked wolf. Moved {step}, toward {toward}.");

        toward = world.Player.DirectionTo(spot);
        step = await StepInTargetedMode(right: -1);
        Require(Mathf.Abs(step.Dot(toward)) < .18f && toward.Cross(step) < -.97f,
            $"A must circle left around the clicked wolf. Moved {step}, toward {toward}.");

        step = await StepInTargetedMode(down: -1, sprint: true);
        Require(step.X < -.65f && step.Y < -.65f, $"Shift and W must move up screen normally. Moved {step}.");

        toward = world.Player.DirectionTo(spot);
        step = await StepInTargetedMode(down: -1);
        Require(step.Dot(toward) > .97f, $"Releasing Shift must return to the same target. Moved {step}, toward {toward}.");

        RemoveWolves(Hosted, w => w == wolf);
        await Frames(4);
        step = await StepInTargetedMode(down: -1);
        Require(step.X < -.65f && step.Y < -.65f, $"With the target gone, W must move up screen normally. Moved {step}.");
        Warp(Hosted, home);
        await Frames(4);
    }

    /// <summary>Space swings at the selected wolf, while a right-click still swings along the pointer's direction.</summary>
    private async Task CheckSpaceAimsAtTheTargetWhileRightClickAimsAtThePointer() {
        int previous = world.ActiveHotbar;
        await KeyStroke(Key.Key1);
        var spot = ClearSpotNearby(.65f);
        var wolf = WolfSteps.StillWolf(Hosted, spot - Hosted.Player);
        await ClickWolf(wolf);
        await KeyStroke(Key.Space);
        await Until(() => ShowingAxeSwing() && Facing(spot), "Space swinging at the wolf", 2);
        await Until(() => !ShowingAxeSwing(), "the Space swing finishing", 3);
        var away = ClearGroundAwayFrom(spot);
        await RightClick(away, height: 0);
        await Until(() => ShowingAxeSwing() && Facing(away), "right-click swinging toward the pointer", 2);
        await Until(() => !ShowingAxeSwing(), "the right-click swing finishing", 3);
        RemoveWolves(Hosted, w => w == wolf);
        world.SelectHotbar(previous);
        await Frames(4);
    }
}
