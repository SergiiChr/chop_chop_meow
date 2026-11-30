using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A grounded rockfall whose loosened stones tumble and roll into different rests
/// beside the passage.</summary>
public sealed class CaveBlockageProp : Prop {
    private const int Pieces = 18, Supports = 8, Progressive = Pieces - Supports;
    private const float FallSeconds = 1.1f;
    private readonly MeshInstance3D[] stones = new MeshInstance3D[Pieces];
    private readonly Vector3[] seats = new Vector3[Pieces], landings = new Vector3[Pieces], axes = new Vector3[Pieces];
    private readonly Basis[] rests = new Basis[Pieces];
    private readonly Vector3[] sizes = new Vector3[Pieces];
    private readonly Quaternion[] turns = new Quaternion[Pieces], restingTurns = new Quaternion[Pieces];
    private readonly Aabb[] bounds = new Aabb[Pieces];
    private readonly float[] falling = new float[Pieces], angles = new float[Pieces], impacts = new float[Pieces];
    private readonly int[] ranks = new int[Pieces];
    private readonly bool[] settled = new bool[Pieces];
    private int lastRemaining = -1;
    private float finalAge = -1;

    internal static readonly Aabb PickBox = new(new Vector3(-CaveBlockage.HalfWidth, 0, -CaveBlockage.HalfDepth),
        new Vector3(CaveBlockage.HalfWidth * 2, CaveBlockage.Height, CaveBlockage.HalfDepth * 2));

    public CaveBlockageProp() {
        for (int i = 0; i < Pieces; i++) {
            int row = i / 3, column = i % 3;
            ranks[i] = i == Supports ? Progressive - 1 : (Pieces / 3 - 1 - row) * 3 + (column + row) % 3;
            float size = .92f + Thing.Variation(i, 11) * .16f;
            var scale = new Vector3(3.1f, 2.5f, 1.9f) * size;
            var turn = new Vector3((Thing.Variation(i, 7) - .5f) * 10,
                (Thing.Variation(i, 17) - .5f) * 24, (Thing.Variation(i, 23) - .5f) * 14);
            seats[i] = CaveBlockage.Seat(i);
            sizes[i] = scale;
            turns[i] = Quaternion.FromEuler(turn * Mathf.Pi / 180);
            restingTurns[i] = Quaternion.FromEuler(new Vector3(0, Thing.Variation(i, 41) * MathF.Tau, 0));
            stones[i] = ModelKit.Add(Body, NatureShape.Pebble(i % NatureShape.Variants, 0), NatureShape.PlainRock,
                seats[i], turn, scale);
            rests[i] = stones[i].Basis;
            bounds[i] = stones[i].Mesh!.GetAabb();
            var resting = new Transform3D(rests[i], Vector3.Zero) * bounds[i];
            if (row == 0) {
                seats[i].Y = -resting.Position.Y;
                stones[i].Position = seats[i];
            }
            float side = column == 0 ? -1 : column == 2 ? 1 : Thing.Variation(i, 29) < .5f ? -1 : 1;
            float along = i % 6 == 0 ? .9f + Thing.Variation(i, 37) * .25f
                : i % 6 == 3 ? -1.1f - Thing.Variation(i, 37) * .4f
                : (Thing.Variation(i, 37) - .5f) * 1.1f;
            landings[i] = new Vector3(side * (1.4f + Thing.Variation(i, 31) * .4f), 0, along);
            var travel = (landings[i] - seats[i]) with { Y = 0 };
            axes[i] = new Vector3(travel.Z, 0, -travel.X).Normalized();
            angles[i] = travel.Length() / (.65f * size);
            impacts[i] = MathF.Sqrt(2 * Math.Max(0, seats[i].Y + resting.Position.Y) / 9.8f);
            falling[i] = float.NaN;
        }
        Hits = [new Hit(CaveBlockage.HalfWidth, 0, CaveBlockage.Height)];
    }

    /// <summary>Each stone drops under gravity, rebounds on contact and rolls toward its own resting place.</summary>
    public void Pose(Thing thing, float dt, bool watched, float time) {
        if (thing.Remaining == 0) finalAge = Math.Max(time - thing.Progress, finalAge < 0 ? 0 : finalAge + dt);
        int loose = (CaveBlockage.Stone - thing.Remaining) * Progressive / CaveBlockage.Stone;
        int before = lastRemaining < 0 ? loose : (CaveBlockage.Stone - lastRemaining) * Progressive / CaveBlockage.Stone;
        for (int i = 0; i < Pieces; i++) {
            if (settled[i] || thing.Remaining > 0 && (i < Supports || ranks[i] >= loose)) continue;
            bool finalPiece = thing.Remaining == 0 && (i < Supports || ranks[i] == Progressive - 1);
            if (finalPiece) falling[i] = finalAge - (i < Supports ? i * .035f : 0);
            else if (float.IsNaN(falling[i])) {
                bool justFell = lastRemaining >= 0 && ranks[i] >= before;
                falling[i] = watched && justFell ? 0 : FallSeconds;
            }
            if (!finalPiece) falling[i] += dt;
            falling[i] = Math.Min(FallSeconds, falling[i]);
            float age = falling[i];
            if (age < 0) continue;
            float rollStart = impacts[i] * .55f;
            float way = Math.Clamp((age - rollStart) / (FallSeconds - rollStart), 0, 1);
            float eased = way * way * (3 - 2 * way);
            var rolling = new Quaternion(axes[i], angles[i] * eased) * turns[i];
            var turn = rolling.Slerp(restingTurns[i], Mathf.SmoothStep(.7f, 1, way));
            var basis = new Basis(turn) * Basis.FromScale(sizes[i]);
            float floor = -(new Transform3D(basis, Vector3.Zero) * bounds[i]).Position.Y;
            float reboundAge = age - impacts[i];
            float rebound = reboundAge is > 0 and < .27f
                ? MathF.Sin(reboundAge / .27f * MathF.PI) * Math.Min(.17f, impacts[i] * .18f) : 0;
            var at = seats[i].Lerp(landings[i], eased);
            at.Y = Math.Max(floor, seats[i].Y - 4.9f * age * age) + rebound;
            stones[i].Transform = new Transform3D(basis, at);
            settled[i] = age >= FallSeconds;
        }
        lastRemaining = thing.Remaining;
    }
}
