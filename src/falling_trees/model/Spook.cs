using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Who runs from a falling tree, which decides what ground is open to them.</summary>
internal enum Runner { Person, Geologist, Wolf, Deer, Rat, BadlandsAnimal, Flier }

/// <summary>How a kind of animal runs once spooked.</summary>
/// <param name="Top">The pace it builds up to, in metres a second.</param>
/// <param name="Calm">The pace it has slowed down to when it goes back to what it does.</param>
/// <param name="Turn">How fast it turns, in radians a second.</param>
internal readonly record struct AnimalRun(Runner Runner, float Top, float Calm, float Turn);

/// <summary>
/// An animal running from a falling tree.
/// It sets off from the way it faced and the pace it had, turns as it gathers speed, runs on and slows down.
/// </summary>
internal sealed class Spook {
    /// <summary>How fast an animal gathers speed and slows down, in metres a second each second.</summary>
    private const float GathersSpeed = 9, SlowsDown = 5;
    /// <summary>The share of its pace an animal keeps while it faces away from where it wants to go.</summary>
    private const float TurningPace = .25f;

    /// <summary>The way out it has settled on, and until when it runs at full pace.</summary>
    internal Vector2 Way;
    internal float Until;
    internal float Heading, Pace;
    /// <summary>When it last ran, since a blow or a fall can hold it up on the way.</summary>
    internal float RanAt;

    /// <summary>Turns it toward its way out and changes its pace. False once it has calmed down.</summary>
    internal bool Advance(AnimalRun run, float now, float dt) {
        bool running = now < Until;
        float off = Mathf.AngleDifference(Heading, Way.Angle());
        Heading = Mathf.Wrap(Heading + Math.Clamp(off, -run.Turn * dt, run.Turn * dt), -MathF.PI, MathF.PI);
        float pace = running ? run.Top * Math.Max(TurningPace, MathF.Cos(off)) : run.Calm;
        Pace = Mathf.MoveToward(Pace, pace, (Pace < pace ? GathersSpeed : SlowsDown) * dt);
        return running || Pace > run.Calm;
    }
}
