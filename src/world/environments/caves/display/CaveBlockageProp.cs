using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The stones of the far cave deposit tumble across the passage as the player mines them.</summary>
public sealed class CaveBlockageProp : Prop {
    private const int Supports = 8;
    private static readonly int Pieces = CaveBlockage.Pieces.Length, Progressive = Pieces - Supports;
    private const float FallSeconds = 1.1f;
    // Local triplanar mapping keeps the rock grain attached even as the underside rolls into view.
    internal static readonly StandardMaterial3D Rock = RollingMaterial();
    private static StandardMaterial3D RollingMaterial() {
        var rock = (StandardMaterial3D)NatureShape.PlainRock.Duplicate();
        rock.Uv1Triplanar = true;
        rock.Uv1Scale *= .55f;
        rock.HeightmapEnabled = false;
        return rock;
    }

    private readonly MeshInstance3D[] stones = new MeshInstance3D[Pieces];
    private readonly Vector3[] seats = new Vector3[Pieces], landings = new Vector3[Pieces], axes = new Vector3[Pieces];
    private readonly Vector3[] sizes = new Vector3[Pieces];
    private readonly Quaternion[] turns = new Quaternion[Pieces];
    private readonly Vector3[][] points = new Vector3[Pieces][];
    private readonly float[] floors = new float[Pieces], falling = new float[Pieces], angles = new float[Pieces], impacts = new float[Pieces];
    private readonly int[] ranks = new int[Pieces];
    private readonly bool[] settled = new bool[Pieces];
    private int lastRemaining = -1;
    private float finalAge = -1;

    internal static readonly Aabb PickBox = new(new Vector3(-CaveBlockage.HalfWidth, 0, -CaveBlockage.HalfDepth),
        new Vector3(CaveBlockage.HalfWidth * 2, CaveBlockage.Height, CaveBlockage.HalfDepth * 2));

    public CaveBlockageProp() {
        var origin = CaveBlockage.At;
        var facing = CaveBlockage.Facing;
        float Floor(Vector3 local) {
            var at = ValleyCaves.Ground(origin + facing * local);
            return ValleyCaves.Map.Spot(at, origin.Y, out var spot) ? ValleyCaves.Map.FloorAt(at, spot) - origin.Y : 0;
        }
        for (int i = 0; i < Pieces; i++) {
            var piece = CaveBlockage.Pieces[i];
            int row = i / 3, column = i % 3;
            ranks[i] = i == Supports ? Progressive - 1 : (Pieces / 3 - 1 - row) * 3 + (column + row) % 3;
            var turn = new Vector3((Thing.Variation(i, 7) - .5f) * 32, Thing.Variation(i, 17) * 180,
                (Thing.Variation(i, 23) - .5f) * 30);
            seats[i] = piece.Seat;
            sizes[i] = new Vector3(1 + .18f * Thing.Variation(i, 11), .93f + .14f * Thing.Variation(i, 29), 1) * piece.Radius;
            turns[i] = Quaternion.FromEuler(turn * Mathf.Pi / 180);
            var mesh = NatureShape.RollingStone(i);
            stones[i] = ModelKit.Add(Body, mesh, Rock, seats[i], turn, sizes[i]);
            points[i] = mesh.GetFaces().Distinct().ToArray();
            floors[i] = Floor(seats[i]);
            float bottom = floors[i] + HeightOnFloor(i, stones[i].Basis);
            if (row == 0) {
                seats[i].Y = bottom;
                stones[i].Position = seats[i];
            }
            var landing = new Vector3(piece.Landing.X, 0, piece.Landing.Y);
            landings[i] = landing with { Y = Floor(landing) };
            var travel = (landing - seats[i]) with { Y = 0 };
            axes[i] = new Vector3(travel.Z, 0, -travel.X).Normalized();
            angles[i] = travel.Length() / piece.Radius;
            impacts[i] = MathF.Sqrt(2 * Math.Max(0, seats[i].Y - bottom) / 9.8f);
            falling[i] = float.NaN;
        }
        Hits = [new Hit(CaveBlockage.HalfWidth, 0, CaveBlockage.Height)];
    }

    /// <summary>The lowest point of the turned mesh touches the floor.</summary>
    private float HeightOnFloor(int i, Basis basis) {
        var up = basis.Transposed() * Vector3.Up;
        float height = 0;
        foreach (var p in points[i]) height = Math.Max(height, -up.Dot(p));
        return height;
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
            var turn = new Quaternion(axes[i], angles[i] * eased) * turns[i];
            var basis = new Basis(turn) * Basis.FromScale(sizes[i]);
            float floor = Mathf.Lerp(floors[i], landings[i].Y, eased) + HeightOnFloor(i, basis);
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
