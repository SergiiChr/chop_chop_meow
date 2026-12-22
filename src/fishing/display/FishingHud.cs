using Godot;

namespace ChopChopMeow;

/// <summary>The time left to reel in a bite and a snapped rod's restring control.</summary>
internal sealed partial class FishingHud : PanelContainer {
    private const float HotbarClearance = 100;
    private readonly World world;
    private readonly PlayerControl control;
    private readonly BackpackDrawer backpack;
    private readonly Label title, restring;
    private readonly HBoxContainer reel;
    private readonly ProgressBar timer;
    private FishingStage? shown;

    internal FishingHud(World world, PlayerControl control, BackpackDrawer backpack) {
        this.world = world;
        this.control = control;
        this.backpack = backpack;
        Name = "fishing";
        MouseFilter = MouseFilterEnum.Ignore;
        AnchorLeft = AnchorRight = .5f;
        AnchorTop = AnchorBottom = 1;
        OffsetTop = OffsetBottom = -HotbarClearance;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        AddThemeStyleboxOverride("panel", Style.Plate);
        var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(rows);
        title = Style.Heading("Line snapped", 17);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.MouseFilter = MouseFilterEnum.Ignore;
        rows.AddChild(title);
        reel = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        reel.AddChild(Style.Glyph("line_mouse", 20, Style.Rim));
        reel.AddChild(Style.Text("Reel in", 14, Style.Rim));
        reel.Visible = false;
        rows.AddChild(reel);
        restring = Style.Text("R  Restring with Nettle fish line", 14, Style.Rim);
        rows.AddChild(restring);
        timer = new ProgressBar { Name = "bite_time", MouseFilter = MouseFilterEnum.Ignore, ShowPercentage = false, MaxValue = 1, CustomMinimumSize = new Vector2(190, 6), Visible = false };
        rows.AddChild(timer);
        Hide();
    }

    internal void Refresh() {
        string? rod = control.RodInHand;
        var fishing = world.Me.FishingCast;
        var stage = fishing?.Stage;
        Visible = rod != null && !world.Downed && !world.Caves.Underground
            && (stage is FishingStage.Bite or FishingStage.Fighting || stage == null && world.FishingRod.LineSnapped(rod));
        if (!Visible) return;
        KeepAboveBackpack();
        if (shown != stage) {
            shown = stage;
            title.Text = stage == FishingStage.Fighting ? "A larger fish is pulling!" : "Line snapped";
            title.Visible = stage != FishingStage.Bite;
            reel.Visible = timer.Visible = stage == FishingStage.Bite;
            restring.Visible = stage == null;
        }
        if (fishing is { Stage: FishingStage.Bite } bite) timer.Value = (bite.Until - world.Time) / FishingRod.BiteSeconds;
    }

    private void KeepAboveBackpack() {
        float bottom = -HotbarClearance;
        if (backpack.Visible) {
            var screen = GetParentAreaSize();
            var drawer = backpack.GetRect();
            if (drawer.Position.X < (screen.X + Size.X) / 2 && drawer.End.X > (screen.X - Size.X) / 2
                && drawer.End.Y > screen.Y - HotbarClearance - Size.Y && drawer.Position.Y > Size.Y + 12)
                bottom = Mathf.Min(bottom, drawer.Position.Y - screen.Y - 10);
        }
        if (OffsetBottom == bottom) return;
        OffsetTop = bottom - Size.Y;
        OffsetBottom = bottom;
    }
}
