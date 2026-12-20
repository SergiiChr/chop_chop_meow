using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A charge's fuse drawn along its panel, from its free end on the right to the charge on the left.
/// A spark eats along it as it burns and leaves it charred behind, so the cord still pale is the time that is left.
/// </summary>
public partial class FuseGauge : Control {
    private static readonly Texture2D Cord = GD.Load<Texture2D>("res://assets/ui/fuse_cord.png"), Spark = GD.Load<Texture2D>("res://assets/ui/fuse_spark.png");
    private static readonly Color Charred = new(.2f, .17f, .15f, .8f);
    private const float ChargeSize = 56, CordHeight = 16, SparkSize = 54, Margin = 8;
    /// <summary>Where the spark's bright middle lies in its picture, as shares of its width and height.</summary>
    private static readonly Vector2 SparkMiddle = new(.33f, .64f);

    private readonly Func<float> left;
    private float shown = -1;

    /// <param name="left">The share of the fuse still to burn, or 1 while it is not lit.</param>
    public FuseGauge(Func<float> left) {
        this.left = left;
        Name = "fuse_gauge";
        CustomMinimumSize = new Vector2(0, ChargeSize + 4);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>The share of the fuse drawn as still to burn.</summary>
    public float Left => shown;

    public override void _Process(double delta) {
        float now = Math.Clamp(left(), 0, 1);
        bool burning = now < 1;
        if (now != shown || burning) { shown = now; QueueRedraw(); }
    }

    public override void _Draw() {
        float middle = Size.Y / 2, from = ChargeSize - 8, to = Size.X - Margin - SparkSize / 2, burnt = Mathf.Lerp(from, to, Math.Max(0, shown));
        DrawCord(from, to, from, burnt, middle, Colors.White);
        DrawCord(from, to, burnt, to, middle, Charred);
        DrawTextureRect(Icons.Of(Explosives.Item), new Rect2(0, middle - ChargeSize / 2, ChargeSize, ChargeSize), false);
        if (shown is < 0 or >= 1) return;
        // The spark flickers with the seconds the fuse has burned, the game's own time.
        float burned = (1 - shown) * Explosives.FuseSeconds;
        float size = SparkSize * (.85f + .15f * MathF.Sin(burned * 31)), height = size * Spark.GetHeight() / Spark.GetWidth();
        DrawTextureRect(Spark, new Rect2(burnt - size * SparkMiddle.X, middle - height * SparkMiddle.Y, size, height), false);
    }

    /// <summary>
    /// Draws the stretch of cord between two places along the gauge, cut from the same place of its picture, so its
    /// twist stays put as it burns. The whole picture spans the whole cord, from <paramref name="start"/> to <paramref name="end"/>.
    /// </summary>
    private void DrawCord(float start, float end, float from, float to, float middle, Color tint) {
        if (to <= from) return;
        float scale = Cord.GetWidth() / (end - start);
        DrawTextureRectRegion(Cord, new Rect2(from, middle - CordHeight / 2, to - from, CordHeight),
            new Rect2((from - start) * scale, 0, (to - from) * scale, Cord.GetHeight()), tint);
    }
}
