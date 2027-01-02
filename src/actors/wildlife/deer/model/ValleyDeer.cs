using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public enum DeerActivity { Entering, Foraging, Browsing, Returning, Leaving, Watching, Fleeing, Kick, KickFollowThrough, ChargeWarning, Charging, Recovering, Downed, Impaling, Toppled }

/// <summary>One valley deer's identity and current movement, shared with every player.</summary>
public sealed class ValleyDeer {
    internal const float FullHealth = 120;
    internal const int CarcassMeat = 4;
    public int Id { get; init; }
    public int Route { get; init; }
    public bool Antlers { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(X, Y); internal set => (X, Y) = (value.X, value.Y); }
    public float Heading { get; set; }
    public double Distance { get; set; }
    public DeerActivity Activity { get; set; }
    public int Bush { get; set; }
    public float GoalX { get; set; }
    public float GoalY { get; set; }
    [JsonIgnore] internal Vector2 Goal { get => new(GoalX, GoalY); set => (GoalX, GoalY) = (value.X, value.Y); }
    public float Arrived { get; set; }
    public float Until { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Health { get; set; } = FullHealth;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool DownedByWolf { get; set; }
    /// <summary>Whether a falling tree flattened it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Crushed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float MeatRemoved { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MeatDepletedDay { get; set; }
    [JsonIgnore] public int MeatLeft => Activity == DeerActivity.Downed ? CarcassMeat - (int)MeatRemoved : 0;

    internal bool Valid => DeerHabitat.ValidRoute(Route) && Id == Route + 1 && Enum.IsDefined(Activity) && Bush >= 0 &&
        float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Heading) && double.IsFinite(Distance) && Distance >= 0 &&
        float.IsFinite(GoalX) && float.IsFinite(GoalY) && float.IsFinite(Arrived) && Arrived >= 0 &&
        float.IsFinite(Until) && Until >= 0 && (Activity != DeerActivity.Browsing || Bush != 0) &&
        float.IsFinite(Health) && Health is >= 0 and <= FullHealth && (Health == 0) == (Activity == DeerActivity.Downed) &&
        MeatRemoved is >= 0 and <= CarcassMeat && MeatDepletedDay >= 0 && (MeatDepletedDay > 0) == (MeatRemoved == CarcassMeat) &&
        (Activity == DeerActivity.Downed || !DownedByWolf && !Crushed && MeatRemoved == 0) &&
        (Antlers || Activity is not (DeerActivity.ChargeWarning or DeerActivity.Charging or DeerActivity.Impaling));
}
