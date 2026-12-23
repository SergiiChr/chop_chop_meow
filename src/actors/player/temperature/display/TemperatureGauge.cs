using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A need's vial that fills from cold at the bottom to hot at the top.</summary>
public partial class TemperatureGauge : Vial {
    internal const int HeaderHeight = 22;
    private static readonly Color Hot = new("ef5548"), Cold = new("54addd"), Comfort = new("a7a8bc");
    private static readonly StyleBoxFlat TemperatureFrame = Round(Style.Line, Style.Rim);
    private readonly Vector2[] triangle = new Vector2[3];
    private (int Level, TemperatureTrend Trend, string Status)? shown;
    protected override StyleBoxFlat Frame => TemperatureFrame;

    public TemperatureGauge() {
        Name = "player_temperature";
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        Level = 50;
        Fill = Comfort;
    }

    internal void Refresh(PlayerTemperature reading) {
        int level = (int)Math.Round(50 * (1 + reading.Level));
        string status = reading.Trend switch {
            TemperatureTrend.Warming => "Warming",
            TemperatureTrend.Cooling => "Cooling",
            _ => reading.Level == PlayerTemperature.Comfortable ? "Comfortable" : "Steady"
        };
        var state = (level, reading.Trend, status);
        if (shown == state) return;
        if (shown?.Status != status) TooltipText = "Temperature\n" + status;
        shown = state;
        Level = level;
        float distance = Math.Abs(level - 50) / 50f;
        Fill = Comfort.Lerp(level < 50 ? Cold : Hot, distance);
        QueueRedraw();
    }

    public override GodotObject _MakeCustomTooltip(string forText) => new TemperatureTooltip(this);

    /// <summary>Keeps the tooltip current while the pointer stays over the gauge.</summary>
    private sealed partial class TemperatureTooltip : VBoxContainer {
        private readonly TemperatureGauge gauge;
        private readonly Label detail = Style.Text("", 16, Style.Rim);

        internal TemperatureTooltip(TemperatureGauge gauge) {
            this.gauge = gauge;
            TooltipTemplate.Fill(this, "Temperature", details: detail);
        }

        public override void _Ready() => UpdateText();
        public override void _Process(double delta) => UpdateText();

        private void UpdateText() {
            string status = gauge.shown?.Status ?? "";
            if (detail.Text == status) return;
            detail.Text = status;
            ResetSize();
        }
    }

    public override void _Draw() {
        base._Draw();
        DrawString(Style.Bold, new Vector2(0, -6), "°C", HorizontalAlignment.Center, Size.X, 14, Hot);
        DrawSnowflake(new Vector2(Size.X / 2, Size.Y + 16));
        if (shown?.Trend is not (TemperatureTrend.Warming or TemperatureTrend.Cooling)) return;

        bool warming = shown?.Trend == TemperatureTrend.Warming;
        float direction = warming ? -1 : 1, x = Size.X + 7, y = Size.Y / 2;
        triangle[0] = new Vector2(x - 4, y - direction * 3);
        triangle[1] = new Vector2(x + 4, y - direction * 3);
        triangle[2] = new Vector2(x, y + direction * 4);
        DrawColoredPolygon(triangle, warming ? Hot : Cold);
    }

    private void DrawSnowflake(Vector2 center) {
        for (int i = 0; i < 6; i++) {
            Vector2 ray = Vector2.Up.Rotated(i * MathF.Tau / 6);
            Vector2 fork = center + ray * 5;
            DrawLine(center, center + ray * 8, Style.Rim, 1.5f, true);
            DrawLine(fork, fork + ray.Rotated(1) * 3, Style.Rim, 1.5f, true);
            DrawLine(fork, fork + ray.Rotated(-1) * 3, Style.Rim, 1.5f, true);
        }
    }
}
