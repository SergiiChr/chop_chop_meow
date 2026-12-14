using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Three exposed parts of a low Sulfur seam, with a slatted bin behind it for the output.</summary>
internal sealed class SulfurQuarryProp : Prop {
    private readonly Node3D stock;
    private int shown = -1;

    internal SulfurQuarryProp() {
        var scoria = Stone("403636");
        for (int lane = -1; lane <= 1; lane++) {
            float x = lane * SulfurQuarry.LaneSpacing;
            Add(Body, NatureShape.Pebble(lane + 2), scoria, new Vector3(x, .03f, .06f),
                new Vector3(0, lane * 31, 0)).Scale = new Vector3(1.47f, 1.75f + (1 - Mathf.Abs(lane)) * .22f, 1.65f);
            Add(Body, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur, new Vector3(x, .31f, .32f),
                new Vector3(0, lane * 25, 0)).Scale = new Vector3(1.04f, .94f, .82f);
        }
        var bin = WorldView.To3(SulfurQuarry.Bin);
        Add(Body, CrateShape.Body, CrateShape.Timber, bin).Scale = new Vector3(2.1f, .69f, .89f);
        stock = Pivot(Body, bin + Vector3.Up * .1f);
        for (int i = -2; i <= 2; i++)
            Add(stock, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur, new Vector3(i * .18f, 0, 0),
                new Vector3(0, i * 33, 0)).Scale = Vector3.One * .66f;
    }

    internal void ShowStock(int count) {
        if (count == shown) return;
        shown = count;
        stock.Visible = count > 0;
        stock.Scale = new Vector3(Mathf.Lerp(.42f, 1, count / (float)Worker.BagStack), Mathf.Lerp(.40f, 1.3f, count / (float)Worker.BagStack), 1);
    }
}
