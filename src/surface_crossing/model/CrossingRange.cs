using Godot;

namespace ChopChopMeow;

/// <summary>The endpoints of a crossing and whether the walker is moving on from its landing.</summary>
internal readonly record struct CrossingRange(float StartX, float StartY, float EndX, float EndY, bool MovingOn) {
    private const float Longest = 3;

    internal CrossingRange(Vector2 start, Vector2 end, bool movingOn = false) :
        this(start.X, start.Y, end.X, end.Y, movingOn) { }

    internal Vector2 Start => new(StartX, StartY);
    internal Vector2 End => new(EndX, EndY);

    internal bool Valid => Start.IsFinite() && End.IsFinite() && Start.DistanceSquaredTo(End) is > 0 and <= Longest * Longest;

    internal bool Near(Vector2 at, float tolerance) =>
        Geometry2D.GetClosestPointToSegment(at, Start, End).DistanceSquaredTo(at) <= tolerance * tolerance;
}
