using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>One owl in flight, either tracking a rat or climbing away.</summary>
public sealed class Owl {
    public int Id { get; set; }
    public int TargetBurrow { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Height { get; set; }
    public float Heading { get; set; }
    public float Pitch { get; set; }

    [JsonIgnore] public Vector2 Pos => new(X, Y);
    [JsonIgnore] public bool Hunting => TargetBurrow != 0;
    [JsonIgnore] internal Vector3 FlightPosition { get => new(X, Height, Y); set { X = value.X; Height = value.Y; Y = value.Z; } }

    internal bool Valid() => Id > 0 && TargetBurrow >= 0 && FlightPosition.IsFinite()
        && float.IsFinite(Heading) && float.IsFinite(Pitch);
}
