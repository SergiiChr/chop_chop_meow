using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>Hoofprints laid beside the bush when a deer takes berries.</summary>
public readonly record struct DeerHoofprints(int Bush, float X, float Y, float Heading, float BrowsedAt) {
    [JsonIgnore] public Vector2 Pos => new(X, Y);
    internal bool Valid => Bush > 0 && float.IsFinite(X) && float.IsFinite(Y) &&
        float.IsFinite(Heading) && float.IsFinite(BrowsedAt) && BrowsedAt >= 0;

    internal float Expires(float daySeconds) => (Mathf.Floor(BrowsedAt / daySeconds) + 1.25f) * daySeconds;
}
