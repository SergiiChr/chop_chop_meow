using Godot;

namespace ChopChopMeow;

/// <summary>The steel in the pot, with a level edge as the bucket narrows at the bottom.</summary>
internal sealed partial class PotLevel : Range {
    private static readonly Vector2[] Shell = [new(5, 14), new(41, 14), new(36, 38), new(10, 38), new(5, 14)];
    private readonly Vector2[] steel = [new(), new(), new(35, 37), new(11, 37)];

    public override void _Ready() {
        CustomMinimumSize = new Vector2(46, 40);
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        AccessibilityName = "Steel in the pot";
    }

    public override void _Draw() {
        DrawArc(new(23, 15), 13, Mathf.Pi, Mathf.Tau, 20, Style.Beige, 2, true);
        DrawColoredPolygon(Shell, Style.Line);
        float level = (float)Ratio;
        if (level > 0) {
            steel[0] = steel[3].Lerp(new(6, 15), level);
            steel[1] = steel[2].Lerp(new(40, 15), level);
            DrawColoredPolygon(steel, Style.Ember);
            DrawLine(steel[0], steel[1], Style.Mustard, 2, true);
        }
        DrawPolyline(Shell, Style.Rim, 2, true);
        DrawLine(new(3, 14), new(43, 14), Style.Rim, 3, true);
    }
}
