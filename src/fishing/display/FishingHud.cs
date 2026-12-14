using Godot;

namespace ChopChopMeow;

/// <summary>The bait controls and the time left to reel in a bite.</summary>
internal sealed partial class FishingHud : PanelContainer {
    private const float HotbarClearance = 100;
    private readonly World world;
    private readonly PlayerControl control;
    private readonly BackpackDrawer backpack;
    private readonly Label title, restring;
    private readonly HBoxContainer cast, reel;
    private readonly ProgressBar timer;
    private FishingStage? shown;
    private bool shownSnapped;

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
        title = Style.Heading("Fishing rod", 17);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.MouseFilter = MouseFilterEnum.Ignore;
        rows.AddChild(title);
        cast = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        cast.AddThemeConstantOverride("separation", 14);
        cast.AddChild(MouseHint("", "Cast with a worm"));
        cast.AddChild(MouseHint("Shift +", "Cast with a firebug"));
        rows.AddChild(cast);
        reel = MouseHint("", "Reel in");
        reel.Visible = false;
        rows.AddChild(reel);
        restring = Style.Text("R  Restring with Nettle fish line", 14, Style.Rim);
        restring.Visible = false;
        rows.AddChild(restring);
        timer = new ProgressBar { Name = "bite_time", MouseFilter = MouseFilterEnum.Ignore, ShowPercentage = false, MaxValue = 1, CustomMinimumSize = new Vector2(190, 6), Visible = false };
        rows.AddChild(timer);
        Hide();
    }

    private static HBoxContainer MouseHint(string modifier, string action) {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        if (modifier != "") row.AddChild(Style.Text(modifier, 14, Style.Rim));
        row.AddChild(Style.Glyph("line_mouse", 20, Style.Rim));
        row.AddChild(Style.Text(action, 14, Style.Rim));
        return row;
    }

    internal void Refresh() {
        string? rod = control.RodInHand;
        var fishing = world.Me.FishingCast;
        Visible = rod != null && !world.Downed && !world.Caves.Underground;
        if (!Visible) return;
        KeepAboveBackpack();
        bool snapped = world.FishingRod.LineSnapped(rod!);
        var stage = fishing?.Stage;
        if (shown != stage || shownSnapped != snapped) {
            (shown, shownSnapped) = (stage, snapped);
            title.Text = stage switch {
                FishingStage.Bite => "Bite! Reel in now",
                FishingStage.Fighting => "A larger fish is pulling!",
                FishingStage.Waiting or FishingStage.OpenWater => "Watch the bobber…",
                _ => snapped ? "Line snapped" : "Fishing rod"
            };
            cast.Visible = stage == null && !snapped;
            reel.Visible = stage == FishingStage.Bite;
            restring.Visible = stage == null && snapped;
            timer.Visible = stage == FishingStage.Bite;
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
