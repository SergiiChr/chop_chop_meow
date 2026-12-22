using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public enum RatActivity { Sheltered, Searching, Eating, Returning, FedAtHome }

public sealed class Rat {
    public float X { get; set; }
    public float Y { get; set; }
    public float Heading { get; set; }
    public RatActivity Activity { get; set; }
    public float EatUntil { get; set; }
    public int FoodSource { get; set; }
    public float SearchAgainAt { get; set; }
    public int AvoidSource { get; set; }
    public float GiveUpAt { get; set; }

    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }
    [JsonIgnore] public bool AboveGround => Activity is RatActivity.Searching or RatActivity.Eating or RatActivity.Returning;
    [JsonIgnore] internal bool Fed => Activity is RatActivity.Eating or RatActivity.Returning or RatActivity.FedAtHome;

    internal bool Valid() => float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Heading)
        && Enum.IsDefined(Activity) && float.IsFinite(EatUntil) && float.IsFinite(SearchAgainAt)
        && float.IsFinite(GiveUpAt) && FoodSource >= 0 && AvoidSource >= 0;
}
