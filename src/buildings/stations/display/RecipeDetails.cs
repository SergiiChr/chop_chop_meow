using Godot;

namespace ChopChopMeow;

/// <summary>
/// A recipe's details, bigger, beside the side panel: the hover popup of the station card the player clicked, with a close button.
/// It closes with that button, with Esc after a held stack is let go (<c>Game</c> routes it), or with a click anywhere else, which still does what it does there, so a click on another card shows that one's.
/// It closes with the page too.
/// </summary>
public partial class RecipeDetails : PanelContainer {
    /// <summary>How much bigger than the hover popup the details are.</summary>
    public const float Zoom = 1.5f;
    /// <summary>How far left of the panel the details stand.</summary>
    private const float Gap = 16;
    private readonly SidePanel panel;
    private readonly MarginContainer content;

    public RecipeDetails(UiKit kit, SidePanel panel) {
        this.panel = panel;
        Name = "recipe_details"; Visible = false;
        AddThemeStyleboxOverride("panel", Style.Tooltip);
        var column = new VBoxContainer(); AddChild(column);
        var close = kit.HeaderButton("close", "Close · Esc", Close, Style.CloseRound, "recipe_details_close");
        close.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; column.AddChild(close);
        content = new MarginContainer(); content.AddThemeConstantOverride("margin_left", 8); content.AddThemeConstantOverride("margin_right", 8);
        content.AddThemeConstantOverride("margin_bottom", 8); column.AddChild(content);
    }

    /// <summary>The popup it shows now, or null while closed.</summary>
    public RecipePopup? Shown => Visible && content.GetChildCount() > 0 ? content.GetChild<RecipePopup>(0) : null;

    /// <summary>Shows these details in place of any it showed.</summary>
    public void Open(RecipePopup popup) {
        Clear();
        content.AddChild(popup);
        Visible = true;
        Fit();
    }

    /// <summary>Keeps the details hugging what they show, left of the panel and halfway down the screen, on the screen. The panel calls it every frame while it shows.</summary>
    public void Fit() {
        if (!Visible) return;
        var size = GetCombinedMinimumSize();
        var room = GetParentAreaSize();
        Size = size;
        Position = new Vector2(panel.GetGlobalRect().Position.X - Gap - size.X, (room.Y - size.Y) / 2).Clamp(Vector2.Zero, (room - size).Max(Vector2.Zero));
    }

    public void Close() { Visible = false; Clear(); }

    private void Clear() { foreach (var child in content.GetChildren()) { content.RemoveChild(child); child.QueueFree(); } }

    public override void _Input(InputEvent ev) {
        if (!Visible) return;
        // The press comes in window pixels, which the screen's stretch scales.
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } && MakeInputLocal(ev) is InputEventMouseButton press
            && !new Rect2(Vector2.Zero, Size).HasPoint(press.Position)) Close();
    }
}
