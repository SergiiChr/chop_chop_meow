using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Yellow crusts spread over an inner wall and its foot. The exposed rock stays when they are gathered.</summary>
internal sealed class SulfurDepositProp : Prop {
    internal static readonly StandardMaterial3D Sulfur = Vertex(Surface.Flat, .78f);
    internal static Mesh Piece => Crust(0);
    private readonly MeshInstance3D[] crusts = new MeshInstance3D[SulfurDeposit.Stock];
    private readonly Vector3[] crustCenters = new Vector3[SulfurDeposit.Stock];
    internal ReadOnlySpan<Vector3> CrustCenters => crustCenters;

    internal SulfurDepositProp(Thing deposit) {
        var upSlope = VolcanoCrater.Center.DirectionTo(deposit.Pos);
        var acrossSlope = upSlope.Orthogonal();
        float floor = VolcanoCrater.FloorAt(deposit.Pos) ?? Ground(deposit.Pos);
        for (int i = 0; i < crusts.Length; i++) {
            int row = i / 4, column = i % 4;
            float spread = (column - 1.5f) * (.47f - row * .075f) + Jitter(i) * .27f;
            float climb = row * .78f + MathF.Abs(spread) * .2f + Jitter(i + 12) * .32f;
            var at = deposit.Pos + upSlope * climb + acrossSlope * spread;
            var position = WorldView.To3(at - deposit.Pos, Ground(at) - floor);
            var normal = new Vector3(Ground(at - Vector2.Right * .16f) - Ground(at + Vector2.Right * .16f), .32f,
                Ground(at - Vector2.Down * .16f) - Ground(at + Vector2.Down * .16f)).Normalized();
            var rotation = new Basis(new Quaternion(Vector3.Up, normal)) * new Basis(Vector3.Up, Jitter(i + 24) * Mathf.Tau);
            float size = 1.33f - .10f * row + .64f * Jitter(i + 36);
            var crust = Add(Body, Crust(i % 3), Sulfur, position);
            crust.Basis = rotation.ScaledLocal(new Vector3(size * 1.22f, .44f, size));
            crusts[i] = crust;
            crustCenters[i] = position + normal * .085f;
        }

        float Jitter(int salt) => Thing.Variation(deposit.Id, salt + 1) - .5f;
    }

    private static Mesh Crust(int variant) => NatureShape.Loose(SulfurDeposit.Item, new Color(SulfurDeposit.Color), new Color("cc9c2b"), variant);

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
