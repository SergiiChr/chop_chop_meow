using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Round terraces through the volcanic layers, with an opening beside the slatted output bin.</summary>
internal sealed class SulfurQuarryProp : Prop {
    internal const float CutHeight = 1.54f;
    private static readonly Material Rock = Vertex(Surface.Stone, .96f);
    private static ArrayMesh? bank;
    private readonly Node3D stock;
    private int shown = -1;

    internal SulfurQuarryProp() {
        Add(Body, bank ??= CutBank(), Rock, Vector3.Zero);
        var bin = WorldView.To3(SulfurQuarry.Bin);
        Add(Body, CrateShape.Body, CrateShape.Timber, bin).Scale = new Vector3(1.23f, .69f, .78f);
        stock = Pivot(Body, bin + Vector3.Up * .1f);
        for (int i = -1; i <= 1; i++)
            Add(stock, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur, new Vector3(i * .17f, 0, 0),
                new Vector3(0, i * 33, 0)).Scale = Vector3.One * .58f;
    }

    internal static float BankScale(float degrees) => 1 - .58f * Mathf.SmoothStep(85, SulfurQuarry.BankSweep, Mathf.Abs(degrees));

    /// <summary>One continuous cut. The wide strips between faces are the benches, with a bank of spoil outside the rim.</summary>
    private static ArrayMesh CutBank() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        ReadOnlySpan<(float Height, float Radius, string Tint)> profile = [
            (-.18f, 1.40f, "70584a"), (.18f, 1.49f, "a17d57"), (.29f, 1.54f, "745448"),
            (.37f, SulfurQuarry.StrikeRadius, "dca931"), (.54f, SulfurQuarry.StrikeRadius, "796054"),
            (.59f, 1.61f, "baa789"), (.63f, 1.94f, "665351"), (.76f, 1.97f, "886552"),
            (.86f, 1.99f, "b78958"), (.98f, 2.04f, "ac987c"), (1.01f, 2.33f, "5d5050"),
            (1.14f, 2.37f, "927866"), (1.24f, 2.40f, "ae9779"), (1.32f, 2.59f, "887260"),
            (1.18f, 2.78f, "786453"), (.61f, 3.10f, "66554b")
        ];
        const int cuts = 32;
        var last = new Vector3[profile.Length];
        var next = new Vector3[profile.Length];
        for (int column = 0; column <= cuts; column++) {
            float angle = Mathf.Lerp(-SulfurQuarry.BankSweep, SulfurQuarry.BankSweep, column / (float)cuts);
            var along = SulfurQuarry.AroundBank(angle);
            float radians = Mathf.DegToRad(angle), scale = BankScale(angle);
            float bed = .05f * Mathf.Sin(radians * 5) + .06f * (Thing.Variation(column, 2) - .5f);
            float erosion = .09f * Mathf.Sin(radians * 4 + .7f) + .06f * Mathf.Sin(radians * 9);
            float crest = .16f * Mathf.Sin(radians * 3 + .4f) + .22f * (Thing.Variation(column, 3) - .5f);
            for (int row = 0; row < profile.Length; row++) {
                var (height, radius, _) = profile[row];
                float fracture = Thing.Variation(column + 11, row + 6) - .5f;
                float upper = Mathf.SmoothStep(.52f, 1.3f, height);
                float y = height + bed + upper * crest + fracture * .055f;
                next[row] = WorldView.To3(along * (radius + erosion * (.4f + upper) + fracture * .09f), y * scale);
            }
            if (column > 0) {
                for (int row = 0; row < profile.Length - 1; row++) {
                    var tint = new Color(profile[row].Tint);
                    float mineral = Thing.Variation(column, 7);
                    if (row == 3) tint = new Color(mineral < .28f ? "956b39" : mineral < .64f ? "ecc03f" : "ffdb52");
                    if (row == 8 && mineral > .77f) tint = new Color("d7a235");
                    tint = tint.Lerp(new Color("332c30"), Thing.Variation(column, row + 27) * .22f);
                    Quad(last[row], next[row], next[row + 1], last[row + 1], tint);
                }
            }
            if (column is 0 or cuts) {
                var inside = WorldView.To3(along * SulfurQuarry.BankRadius, -.23f);
                for (int row = 0; row < profile.Length - 1; row++) {
                    var a = next[row]; var b = next[row + 1];
                    var tint = new Color(profile[row].Tint).Lerp(new Color("3a3033"), .28f);
                    if (column == 0) Triangle(b, a, inside, tint); else Triangle(a, b, inside, tint);
                }
            }
            // Crusts along the seam, broken stone on the benches and loose fragments at the foot.
            if (column is > 1 and < cuts - 1) {
                var outward = WorldView.To3(along);
                if (Thing.Variation(column, 7) > .4f)
                    Shard(next[3].Lerp(next[4], .55f), -outward, .11f + .1f * Thing.Variation(column, 3), column, "ffda45");
                float ledge = .2f + .6f * Thing.Variation(column, 4);
                var bench = Thing.Variation(column, 5) < .55f ? next[5].Lerp(next[6], ledge) : next[9].Lerp(next[10], ledge);
                Shard(bench, Vector3.Up, .05f + .15f * Thing.Variation(column, 8), column, column % 4 == 0 ? "e1b338" : "806b58");
                Shard(outward * (1.3f + .18f * Thing.Variation(column, 9)), Vector3.Up, .09f + .16f * Thing.Variation(column, 10),
                    column, column % 3 == 0 ? "ecc23f" : "82715a");
                if (Thing.Variation(column, 11) > .45f)
                    Shard(next[13], Vector3.Up, .1f + .26f * Thing.Variation(column, 13), column, "897462");
            }
            (last, next) = (next, last);
        }
        return mesh.Commit();

        void Shard(Vector3 center, Vector3 normal, float size, int seed, string tint) {
            var across = normal == Vector3.Up ? Vector3.Right : normal.Cross(Vector3.Up);
            var along = across.Cross(normal);
            var a = center - across * size - along * size * .46f;
            var b = center + across * size * .67f - along * size * .65f;
            var c = center + across * size + along * size * .37f;
            var d = center - across * size * .48f + along * size * .72f;
            var top = center + normal * size * (.45f + Thing.Variation(seed, 12) * .54f) + across * size * .15f;
            var color = new Color(tint);
            Triangle(a, b, top, color);
            Triangle(b, c, top, color.Darkened(.08f));
            Triangle(c, d, top, color.Lightened(.14f));
            Triangle(d, a, top, color);
            var basePoint = center - normal * size * .65f;
            Triangle(b, a, basePoint, color);
            Triangle(c, b, basePoint, color);
            Triangle(d, c, basePoint, color);
            Triangle(a, d, basePoint, color);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint) {
            Triangle(a, c, b, tint);
            Triangle(a, d, c, tint.Lightened(.035f));
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color tint) {
            mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.SetColor(tint);
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
    }

    internal void ShowStock(int count) {
        if (count == shown) return;
        shown = count;
        stock.Visible = count > 0;
        stock.Scale = new Vector3(Mathf.Lerp(.42f, 1, count / (float)Worker.BagStack), Mathf.Lerp(.40f, 1.3f, count / (float)Worker.BagStack), 1);
    }
}
