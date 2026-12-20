using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>Where a school scatters from, where it regroups, and when it left.</summary>
public readonly record struct FishSchoolRelocation(float FromX, float FromY, float ToX, float ToY, float StartedAt) {
    internal FishSchoolRelocation(Vector2 from, Vector2 to, float startedAt) : this(from.X, from.Y, to.X, to.Y, startedAt) { }

    [JsonIgnore] public Vector2 From => new(FromX, FromY);
    [JsonIgnore] public Vector2 To => new(ToX, ToY);
    internal bool ScatteringAt(float time) => time < StartedAt + FishSchools.ScatterSeconds;
}
