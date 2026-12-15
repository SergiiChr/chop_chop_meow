using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>A laid pipe's shape, clockwise rotation from east in radians, and winter condition.</summary>
public readonly record struct PipeTile(float Rotation, PipeShape Shape) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Insulated { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public RepairWork? Repair { get; init; }
    [JsonIgnore] public bool Broken => Repair != null;
}
