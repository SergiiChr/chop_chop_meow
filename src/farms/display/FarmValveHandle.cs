using Godot;

namespace ChopChopMeow;

/// <summary>A quarter-turn handle shows whether the sprinkler inlet is open or closed.</summary>
internal partial class FarmValveHandle(bool closed) : Control {
    private float angle = closed ? 90 : 0;
    private bool shut = closed;

    public override void _Ready() => SetProcess(false);

    public void Turn(bool closed) {
        if (closed == shut) return;
        shut = closed;
        SetProcess(true);
    }

    public override void _Process(double delta) {
        float target = shut ? 90 : 0;
        angle = Mathf.MoveToward(angle, target, (float)delta * 90 / (DoorKeyView.TurnTo - DoorKeyView.TurnFrom));
        QueueRedraw();
        if (angle == target) SetProcess(false);
    }

    public override void _Draw() {
        Vector2 center = Size / 2;
        DrawLine(center - Vector2.Right * 21, center + Vector2.Right * 21, Style.Line, 12, true);
        DrawLine(center - Vector2.Right * 19, center + Vector2.Right * 19, Style.Sky, 7, true);
        DrawCircle(center, 13, Style.Line, antialiased: true);
        DrawCircle(center, 11, Style.Tan, antialiased: true);
        Vector2 grip = Vector2.Right.Rotated(Mathf.DegToRad(angle)) * 15;
        DrawLine(center - grip, center + grip, Style.Line, 9, true);
        DrawLine(center - grip, center + grip, Style.Mustard, 5, true);
        DrawCircle(center, 2.5f, Style.Rim, antialiased: true);
    }
}
