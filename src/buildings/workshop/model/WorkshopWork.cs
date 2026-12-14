using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>The one assembly in a Workshop. A step at zero progress still needs its materials.</summary>
public sealed class WorkshopWork {
    public string Project { get; init; } = "";
    public int Step { get; set; }
    public float Progress { get; set; }
    /// <summary>The shelf cell the visible component came from, or null when the step moves none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? ComponentSlot { get; set; }
}
