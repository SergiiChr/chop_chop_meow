using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Spent shotgun shell casings lying on the ground where a reload dropped them, up to six shown.</summary>
public sealed class CasingsProp : LooseProp {
    private const int Most = 6;
    private readonly Node3D[] casings = new Node3D[Most];

    public CasingsProp(int id) {
        for (int i = 0; i < Most; i++) {
            var casing = casings[i] = ShotgunShape.Shell(false);
            // Each lies on its side where it rolled to, turned its own way.
            float turn = Thing.Variation(id, i) * Mathf.Tau, off = .03f + .05f * (i / 2) + .03f * Thing.Variation(id, i + 7);
            casing.Basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Back, MathF.PI / 2);
            casing.Position = new Vector3(MathF.Cos(turn * 1.7f + i * 2.4f) * off, ShotgunShape.ShellRadius * 1.14f, MathF.Sin(turn * 1.7f + i * 2.4f) * off);
            Body.AddChild(casing);
        }
    }

    /// <summary>How many casings the heap was last shown with.</summary>
    public int Count { get; private set; }

    /// <summary>Shows as many casings as lie in the heap.</summary>
    public void Show(int count) {
        Count = count;
        for (int i = 0; i < Most; i++) casings[i].Visible = i < count;
    }
}
