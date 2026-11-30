using System;
using System.Buffers.Binary;
using Godot;

namespace ChopChopMeow;

/// <summary>A short scorch and a different cut of the nettle groan on every torch burn.</summary>
internal sealed partial class CaveTorchAudio : Node {
    private static readonly float[] GroanOffsets = [.28f, 1.34f, 4.80f];
    private static readonly float[] GroanLevels = [-6, -2, -4];
    private AudioStreamPlayer scorch = null!, groan = null!;
    private float age;
    private int hits;

    public override void _Ready() {
        scorch = AddSound(Scorch(), -5);
        groan = AddSound(GD.Load<AudioStream>("res://assets/sounds/sting_groan.wav"), -6);
    }

    public void PlayHit() {
        age = 0;
        scorch.PitchScale = 1 + .055f * (hits % 3);
        scorch.Play();
        groan.VolumeDb = GroanLevels[hits % GroanLevels.Length];
        groan.Play(GroanOffsets[hits++ % GroanOffsets.Length]);
    }

    public override void _Process(double delta) {
        if (!groan.Playing) return;
        age += (float)delta;
        if (age >= .56f) groan.VolumeDb = GroanLevels[(hits - 1) % GroanLevels.Length] - 250 * (age - .56f);
        if (age >= .78f) groan.Stop();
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
