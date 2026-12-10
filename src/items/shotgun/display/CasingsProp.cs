using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Spent shotgun shell casings lying on the ground where a reload threw them, up to six shown.
/// New ones fly out of the opened breech one after the other, tumbling end over end, and land on the heap.
/// </summary>
public sealed class CasingsProp : Prop {
    private const int Most = 6;
    /// <summary>How high over a straight line a casing is thrown, the turns it tumbles on the way, and the seconds the next leaves after it.</summary>
    private const float Toss = .28f, Tumbles = 2.5f, Apart = .05f;
    private readonly Node3D[] casings = new Node3D[Most];
    private readonly Transform3D[] rest = new Transform3D[Most];
    // Where each casing in the air came from, in the world, and the seconds it has flown: below zero while it waits its turn.
    private readonly Vector3[] from = new Vector3[Most];
    private readonly float[] flown = new float[Most];

    public CasingsProp(int id) {
        for (int i = 0; i < Most; i++) {
            var casing = casings[i] = ShotgunShape.Shell(false);
            // Each lies on its side where it rolled to, turned its own way.
            float turn = Thing.Variation(id, i) * Mathf.Tau, off = .03f + .05f * (i / 2) + .03f * Thing.Variation(id, i + 7);
            casing.Basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Back, MathF.PI / 2);
            casing.Position = new Vector3(MathF.Cos(turn * 1.7f + i * 2.4f) * off, ShotgunShape.ShellRadius * 1.14f, MathF.Sin(turn * 1.7f + i * 2.4f) * off);
            rest[i] = casing.Transform;
            flown[i] = Shotguns.CasingsFall;
            Body.AddChild(casing);
        }
    }

    /// <summary>How many casings the heap was last shown with.</summary>
    public int Count { get; private set; }
    /// <summary>Whether a casing is still in the air.</summary>
    public bool Flying { get; private set; }

    /// <summary>Shows as many casings as lie in the heap.</summary>
    public void Show(int count) {
        Count = count;
        for (int i = 0; i < Most; i++) casings[i].Visible = i < count;
    }

    /// <summary>Throws the heap's newest <paramref name="fresh"/> casings out of an opened breech at a spot in the world.</summary>
    public void Eject(int fresh, Vector3 breech) {
        int shown = Math.Min(Count, Most);
        for (int n = 0; n < Math.Min(fresh, shown); n++) {
            int i = shown - 1 - n;
            (from[i], flown[i]) = (breech, -n * Apart);
            // It stays in its barrel until its turn.
            casings[i].Visible = n == 0;
        }
        Flying = fresh > 0 && shown > 0;
    }

    /// <summary>Moves the casings in the air on: an arc from the breech to where each comes to lie.</summary>
    public void Fly(float dt) {
        Flying = false;
        for (int i = 0; i < Most; i++) {
            if (flown[i] >= Shotguns.CasingsFall) continue;
            flown[i] += dt;
            var lies = Body.GlobalTransform * rest[i];
            if (flown[i] >= Shotguns.CasingsFall) { casings[i].GlobalTransform = lies; continue; }
            Flying = true;
            if (flown[i] < 0) continue;
            float share = flown[i] / Shotguns.CasingsFall;
            casings[i].Visible = i < Count;
            casings[i].GlobalTransform = new Transform3D(lies.Basis * new Basis(Vector3.Right, Mathf.Tau * Tumbles * share),
                from[i].Lerp(lies.Origin, share) + Vector3.Up * (Toss * 4 * share * (1 - share)));
        }
    }
}
