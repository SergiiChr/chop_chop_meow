using System.Collections.Generic;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>Who a blast tore apart.</summary>
public enum BlastVictimKind { Player, Worker, Wolf }

/// <summary>One body a blast tore apart: where it stood, and for a player who it was.</summary>
public sealed class BlastVictim {
    public BlastVictimKind Kind { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>The player's id, or zero for a worker or a wolf.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Player { get; set; }
    [JsonIgnore] public Vector2 Pos => new(X, Y);
}

/// <summary>
/// An explosion that has just gone off, kept for a few seconds so every window can show it: where it was, whether rock
/// came down with it and who it tore apart.
/// </summary>
public sealed class Blast {
    public int Id { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>The height of the cave floor it went off on, or null on the surface.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float? CaveFloor { get; set; }
    /// <summary>The world time it went off at.</summary>
    public float Time { get; set; }
    /// <summary>Whether it brought down a section of the pass's rock.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Rock { get; set; }
    public List<BlastVictim> Victims { get; set; } = new();
    [JsonIgnore] public Vector2 Pos => new(X, Y);
}
