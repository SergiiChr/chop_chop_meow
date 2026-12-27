using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A Nettle fish net left at a sea school, which holds a full catch from <see cref="ReadyAt"/>.</summary>
public readonly record struct FishNet(int Id, float X, float Y, float ReadyAt) {
    [JsonIgnore] public Vector2 Position => new(X, Y);
}
