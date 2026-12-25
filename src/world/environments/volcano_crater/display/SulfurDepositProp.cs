using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Yellow crusts spread over an inner wall and its foot. The exposed rock stays when they are gathered.</summary>
internal sealed class SulfurDepositProp : Prop {
    internal static readonly StandardMaterial3D Sulfur = Vertex(Surface.Flat, .78f);
    internal static Mesh Piece => Crust(0);
    private readonly Node3D[] crusts = new Node3D[SulfurDeposit.Stock];
    private readonly Vector3[] crustCenters = new Vector3[SulfurDeposit.Stock];
    internal ReadOnlySpan<Vector3> CrustCenters => crustCenters;

    internal SulfurDepositProp(Thing deposit) {
        var upSlope = VolcanoCrater.Center.DirectionTo(deposit.Pos);
        var acrossSlope = upSlope.Orthogonal();
        float floor = VolcanoCrater.FloorAt(deposit.Pos) ?? Ground(deposit.Pos);
        for (int i = 0; i < crusts.Length; i++) {
            int row = i / 4, column = i % 4;
            float spread = (column - 1.5f) * (.75f - row * .08f) + Jitter(i) * .42f;
            float climb = row * .92f + MathF.Abs(spread) * .2f + Jitter(i + 12) * .46f;
            var at = deposit.Pos + upSlope * climb + acrossSlope * spread;
            var position = WorldView.To3(at - deposit.Pos, Ground(at) - floor);
            var normal = new Vector3(Ground(at - Vector2.Right * .16f) - Ground(at + Vector2.Right * .16f), .32f,
                Ground(at - Vector2.Down * .16f) - Ground(at + Vector2.Down * .16f)).Normalized();
            var rotation = new Basis(new Quaternion(Vector3.Up, normal)) * new Basis(Vector3.Up, Jitter(i + 24) * Mathf.Tau);
            float size = 1.15f + .64f * Jitter(i + 36);
            var crust = Pivot(Body, position);
            Add(crust, MineralLayer(at, i), Sulfur, Vector3.Zero);
            var lumps = Add(crust, Crust(i % 3), Sulfur, Vector3.Zero);
            lumps.Basis = rotation.ScaledLocal(new Vector3(size * 1.22f, .54f, size));
            crusts[i] = crust;
            crustCenters[i] = position + normal * .085f;
        }

        float Jitter(int salt) => Thing.Variation(deposit.Id, salt + 1) - .5f;
    }

    private static Mesh Crust(int variant) => NatureShape.Loose(SulfurDeposit.Item, new Color(SulfurDeposit.Color), new Color("cc9c2b"), variant);

    /// <summary>A ragged mineral coating that follows the slope underneath each removable cluster.</summary>
    private static Mesh MineralLayer(Vector2 at, int piece) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        const int sides = 13;
        var center = Vector3.Up * .16f;
        var gold = new Color("e5b72e");
        var ochre = new Color("a87424");
        for (int i = 0; i < sides; i++) {
            int next = (i + 1) % sides;
            var a = Point(i, .42f);
            var b = Point(next, .42f);
            var c = Point(next, .78f);
            var d = Point(i, .78f);
            Triangle(center, a, b, gold);
            Triangle(a, d, c, gold.Lerp(ochre, Thing.Variation(piece, i)));
            Triangle(a, c, b, gold.Lerp(ochre, Thing.Variation(piece, i + sides)));
        }
        return mesh.Commit();

        Vector3 Point(int index, float radius) {
            var offset = Vector2.FromAngle(Mathf.Tau * index / sides) * radius * (.75f + .6f * Thing.Variation(piece, index + 30));
            return WorldView.To3(offset, Ground(at + offset) - Ground(at) + .08f);
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color) {
            mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.SetColor(color);
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
    }

    /// <summary>The same triangles as the rendered metre grid under the crusts.</summary>
    private static float Ground(Vector2 at) {
        int x = Mathf.FloorToInt(at.X), z = Mathf.FloorToInt(at.Y);
        float u = at.X - x, v = at.Y - z;
        float a = ValleyGround.Sample(x, z), d = ValleyGround.Sample(x + 1, z + 1);
        return u >= v
            ? a * (1 - u) + ValleyGround.Sample(x + 1, z) * (u - v) + d * v
            : a * (1 - v) + ValleyGround.Sample(x, z + 1) * (v - u) + d * u;
    }

    internal void ShowStock(int remaining) {
        for (int i = 0; i < crusts.Length; i++) crusts[i].Visible = i < remaining;
    }
}
