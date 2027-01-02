using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The process row every station shares: inputs with what one batch takes under each, the batch time over the progress bar,
/// the fuel under it with how long it lasts, and the main output with its side outputs in a second row.
/// Crafting puts a Craft button above the batch time, and a recipe station puts its X beside the batch time.
/// </summary>
public partial class ProcessRow(LiveUpdates live, IEnumerable<Control> inputs, string time, Func<float> progress,
        Control? fuel, Control? main, IEnumerable<Control> side, Button? cancel = null, Button? craft = null) : PanelContainer {
    // The input slots and the output slots, each group in a box of its own.
    private HBoxContainer left = null!;
    private VBoxContainer right = null!;
    private Tween? shake;

    /// <summary>Whether the slots are shaking now.</summary>
    public bool Shaking => shake != null && shake.IsValid();
    /// <summary>
    /// How many shakes any station's slots have begun, so a check can tell one ran even when a slow frame has already ended it, or the
    /// server's answer to the click before redrew the page under it.
    /// </summary>
    public static int ShakesBegun { get; private set; }

    /// <summary>Shakes the input and output slots from side to side and back to rest, to show they are taken; a shake under way goes on as it is.</summary>
    public void Shake() {
        if (Shaking) return;
        shake = Shaker.Shake(this, left, right);
        ShakesBegun++;
    }

    public override void _Ready() {
        AddThemeStyleboxOverride("panel", Style.Well); MouseFilter = MouseFilterEnum.Pass;
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); AddChild(row);
        left = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }; left.AddThemeConstantOverride("separation", 12); row.AddChild(left);
        foreach (var input in inputs) left.AddChild(input);
        var middle = ProgressColumn(live, time, progress, cancel, craft: craft); row.AddChild(middle);
        if (fuel != null) { fuel.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; middle.AddChild(fuel); }
        right = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }; right.AddThemeConstantOverride("separation", 10); row.AddChild(right);
        if (main != null) right.AddChild(main);
        var extras = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; extras.AddThemeConstantOverride("separation", 10); right.AddChild(extras);
        foreach (var output in side) extras.AddChild(output);
        extras.Visible = extras.GetChildCount() > 0;
    }

    /// <summary>The total time above the live progress bar for one batch or construction stage.</summary>
    internal static VBoxContainer ProgressColumn(LiveUpdates live, string time, Func<float> progress, Button? cancel = null, string barName = "progress", Button? craft = null) {
        var middle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; middle.AddThemeConstantOverride("separation", 8);
        if (craft != null) middle.AddChild(craft);
        var clock = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; clock.AddThemeConstantOverride("separation", 4);
        var timeLabel = Style.Text(time, 14, Style.Ink); timeLabel.Name = "batch_time";
        clock.AddChild(Style.Glyph("line_clock", 16, Style.Ink)); clock.AddChild(timeLabel);
        if (cancel != null) {
            // Reserve the X's room so neither the time nor the progress bar moves when a batch starts or ends.
            var header = new HBoxContainer(); header.AddThemeConstantOverride("separation", 6); middle.AddChild(header);
            var size = cancel.CustomMinimumSize;
            header.AddChild(new Control { CustomMinimumSize = new Vector2(size.X, 0), MouseFilter = MouseFilterEnum.Ignore });
            clock.SizeFlagsHorizontal = SizeFlags.ExpandFill; header.AddChild(clock);
            var action = new Control { CustomMinimumSize = size, MouseFilter = MouseFilterEnum.Ignore }; header.AddChild(action);
            action.AddChild(cancel); cancel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        } else middle.AddChild(clock);
        var bar = new ProgressBar { MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 14), Name = barName };
        middle.AddChild(bar);
        // Redrawn only when the bar moves a pixel's worth.
        live.Watch(() => (int)(progress() * 200), at => bar.Value = at / 200f);
        return middle;
    }
}

/// <summary>The fuel position under a process bar with the slot, remaining time and accepted fuels.</summary>
public partial class FuelRow(string glyph, Color tint, Control slot, Control lasts, Control? accepted = null) : HBoxContainer {
    /// <summary>The current unit counts down from full to empty independently of the waiting stack.</summary>
    internal static VBoxContainer BurnTime(LiveUpdates live, Func<float> duration, Func<float> remaining) {
        var column = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var time = Style.Text("", 14, Style.Ink);
        time.Name = "fire_remaining";
        time.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(time);
        var bar = new ProgressBar { Name = "fuel_remaining", MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 10) };
        column.AddChild(bar);
        live.Bind(time, text => PageText.AppendDuration(text, remaining()));
        live.Watch(() => duration() is > 0 and float seconds ? Mathf.RoundToInt(remaining() / seconds * 100) : 0, percent => bar.Value = percent / 100f);
        return column;
    }

    public override void _Ready() {
        AddThemeConstantOverride("separation", 8);
        AddChild(Style.Glyph(glyph, 24, tint)); AddChild(slot); AddChild(lasts);
        if (accepted != null) AddChild(accepted);
    }
}

/// <summary>Swings controls from side to side and back to rest, to show a refusal.</summary>
public static class Shaker {
    /// <summary>How long a shake lasts, in seconds, how far it swings to each side, in pixels, and how many times it swings.</summary>
    private const float Seconds = .4f, Reach = 8, Swings = 4;

    /// <summary>Shakes the parts together on a tween of the owner's.</summary>
    public static Tween Shake(Node owner, params Control[] parts) {
        var homes = new Vector2[parts.Length];
        bool placed = false;
        var tween = owner.CreateTween();
        tween.TweenMethod(Callable.From<float>(done => {
            // The parts' places are read on the first step: a row drawn this frame is laid out only by then.
            if (!placed) { placed = true; for (int i = 0; i < parts.Length; i++) homes[i] = parts[i].Position; }
            var swing = new Vector2(MathF.Sin(done * MathF.Tau * Swings) * (1 - done) * Reach, 0);
            for (int i = 0; i < parts.Length; i++) parts[i].Position = homes[i] + swing;
        }), 0f, 1f, Seconds);
        return tween;
    }
}
