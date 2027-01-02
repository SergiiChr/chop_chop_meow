using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The shared title, status, description, optional detail body, and shortcut rows of a tooltip.</summary>
internal static class TooltipTemplate {
    /// <summary>A mouse shortcut or a note shown among the shortcut rows.</summary>
    internal readonly record struct Shortcut(string Modifier, string Action, MouseButton Button = MouseButton.Left) {
        internal static Shortcut Note(string text) => new("", text, MouseButton.None);
    }

    internal static void Set(ItemSlot slot, string title, string status = "", string description = "", string details = "", string controls = "",
        Func<Control>? detailBody = null, float descriptionWidth = 0f, Shortcut[]? shortcuts = null) =>
        (slot.TooltipText, slot.Popup) = Create(title, status, description, details, controls, detailBody, descriptionWidth, shortcuts);

    /// <summary>The plain text and lazily built visual content of a tooltip.</summary>
    internal static (string Text, Func<Control> Popup) Create(string title, string status = "", string description = "", string details = "",
        string controls = "", Func<Control>? detailBody = null, float descriptionWidth = 0f, Shortcut[]? shortcuts = null) {
        string text = PlainText(title, status, description, details, controls, shortcuts);
        return (text, Build);

        Control Build() {
            var column = new VBoxContainer();
            var body = detailBody?.Invoke() ?? (details.Length > 0 ? Style.Text(details, 16, Style.Rim) : null);
            Fill(column, title, status, description, body, controls, descriptionWidth: descriptionWidth, shortcuts: shortcuts);
            return column;
        }
    }

    /// <summary>Words the same title, description, details and shortcuts for callers that read the tooltip as text.</summary>
    internal static string PlainText(string title, string status = "", string description = "", string details = "", string controls = "", Shortcut[]? shortcuts = null) =>
        WithShortcutText(Rows(Rows(Rows(Rows(title, status), Quote(description)), details), ControlRows(controls)), shortcuts);

    /// <summary>Builds a tooltip around an optional detail body, such as the rows of a recipe.</summary>
    internal static void Fill(VBoxContainer column, string title, string status = "", string description = "", Control? details = null,
        string controls = "", float zoom = 1f, float descriptionWidth = 0f, Shortcut[]? shortcuts = null) {
        int Px(float size) => (int)Math.Round(size * zoom);
        column.MouseFilter = Control.MouseFilterEnum.Ignore;
        column.AddThemeConstantOverride("separation", Px(5));
        var heading = Style.Text(title, Px(20), Style.Rim, Style.Head);
        heading.Name = "tooltip_title";
        column.AddChild(heading);
        if (status.Length > 0) {
            var state = Style.Text(status, Px(16), Style.Held);
            state.Name = "tooltip_status";
            column.AddChild(state);
        }
        if (description.Length > 0) {
            var about = Style.Text(Quote(description), Px(16), Style.Beige, Style.Italic, wrap: descriptionWidth > 0);
            about.Name = "tooltip_description";
            if (descriptionWidth > 0) about.CustomMinimumSize = new Vector2(Px(descriptionWidth), 0);
            column.AddChild(about);
        }
        if (details != null) column.AddChild(details);
        if (controls.Length == 0 && shortcuts is not { Length: > 0 }) return;

        var rows = new VBoxContainer { Name = "tooltip_shortcuts", MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", Px(2));
        column.AddChild(rows);
        foreach (string line in ControlRows(controls).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            if (LegacyShortcut(line) is Shortcut shortcut) AddShortcutRow(shortcut);
            else rows.AddChild(Style.Text(line, Px(16), Style.Rim));
        }
        if (shortcuts != null) foreach (var shortcut in shortcuts) AddShortcutRow(shortcut);

        void AddShortcutRow(Shortcut shortcut) {
            if (shortcut.Button == MouseButton.None) { rows.AddChild(Style.Text(shortcut.Action, Px(16), Style.Rim)); return; }
            rows.AddChild(ShortcutRow(shortcut, Px(16), Px(24), Px(6)));
        }
    }

    internal static HBoxContainer ShortcutRow(Shortcut shortcut, int fontSize = 16, int iconSize = 24, int spacing = 6) {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", spacing);
        if (shortcut.Modifier != "") {
            string modifier = shortcut.Modifier is "Double" or "Hold" ? shortcut.Modifier : $"{shortcut.Modifier} +";
            row.AddChild(Style.Text(modifier, fontSize, Style.Rim));
        }
        var mouse = Style.Glyph("line_mouse", iconSize, Style.Rim);
        mouse.Name = "mouse_button";
        mouse.FlipH = shortcut.Button == MouseButton.Left;
        row.AddChild(mouse);
        row.AddChild(Style.Text(shortcut.Action, fontSize, Style.Rim));
        return row;
    }

    internal const int DetailLabelWidth = 62, DetailGap = 8;

    /// <summary>Labels a detail column at the same left edge as the popup's other details.</summary>
    internal static HBoxContainer DetailRow(string label, Control value, float zoom) {
        int Px(float size) => (int)Math.Round(size * zoom);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Px(DetailGap));
        var key = Style.Text(label, Px(12), Style.Beige);
        key.CustomMinimumSize = new Vector2(Px(DetailLabelWidth), Px(30));
        key.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        value.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(key); row.AddChild(value);
        return row;
    }

    /// <summary>Shows each material with its icon, required quantity and, when short, the quantity available.</summary>
    internal static HBoxContainer Requirements(World world, IReadOnlyDictionary<string, int> cost, string label = "Requires",
        float zoom = 1, Func<string, int>? available = null) {
        int Px(float size) => (int)Math.Round(size * zoom);
        var items = new VBoxContainer { Name = "requires", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        items.AddThemeConstantOverride("separation", Px(2));
        foreach (var (item, amount) in cost) {
            var need = new HBoxContainer();
            need.AddThemeConstantOverride("separation", Px(6));
            need.AddChild(Style.Icon(Icons.Of(item), Px(26)));
            need.AddChild(Style.Text($"{amount} {world.Data.Name(item)}", Px(14), Style.Rim));
            int held = available?.Invoke(item) ?? world.Carried(item);
            if (held < amount) need.AddChild(Style.Text($"you have {held}", Px(14), Style.Warn));
            items.AddChild(need);
        }
        return DetailRow(label, items, zoom);
    }

    // Older panels supply complete, plain-text rows. Recognize only explicit bindings at the start of a row.
    private static Shortcut? LegacyShortcut(string line) {
        int colon = line.IndexOf(':');
        if (colon >= 0) {
            (string Modifier, bool Right)? binding = line.AsSpan(0, colon).Trim() switch {
                "Click" or "LMB" or "Left click" or "Left-click" => ("", false),
                "RMB" or "Right click" or "Right-click" => ("", true),
                "Double LMB" or "Double click" or "Double-click" => ("Double", false),
                "Alt" or "Alt-click" => ("Alt", false),
                "Shift" or "Shift-click" => ("Shift", false),
                "Ctrl" or "Ctrl-click" or "Ctrl in the backpack" => ("Ctrl", false),
                "Shift or Ctrl" => ("Shift or Ctrl", false),
                _ => null
            };
            if (binding is { } key) return FromText(key.Modifier, key.Right, line.AsSpan(colon + 1).TrimStart());
        }
        if (line.StartsWith("Click to ", StringComparison.OrdinalIgnoreCase))
            return FromText("", false, line.AsSpan("Click to ".Length));
        if (line.StartsWith("Left click to ", StringComparison.OrdinalIgnoreCase))
            return FromText("", false, line.AsSpan("Left click to ".Length));
        if (line.StartsWith("Right click to ", StringComparison.OrdinalIgnoreCase))
            return FromText("", true, line.AsSpan("Right click to ".Length));
        if (line.StartsWith("Double-click to ", StringComparison.OrdinalIgnoreCase))
            return FromText("Double", false, line.AsSpan("Double-click to ".Length));
        return null;
    }

    private static Shortcut? FromText(string modifier, bool right, ReadOnlySpan<char> action) {
        if (action.IsEmpty) return null;
        string caption = char.IsLower(action[0]) ? string.Concat(char.ToUpperInvariant(action[0]).ToString().AsSpan(), action[1..]) : action.ToString();
        return new Shortcut(modifier, caption, right ? MouseButton.Right : MouseButton.Left);
    }

    /// <summary>Words the same shortcuts for callers that read the tooltip's plain text.</summary>
    private static string WithShortcutText(string text, Shortcut[]? shortcuts) {
        if (shortcuts == null) return text;
        foreach (var shortcut in shortcuts) {
            if (shortcut.Button == MouseButton.None) { text = Rows(text, shortcut.Action); continue; }
            bool right = shortcut.Button == MouseButton.Right;
            string click = shortcut.Modifier switch {
                "" => right ? "Right click" : "Left click",
                "Double" => right ? "Double right click" : "Double click",
                _ => right ? $"{shortcut.Modifier}-right-click" : $"{shortcut.Modifier}-click"
            };
            text = Rows(text, $"{click}: {shortcut.Action}");
        }
        return text;
    }

    private static string ControlRows(string controls) => controls.Replace(" · ", "\n", StringComparison.Ordinal);
    private static string Quote(string description) => description.Length == 0 ? "" : $"\"{description}\"";

    internal static string Rows(string first, string second) =>
        first.Length == 0 ? second : second.Length == 0 ? first : $"{first}\n{second}";
}
