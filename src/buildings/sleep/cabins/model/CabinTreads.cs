using System;
using Godot;

namespace ChopChopMeow;

/// <summary>How high a cabin's step and floor stand, measured from its door point, as <see cref="WorldModels"/> builds the cabin.</summary>
public static class CabinTreads {
    /// <summary>
    /// Where the treads of a cabin's step and then its floor begin, in from the door point, each this much higher than the
    /// last.
    /// </summary>
    public static ReadOnlySpan<float> StepEdges => new[] { .4f, .62f, .8f };
    public const float StepRise = .14f;
    /// <summary>A swinging boot rises onto a tread over this far ahead of its edge, so it clears the edge rather than snapping up at it.</summary>
    public const float StepClearance = .12f;
    /// <summary>Half the width of a cabin's step, which lies centred on its door point, and how far in from the door point the door itself is.</summary>
    public const float StepHalfWidth = .5f, DoorDepth = .925f;

    /// <summary>
    /// How high a cabin's step, or its floor past the door, stands over the ground at <paramref name="from"/>, a spot measured from
    /// the cabin's door point. A paw or boot in the air, <paramref name="lifted"/>, rises onto a tread ahead of its edge.
    /// </summary>
    public static float HeightAt(Vector2 from, bool lifted = false) {
        float depth = -from.Dot(Doorways.OutOfDoor);
        return Math.Abs(from.Dot(Doorways.AsideWay)) > StepHalfWidth && depth < DoorDepth ? 0 : StepGround(depth, StepEdges, StepRise, lifted ? StepClearance : 0);
    }

    /// <summary>How high steps rising <paramref name="rise"/> at each of <paramref name="edges"/>, depths along the way up, are at <paramref name="depth"/>.</summary>
    public static float StepGround(float depth, ReadOnlySpan<float> edges, float rise) => StepGround(depth, edges, rise, 0);

    /// <summary>The steps' height at <paramref name="depth"/>, rising onto each tread over <paramref name="ahead"/> before its edge.</summary>
    public static float StepGround(float depth, ReadOnlySpan<float> edges, float rise, float ahead) {
        float ground = 0;
        foreach (float edge in edges)
            ground += depth >= edge ? rise : ahead > 0 && depth > edge - ahead ? rise * Mathf.SmoothStep(0, 1, (depth - edge + ahead) / ahead) : 0;
        return ground;
    }
}
