using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A successful throw or collection, timed on the server for all windows.</summary>
public readonly record struct FishNetHandling(int NetId, int BoatId, float X, float Y, float StartedAt, bool Collecting, int Caught) {
    internal const float LandsAt = .98f;
    internal const float EndsCollectionAt = 1.60f;
    [JsonIgnore] internal Vector2 Position => new(X, Y);
    internal float Age(float time) => Mathf.Max(0, time - StartedAt);
    internal bool IsActive(float time) => Age(time) < (Collecting ? EndsCollectionAt : LandsAt);
    internal bool IsActive(PlayerState player, float time) => player.BoatId == BoatId &&
        player.BoatStep == BoatStep.None && player.RespawnIn <= 0 && !player.Mauled &&
        IsActive(time);
}
