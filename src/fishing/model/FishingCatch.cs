using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A fish already caught, with the point and time the rod began bringing it to hand.</summary>
public readonly record struct FishingCatch(string Rod, int Boat, FishingWater Water, float X, float Y, float StartedAt) {
    internal const float Seconds = 1.35f;
    [JsonIgnore] public Vector2 At => new(X, Y);
}
