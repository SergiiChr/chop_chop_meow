using System.Collections.Generic;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// An explosion that has just gone off, kept for a few seconds so every window can show it: where it was, which rocks
/// and deposits it broke and who it tore apart.
/// </summary>
public sealed class Blast {
    public int Id { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>The height of the cave floor it went off on, or null on the surface.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float? CaveFloor { get; set; }
    /// <summary>Whether the charge fired from its recess in the utility tunnel wall.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool InTunnelWall { get; set; }
    /// <summary>Whether a shotgun misfired at the holder's hands instead of a charge going off.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool FromShotgun { get; set; }
    /// <summary>The world time it went off at.</summary>
    public float Time { get; set; }
    public List<BlastVictim> Victims { get; set; } = new();
    public List<BlastRock> Rocks { get; set; } = new();
    [JsonIgnore] public Vector2 Pos => new(X, Y);
}
