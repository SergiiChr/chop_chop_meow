using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>A boat's bow points from world X toward world Z as its heading increases. A free boat has no pier.</summary>
public sealed class BoatState {
    internal const float OverturnSeconds = 4;

    public float Heading { get; set; }
    public float Speed { get; set; }
    public float TurnSpeed { get; set; }
    public int Thrust { get; set; }
    public int Helm { get; set; }
    public int PierId { get; set; }
    public int Berth { get; set; }
    /// <summary>The deployed net this boat's assigned worker will return for, if any.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FishingNet { get; set; }
    /// <summary>Seconds left to glide from the slip into this dock after the builder lets go.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float LaunchLeft { get; set; }
    /// <summary>Continuous seconds in dangerous water. It holds at the limit while the hull is upside down.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float RoughSeconds { get; set; }
    [JsonIgnore] public bool Overturned => RoughSeconds >= OverturnSeconds;
}
