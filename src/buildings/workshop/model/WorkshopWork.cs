using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>The one assembly in a Workshop. A step at zero progress still needs its materials.</summary>
public sealed class WorkshopWork {
    public string Project { get; init; } = "";
    /// <summary>The player doing the work, or the negative worker id, as at the Pier. Zero while idle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Builder { get; set; }
    internal bool Worked;
    public int Step { get; set; }
    public float Progress { get; set; }
    /// <summary>The shelf cell the visible component came from, or null when the step moves none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? ComponentSlot { get; set; }
}
