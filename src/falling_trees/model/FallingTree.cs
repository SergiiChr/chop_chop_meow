using System.Collections.Generic;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A felled tree on its way down, from the last blow until it lies on the ground, shared with every window.</summary>
public sealed class FallingTree {
    /// <summary>The id of the tree, which its look and size go by.</summary>
    public int Id { get; set; }
    public int Stage { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>The way it falls, from the ground's x axis toward its y axis, in radians.</summary>
    public float Heading { get; set; }
    public float StartedAt { get; set; }
    /// <summary>The building it comes down on, or zero when nothing is in its way.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Building { get; set; }
    /// <summary>The lean at which it meets that building, in radians from upright.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Rests { get; set; }
    /// <summary>How far it swings aside as it rolls off that building.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Swing { get; set; }
    /// <summary>Whether whoever felled it yelled a warning, which those in its way run from.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Warned { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }

    /// <summary>Its motion, worked out again after a load, and the time it has been played to.</summary>
    internal FallingBody? Body;
    /// <summary>Who its crown has already struck, so each is hurt once.</summary>
    internal readonly HashSet<object> Struck = new();
    /// <summary>The same for the animals known by a number only.</summary>
    internal readonly HashSet<(StruckAnimalKind Kind, int Animal)> StruckAnimals = new();

    /// <summary>Who has run from it and waits for it to land.</summary>
    internal readonly HashSet<object> Ran = new();

    internal bool Valid(float now) => Id > 0 && Stage >= 0 && Pos.IsFinite() && float.IsFinite(Heading) && float.IsFinite(Rests)
        && float.IsFinite(Swing) && float.IsFinite(StartedAt) && StartedAt <= now && Building >= 0;
}
