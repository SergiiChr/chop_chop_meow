using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A grounded wall of separate stones whose upper pieces loosen before its supporting boulders roll aside.</summary>
public sealed class CaveBlockageProp : Prop {
    private const int Pieces = 18, Supports = 8, Progressive = Pieces - Supports;
    private const float FallSeconds = .85f;
    private readonly MeshInstance3D[] stones = new MeshInstance3D[Pieces];
    private readonly Vector3[] seats = new Vector3[Pieces];
    private readonly Vector3[] landings = new Vector3[Pieces];
    private readonly Vector3[] turns = new Vector3[Pieces];
    private readonly float[] falling = new float[Pieces];
    private readonly bool[] settled = new bool[Pieces];
    private int lastRemaining = -1;
    private float finalAge = -1;

    public CaveBlockageProp() {
        for (int i = 0; i < Pieces; i++) {
            int row = i / 3, column = i % 3;
            seats[i] = new Vector3((column - 1) * .54f + (Thing.Variation(i, 13) - .5f) * .2f,
                .45f + row * .36f + Thing.Variation(i, 17) * .12f, Thing.Variation(i, 19) * .35f);
            turns[i] = new Vector3(i * 7 % 17, i * 47, i * 5 % 13);
            stones[i] = ModelKit.Add(Body, NatureShape.Pebble(i % NatureShape.Variants, 0), NatureShape.PlainRock,
                seats[i], turns[i], new Vector3(3.7f, 3.3f, 3.3f));
            if (row == 0) {
                seats[i].Y -= (stones[i].Transform * stones[i].Mesh!.GetAabb()).Position.Y;
                stones[i].Position = seats[i];
            }
            float side = i % 2 == 0 ? 1 : -1;
            var settled = new Transform3D(Basis.FromEuler((turns[i] + new Vector3(52, 31, side * 76)) * Mathf.Pi / 180)
                .Scaled(new Vector3(3.7f, 3.3f, 3.3f) * .4f), Vector3.Zero) * stones[i].Mesh!.GetAabb();
            landings[i] = new Vector3(side * (1.35f + i % 3 * .12f), -settled.Position.Y + i % 3 * .04f,
                (i / 3 % 3) * .32f);
            falling[i] = float.NaN;
        }
        Hits = [new Hit(1.05f, 0, 2.7f)];
    }

    /// <summary>Drops chips from the upper face, then tips the supporting boulders onto the passage's edges.</summary>
    public void Pose(Thing thing, float dt, bool watched, float time) {
        if (thing.Remaining == 0)
            finalAge = Math.Max(time - thing.Progress, finalAge < 0 ? 0 : finalAge + dt);
        int loose = (CaveBlockage.Stone - thing.Remaining) * Progressive / CaveBlockage.Stone;
        int before = lastRemaining < 0 ? loose : (CaveBlockage.Stone - lastRemaining) * Progressive / CaveBlockage.Stone;
        for (int i = 0; i < Pieces; i++) {
            if (settled[i] || thing.Remaining > 0 && (i < Supports || i - Supports >= loose)) continue;
            bool finalPiece = thing.Remaining == 0 && (i < Supports || i == Pieces - 1);
            if (finalPiece) falling[i] = finalAge - (i < Supports ? i * .055f : 0);
            else if (float.IsNaN(falling[i])) {
                bool justFell = lastRemaining >= 0 && (i < Supports || i - Supports >= before);
                falling[i] = watched && justFell ? -(i < Supports ? i * .055f : 0) : FallSeconds;
            }
            if (!finalPiece) falling[i] += dt;
            falling[i] = Math.Min(FallSeconds, falling[i]);
            float age = falling[i];
            if (age < 0) continue;
            float way = Math.Clamp(age / FallSeconds, 0, 1);
            float ease = way * way * (3 - 2 * way);
            float side = i % 2 == 0 ? 1 : -1;
            var landed = landings[i];
            var at = seats[i].Lerp(landed, ease);
            at.Y = Math.Max(landed.Y, seats[i].Y - 4.9f * age * age);
            stones[i].Position = at;
            stones[i].RotationDegrees = turns[i] + new Vector3(way * 52, way * 31, side * way * 76);
            stones[i].Scale = new Vector3(3.7f, 3.3f, 3.3f) * Mathf.Lerp(1, .4f, ease);
            settled[i] = age >= FallSeconds;
        }
        lastRemaining = thing.Remaining;
    }
}
