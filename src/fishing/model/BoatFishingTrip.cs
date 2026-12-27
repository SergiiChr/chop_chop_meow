using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public enum BoatFishingPhase { Boarding, Outbound, Returning, Landing }

/// <summary>The assignment that keeps a worker aboard for the round trip, even if their work list changes offshore.</summary>
public sealed class BoatFishingTrip {
    public int BoatId { get; init; }
    public int PierId { get; init; }
    public int Berth { get; init; }
    public int LiftNetId { get; init; }
    public BoatFishingPhase Phase { get; set; }
    public float TargetX { get; init; }
    public float TargetY { get; init; }
    [JsonIgnore] public Vector2 Target => new(TargetX, TargetY);
    public float ShoreX { get; set; }
    public float ShoreY { get; set; }
    [JsonIgnore] public Vector2 Shore { get => new(ShoreX, ShoreY); set { ShoreX = value.X; ShoreY = value.Y; } }
    public float CrossingStarted { get; set; }
    public bool CrossesLeft { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FishNetHandling? FishNetHandling { get; set; }
    [JsonIgnore]
    internal BoatStep Step => Phase == BoatFishingPhase.Boarding ? BoatStep.Boarding
        : Phase == BoatFishingPhase.Landing ? BoatStep.Leaving : BoatStep.None;

    [JsonIgnore] internal BoatRoute? Route;
    [JsonIgnore] internal float RetryAt;
}
