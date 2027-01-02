using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The day dial, clock and season at the top of the right-hand corner column; the side panel opens below it.</summary>
public partial class ClockPlate : PanelContainer {
    private readonly World world;
    private readonly DayDial dial;
    private readonly Label time, season;
    // What the clock shows, so its text is built only when it changes: building it allocates.
    private (int Day, int Minute, bool MoonUp) shown = (-1, -1, false);

    public ClockPlate(World world) {
        this.world = world;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", Style.Plate);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; column.AddThemeConstantOverride("separation", 6); AddChild(column);
        dial = new DayDial(world) {
            Name = "sky_dial",
            CustomMinimumSize = new Vector2(0, 84),
            MouseFilter = MouseFilterEnum.Pass,
        }; column.AddChild(dial);
        time = Style.Heading("", 16); time.HorizontalAlignment = HorizontalAlignment.Center; column.AddChild(time);
        season = Style.Text("", 14, Style.Rim); season.HorizontalAlignment = HorizontalAlignment.Center; column.AddChild(season);
    }

    public void Refresh() {
        var now = (world.Day, Minute: (int)(world.DayPhase * GameData.MinutesPerDay), world.MoonUp);
        if (now == shown) return;
        if (now.Day != shown.Day) season.Text = world.Season.ToString();
        shown = now;
        int hour = (int)world.Hour;
        time.Text = $"Day {now.Day} · {hour}:{now.Minute % 60:00}";
        dial.QueueRedraw();
    }
}

/// <summary>The right-hand corner column: the clock plate with the frame rate under it.</summary>
public partial class Corner : VBoxContainer {
    public readonly ClockPlate Clock;
    public readonly FrameRate FrameRate = new();

    public Corner(World world) {
        AnchorLeft = 1; AnchorRight = 1; OffsetLeft = -200; OffsetRight = -20; OffsetTop = 18; OffsetBottom = 18; MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);
        Clock = new ClockPlate(world); AddChild(Clock); AddChild(FrameRate);
    }

    public void Refresh() { Clock.Refresh(); FrameRate.Refresh(); }
}

/// <summary>The frame rate under the clock, built only when the whole number changes: building it allocates.</summary>
public partial class FrameRate : Label {
    private int shown = -1;

    public FrameRate() {
        Name = "frame_rate";
        AddThemeFontSizeOverride("font_size", 15); Style.Outlined(this);
        HorizontalAlignment = HorizontalAlignment.Right; MouseFilter = MouseFilterEnum.Ignore; Visible = Settings.FrameRate;
    }

    public void Refresh() {
        if (!Visible) return;
        int now = (int)Engine.GetFramesPerSecond();
        if (now == shown) return;
        shown = now;
        Text = $"{now} fps";
    }
}

/// <summary>Says what the next click in the world does while a placement or a work order is under way.</summary>
public partial class ModeLabel : VBoxContainer {
    private readonly World world;
    private readonly PlayerControl player;
    private readonly Label title = Style.Outlined(new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
    private readonly GridContainer pipeKeys = new() { Columns = 2, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly HBoxContainer supportShortcut = TooltipTemplate.ShortcutRow(new("", "Fit at the snapped support point"), fontSize: 15);
    private ClickMode shown = new ClickMode.Normal();
    private (bool Hover, bool Carrying) rescueShown;
    private readonly HBoxContainer rescueShortcut = new() {
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
        Visible = false
    };
    private readonly Label rescueAction = Style.Outlined(Style.Text("", 15, Style.Rim));
    internal bool HoveringPatient { get; set; }

    public ModeLabel(UiKit kit, PlayerControl player) {
        world = kit.World; this.player = player;
        AnchorRight = 1; OffsetTop = 18; MouseFilter = MouseFilterEnum.Ignore;
        title.AddThemeFontSizeOverride("font_size", 17); AddChild(title);
        pipeKeys.AddThemeConstantOverride("h_separation", 5);
        pipeKeys.AddThemeConstantOverride("v_separation", 2);
        foreach (var (button, action) in new[] { (MouseButton.Left, "- build"), (MouseButton.Right, "- remove") }) {
            var glyph = Style.Glyph("line_mouse", 22, Style.Rim);
            glyph.FlipH = button == MouseButton.Left;
            pipeKeys.AddChild(glyph);
            pipeKeys.AddChild(Style.Outlined(Style.Text(action, 15, Style.Rim)));
        }
        foreach (var (key, action) in new[] { ("R", "- rotate"), ("T", "- change type") }) {
            pipeKeys.AddChild(Style.Pill(key, Style.KeyPill, Style.Line, 13));
            pipeKeys.AddChild(Style.Outlined(Style.Text(action, 15, Style.Rim)));
        }
        AddChild(pipeKeys);
        supportShortcut.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        supportShortcut.Visible = false;
        AddChild(supportShortcut);
        var mouse = Style.Glyph("line_mouse", 24, Style.Rim);
        mouse.FlipH = true;
        rescueShortcut.AddChild(mouse);
        rescueShortcut.AddChild(rescueAction);
        AddChild(rescueShortcut);
    }

    public void Refresh() {
        var rescue = (Hover: HoveringPatient, Carrying: world.Rescue.PatientOf(world.Me) != null);
        if (player.Mode == shown && rescue == rescueShown) return;
        shown = player.Mode;
        rescueShown = rescue;
        rescueShortcut.Visible = rescue.Hover || rescue.Carrying;
        rescueAction.Text = rescue.Carrying ? "Bring them inside an unlocked cabin" : "Carry the collapsed player";
        pipeKeys.Visible = SteelPipes.IsPlan(shown.Placing);
        supportShortcut.Visible = shown.Placing is ThingKind support && MineSupports.IsPlan(support);
        title.Text = rescue.Carrying ? "Carrying the collapsed player · Esc to set down" : shown switch {
            { Placing: ThingKind.InsulatedPipe } => "Build or upgrade an insulated pipe",
            { Placing: ThingKind.SteelPiping } => "Place steel piping",
            ClickMode.Assign => "Click on a resource for a worker to gather. Or choose one from the list.",
            ClickMode.Remove { Layer: Layer.Underground } => "REMOVE · Underground · Right click for surface · Esc to finish",
            ClickMode.Remove => "REMOVE · Surface · Right click for underground · Esc to finish",
            { Placing: ThingKind.Pier } => "PLACE PIER · Left click sea shore · Esc to cancel",
            { Placing: ThingKind.Tunnel } => "MARK TUNNEL · Left click the cliff outline or GPS site · Esc to cancel",
            { Placing: ThingKind.MountainStairs } => "MARK MOUNTAIN STAIRS · C / V to turn uphill · Esc to cancel",
            { Placing: ThingKind.Mine } => "PLACE MINE · Left click ground · Esc to cancel",
            { Placing: ThingKind.SteelSupport } => "PLACE STEEL SUPPORT · Aim near an open support point · Esc to cancel",
            { Placing: ThingKind.TimberSupport } => "PLACE TIMBER SUPPORT · Aim near an open support point · Esc to cancel",
            ClickMode.Dig => "DIG · Hold right mouse on open ground",
            { Placing: ThingKind kind } => $"PLACE {world.Data.Name(kind).ToUpperInvariant()} · Left click ground · C / V to turn · Esc to cancel",
            _ => ""
        };
    }
}

/// <summary>The respawn countdown and what happened to the player.</summary>
public partial class DeathLabel : Label {
    private readonly World world;
    private (bool Dead, bool Mauled, bool Drowned, bool Cracking, bool Impaled, bool PlayingImpale, int Seconds, TemperatureCollapseCause Collapse, bool Recovering, bool Carried) shown;

    public DeathLabel(World world) {
        this.world = world;
        AddThemeFontSizeOverride("font_size", 26); Style.Outlined(this);
        AutowrapMode = TextServer.AutowrapMode.Off; SetAnchorsAndOffsetsPreset(LayoutPreset.Center); GrowHorizontal = GrowDirection.Both;
        // Raised above the centred player so a downed body stays visible under the message.
        OffsetTop -= 190; OffsetBottom -= 190;
        HorizontalAlignment = HorizontalAlignment.Center; MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Refresh() {
        var temperature = world.Temperature;
        var impale = world.Deaths.RecentImpale;
        var now = (world.Dead, world.Mauled, world.Me.Drowned, Cracking: !world.Downed && !world.Caves.Underground && world.LakeIce.Thin(world.Player), Impaled: impale.HasValue,
            PlayingImpale: impale?.ImpalePlaying(world.Time) == true, Seconds: (int)MathF.Ceiling(world.RespawnIn), temperature.Collapse, temperature.Recovering, Carried: world.Me.RescueCarrier != 0);
        if (now == shown) return;
        if (shown.Cracking != now.Cracking) Position += Vector2.Up * (now.Cracking ? 105 : -105);
        shown = now;
        string cause = now.Impaled ? "The stag impaled you\n" : now.Drowned ? "You drowned\n" : now.Mauled ? "" : "You collapsed\n";
        Text = now.Cracking ? "Thin ice is cracking!\nMove away!" : now.Dead ? (now.PlayingImpale ? "" : $"{cause}Respawning in {now.Seconds}s") : now.Collapse switch {
            TemperatureCollapseCause.Heat when now.Carried && !now.Recovering => "Being carried",
            TemperatureCollapseCause.Cold when now.Carried && !now.Recovering => "Collapsed from cold\nBeing carried",
            TemperatureCollapseCause.Heat when now.Recovering => "Cooling down",
            TemperatureCollapseCause.Cold => now.Recovering ? "Collapsed from cold\nWarming up" : "Collapsed from cold\nWarmth from a fire or cabin can help",
            _ => ""
        };
    }
}
