using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Round terraces through the volcanic layers, with braced walls and twin ramps leading to the pallet.</summary>
internal sealed class SulfurQuarryProp : Prop {
    internal const float CutHeight = 1.54f;
    private static readonly Material Rock = Vertex(Surface.Stone, .96f);
    private static ArrayMesh? bank;
    private readonly StockPile stock;

    internal SulfurQuarryProp(Thing quarry) {
        Add(Body, bank ??= CutBank(), Rock, Vector3.Zero);
        foreach (float angle in new[] { -112, -39, 34, 113 }) Support(angle);
        Ramps(quarry);
        var pallet = WorldView.To3(SulfurQuarry.Pallet, SulfurQuarry.Rise(quarry, SulfurQuarry.Pallet));
        Add(Body, PileShape.Pallet, PileShape.Timber, pallet, scale: new Vector3(.37f, 1, .39f));
        var pile = Pivot(Body, pallet + Vector3.Up * PileShape.PalletTop);
        pile.Scale = new Vector3(.86f, 2, .92f);
        stock = new StockPile(pile, Vector3.Zero, new Vector2(1.12f, 1.05f), 450, 2.12f);
    }

    private void Support(float angle) {
        var frame = Pivot(Body, WorldView.To3(SulfurQuarry.AroundBank(angle) * 1.79f), new Vector3(0, -angle, 0));
        var post = Wood("804929");
        var brace = Wood("bc8347");
        foreach (int side in new[] { -1, 1 }) {
            Box(frame, new(.15f, 1.04f, .17f), new(side * .44f, 1.05f, 0), post);
            Box(frame, new(.10f, .58f, .11f), new(side * .28f, 1.26f, .10f), brace, new(0, 0, side * 43));
            Box(frame, new(.075f, .20f, .25f), new(side * .44f, 1.59f, 0), Metal("514539", .7f, .4f));
        }
        Box(frame, new(1.25f, .16f, .23f), new(0, 1.59f, 0), brace);
    }

    private void Ramps(Thing quarry) {
        const float length = SulfurQuarry.RampEnd - SulfurQuarry.RampStart;
        const float width = SulfurQuarry.RampHalfWidth;
        var ramps = Pivot(Body, new Vector3(0, 0, SulfurQuarry.RampStart));
        // Shear the deck up to the landing so its posts stay upright on every slope.
        ramps.Basis = new Basis(Vector3.Right, Vector3.Up, new Vector3(0, SulfurQuarry.RampRise(quarry) / length, 1));
        var timber = Wood("71422b");
        var light = Wood("daaa6c");
        var dark = Wood("b47d47");
        foreach (int side in new[] { -1, 1 }) {
            float edge = side * width;
            Box(ramps, new(.13f, .18f, length), new(edge, -.15f, length / 2), timber);
            for (int i = 0; i < 9; i++)
                Box(ramps, new(width - .04f, .09f, length / 9 - .026f), new(side * width / 2, -.045f, (i + .5f) * length / 9),
                    (i + side) % 3 == 0 ? light : dark);
            foreach (float z in new[] { SulfurQuarry.RailStart, SulfurQuarry.RailEnd })
                Box(ramps, new(.10f, .80f, .10f), new(edge, .18f, z - SulfurQuarry.RampStart), timber);
            Box(ramps, new(.12f, .09f, 1.30f), new(edge, .58f, .70f), light);
        }
        Box(ramps, new(.17f, .17f, length), new(0, -.14f, length / 2), timber);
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
        const int cuts = 23;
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

    internal void ShowStock(int count, GameData data) => stock.Fill(SulfurDeposit.Item, count / (float)Worker.BagStack, data);
}
