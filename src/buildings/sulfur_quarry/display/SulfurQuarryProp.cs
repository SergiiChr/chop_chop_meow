using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A terraced cut through the volcanic layers with a slatted output bin on the loading side.</summary>
internal sealed class SulfurQuarryProp : Prop {
    internal const float CutHeight = 1.5f;
    private static readonly Material Rock = Vertex(Surface.Stone, .96f);
    private static ArrayMesh? bank;
    private readonly Node3D stock;
    private int shown = -1;

    internal SulfurQuarryProp() {
        Add(Body, bank ??= CutBank(), Rock, Vector3.Zero);
        for (int i = 0; i < 13; i++) {
            float x = (i - 6) * .195f, turn = Thing.Variation(i + 10, 2) * 360;
            float z = .56f + FaceOffset(x) + Thing.Variation(i + 8, 1) * .19f;
            float scale = .17f + .33f * Thing.Variation(i + 13, 3);
            Add(Body, NatureShape.Pebble(i % NatureShape.Variants, detail: 0), Stone(i % 3 == 0 ? "a19279" : "67594d"),
                new Vector3(x, .012f, z), new Vector3(0, turn, 0)).Scale = new Vector3(scale, scale * .48f, scale);
            if (i % 3 == 0) Add(Body, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur,
                new Vector3(x + .05f, .025f, z + .08f), new Vector3(0, turn, 0)).Scale = Vector3.One * .26f;
        }
        var bin = WorldView.To3(SulfurQuarry.Bin);
        Add(Body, CrateShape.Body, CrateShape.Timber, bin).Scale = new Vector3(1.23f, .69f, .78f);
        stock = Pivot(Body, bin + Vector3.Up * .1f);
        for (int i = -2; i <= 2; i++)
            Add(stock, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur, new Vector3(i * .112f, 0, 0),
                new Vector3(0, i * 33, 0)).Scale = Vector3.One * .54f;
    }

    private static float FaceOffset(float x) => -.15f * MathF.Cos(x / .86f * MathF.PI) - .08f * x;

    /// <summary>Uneven faces cut across layered rock. The wide strips between faces are the benches.</summary>
    private static ArrayMesh CutBank() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        ReadOnlySpan<(float Height, float Edge, string Tint)> profile = [
            (-.20f, .69f, "675446"), (.12f, .61f, "76604e"), (.26f, .58f, "9d825f"),
            (.35f, .56f, "725748"), (.43f, .54f, "a78437"), (.52f, .51f, "7a6958"),
            (.57f, .49f, "b6a78a"), (.60f, .14f, "625557"), (.74f, .12f, "79635c"),
            (.83f, .10f, "a27b57"), (.98f, .06f, "a69580"), (1.01f, -.29f, "62535b"),
            (1.16f, -.32f, "806d64"), (1.26f, -.36f, "b29c79"), (1.40f, -.39f, "a08c76"),
            (1.46f, -.56f, "544a48"), (1.18f, -.72f, "544a48"), (-.22f, -.67f, "544a48")
        ];
        const int cuts = 16;
        var last = new Vector3[profile.Length];
        var next = new Vector3[profile.Length];
        for (int column = 0; column <= cuts; column++) {
            float x = Mathf.Lerp(-1.24f, 1.24f, column / (float)cuts);
            float face = FaceOffset(x), shoulder = Mathf.SmoothStep(.92f, 1.24f, Mathf.Abs(x));
            float bed = (Thing.Variation(column + 5, 1) - .5f) * .09f + .045f * Mathf.Sin(x * 3.7f);
            for (int row = 0; row < profile.Length; row++) {
                var (height, edge, _) = profile[row];
                float fracture = (Thing.Variation(column + 11, row + 6) - .5f) * .073f;
                float width = x * (1 - .045f * Math.Max(0, height));
                float y = height + bed - shoulder * Math.Max(0, height) * .56f;
                next[row] = new Vector3(width, y, edge + fracture + face * Mathf.SmoothStep(-.70f, .46f, edge));
            }
            if (column > 0) {
                for (int row = 0; row < profile.Length - 1; row++) {
                    var tint = new Color(profile[row].Tint);
                    if (row == 4 && column % 5 is 1 or 2) tint = new Color(column % 2 == 0 ? "c6a444" : "b69239");
                    tint = tint.Lerp(new Color("332c30"), Thing.Variation(column, row + 27) * .23f);
                    Quad(last[row], next[row], next[row + 1], last[row + 1], tint);
                }
            }
            if (column is 0 or cuts) {
                // The sections at the ends expose the same strata as the face, down to the bank's buried foot.
                for (int row = 0; row < profile.Length - 1; row++) {
                    var a = next[row]; var b = next[row + 1];
                    var tint = new Color(profile[row].Tint).Lerp(new Color("3a3033"), .28f);
                    var inside = new Vector3(x + (column == 0 ? .08f : -.08f), -.22f, -.51f);
                    if (column == 0) Triangle(b, a, inside, tint); else Triangle(a, b, inside, tint);
                }
            }
            (last, next) = (next, last);
        }
        return mesh.Commit();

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
