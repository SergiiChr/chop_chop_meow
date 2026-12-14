using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Broken black rock carrying shallow yellow crusts, which are worked down to bare rock.</summary>
internal sealed class SulfurDepositProp : Prop {
    internal static readonly StandardMaterial3D Sulfur = Vertex(Surface.Flat, .78f);
    private static readonly StandardMaterial3D Scoria = Stone("3d3638");
    internal static Mesh Piece => NatureShape.Loose(SulfurDeposit.Item, new Color(SulfurDeposit.Color), new Color("cc9c2b"), 0);
    private readonly Node3D crust;

    internal SulfurDepositProp(int id) {
        var rock = NatureShape.Pebble(id % NatureShape.Variants);
        Add(Body, rock, Scoria, new Vector3(-.24f, .04f, .09f)).Scale = new(2.3f, 1.9f, 2.2f);
        Add(Body, rock, Scoria, new Vector3(.38f, .03f, -.18f), new Vector3(0, 80, 0)).Scale = new(1.85f, 1.45f, 1.8f);
        crust = Pivot(Body, new Vector3(0, .06f, 0));
        Add(crust, Piece, Sulfur, new Vector3(-.27f, .19f, .10f), new Vector3(0, 12, 0)).Scale = new(1.2f, 1.15f, 1.05f);
        Add(crust, Piece, Sulfur, new Vector3(.26f, .095f, -.15f), new Vector3(0, -62, 0));
        Add(crust, Piece, Sulfur, new Vector3(.47f, .02f, .28f), new Vector3(0, 132, 0)).Scale = Vector3.One * .58f;
    }

    internal void ShowStock(int remaining) {
        crust.Visible = remaining > 0;
        crust.Scale = Vector3.One * Mathf.Lerp(.48f, 1, remaining / (float)SulfurDeposit.Stock);
    }
}
