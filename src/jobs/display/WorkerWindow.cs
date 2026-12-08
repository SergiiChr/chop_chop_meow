using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The Worker assignment window: a place's jobs and, at a station, what its workers produce, over the page that opened it.
/// The page's hard hat button opens it beside the panel; the player moves it by dragging an empty spot, and it closes with its own button or with the page.
/// </summary>
public partial class WorkerWindow : MovableWindow {
    /// <summary>How wide the window is.</summary>
    private const float Width = 340;
    /// <summary>How far the window reaches over the panel's left edge where it opens.</summary>
    private const float Overlap = 120;
    /// <summary>How far below the panel's top the window opens.</summary>
    private const float Drop = 200;
    private readonly SidePanel panel;
    // Whether the window has its place for the page that fills it.
    private bool placed;

    /// <summary>The column the page fills.</summary>
    public VBoxContainer Content { get; }
    /// <summary>Whether the open page fills the window.</summary>
    public bool Filled => Content.GetChildCount() > 0;

    /// <summary>What the close button does, which the page that fills the window sets.</summary>
    public Action? Close { get; set; }

    public WorkerWindow(UiKit kit, SidePanel panel) {
        this.panel = panel;
        Name = "worker_window"; Visible = false;
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(Width, 0) }; column.AddThemeConstantOverride("separation", 12); AddChild(column);
        var header = new HBoxContainer(); header.AddThemeConstantOverride("separation", 10); column.AddChild(header);
        var hat = Style.Icon(Icons.Of("hardhat"), 34); hat.MouseFilter = MouseFilterEnum.Pass; header.AddChild(hat);
        var title = Style.Heading("Worker assignment", 20); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; title.MouseFilter = MouseFilterEnum.Pass; header.AddChild(title);
        header.AddChild(kit.HeaderButton("close", "Close", () => Close?.Invoke(), Style.CloseRound, "worker_window_close"));
        Content = new VBoxContainer(); Content.AddThemeConstantOverride("separation", 10); column.AddChild(Content);
    }

    /// <summary>Empties the window for the next page; one that opens elsewhere goes back to where it opens.</summary>
    public void Clear(bool redrawing) {
        foreach (var child in Content.GetChildren()) { Content.RemoveChild(child); child.QueueFree(); }
        Close = null;
        if (!redrawing) placed = false;
    }

    /// <summary>
    /// Shows the window while the page fills it, over the panel's left edge and below its top the first time, on the screen.
    /// The panel calls it every frame while it shows.
    /// </summary>
    public void Fit() {
        if (Visible != Filled) Visible = Filled;
        if (!Visible) { placed = false; return; }
        if (placed) return;
        placed = true;
        var room = GetParentAreaSize() - GetCombinedMinimumSize();
        var at = new Vector2(panel.Position.X + Overlap - GetCombinedMinimumSize().X, panel.Position.Y + Drop).Clamp(Vector2.Zero, room.Max(Vector2.Zero));
        // Its right and bottom offsets stay at its left and top, so it hugs what it shows.
        Shift(at - Position);
    }
}
