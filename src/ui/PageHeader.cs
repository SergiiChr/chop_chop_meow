using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The shared icon, title and actions along the top of a page.</summary>
public partial class PageHeader : HBoxContainer {
    public ItemTooltipIcon Icon { get; } = new(null, 44) { Visible = false };
    public Label Title { get; } = Style.Heading("");

    public PageHeader(UiKit kit, Action close, string closeName) {
        AddThemeConstantOverride("separation", 12);
        AddChild(Icon);
        Title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(Title);
        AddChild(kit.HeaderButton("close", "Close · Esc", close, Style.CloseRound, closeName));
    }

    /// <summary>Puts a control before the close button.</summary>
    public void AddAction(Control control) { AddChild(control); MoveChild(control, GetChildCount() - 2); }

    /// <summary>Clears the icon and actions supplied by the page.</summary>
    public void Clear(string title) {
        while (GetChildCount() > 3) { var extra = GetChild(2); RemoveChild(extra); extra.QueueFree(); }
        Icon.Texture = null; Icon.Visible = false; Icon.TooltipText = ""; Icon.Popup = null; Icon.SelfModulate = Colors.White;
        Title.Text = title;
    }
}
