using System;
using Godot;
using Shortcut = ChopChopMeow.TooltipTemplate.Shortcut;

namespace ChopChopMeow;

/// <summary>The Craft button shared by the hand and station process rows, with the waiting batch count on its corner.</summary>
internal static class CraftButton {
    private const string Title = "Craft";
    private const int Height = 38, CornerRadius = 8;
    private static readonly Color Green = new("789476"), Ink = new("202b20");
    private static readonly StyleBoxFlat Normal = Style.Flat(Green, CornerRadius, 0, Ink, 2, horizontal: 8),
        Hover = Style.Flat(Green.Lightened(.15f), CornerRadius, 0, Ink, 2, horizontal: 8),
        Pressed = Style.Flat(Green.Darkened(.12f), CornerRadius, 0, Ink, 2, horizontal: 8);
    private static readonly StringName[] ForegroundColors = [
        "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color",
        ItemSlot.IconNormal, "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color", "icon_focus_color"
    ];
    private static readonly Shortcut[] shortcuts = [new("", "Make 1"), .. RecipeBoard.BatchShortcuts];
    private static readonly Texture2D icon = GD.Load<Texture2D>("res://assets/ui/craft_button.png");

    /// <summary>Only stations that queue batches show the count and the batch shortcuts.</summary>
    internal static ItemSlot Create(LiveUpdates live, Func<int>? waiting = null) {
        var (button, count) = ItemSlot.Create("craft_button", Height);
        button.CustomMinimumSize = new Vector2(2 * Height, Height);
        button.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        button.Text = ">>";
        button.AccessibilityName = Title;
        button.Icon = icon;
        button.IconAlignment = HorizontalAlignment.Left;
        button.AddThemeConstantOverride("icon_max_width", 22);
        button.AddThemeConstantOverride("h_separation", 5);
        button.AddThemeFontOverride("font", Style.Bold);
        button.AddThemeFontSizeOverride("font_size", 18);
        Style.Skin(button, Normal, Hover, Pressed);
        foreach (var color in ForegroundColors) button.AddThemeColorOverride(color, Ink);
        button.AddThemeColorOverride("font_disabled_color", new Color(Ink, .6f));
        button.AddThemeColorOverride("icon_disabled_color", new Color(Ink, .6f));
        if (waiting != null) {
            count.Name = "queued";
            Style.Corner(count, 1, 0);
            live.Watch(waiting, batches => count.Text = batches > 0 ? batches.ToString() : "");
            TooltipTemplate.Set(button, Title, shortcuts: shortcuts);
        }
        return button;
    }
}
