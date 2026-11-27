using System;
using Godot;

namespace ChopChopMeow;

/// <summary>In the staged crawl, one hit a second flashes the health display and plays a scorch and a nettle groan.</summary>
internal sealed partial class CaveTorchReview : CanvasLayer {
    private DamageEdges edges = null!;
    private Label health = null!, loss = null!;
    private ProgressBar bar = null!;
    private readonly CaveTorchAudio audio = new();
    private CaveTorchHeat heat;
    private float sinceHit = 1;
    private int remaining = 100;

    public override void _Ready() {
        edges = new DamageEdges();
        edges.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(edges);
        var plate = new PanelContainer { OffsetLeft = 34, OffsetTop = 32 };
        plate.AddThemeStyleboxOverride("panel", Style.Plate);
        AddChild(plate);
        var values = new VBoxContainer { CustomMinimumSize = new Vector2(188, 0) };
        values.AddThemeConstantOverride("separation", 5);
        plate.AddChild(values);
        health = Style.Heading("Health  100%", 20);
        values.AddChild(health);
        bar = new ProgressBar { Value = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(188, 9) };
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Style.SlotFill });
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Style.Brick });
        values.AddChild(bar);
        loss = Style.Text($"Torch burn  −{CaveTorchHeat.Hit}% per second", 14, new Color("f5ab8d"));
        loss.Modulate = Colors.Transparent;
        values.AddChild(loss);
        AddChild(audio);
    }

    public float Advance(float step, bool crawling) {
        sinceHit += step;
        if (heat.Tick(step, crawling) && remaining > 0) {
            remaining = Math.Max(0, remaining - CaveTorchHeat.Hit);
            health.Text = $"Health  {remaining}%";
            bar.Value = remaining;
            loss.Modulate = Colors.White;
            edges.Strength = .75f;
            sinceHit = 0;
            audio.PlayHit();
        }
        return 1 - Mathf.SmoothStep(.03f, .33f, sinceHit);
    }

    public void StopAudio() => audio.StopAudio();
}
