using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The step a player's run is in when the keys change what it does.</summary>
public enum MoveStep : byte {
    /// <summary>Standing, or running at full pace.</summary>
    None,
    /// <summary>Building up pace from a stand or after a turn.</summary>
    Start,
    /// <summary>Braking to a stand with the keys let go.</summary>
    Stop,
    /// <summary>Braking to push off to their left, for a key about a quarter turn that way.</summary>
    SideLeft,
    /// <summary>Braking to push off to their right.</summary>
    SideRight,
    /// <summary>Braking to turn round where they stand, for a key about the opposite way.</summary>
    Back
}

/// <summary>
/// How the player's movement answers the movement keys, with the weight of a running body.
/// Setting off builds up pace, and letting go of the keys brakes to a stand.
/// A key within a sixth of a turn of the run bends it at once.
/// A key about a quarter turn off brakes the run and pushes off the new way, and a key for about the opposite way brakes
/// it, holds a moment to turn round and then runs back.
/// </summary>
public struct Momentum {
    /// <summary>
    /// Seconds to get up to full pace, to brake from full pace to a stand, to brake for a push off to the side and for
    /// a turn round, and to stand turning round.
    /// </summary>
    public const float StartSeconds = .15f, StopSeconds = .12f, SideSeconds = .1f, BackSeconds = .15f, TurnSeconds = .08f;
    /// <summary>How near the run a key has to be to bend it at once, and past which it turns the runner round, as the cosine of the angle between them.</summary>
    private const float Carried = .5f, Reversed = -.5f;
    /// <summary>Which way the player runs, and the share of their full pace they run at.</summary>
    public Vector2 Heading;
    public float Pace;
    private float turning;
    /// <summary>The step the run is in.</summary>
    public MoveStep Phase { readonly get; private set; }

    /// <summary>The share of full speed, and its way, to move this frame with <paramref name="wanted"/> held, a unit vector or zero.</summary>
    public Vector2 Step(Vector2 wanted, float dt) {
        if (turning > 0) {
            // Turning round where they stand; whatever is held as the turn ends is the way they set off.
            if ((turning -= dt) > 0) return Vector2.Zero;
            Heading = Vector2.Zero;
        }
        if (Heading == Vector2.Zero) {
            if (wanted == Vector2.Zero) { this = default; return Vector2.Zero; }
            Heading = wanted; Pace = 0; Phase = MoveStep.Start;
        }
        float along = wanted.Dot(Heading);
        if (wanted != Vector2.Zero && along > Carried) {
            Heading = wanted;
            Pace = Math.Min(1, Pace + dt / StartSeconds);
            Phase = Pace < 1 ? MoveStep.Start : MoveStep.None;
            return Heading * Pace;
        }
        Phase = wanted == Vector2.Zero ? MoveStep.Stop : along < Reversed ? MoveStep.Back
            : BodySide.Of(Vector2.Zero, Heading, wanted) == BodySide.Left ? MoveStep.SideLeft : MoveStep.SideRight;
        Pace -= dt / (Phase switch { MoveStep.Stop => StopSeconds, MoveStep.Back => BackSeconds, _ => SideSeconds });
        if (Pace > 0) return Heading * Pace;
        if (Phase == MoveStep.Back) { this = default; turning = TurnSeconds; Phase = MoveStep.Back; return Vector2.Zero; }
        bool stopped = Phase == MoveStep.Stop;
        this = default;
        if (!stopped) { Heading = wanted; Phase = MoveStep.Start; }
        return Vector2.Zero;
    }
}
