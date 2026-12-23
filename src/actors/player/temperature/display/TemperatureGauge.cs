using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The temperature marker rises toward hot and falls toward cold, with comfort in the middle.</summary>
public partial class TemperatureGauge : Control {
    private static readonly Color Hot = new("d78269"), Cold = new("80b7d5"), Comfort = new("ddd3b3");
    private (int Level, SunExposure SunExposure, TemperatureExposure Exposure, TemperatureTrend Trend)? shown;
    private string conditions = "";

    public TemperatureGauge() {
        Name = "player_temperature";
        CustomMinimumSize = new Vector2(31, 82);
        MouseFilter = MouseFilterEnum.Pass;
    }

    internal void Refresh(PlayerTemperature reading) {
        var state = ((int)Math.Round(reading.Level * 50), reading.SunExposure, reading.Exposure, reading.Trend);
        if (shown == state) return;
        bool changedText = shown is not { } previous || previous.SunExposure != state.SunExposure || previous.Exposure != state.Exposure || previous.Trend != state.Trend;
        shown = state;
        if (changedText) {
            string trend = reading.Trend switch { TemperatureTrend.Warming => "Warming", TemperatureTrend.Cooling => "Cooling", _ => "Steady" };
            string sun = reading.SunExposure switch { SunExposure.DirectSun => "Direct sun", SunExposure.Shade => "Shade", SunExposure.Sheltered => "Sheltered", _ => "Night" };
            string exposure = reading.Exposure switch { TemperatureExposure.Hot => "Hot exposure", TemperatureExposure.Cold => "Cold exposure", _ => "Comfortable exposure" };
            conditions = $"{trend}\n{sun} · {exposure}\nComfort is in the middle.";
            TooltipText = $"Temperature\n{conditions}";
        }
        QueueRedraw();
    }

    public override GodotObject _MakeCustomTooltip(string forText) => new ExposureTooltip(this);

    /// <summary>Keeps the text current even while the pointer remains over the gauge.</summary>
    private sealed partial class ExposureTooltip : VBoxContainer {
        private readonly TemperatureGauge gauge;
        private readonly Label detail = Style.Text("", 16, Style.Rim);

        internal ExposureTooltip(TemperatureGauge gauge) {
            this.gauge = gauge;
            TooltipTemplate.Fill(this, "Temperature", details: detail);
        }

        public override void _Ready() => UpdateText();
        public override void _Process(double delta) => UpdateText();

        private void UpdateText() {
            if (detail.Text == gauge.conditions) return;
            detail.Text = gauge.conditions;
            ResetSize();
        }
    }

    public override void _Draw() {
        const float x = 13, top = 5, middle = 28, bottom = 51;
        DrawLine(new Vector2(x, top), new Vector2(x, bottom), Style.Line, 13, true);
        DrawCircle(new Vector2(x, top), 6.5f, Style.Line, antialiased: true);
        DrawCircle(new Vector2(x, bottom), 6.5f, Style.Line, antialiased: true);
        DrawLine(new Vector2(x, top), new Vector2(x, middle), Hot, 7, true);
        DrawLine(new Vector2(x, middle), new Vector2(x, bottom), Cold, 7, true);
        DrawLine(new Vector2(x - 8, middle), new Vector2(x + 8, middle), Comfort, 2, true);
        float y = middle - ((shown?.Level ?? 0) / 50f) * (middle - top);
        DrawCircle(new Vector2(x, y), 5, Style.Ink, antialiased: true);
        DrawCircle(new Vector2(x, y), 3, Colors.White, antialiased: true);
        if (shown?.Trend is TemperatureTrend.Warming or TemperatureTrend.Cooling) {
            bool warming = shown?.Trend == TemperatureTrend.Warming;
            float direction = warming ? -1 : 1;
            var color = warming ? Hot : Cold;
            DrawLine(new Vector2(25, 28 + direction * 4), new Vector2(25, 28 - direction * 6), color, 2, true);
            DrawLine(new Vector2(21, 28), new Vector2(25, 28 + direction * 4), color, 2, true);
            DrawLine(new Vector2(29, 28), new Vector2(25, 28 + direction * 4), color, 2, true);
        }
        DrawLine(new Vector2(x, 65), new Vector2(x, 76), Style.Rim, 7, true);
        DrawCircle(new Vector2(x, 77), 5, Style.Rim, antialiased: true);
        DrawLine(new Vector2(x, 65), new Vector2(x, 76), Style.Ink, 3, true);
        DrawCircle(new Vector2(x, 77), 3, Style.Ink, antialiased: true);
    }
}
