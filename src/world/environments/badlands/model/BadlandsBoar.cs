using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public enum BoarMode { Roaming, SeekingAcorns, Foraging, Bracing, Charging, Recovering, Reeling, Returning, Dead, SeekingCrop, Rooting, Toppled, Fleeing }

/// <summary>A Badlands boar's health and its place on or away from its roaming route.</summary>
public sealed class BadlandsBoar {
    public int Id { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Health { get; set; } = BadlandsBoars.FullHealth;
    public BoarMode Mode { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Facing { get; set; }
    public float Walked { get; set; }
    public double RouteDistance { get; set; }
    public float RoamSince { get; set; }
    public float EndsAt { get; set; }
    public int LeafSpotId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FarmId { get; set; }
    /// <summary>The chosen crop spot within the target farm, or null for the centre.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int? FarmSpot { get; set; }
    public float NextForageAt { get; set; }
    /// <summary>Whether a falling tree flattened it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Crushed { get; set; }

    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }
    [JsonIgnore] internal Vector2 Heading => Vector2.FromAngle(Facing);

    internal bool Valid() => BadlandsWildlife.IsBoar(Id) && Enum.IsDefined(Mode)
        && float.IsFinite(Health) && Health is >= 0 and <= BadlandsBoars.FullHealth && (Health == 0) == (Mode == BoarMode.Dead) && (!Crushed || Health == 0)
        && Pos.IsFinite() && BadlandsTerrain.Contains(Pos) && float.IsFinite(Facing)
        && float.IsFinite(Walked) && Walked >= 0 && double.IsFinite(RouteDistance) && RouteDistance >= 0
        && float.IsFinite(RoamSince) && RoamSince >= 0 && float.IsFinite(EndsAt) && EndsAt >= 0
        && float.IsFinite(NextForageAt) && NextForageAt >= 0
        && (Mode is BoarMode.SeekingAcorns or BoarMode.Foraging ? LeafSpotId > 0 : LeafSpotId == 0)
        && (Mode is BoarMode.SeekingCrop or BoarMode.Rooting ? FarmId > 0 && FarmSpot is null or >= 0 and < Farms.CropSpotCount
            : FarmId == 0 && FarmSpot == null);
}
