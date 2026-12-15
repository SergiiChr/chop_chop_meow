using System;

namespace ChopChopMeow;

public enum SunExposure { Night, DirectSun, Shade, Sheltered }
public enum TemperatureExposure { Comfortable, Hot, Cold }
public enum TemperatureTrend { Steady, Warming, Cooling }
public enum TemperatureCollapseCause { None, Heat, Cold }

/// <summary>A player's temperature on a relative scale with zero at comfort, and their current exposure and trend.</summary>
public readonly record struct PlayerTemperature(double Level, SunExposure SunExposure, TemperatureExposure Exposure, TemperatureTrend Trend, TemperatureCollapseCause Collapse = TemperatureCollapseCause.None) {
    public const double ColdEnd = -1, Comfortable = 0, HotEnd = 1;
    /// <summary>Hours of uninterrupted peak summer sun to go from comfortable to the hot end of the gauge.</summary>
    public const float PeakHeatHours = 3;
    public bool Recovering => Collapse != TemperatureCollapseCause.None && Exposure == TemperatureExposure.Comfortable;

    internal static bool Valid(PlayerState player) =>
        player.Temperature is >= ColdEnd and <= HotEnd && Enum.IsDefined(player.SunExposure)
        && Enum.IsDefined(player.TemperatureExposure) && Enum.IsDefined(player.TemperatureTrend)
        && Enum.IsDefined(player.TemperatureCollapse) && double.IsFinite(player.UninterruptedTemperatureExposure)
        && double.IsFinite(player.TemperatureExposureAfterCollapse) && player.UninterruptedTemperatureExposure >= 0
        && player.TemperatureExposureAfterCollapse >= 0
        && (player.TemperatureCollapsed ? player.RespawnIn == 0 && player.UninterruptedTemperatureExposure == 0 : player.TemperatureExposureAfterCollapse == 0);

    /// <summary>The three hours centred on solar noon are peak heat. Lower sun warms the body more slowly.</summary>
    internal static double HeatRate(float sunlight, GameData data) {
        float peakHeight = MathF.Cos(MathF.PI * PeakHeatHours / (2 * 24 * data.Sunset));
        return Math.Clamp(sunlight / peakHeight, 0, 1);
    }

    internal static void Tick(PlayerState player, SunExposure sun, TemperatureExposure exposure, double exposureSeconds, GameData data) {
        double goal = exposure switch { TemperatureExposure.Hot => HotEnd, TemperatureExposure.Cold => ColdEnd, _ => Comfortable };
        double change = exposureSeconds / (PeakHeatHours * (double)data.HourSeconds);
        double remaining = goal - player.Temperature;
        player.SunExposure = sun;
        player.TemperatureExposure = exposure;
        player.TemperatureTrend = remaining > 0 ? TemperatureTrend.Warming : remaining < 0 ? TemperatureTrend.Cooling : TemperatureTrend.Steady;
        if (change >= Math.Abs(remaining)) player.Temperature = goal;
        else player.Temperature += Math.CopySign(change, remaining);
    }
}
