using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A school's departure, curve through the water, and new fishing spot.</summary>
public readonly record struct FishSchoolRelocation(float FromX, float FromY, float ToX, float ToY, float StartedAt, float? BendX = null, float? BendY = null) {
    private const float FormerSwimSeconds = 2.4f;
    private const float SwimPace = 3.1f, MinimumSwimSeconds = 4.5f;

    internal FishSchoolRelocation(Vector2 from, Vector2 bend, Vector2 to, float startedAt)
        : this(from.X, from.Y, to.X, to.Y, startedAt, bend.X, bend.Y) { }

    [JsonIgnore] public Vector2 From => new(FromX, FromY);
    [JsonIgnore] public Vector2 To => new(ToX, ToY);
    internal Vector2 Bend => BendX is float x && BendY is float y ? new(x, y) : From.Lerp(To, .5f);
    internal float SwimLength => From.DistanceTo(Bend) + Bend.DistanceTo(To);
    internal float SwimSeconds => BendX.HasValue ? Mathf.Max(MinimumSwimSeconds, SwimLength / SwimPace) : FormerSwimSeconds;
    internal bool SwimmingAt(float time) => time < StartedAt + SwimSeconds;

    /// <summary>A point along the quadratic curve used by the fish shadows.</summary>
    internal Vector2 Along(float progress) => From.Lerp(Bend, progress).Lerp(Bend.Lerp(To, progress), progress);
}
