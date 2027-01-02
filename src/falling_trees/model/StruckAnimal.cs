using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public enum StruckAnimalKind { Rat, Owl, Firebug, BadlandsDeer }

/// <summary>What falling trees have done to an animal that has no health of its own, for as long as it lives.</summary>
public sealed class StruckAnimal {
    public StruckAnimalKind Kind { get; set; }
    /// <summary>The burrow of a rat, the id of an owl or a firebug, or a deer's place in <see cref="BadlandsWildlife"/>.</summary>
    public int Animal { get; set; }
    /// <summary>The share of its full health it has left.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Health { get; set; } = 1;
    /// <summary>When it was last knocked down.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float DownAt { get; set; } = -Shove.KnockdownSeconds;
    /// <summary>How long it has lain on the ground and been off its route in all, which a deer is behind on that route.</summary>
    public float Lost { get; set; }

    /// <summary>How a Badlands deer that ran from a tree moves now, its offset from its place on its route, the way it faces and how far it has gone.</summary>
    public BoarMode Gait { get; set; }
    /// <summary>How far along its route it was as it left it, by that route's clock.</summary>
    public float LeftRouteAt { get; set; }
    public float AsideX { get; set; }
    public float AsideY { get; set; }
    public float Facing { get; set; }
    public float Walked { get; set; }
    [JsonIgnore] internal Vector2 Aside { get => new(AsideX, AsideY); set { AsideX = value.X; AsideY = value.Y; } }

    internal bool Down(float now) => now < DownAt + Shove.KnockdownSeconds;

    /// <summary>The time by which a deer that follows the clock has walked its route, standing still while it is down.</summary>
    internal float Clock(float now) => Gait != BoarMode.Roaming ? LeftRouteAt : Down(now) ? DownAt + Shove.KnockdownSeconds - Lost : now - Lost;

    /// <summary>A Badlands deer where it has got to, which is beside its route after running from a tree.</summary>
    internal BadlandsAnimal Place(float now) {
        var animal = BadlandsWildlife.At(Animal, Clock(now));
        return Gait == BoarMode.Roaming ? animal
            : animal with { Position = animal.Position + Aside, Heading = Vector2.FromAngle(Facing), Distance = Walked, Mode = Gait };
    }

    internal void LeaveRoute(float now, float facing) => (LeftRouteAt, Facing, Gait) = (Clock(now), facing, BoarMode.Recovering);

    internal void RejoinRoute(float now) => (Lost, Aside, Gait) = (now - LeftRouteAt, Vector2.Zero, BoarMode.Roaming);

    internal bool Sound => Enum.IsDefined(Kind) && Animal >= 0 && Health is > 0 and <= 1 && float.IsFinite(DownAt) && float.IsFinite(Lost) && Lost >= 0
        && Gait is BoarMode.Roaming or BoarMode.Recovering or BoarMode.Charging or BoarMode.Returning && float.IsFinite(LeftRouteAt) && Aside.IsFinite() && float.IsFinite(Facing) && float.IsFinite(Walked) && Walked >= 0
        && (Kind != StruckAnimalKind.BadlandsDeer || Animal < BadlandsWildlife.Count && !BadlandsWildlife.IsBoar(Animal));
}
