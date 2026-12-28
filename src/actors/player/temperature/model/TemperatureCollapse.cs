using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Exposure can knock out a player. Safe conditions let the same player return to comfort and wake.</summary>
public sealed class TemperatureCollapse {
    private readonly World world;
    private readonly SunShade shade;
    private const double HeatDeathHours = 1;
    // Tolerance for rounding at the end of an exposure split across float tick intervals.
    private const double EndTolerance = .0001;
    /// <summary>Fixture timings to exercise the cold sequence.</summary>
    internal (double CollapseHours, double DeathHours)? ColdTiming { get; set; }

    internal TemperatureCollapse(World world, SunShade shade) { this.world = world; this.shade = shade; }

    internal enum Change { None, Collapsed, Recovered, Died }

    internal Change Tick(PlayerState player, float dt) {
        var light = SkyLight.At(world.DayPhase, world.Data.Sunset);
        var sun = shade.At(player, light);
        var previous = player.TemperatureExposure;
        var exposure = ExposureAt(player, sun);
        double rate = exposure == TemperatureExposure.Hot ? PlayerTemperature.HeatRate(light.Height, world.Data) : 1;
        double exposedSeconds = dt * rate;
        PlayerTemperature.Tick(player, sun, exposure, exposedSeconds, world.Data);

        if (player.TemperatureCollapsed) {
            if (exposure == TemperatureExposure.Comfortable) {
                if (player.Temperature != PlayerTemperature.Comfortable) return Change.None;
                Clear(player);
                return Change.Recovered;
            }
            return AfterCollapse(player, dt);
        }

        var timing = TimingFor(exposure);
        if (previous != exposure || timing == null) player.UninterruptedTemperatureExposure = 0;
        if (timing is not { } limit || rate <= 0) return Change.None;
        double remaining = limit.CollapseHours * world.Data.HourSeconds - player.UninterruptedTemperatureExposure;
        if (remaining > exposedSeconds + EndTolerance) {
            player.UninterruptedTemperatureExposure += exposedSeconds;
            return Change.None;
        }
        if (player.Mauled || player.BoarHit.HasValue) return Change.None;
        player.UninterruptedTemperatureExposure = 0;
        player.TemperatureCollapse = exposure == TemperatureExposure.Hot ? TemperatureCollapseCause.Heat : TemperatureCollapseCause.Cold;
        double secondsAfterCollapse = dt - Math.Clamp(remaining / rate, 0, dt);
        return AfterCollapse(player, secondsAfterCollapse) == Change.Died ? Change.Died : Change.Collapsed;
    }

    private TemperatureExposure ExposureAt(PlayerState player, SunExposure sun) {
        var season = world.Season;
        bool coldCollapse = player.TemperatureCollapse == TemperatureCollapseCause.Cold;
        if (coldCollapse || season == Season.Winter && player.TemperatureCollapse == TemperatureCollapseCause.None) {
            bool warm = world.Find(player.Sheltered)?.Kind == ThingKind.Hut || player.CaveFloor == null && world.Protected(player.Pos);
            if (warm) return TemperatureExposure.Comfortable;
            if (coldCollapse || sun != SunExposure.Sheltered) return TemperatureExposure.Cold;
        }
        return season == Season.Summer && sun == SunExposure.DirectSun ? TemperatureExposure.Hot : TemperatureExposure.Comfortable;
    }

    /// <summary>Whether setting this player down here offers recovery under the current sun and fire.</summary>
    internal bool SafeOnGround(PlayerState player, Vector2 at) =>
        player.TemperatureCollapse == TemperatureCollapseCause.Cold ? world.Protected(at)
        : world.Season != Season.Summer || shade.AtGround(at, SkyLight.At(world.DayPhase, world.Data.Sunset)) != SunExposure.DirectSun;

    private (double CollapseHours, double DeathHours)? TimingFor(TemperatureExposure exposure) => exposure switch {
        TemperatureExposure.Hot => (PlayerTemperature.PeakHeatHours, HeatDeathHours),
        TemperatureExposure.Cold => ColdTiming,
        _ => null
    };

    private double? DeathHours(TemperatureCollapseCause cause) =>
        cause == TemperatureCollapseCause.Heat ? HeatDeathHours : ColdTiming?.DeathHours;

    /// <summary>The time this unconscious player has left in dangerous exposure.</summary>
    internal double ExposureSecondsLeft(PlayerState player) => DeathHours(player.TemperatureCollapse) is double limit
        ? Math.Max(0, limit * world.Data.HourSeconds - player.TemperatureExposureAfterCollapse)
        : double.PositiveInfinity;

    private Change AfterCollapse(PlayerState player, double seconds) {
        double? limit = DeathHours(player.TemperatureCollapse);
        if (limit == null) return Change.None;
        player.TemperatureExposureAfterCollapse += seconds;
        return player.TemperatureExposureAfterCollapse + EndTolerance >= limit * world.Data.HourSeconds ? Change.Died : Change.None;
    }

    internal static void Clear(PlayerState player) {
        player.TemperatureCollapse = TemperatureCollapseCause.None;
        player.UninterruptedTemperatureExposure = player.TemperatureExposureAfterCollapse = 0;
    }

    internal static bool Valid(PlayerState player) =>
        double.IsFinite(player.UninterruptedTemperatureExposure) && player.UninterruptedTemperatureExposure >= 0
        && double.IsFinite(player.TemperatureExposureAfterCollapse) && player.TemperatureExposureAfterCollapse >= 0
        && (player.TemperatureCollapsed ? player.RespawnIn == 0 && player.UninterruptedTemperatureExposure == 0 : player.TemperatureExposureAfterCollapse == 0);

    /// <summary>Moves a temperature-collapsed player during rescue, using the same exposure at the new position on the next world tick.</summary>
    public bool TryMove(int playerId, Vector2 at, int cabinId = 0, bool carried = false) {
        if (world.Remote || world.PlayerById(playerId) is not { TemperatureCollapsed: true, Health: > 0, Mauled: false, BoarHit: null, RespawnIn: 0, BoatId: 0, CaveFloor: null } player) return false;
        if (cabinId != 0) {
            if (world.Find(cabinId) is not { Kind: ThingKind.Hut, Locked: false } cabin || !world.Doorways.HasPlace(cabinId, player)) return false;
            at = world.Doorways.Doorstep(cabin);
            if (player.Sheltered != cabinId) player.CabinEntry = player.DoorQueued = ++world.S.DoorArrivals;
        } else if (!at.IsFinite() || !world.CanStand(at)) return false;

        int previousCabin = player.Sheltered;
        if (player.Pos == at && previousCabin == cabinId) return true;
        player.Pos = at;
        player.Sheltered = cabinId;
        if (!carried) player.Warp++;
        if (previousCabin != 0 && previousCabin != cabinId) world.Doorways.UnlockEmpty(previousCabin);
        return true;
    }
}
