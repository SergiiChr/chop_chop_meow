using System.Text.Json.Serialization;

namespace ChopChopMeow;

internal enum ExcavationStage { Approach, Advance, Working, WaitingForOutput }

// Keep the target key used by saves with an active mine order.
internal sealed record AutomatonExcavationOrder([property: JsonPropertyName("Mine")] int Site) {
    public ExcavationStage Stage { get; set; }
}
