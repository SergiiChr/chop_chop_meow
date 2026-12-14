using System;

namespace ChopChopMeow;

public enum SunExposure { Night, DirectSun, Shade, Sheltered }
public enum TemperatureExposure { Comfortable, Hot, Cold }
public enum TemperatureTrend { Steady, Warming, Cooling }

/// <summary>A player's temperature on a relative scale with zero at comfort, and their current exposure and trend.</summary>
public readonly record struct PlayerTemperature(double Level, SunExposure SunExposure, TemperatureExposure Exposure, TemperatureTrend Trend) {
    public const double ColdEnd = -1, Comfortable = 0, HotEnd = 1;
    /// <summary>Hours of uninterrupted peak summer sun to go from comfortable to the hot end of the gauge.</summary>
    public const float PeakHeatHours = 3;

    internal static bool Valid(PlayerState player) =>
        player.Temperature is >= ColdEnd and <= HotEnd && Enum.IsDefined(player.SunExposure)
        && Enum.IsDefined(player.TemperatureExposure) && Enum.IsDefined(player.TemperatureTrend);

    internal static void Tick(PlayerState player, Season season, SunExposure sun, float sunlight, GameData data, float dt) {
        var exposure = season switch {
            Season.Summer when sun == SunExposure.DirectSun => TemperatureExposure.Hot,
            Season.Winter when sun != SunExposure.Sheltered => TemperatureExposure.Cold,
            _ => TemperatureExposure.Comfortable
        };
        double goal = exposure switch { TemperatureExposure.Hot => HotEnd, TemperatureExposure.Cold => ColdEnd, _ => Comfortable };
        double change = dt / (PeakHeatHours * (double)data.HourSeconds);
        if (exposure == TemperatureExposure.Hot) {
            // The three hours centred on solar noon are peak heat. Lower sun warms the body more slowly.
            float peakHeight = MathF.Cos(MathF.PI * PeakHeatHours / (2 * 24 * data.Sunset));
            change *= Math.Clamp(sunlight / peakHeight, 0, 1);
        }
        double remaining = goal - player.Temperature;
        player.SunExposure = sun;
        player.TemperatureExposure = exposure;
        player.TemperatureTrend = remaining > 0 ? TemperatureTrend.Warming : remaining < 0 ? TemperatureTrend.Cooling : TemperatureTrend.Steady;
        if (change >= Math.Abs(remaining)) player.Temperature = goal;
        else player.Temperature += Math.CopySign(change, remaining);
    }
}
