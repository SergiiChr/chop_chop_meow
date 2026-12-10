using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// How the player's movement answers the movement keys, with the weight of a running body.
/// Setting off builds up pace, and letting go of the keys brakes to a stand.
/// A key for another way swings the run round to it in an arc without slowing, so the player can weave and run in
/// circles, and a key for about the opposite way brakes the run, holds a moment to turn round and then runs back.
/// </summary>
public struct Momentum {
    /// <summary>
    /// Seconds to get up to full pace, to brake from full pace to a stand, to brake for a turn round, and to stand
    /// turning round.
    /// </summary>
    public const float StartSeconds = .15f, StopSeconds = .12f, BackSeconds = .15f, TurnSeconds = .08f;
    /// <summary>How fast a run swings round to a new way, in radians a second: a quarter turn in 0.15 seconds.</summary>
    public const float SwingRate = MathF.PI / 2 / .15f;
    /// <summary>Past which a key turns the runner round rather than swinging the run, as the cosine of the angle between them.</summary>
    private const float Reversed = -.5f;
    /// <summary>Which way the player runs, and the share of their full pace they run at.</summary>
    public Vector2 Heading;
    public float Pace;
    private float turning;
    /// <summary>The step the run is in.</summary>
    public MoveStep Step { readonly get; private set; }

    /// <summary>The share of full speed, and its way, to move this frame with <paramref name="wanted"/> held, a unit vector or zero.</summary>
    public Vector2 Advance(Vector2 wanted, float dt) {
        if (turning > 0) {
            // Turning round where they stand; whatever is held as the turn ends is the way they set off.
            if ((turning -= dt) > 0) return Vector2.Zero;
            Heading = Vector2.Zero;
        }
        if (Heading == Vector2.Zero) {
            if (wanted == Vector2.Zero) { this = default; return Vector2.Zero; }
            Heading = wanted; Pace = 0; Step = MoveStep.Start;
        }
        if (wanted != Vector2.Zero && wanted.Dot(Heading) > Reversed) {
            float off = Heading.AngleTo(wanted);
            Heading = Math.Abs(off) <= SwingRate * dt ? wanted : Heading.Rotated(MathF.CopySign(SwingRate * dt, off));
            Pace = Math.Min(1, Pace + dt / StartSeconds);
            Step = Pace < 1 ? MoveStep.Start : MoveStep.None;
            return Heading * Pace;
        }
        Step = wanted == Vector2.Zero ? MoveStep.Halt : MoveStep.Brake;
        Pace -= dt / (Step == MoveStep.Halt ? StopSeconds : BackSeconds);
        if (Pace > 0) return Heading * Pace;
        bool back = Step == MoveStep.Brake;
        this = default;
        if (back) { turning = TurnSeconds; Step = MoveStep.Brake; }
        return Vector2.Zero;
    }
}
