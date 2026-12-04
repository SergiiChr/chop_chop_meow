using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The day dial and clock on a plate at the top of the right-hand corner column; the side panel opens below it.</summary>
public partial class ClockPlate : PanelContainer {
    private readonly World world;
    private readonly DayDial dial;
    private readonly Label time;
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
    }

    public void Refresh() {
        var now = (world.Day, Minute: (int)(world.DayPhase * GameData.MinutesPerDay), world.MoonUp);
        if (now == shown) return;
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

/// <summary>Shows what the next click in the world does, and offers resource choices during a work order.</summary>
public partial class ModeLabel : VBoxContainer {
    internal const string ChooseResource = "Choose resource…";
    private readonly World world;
    private readonly PlayerControl player;
    private readonly Label title = Style.Outlined(new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
    private readonly GridContainer pipeKeys = new() { Columns = 2, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly Button chooseResource;
    private readonly PanelContainer resources = new() { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, Visible = false };
    private ClickMode shown = new ClickMode.Normal();
    private bool shownFirstPerson;

    public ModeLabel(UiKit kit, PlayerControl player) {
        world = kit.World; this.player = player;
        AnchorRight = 1; OffsetTop = 18; MouseFilter = MouseFilterEnum.Ignore;
        title.AddThemeFontSizeOverride("font_size", 17); AddChild(title);
        pipeKeys.AddThemeConstantOverride("h_separation", 5);
        pipeKeys.AddThemeConstantOverride("v_separation", 2);
        foreach (var (key, action) in new[] { ("LMB", "- build"), ("RMB", "- remove"), ("R", "- rotate"), ("T", "- change type") }) {
            pipeKeys.AddChild(Style.Pill(key, Style.KeyPill, Style.Line, 13));
            pipeKeys.AddChild(Style.Outlined(Style.Text(action, 15, Style.Rim)));
        }
        AddChild(pipeKeys);

        chooseResource = kit.Button(ChooseResource, () => {
            if (player.Mode is ClickMode.Assign assign) player.Mode = assign with { ResourceListOpen = !assign.ResourceListOpen };
        });
        chooseResource.Name = "gather_resources";
        chooseResource.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        chooseResource.Visible = false;
        chooseResource.AddThemeFontSizeOverride("font_size", 14);
        Style.SkinPill(chooseResource, Style.Enamel);
        AddChild(chooseResource);
        AddChild(resources);
        BuildResourceChoices(kit);
    }

    /// <summary>One button per gathering job, whether or not the worker knows a spot for it.</summary>
    private void BuildResourceChoices(UiKit kit) {
        resources.AddThemeStyleboxOverride("panel", Style.Plate);
        var choices = new GridContainer { Columns = 4 };
        choices.AddThemeConstantOverride("h_separation", 5);
        choices.AddThemeConstantOverride("v_separation", 5);
        resources.AddChild(choices);
        var kinds = GatherRules.WorkOrderKinds.ToArray();
        Array.Sort(kinds, (a, b) => StringComparer.Ordinal.Compare(ResourceName(a), ResourceName(b)));
        foreach (var kind in kinds) {
            var button = kit.Button(ResourceName(kind), () => player.AssignGather(kind));
            button.Name = $"gather_{kind.Id()}";
            button.CustomMinimumSize = new Vector2(120, 34);
            button.Alignment = HorizontalAlignment.Left;
            button.Icon = Icons.Of(ResourceItem(kind));
            button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 22);
            button.AddThemeFontSizeOverride("font_size", 14);
            Style.Skin(button, Style.PlateNormal, Style.PlateHover, Style.PlateSelected);
            Style.InkText(button);
            choices.AddChild(button);
        }

        string ResourceName(ThingKind kind) => kind == ThingKind.Bush ? "Bushes" : world.Data.Name(ResourceItem(kind));
        static string ResourceItem(ThingKind kind) => kind == ThingKind.Water ? Water.Liquid : World.ResourceItem(kind);
    }

    public void Refresh(bool firstPerson) {
        if (player.Mode == shown && firstPerson == shownFirstPerson) return;
        shown = player.Mode;
        shownFirstPerson = firstPerson;
        pipeKeys.Visible = shown.Placing == ThingKind.SteelPiping;
        resources.Visible = shown is ClickMode.Assign { ResourceListOpen: true };
        chooseResource.Visible = shown is ClickMode.Assign && (!firstPerson || resources.Visible);
        title.Text = shown switch {
            { Placing: ThingKind.SteelPiping } => "Place steel piping",
            ClickMode.Assign => "Click on a resource for a worker to gather. Or choose one from the list.",
            ClickMode.Remove { Layer: Layer.Underground } => "REMOVE · Underground · Right click for surface · Esc to finish",
            ClickMode.Remove => "REMOVE · Surface · Right click for underground · Esc to finish",
            { Placing: ThingKind.Pier } => "PLACE PIER · Left click sea shore · Esc to cancel",
            { Placing: ThingKind.Mine } => "PLACE MINE · Left click ground · Esc to cancel",
            ClickMode.Dig => "DIG · Hold right mouse on open ground",
            { Placing: ThingKind kind } => $"PLACE {world.Data.Name(kind).ToUpperInvariant()} · Left click ground · C / V to turn · Esc to cancel",
            _ => ""
        };
    }
}

/// <summary>The respawn countdown, under "You collapsed" for a player no wolf pinned.</summary>
public partial class DeathLabel : Label {
    private readonly World world;
    private (bool Dead, bool Mauled, int Seconds) shown;

    public DeathLabel(World world) {
        this.world = world;
        AddThemeFontSizeOverride("font_size", 26); Style.Outlined(this);
        AutowrapMode = TextServer.AutowrapMode.Off; SetAnchorsAndOffsetsPreset(LayoutPreset.Center); GrowHorizontal = GrowDirection.Both;
        // Raised above the centred player so a downed body stays visible under the message.
        OffsetTop -= 190; OffsetBottom -= 190;
        HorizontalAlignment = HorizontalAlignment.Center; MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Refresh() {
        var now = (world.Dead, world.Mauled, Seconds: (int)MathF.Ceiling(world.RespawnIn));
        if (now == shown) return;
        shown = now;
        Text = world.Dead ? $"{(world.Mauled ? "" : "You collapsed\n")}Respawning in {now.Seconds}s" : "";
    }
}
