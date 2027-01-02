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
    private static readonly StyleBoxFlat WarningPlate = Style.Flat(Style.SlotFill, 10, 10, Style.Brick, 2);
    private readonly SidePanel panel;
    // Whether the window has its place for the page that fills it.
    private bool placed;
    private (JobKind Job, ScrollContainer Scroll, VBoxContainer Rows, LineEdit Search)? workerList;
    // A redraw keeps the list's height, scroll position and text editing while the same job's list is open.
    private (JobKind Job, float Height, int Offset, int? Caret, (int From, int To) Selection)? listPlace;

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

    /// <summary>Shows the station's risk before the production controls and job buttons.</summary>
    internal void ShowSafetyWarning(WorkerSafetyWarning warning) {
        var plate = new PanelContainer { Name = "worker_safety_warning", MouseFilter = MouseFilterEnum.Pass };
        plate.AddThemeStyleboxOverride("panel", WarningPlate);
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        lines.AddChild(Style.Text("Safety warning", 17, Style.Ink, Style.Head));
        lines.AddChild(Style.Wrapped(warning.Risk, 15, Style.Ink));
        lines.AddChild(Style.Wrapped(warning.SkilledPrevents, 15, Style.Ink));
        plate.AddChild(lines);
        Content.AddChild(plate);
    }

    /// <summary>Gives the worker list the height that the rest of the window leaves on screen.</summary>
    internal void ShowWorkerList(JobKind job, ScrollContainer scroll, VBoxContainer rows, LineEdit search) {
        workerList = (job, scroll, rows, search);
        if (listPlace is not { } place || place.Job != job) return;
        // Fit sizes the list only on the next frame, and a click before then would miss the rows of a list with no height.
        scroll.CustomMinimumSize = new Vector2(0, place.Height);
        panel.RestoreScroll(scroll, place.Offset);
        if (place.Caret is not int caret) return;
        search.Edit();
        if (place.Selection.From < place.Selection.To) search.Select(place.Selection.From, place.Selection.To);
        search.CaretColumn = caret;
    }

    /// <summary>Empties the window for the next page; one that opens elsewhere goes back to where it opens.</summary>
    public void Clear(bool redrawing) {
        listPlace = null;
        if (redrawing && workerList is { } list) {
            var search = list.Search;
            bool editing = search.IsEditing();
            var selection = editing && search.HasSelection() ? (search.GetSelectionFromColumn(), search.GetSelectionToColumn()) : default;
            listPlace = (list.Job, list.Scroll.CustomMinimumSize.Y, list.Scroll.ScrollVertical, editing ? search.CaretColumn : null, selection);
        }
        workerList = null;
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
        var screen = GetParentAreaSize();
        if (workerList is { } list) {
            float current = list.Scroll.CustomMinimumSize.Y;
            float rest = GetCombinedMinimumSize().Y - current;
            float height = Mathf.Clamp(screen.Y - rest, 0, list.Rows.GetCombinedMinimumSize().Y);
            if (current != height) list.Scroll.CustomMinimumSize = new Vector2(0, height);
        }
        var size = GetCombinedMinimumSize();
        if (Size != size) Size = size;
        var at = placed ? Position : new Vector2(panel.Position.X + Overlap - size.X, panel.Position.Y + Drop);
        placed = true;
        at = at.Clamp(Vector2.Zero, (screen - size).Max(Vector2.Zero));
        if (at != Position) Shift(at - Position);
    }
}
