using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>One ferry: where it lands, what it is doing and how far out it is.</summary>
public sealed class FerryState {
    /// <summary>Where it lands: a finished Pier's id, or <see cref="Ferries.Shore"/> off the open shore.</summary>
    public int Id { get; set; }
    public FerryLeg Leg { get; set; }
    /// <summary>Metres out from where it lands, along its lane.</summary>
    public float Out { get; set; }
    /// <summary>
    /// Seconds: while away, until it sails back in with those it took to Town and zero while it waits for a call;
    /// while inbound, since it entered its lane; while landed, since it landed; while outbound, since it cast off.
    /// </summary>
    public float Timer { get; set; }
    /// <summary>When on <see cref="Timer"/> the next one may start on or off the landed ferry.</summary>
    public float NextMove { get; set; }
    /// <summary>The point of the shore its landing is anchored at, its Pier's own or the one it stops off, and the way the shore faces there.</summary>
    public float X { get; set; }
    public float Y { get; set; }
    public float Rotation { get; set; }
    [JsonIgnore] internal Vector2 Anchor { get => new(X, Y); set { X = value.X; Y = value.Y; } }
}
