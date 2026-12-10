using System;
using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>Steps for the checks of how the player moves.</summary>
internal static class MovementSteps {
    /// <summary>The seconds of one frame the checks step a run by.</summary>
    public const float Frame = 1 / 60f;

    /// <summary>A momentum running at full pace along <paramref name="way"/>.</summary>
    public static Momentum Running(Vector2 way) {
        var momentum = new Momentum();
        for (int i = 0; i < 12; i++) momentum.Advance(way, Frame);
        Require(momentum.Advance(way, Frame) == way && momentum.Step == MoveStep.None, "a player should be at full pace 0.2 s after setting off");
        return momentum;
    }

    /// <summary>
    /// Follows an actor's boots through the frames of a motion along one line: how far a toe or heel slid from where it
    /// came down, how deep one sank into the ground and how high one lifted, in metres.
    /// A toe or heel within <paramref name="grounded"/> metres of the ground counts as on it.
    /// </summary>
    public sealed class Boots(float grounded) {
        private readonly float?[] planted = new float?[4];
        public float Slid { get; private set; }
        public float Sunk { get; private set; }
        public float Lifted { get; private set; }

        /// <summary>
        /// Takes one frame's pose, with the body <paramref name="at"/> metres along the line and its legs facing along
        /// it by <paramref name="facing"/>: 1 straight along, -1 straight back.
        /// </summary>
        public void See(Pose pose, float at, float facing = 1) {
            for (int side = 0; side < 2; side++) {
                var (toe, heel) = side == 0 ? ActorAnimation.SoleOf(pose.SwingL, pose.KneeL, pose.FootL) : ActorAnimation.SoleOf(pose.SwingR, pose.KneeR, pose.FootR);
                for (int end = 0; end < 2; end++) {
                    var point = end == 0 ? toe : heel;
                    float clear = pose.HipHeight - point.Y;
                    Sunk = Math.Max(Sunk, -clear); Lifted = Math.Max(Lifted, clear);
                    if (clear > grounded) { planted[side * 2 + end] = null; continue; }
                    float spot = at + point.X * facing;
                    planted[side * 2 + end] ??= spot;
                    Slid = Math.Max(Slid, Math.Abs(spot - planted[side * 2 + end]!.Value));
                }
            }
        }
    }
}
