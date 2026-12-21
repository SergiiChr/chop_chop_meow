using Godot;

namespace ChopChopMeow;

/// <summary>
/// The endpoints of a crossing, whether the walker is moving on from its landing, how far through it they are and how
/// much a hand landing carries them on (<see cref="CrossingMotion"/>), so every machine has their body where theirs does.
/// </summary>
internal readonly record struct CrossingRange(float StartX, float StartY, float EndX, float EndY, bool MovingOn,
    float Phase, float TravelOn) {
    private const float Longest = 3;

    internal CrossingRange(Vector2 start, Vector2 end, bool movingOn = false, float phase = 0, float travelOn = 0) :
        this(start.X, start.Y, end.X, end.Y, movingOn, phase, travelOn) { }

    /// <summary>The range of the crossing a walker is in the middle of.</summary>
    internal CrossingRange(SurfaceCrossing crossing, CrossingMotion motion) :
        this(crossing.Start, crossing.End, motion.MovingOn, motion.Phase, motion.TravelOn) { }

    internal Vector2 Start => new(StartX, StartY);
    internal Vector2 End => new(EndX, EndY);

    internal bool Valid => Start.IsFinite() && End.IsFinite() && Start.DistanceSquaredTo(End) is > 0 and <= Longest * Longest
        && Phase is >= 0 and <= 1 && TravelOn is >= 0 and <= 1;
}
