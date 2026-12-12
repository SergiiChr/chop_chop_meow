using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The worker page opened from a crew card, alongside the crew overview.</summary>
internal partial class CrewWorkerWindow : PanelContainer {
    public const float Gap = 12;
    private readonly ScrollContainer scroll;
    private readonly MarginContainer inset;
    public PageHeader Header { get; }
    public WorkerPanel? Page { get; private set; }

    public CrewWorkerWindow(UiKit kit, Action close) {
        Name = "crew_worker_page";
        Visible = false;
        CustomMinimumSize = new Vector2(-SidePanel.Left - 20, 0);
        var column = new VBoxContainer(); AddChild(column);
        Header = new PageHeader(kit, close, "crew_worker_close"); column.AddChild(Header);
        scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; column.AddChild(scroll);
        inset = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inset.AddThemeConstantOverride("margin_right", SidePanel.PillRoom);
        inset.AddThemeConstantOverride("margin_bottom", SidePanel.PillRoom);
        scroll.AddChild(inset);
    }

    public void Open(WorkerPanel page) {
        Clear();
        Page = page;
        inset.AddChild(page);
        Visible = true;
        page.Refresh();
    }

    public void Clear() {
        if (Page == null) return;
        inset.RemoveChild(Page); Page.QueueFree(); Page = null;
        Header.Clear(""); scroll.ScrollVertical = 0; Visible = false;
    }

    /// <summary>Lines up with the crew overview and keeps long job lists above the hotbar.</summary>
    public void Fit(Vector2 crewAt, float room) {
        float rest = GetCombinedMinimumSize().Y - scroll.CustomMinimumSize.Y;
        float height = Math.Min(inset.GetCombinedMinimumSize().Y, Math.Max(80, room - rest));
        if (Math.Abs(scroll.CustomMinimumSize.Y - height) >= .5f) scroll.CustomMinimumSize = new Vector2(0, height);
        var size = GetCombinedMinimumSize();
        if (Size != size) Size = size;
        var at = crewAt - new Vector2(size.X + Gap, 0);
        if (GlobalPosition != at) GlobalPosition = at;
    }
}
