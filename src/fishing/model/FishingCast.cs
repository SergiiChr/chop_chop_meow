using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public enum FishingStage { OpenWater, Waiting, Bite, Fighting }

/// <summary>The bobber and next timed change, shared by the server with every player who can see the cast.</summary>
public readonly record struct FishingCast(string Rod, FishingWater Water, FishingAccess Access, int Boat, FishingStage Stage,
    float X, float Y, float Until, bool Large) {
    [JsonIgnore] public Vector2 At => new(X, Y);
}
