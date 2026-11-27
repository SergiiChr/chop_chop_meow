using System;
using System.Buffers.Binary;
using Godot;

namespace ChopChopMeow;

/// <summary>In the staged crawl, one hit a second flashes the health display and plays a scorch and a nettle groan.</summary>
internal sealed partial class CaveTorchReview : CanvasLayer {
    private const int Hit = 5;
    private static readonly float[] GroanOffsets = [.28f, 1.34f, 4.80f];
    private static readonly float[] GroanLevels = [-6, -2, -4];
    private DamageEdges edges = null!;
    private Label health = null!, loss = null!;
    private ProgressBar bar = null!;
    private AudioStreamPlayer scorch = null!, groan = null!;
    private float inCrawl, sinceHit = 1;
    private int remaining = 100, hits;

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
        loss = Style.Text($"Torch burn  −{Hit}% per second", 14, new Color("f5ab8d"));
        loss.Modulate = Colors.Transparent;
        values.AddChild(loss);
        scorch = AddSound(Scorch(), -5);
        groan = AddSound(GD.Load<AudioStream>("res://assets/sounds/sting_groan.wav"), -6);
    }

    public float Advance(float step, bool crawling) {
        sinceHit += step;
        if (!crawling) inCrawl = 0;
        else if (remaining > 0 && (inCrawl += step) >= 1) {
            inCrawl -= 1;
            remaining = Math.Max(0, remaining - Hit);
            health.Text = $"Health  {remaining}%";
            bar.Value = remaining;
            loss.Modulate = Colors.White;
            edges.Strength = .75f;
            sinceHit = 0;
            scorch.PitchScale = 1 + .055f * (hits % 3);
            scorch.Play();
            groan.VolumeDb = GroanLevels[hits % GroanLevels.Length];
            groan.Play(GroanOffsets[hits++ % GroanOffsets.Length]);
        }
        if (groan.Playing && sinceHit >= .56f)
            groan.VolumeDb = GroanLevels[(hits - 1) % GroanLevels.Length] - 250 * (sinceHit - .56f);
        if (groan.Playing && sinceHit >= .78f) groan.Stop();
        return 1 - Mathf.SmoothStep(.03f, .33f, sinceHit);
    }

    public void StopAudio() {
        scorch.Stop();
        groan.Stop();
        scorch.Stream = null;
        groan.Stream = null;
    }

    private AudioStreamPlayer AddSound(AudioStream stream, float level) {
        var player = new AudioStreamPlayer { Stream = stream, VolumeDb = level };
        AddChild(player);
        return player;
    }

    // A short, band-limited hiss with little crackles rather than a second voice.
    private static AudioStreamWav Scorch() {
        const int rate = 24000, samples = rate / 3;
        var pcm = new byte[samples * 2];
        var random = new Random(175);
        float lower = 0, upper = 0;
        for (int i = 0; i < samples; i++) {
            float noise = random.NextSingle() * 2 - 1;
            lower = Mathf.Lerp(lower, noise, .11f);
            upper = Mathf.Lerp(upper, noise, .74f);
            float t = (float)i / rate;
            float envelope = Mathf.SmoothStep(0, .024f, t) * (1 - Mathf.SmoothStep(.04f, .33f, t));
            float crackle = .68f + .21f * Mathf.Sin(t * 360) + .11f * Mathf.Cos(t * 249);
            short sample = (short)((upper - lower) * envelope * crackle * 13400);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(2 * i, 2), sample);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = pcm };
    }
}
