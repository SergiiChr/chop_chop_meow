using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>A laid pipe's shape, clockwise rotation from east in radians, and insulation.</summary>
public readonly record struct PipeTile(float Rotation, PipeShape Shape) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Insulated { get; init; }
}
