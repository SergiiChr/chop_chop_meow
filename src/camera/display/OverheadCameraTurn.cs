using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Eases the overhead camera toward the quarter turn selected by the bracket keys.</summary>
internal sealed class OverheadCameraTurn {
    private const float QuarterTurn = Mathf.Pi / 2, Damping = 22, AngleTolerance = .003f, SpeedTolerance = .1f;
    private int targetQuarterTurns;
    private float angle, speed;
    private Vector2 axes = Vector2.Right;

    public bool AtStartingAngle => angle == 0;

    public void Turn(int quarters) => targetQuarterTurns += quarters;

    /// <summary>Advances one frame and preserves the turn speed when another press moves the target.</summary>
    public void Advance(float dt) {
        float target = targetQuarterTurns * QuarterTurn;
        if (dt <= 0 || angle == target && speed == 0) return;

        // Count every press, but do not let a backlog of turns swing the view too far in one slow frame.
        float springTarget = Math.Clamp(target, angle - QuarterTurn, angle + QuarterTurn);
        Movement.Spring(ref angle, ref speed, springTarget, Damping, dt);

        if (Math.Abs(angle - target) <= AngleTolerance && Math.Abs(speed) <= SpeedTolerance) {
            targetQuarterTurns = (targetQuarterTurns % 4 + 4) % 4;
            angle = targetQuarterTurns * QuarterTurn;
            speed = 0;
            axes = targetQuarterTurns switch {
                1 => Vector2.Down,
                2 => Vector2.Left,
                3 => Vector2.Up,
                _ => Vector2.Right
            };
        } else {
            var (sin, cos) = MathF.SinCos(angle);
            axes = new Vector2(cos, sin);
        }
    }

    /// <summary>Turns a ground direction from the starting view to the angle now on screen.</summary>
    public Vector2 RotateGround(Vector2 direction) => AtStartingAngle ? direction
        : new Vector2(axes.X * direction.X + axes.Y * direction.Y, axes.X * direction.Y - axes.Y * direction.X);
}
