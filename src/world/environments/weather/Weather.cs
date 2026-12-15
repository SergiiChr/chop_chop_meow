using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Precipitation and its reach at ground level.</summary>
public sealed class Weather(World world) {
    private const int RainChance = 10, LightChance = 70;
    private const float ExtinguishHours = .25f;

    /// <summary>How hard rain is falling in the open.</summary>
    public Precipitation Rain => Current().Kind;

    /// <summary>The rain that reaches the ground at this position.</summary>
    public Precipitation RainAt(Vector2 at, float? caveFloor = null) {
        var rain = Rain;
        return rain != Precipitation.None && IsExposed(at, caveFloor) ? rain : Precipitation.None;
    }

    /// <summary>The rain that reaches this thing on its own floor.</summary>
    public Precipitation RainAt(Thing thing) => RainAt(thing.Pos, thing.CaveFloor);

    /// <summary>The rain reaching the corners or center of a component's footprint in the thing's own coordinates.</summary>
    internal Precipitation RainAt(Thing thing, Rect2 footprint) {
        var rain = Rain;
        return rain != Precipitation.None && IsExposed(thing, footprint) ? rain : Precipitation.None;
    }

    internal float? HeavyRainStartedAt {
        get {
            var rain = Current();
            return rain.Kind == Precipitation.Heavy ? rain.Start : null;
        }
    }

    /// <summary>Times continuous heavy rain reaching the campfire, returning whether it can no longer burn.</summary>
    internal bool Douses(Thing fire, float before, float? rainStartedAt) {
        if (rainStartedAt is not float start || !IsExposed(fire)) { fire.RainDousesAt = 0; return false; }
        if (fire.RainDousesAt <= start) fire.RainDousesAt = Math.Max(start, before) + world.Data.HourSeconds * ExtinguishHours;
        return world.Time >= fire.RainDousesAt;
    }

    internal bool KeepsFireOut(Thing fire) => fire.RainDousesAt > 0 && world.Time >= fire.RainDousesAt
        && HeavyRainStartedAt is float start && fire.RainDousesAt > start && IsExposed(fire);

    private (Precipitation Kind, float Start) Current() {
        float now = world.Time;
        int day = world.Day;
        var (rain, start, end) = RainWindow(day);
        return now >= start && now < end ? (rain, start) : default;
    }

    /// <summary>The rain window for a day, with its start picked from the times that leave room for the full shower.</summary>
    internal (Precipitation Kind, float Start, float End) RainWindow(int day) {
        uint percentile = Roll(day, 0) % 100;
        if (percentile >= RainChance) return default;
        bool light = percentile < RainChance * LightChance / 100;
        float hours = (light ? 1 : 2) + 2 * Share(Roll(day, 0x2c9277b5u));
        float duration = hours * world.Data.HourSeconds;
        float start = (day - 1) * world.Data.DaySeconds + (world.Data.DaySeconds - duration) * Share(Roll(day, 0x94d049bbu));
        return (light ? Precipitation.Light : Precipitation.Heavy, start, start + duration);
    }

    private uint Roll(int day, uint draw) {
        // Mix the saved seed with the day independently, so loading or skipping time cannot reroll the weather.
        uint roll = unchecked((uint)world.S.WeatherSeed + (uint)day * 0x9e3779b9u + draw);
        roll = unchecked((roll ^ (roll >> 16)) * 0x7feb352du);
        roll = unchecked((roll ^ (roll >> 15)) * 0x846ca68bu);
        return roll ^ (roll >> 16);
    }

    private static float Share(uint roll) => (roll >> 8) / 16777216f;

    /// <summary>Whether rain can reach the ground at a world position. A cave floor and the surface above it are separate.</summary>
    public bool IsExposed(Vector2 at, float? caveFloor = null) {
        if (caveFloor.HasValue || world.Tunnel.HasRoofAt(at)) return false;
        foreach (var cabin in world.ThingsOf(ThingKind.Hut))
            if (CabinRoof.Covers(cabin, at)) return false;
        foreach (var tent in world.ThingsOf(ThingKind.Tent))
            if (Tent.Covers(tent, at)) return false;
        return true;
    }

    /// <summary>Whether rain can reach this thing's position on its own floor.</summary>
    public bool IsExposed(Thing thing) => IsExposed(thing.Pos, thing.CaveFloor);

    /// <summary>Whether the roof leaves any corner or the center of the component exposed.</summary>
    internal bool IsExposed(Thing thing, Rect2 footprint) {
        var start = footprint.Position;
        var end = footprint.End;
        return IsExposed(thing.ToWorld(start), thing.CaveFloor)
            || IsExposed(thing.ToWorld(new Vector2(start.X, end.Y)), thing.CaveFloor)
            || IsExposed(thing.ToWorld(new Vector2(end.X, start.Y)), thing.CaveFloor)
            || IsExposed(thing.ToWorld(end), thing.CaveFloor)
            || IsExposed(thing.ToWorld(footprint.GetCenter()), thing.CaveFloor);
    }
}
