using System.Text.Json.Serialization;

namespace ChopChopMeow;

internal enum SawmillMotion { Idle, Feeding, Sawing }

/// <summary>The fitted engine, supported Log, powered cut and current operator that the host saves and sends to each window.</summary>
internal sealed class SawmillState {
    public SteamEngineSlot Engine { get; init; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LogWood { get; set; }
    [JsonIgnore] internal int Planks => LogWood == 0 ? 0 : HandheldSaw.Yield(LogWood);
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Fed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Sawed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float KickbackLeft { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Wetness { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public SawmillMotion Motion { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Operator { get; set; }
    [JsonIgnore] internal Worker? AtHandle { get; set; }
}
