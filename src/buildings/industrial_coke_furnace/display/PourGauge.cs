using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>The moving edge of the pour and the interval in which to close the tap.</summary>
internal sealed partial class PourGauge(Thing furnace) : Range {
    private const float End = GreenEnd + .10f;
    private static readonly Color Target = new("77c984");

    public override void _Ready() {
        Name = "pour_gauge";
        CustomMinimumSize = new Vector2(0, 28);
        MouseFilter = MouseFilterEnum.Ignore;
        AccessibilityName = "Pour into mold";
        MaxValue = End;
        Step = 0;
    }

    public override void _Process(double delta) {
        float at = 0;
        if (furnace.Casting is { Phase: CastingPhase.Pouring } run) {
            at = run.StopAt > 0 ? Mathf.Min(furnace.Progress, run.StopAt) : furnace.Progress;
        }
        at = Mathf.Min(at, End);
        if (Mathf.IsEqualApprox((float)Value, at)) return;
        Value = at;
        QueueRedraw();
    }

    public override void _Draw() {
        float scale = (Size.X - 8) / End;
        float left = 4 + GreenStart * scale, right = 4 + GreenEnd * scale;
        float edge = 4 + (float)Value * scale;
        DrawRect(new Rect2(0, 3, Size.X, 22), Style.Line);
        DrawRect(new Rect2(4, 6, Size.X - 8, 16), Style.Enamel);
        DrawRect(new Rect2(right, 6, Size.X - right - 4, 16), Style.Brick);
        DrawRect(new Rect2(left, 4, right - left, 20), Target);
        DrawRect(new Rect2(4, 10, edge - 4, 8), Style.Mustard);
        DrawRect(new Rect2(edge - 3, 0, 6, 28), Style.Line);
        DrawRect(new Rect2(edge - 1.5f, 1, 3, 26), Style.Rim);
    }
}
