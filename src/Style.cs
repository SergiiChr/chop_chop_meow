using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The enamel camp-gear look shared by every panel: speckled slate-blue enamel with a cream rim, beige wells,
/// cream slots for items with a count pill on their corner, and rounded buttons in muted brick, sage and mustard.
/// Style boxes, fonts and the enamel texture are made once, since creating a resource allocates.
/// </summary>
public static class Style {
    public static readonly Color Enamel = new("3b5470");
    public static readonly Color Line = new("263849");
    public static readonly Color Rim = new("efe6d2");
    public static readonly Color Beige = new("e3d5b8");
    /// <summary>A darker beige for a haul group, which sits on a beige well.</summary>
    public static readonly Color GroupTint = new("d3c3a1");
    public static readonly Color SlotFill = new("f6f0e2");
    public static readonly Color Ink = new("4a3d2e");
    public static readonly Color Tan = new("6d5b45");
    public static readonly Color Brick = new("b65a43");
    public static readonly Color Mustard = new("c9a14f");
    public static readonly Color Sage = new("6b8a6e");
    public static readonly Color Sky = new("6fa3c4");
    public static readonly Color Ember = new("d98a4e");
    /// <summary>Text on enamel that warns: a cost the bank cannot cover, a count the backpack is short of.</summary>
    public static readonly Color Warn = new("f2937c");
    /// <summary>On a dark popup: something there and ready, and something the player has that is not where it works for everyone.</summary>
    public static readonly Color Ready = new("8fcf9a"), Held = new("e8c468");
    public static readonly Color Rise = new("4f7a55");
    public static readonly Color FirebugGreen = new("adff76");
    /// <summary>Modulates: a faint picture of what an empty slot wants, something not ready yet, and what the open page does not take.</summary>
    public static readonly Color Ghost = new(1, 1, 1, .28f), Unready = new(1, 1, 1, .5f), Faded = new(1, 1, 1, .4f);

    // Boxes by colour are made once and shared, since creating a resource allocates; declared first so the boxes below can use them.
    private static readonly System.Collections.Generic.Dictionary<Color, StyleBoxFlat> tags = new();
    private static readonly System.Collections.Generic.Dictionary<Color, (StyleBoxFlat, StyleBoxFlat)> pills = new();
    private static readonly System.Collections.Generic.Dictionary<(Color, int), (StyleBoxFlat, StyleBoxFlat)> rounds = new();

    private const string BodyFontPath = "res://assets/fonts/Nunito.ttf";
    public static readonly Font Head = Weighted("res://assets/fonts/Fredoka.ttf", 600);
    public static readonly Font Body = Weighted(BodyFontPath, 700);
    public static readonly Font Bold = Weighted(BodyFontPath, 800);
    public static readonly Font Italic = Weighted(BodyFontPath, 700, new Transform2D(new Vector2(1f, .22f), Vector2.Down, Vector2.Zero));
    /// <summary>Handwriting, for the diary.</summary>
    public static readonly Font Hand = Weighted("res://assets/fonts/Caveat.ttf", 500), HandBold = Weighted("res://assets/fonts/Caveat.ttf", 700);
    /// <summary>The diary's ink.</summary>
    public static readonly Color DiaryInk = new("3f4a5e");
    /// <summary>The colour of the diary's paper in its cells.</summary>
    public static readonly Color DiaryPaper = new("f3ead2");

    private static Font Weighted(string path, int weight, Transform2D? transform = null) {
        var font = new FontVariation { BaseFont = GD.Load<FontFile>(path), VariationTransform = transform ?? Transform2D.Identity };
        font.VariationOpentype = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("wght"), weight } };
        return font;
    }

    // Built before the boards that use it, since static fields start in the order they are written.
    private static readonly Texture2D EnamelTexture = MakeEnamel();
    /// <summary>The enamel board every panel sits on: a cream rim with a dark outline around speckled enamel.</summary>
    public static readonly StyleBoxTexture Board = EnamelBox(20, 18);
    /// <summary>The Tools window's board, snug around what it shows so the window stays narrow beside the page.</summary>
    public static readonly StyleBoxTexture ToolsBoard = EnamelBox(6, 6);
    /// <summary>The HUD's smaller enamel plates.</summary>
    public static readonly StyleBoxTexture Plate = EnamelBox(14, 10);
    /// <summary>A beige well inside a board, holding a station's process row or a group of slots.</summary>
    public static readonly StyleBoxFlat Well = Flat(Beige, 14, 16);
    /// <summary>A job chip on a worker card: a small cream pill with a thin outline.</summary>
    public static readonly StyleBoxFlat Chip = Flat(SlotFill, 13, 2, Line, 2, horizontal: 8);
    /// <summary>A haul group's chip on a crew card.</summary>
    public static readonly StyleBoxFlat GroupChip = Flat(GroupTint, 13, 2, Line, 2, horizontal: 8);
    /// <summary>The ring a clickable well, such as a worker card, gets on hover.</summary>
    public static readonly StyleBoxFlat CardHover = Flat(Colors.Transparent, 14, 0, Mustard, 3);
    /// <summary>The trading post's price sign: beige enamel in a slate frame.</summary>
    public static readonly StyleBoxFlat Sign = Flat(Beige, 16, 16, Enamel, 5);
    /// <summary>The worker list that drops down from a job button.</summary>
    public static readonly StyleBoxFlat Dropdown = Flat(Beige, 12, 8, Line, 2);
    public static readonly StyleBoxFlat Tooltip = Flat(Line, 10, 10, Rim, 2);
    public static readonly StyleBoxFlat ButtonNormal = Flat(new Color("4b6582"), 20, 10, Rim, 3);
    public static readonly StyleBoxFlat ButtonHover = Flat(new Color("5a7593"), 20, 10, Rim, 3);
    public static readonly StyleBoxFlat ButtonPressed = Flat(Brick, 20, 10, Rim, 3);
    public static readonly StyleBoxFlat ButtonDisabled = Flat(new Color("40536a"), 20, 10, new Color(Rim, .5f), 3);
    public static readonly StyleBoxFlat SlotNormal = Flat(SlotFill, 14, 3, Line, 2);
    public static readonly StyleBoxFlat SlotHover = Flat(SlotFill, 14, 3, Mustard, 3);
    public static readonly StyleBoxFlat SlotPressed = Flat(new Color("ece2cc"), 14, 3, Brick, 3);
    /// <summary>A slot whose item the open page takes, a station's output, or the slot selected on the hotbar.</summary>
    public static readonly StyleBoxFlat SlotWanted = Flat(SlotFill, 14, 3, Brick, 3);
    public static readonly StyleBoxFlat SlotFuel = Flat(SlotFill, 14, 3, Ember, 3);
    public static readonly StyleBoxFlat SlotBank = Flat(SlotFill, 28, 3, Line, 2);
    /// <summary>A recipe plate: a larger slot; the recipe a station makes is ringed in mustard.</summary>
    public static readonly StyleBoxFlat PlateNormal = Flat(SlotFill, 16, 6, Line, 2), PlateHover = Flat(SlotFill, 16, 6, Mustard, 3), PlateKept = Flat(SlotFill, 16, 6, Brick, 6), PlateSelected = Flat(SlotFill, 16, 6, Brick, 3);
    /// <summary>The pill on a slot's corner that counts what it holds.</summary>
    public static readonly StyleBoxFlat CountPill = Flat(Line, 9, 0, Rim, 2, horizontal: 5);
    public static readonly StyleBoxFlat FirebugCountPill = Flat(new Color("234232"), 9, 0, FirebugGreen, 2, horizontal: 5);
    /// <summary>The count beside a job's name, and a menu badge's key.</summary>
    public static readonly StyleBoxFlat BeigePill = Flat(Beige, 12, 0, horizontal: 6);
    public static readonly StyleBoxFlat KeyPill = Flat(Beige, 9, 0, Line, 2, horizontal: 5);
    public static readonly StyleBoxFlat TagPill = Tag(Sage), BlueTag = Tag(Enamel);
    /// <summary>A flat pill for a short label, with room either side of its text.</summary>
    public static StyleBoxFlat Tag(Color bg) {
        if (!tags.TryGetValue(bg, out var box)) tags[bg] = box = Flat(bg, 13, 0, horizontal: 10);
        return box;
    }
    public static readonly StyleBoxFlat BarBack = Flat(Line, 7, 0);
    public static readonly StyleBoxFlat BarFill = Flat(Mustard, 7, 0);
    public static readonly StyleBoxFlat BarGrow = Flat(Sage, 7, 0);
    public static readonly StyleBoxEmpty None = new();
    /// <summary>A haul group's box in a worker's job list, and the same while a haul is dragged over it.</summary>
    public static readonly StyleBoxFlat GroupWell = Flat(GroupTint, 12, 6, GroupTint, 3), GroupOver = Flat(GroupTint, 12, 6, Sage, 3);
    /// <summary>The small cup on a job that shows what its place is set to make.</summary>
    public static readonly StyleBoxFlat MadeCup = Flat(SlotFill, 9, 3, new Color("b9a988"), 2);
    /// <summary>The ring round a job's number in the list.</summary>
    public static readonly StyleBoxFlat NumberRing = Flat(Colors.Transparent, 11, 0, Tan, 2);
    /// <summary>A job's row lifted onto the mouse.</summary>
    public static readonly StyleBoxFlat Lifted = Flat(SlotFill, 14, 4, Line, 3, horizontal: 8);
    /// <summary>A quiet button on a beige well: an outline only.</summary>
    public static readonly StyleBoxFlat OutlinePill = Flat(Colors.Transparent, 17, 6, Tan, 2, horizontal: 14), OutlinePillHover = Flat(new Color(SlotFill, .6f), 17, 6, Mustard, 2, horizontal: 14);

    /// <summary>The colours a job button comes in; the first is for the main job of a place, the next for hauling.</summary>
    public static readonly Color[] JobColors = { Brick, Sage, new("b08a45"), new("5f8aa6") };
    /// <summary>Round buttons in a panel's header: close in brick, an action in sage, filters in beige.</summary>
    public static readonly (StyleBoxFlat Normal, StyleBoxFlat Hover) CloseRound = Round(Brick, 18), ActionRound = Round(Sage, 18), FilterRound = Round(Beige, 18);
    public static readonly (StyleBoxFlat Normal, StyleBoxFlat Hover) TabRound = Round(Line, 24);
    private static readonly Color SlateTabFill = Sky.Darkened(.34f);
    /// <summary>Slate tabs lighten on hover and use a mustard rim only while selected.</summary>
    public static readonly (StyleBoxFlat Normal, StyleBoxFlat Hover) SlateTab = SlateTabLook(Rim), SlateTabSelected = SlateTabLook(Mustard);
    private static (StyleBoxFlat, StyleBoxFlat) SlateTabLook(Color rim) =>
        (Flat(SlateTabFill, 24, 0, rim, 3), Flat(SlateTabFill.Lightened(.12f), 24, 0, rim, 3));

    /// <summary>A stage on a track: done, the current one, and still to come.</summary>
    public static readonly StyleBoxFlat StageDone = Round(Sage, 24).Item1, StageNow = Round(Mustard, 24).Item1, StageTodo = Round(Line, 24).Item1;

    /// <summary>A flat rounded box: its fill, corner radius, the room inside it top and bottom, then its edge, the edge's width and other room left and right.</summary>
    public static StyleBoxFlat Flat(Color bg, int radius, int margin, Color? edge = null, int border = 0, int horizontal = -1) {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = edge ?? Colors.Transparent, AntiAliasing = true };
        box.SetCornerRadiusAll(radius);
        if (border > 0) box.SetBorderWidthAll(border);
        box.ContentMarginTop = box.ContentMarginBottom = margin;
        box.ContentMarginLeft = box.ContentMarginRight = horizontal >= 0 ? horizontal : margin;
        return box;
    }

    public static (StyleBoxFlat, StyleBoxFlat) Round(Color bg, int radius) {
        if (!rounds.TryGetValue((bg, radius), out var look)) rounds[(bg, radius)] = look = (Flat(bg, radius, 0, Rim, 3), Flat(bg.Lightened(.12f), radius, 0, Mustard, 3));
        return look;
    }

    /// <summary>A rounded job or action button's colours: its fill with the cream rim, and a lighter fill on hover.</summary>
    public static (StyleBoxFlat, StyleBoxFlat) Pill(Color bg) {
        if (!pills.TryGetValue(bg, out var look)) pills[bg] = look = (Flat(bg, 24, 0, Rim, 3, horizontal: 14), Flat(bg.Lightened(.1f), 24, 0, Mustard, 3, horizontal: 14));
        return look;
    }

    /// <summary>Sets a button's states to the given boxes.</summary>
    public static void Skin(Button button, StyleBox normal, StyleBox hover, StyleBox? pressed = null) {
        button.AddThemeStyleboxOverride("normal", normal); button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed ?? hover); button.AddThemeStyleboxOverride("hover_pressed", pressed ?? hover);
        button.AddThemeStyleboxOverride("disabled", normal); button.AddThemeStyleboxOverride("focus", None);
    }

    /// <summary>Sets a panel on the enamel board in the middle of the screen, at a size it grows from both ways.</summary>
    public static void Centered(PanelContainer panel, float width, float height) {
        panel.AnchorLeft = .5f; panel.AnchorRight = .5f; panel.AnchorTop = .5f; panel.AnchorBottom = .5f;
        panel.OffsetLeft = -width / 2; panel.OffsetRight = width / 2; panel.OffsetTop = -height / 2; panel.OffsetBottom = height / 2;
        panel.GrowHorizontal = Control.GrowDirection.Both; panel.GrowVertical = Control.GrowDirection.Both;
        panel.AddThemeStyleboxOverride("panel", Board);
    }

    /// <summary>Gives a button the rounded look of a job or action button in this colour.</summary>
    public static void SkinPill(Button button, Color color) { var look = Pill(color); Skin(button, look.Item1, look.Item2); }

    /// <summary>Dark text on a check box that sits on a beige well.</summary>
    public static void InkCheck(CheckBox box) => InkText(box);

    /// <summary>Dark text on a button that sits on a beige well, in every state.</summary>
    public static void InkText(Button button) {
        foreach (var state in CheckStates) button.AddThemeColorOverride(state, Ink);
    }
    private static readonly string[] CheckStates = { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" };

    /// <summary>The theme of the whole interface.</summary>
    public static Theme Interface() {
        var theme = new Theme { DefaultFont = Body };
        theme.DefaultFontSize = 16;
        theme.SetStylebox("panel", "PanelContainer", Board);
        theme.SetStylebox("normal", "Button", ButtonNormal);
        theme.SetStylebox("hover", "Button", ButtonHover);
        theme.SetStylebox("pressed", "Button", ButtonPressed);
        theme.SetStylebox("disabled", "Button", ButtonDisabled);
        theme.SetStylebox("hover_pressed", "Button", ButtonPressed);
        theme.SetStylebox("focus", "Button", None);
        theme.SetFont("font", "Button", Head);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" }) theme.SetColor(state, "Button", Rim);
        theme.SetColor("font_disabled_color", "Button", new Color(Rim, .45f));
        theme.SetColor("font_color", "Label", Rim);
        theme.SetColor("font_color", "CheckBox", Rim);
        theme.SetStylebox("normal", "CheckBox", None); theme.SetStylebox("hover", "CheckBox", None); theme.SetStylebox("pressed", "CheckBox", None); theme.SetStylebox("hover_pressed", "CheckBox", None);
        theme.SetConstant("separation", "VBoxContainer", 16);
        theme.SetConstant("separation", "HBoxContainer", 10);
        theme.SetStylebox("normal", "OptionButton", ButtonNormal);
        theme.SetStylebox("background", "ProgressBar", BarBack);
        theme.SetStylebox("fill", "ProgressBar", BarFill);
        // Tooltips read as solid popups with a bright edge rather than a translucent wash over the scene.
        theme.SetStylebox("panel", "TooltipPanel", Tooltip);
        theme.SetColor("font_color", "TooltipLabel", Rim);
        theme.SetFont("font", "TooltipLabel", Bold);
        return theme;
    }

    /// <summary>A label in the theme's body font that wraps at its width.</summary>
    public static Label Wrapped(string text, int size = 15, Color? color = null) {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", size); if (color != null) l.AddThemeColorOverride("font_color", color.Value); return l;
    }

    /// <summary>A beige well around a control.</summary>
    public static PanelContainer InWell(Control inner) {
        // A press on the well's own surface passes on, so it moves the window the well sits in.
        var well = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass }; well.AddThemeStyleboxOverride("panel", Well); well.AddChild(inner);
        return well;
    }

    /// <summary>Text over the world gets a dark outline so it reads on grass by day and night.</summary>
    public static Label Outlined(Label label) {
        label.AddThemeColorOverride("font_outline_color", Line); label.AddThemeConstantOverride("outline_size", 6);
        return label;
    }

    public static Label Heading(string text, int size = 23) {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontOverride("font", Head); label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", Rim);
        return label;
    }

    /// <summary>Plain text in the given colour, the body face by default; with <paramref name="wrap"/> it wraps at its width.</summary>
    public static Label Text(string text, int size, Color color, Font? font = null, bool wrap = false) {
        var label = new Label { Text = text, AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", font ?? Bold); label.AddThemeFontSizeOverride("font_size", size); label.AddThemeColorOverride("font_color", color);
        return label;
    }

    /// <summary>A small heading at the top of a well.</summary>
    public static Label WellLabel(string text) => Text(text, 13, Tan, Head);

    /// <summary>A label under a slot: what one batch takes or makes.</summary>
    public static Label PerBatch(string text) {
        var label = Text(text, 13, Tan); label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
    }

    /// <summary>A small pill with a key or count on it.</summary>
    public static Label Pill(string text, StyleBox box, Color color, int size = 12) {
        var label = Text(text, size, color);
        label.AddThemeStyleboxOverride("normal", box); label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
    }

    public static TextureRect Icon(Texture2D? texture, float size) => new() {
        Texture = texture,
        CustomMinimumSize = new Vector2(size, size),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

    /// <summary>A line icon from <c>assets/ui</c>, tinted for the background it sits on.</summary>
    public static TextureRect Glyph(string name, float size, Color tint) {
        var icon = Icon(GD.Load<Texture2D>($"res://assets/ui/{name}.svg"), size);
        icon.SelfModulate = tint;
        return icon;
    }

    /// <summary>The chevron points down beside an open group and right beside a closed one.</summary>
    public static string DisclosureGlyph(bool open) => open ? "line_chevron_down" : "line_chevron_right";

    /// <summary>Lays a control on a parent's corner: <paramref name="x"/> and <paramref name="y"/> are 0 or 1 for the side, the offset pushes it past the edge.</summary>
    public static T Corner<T>(T control, float x, float y, float offset = 6) where T : Control {
        control.AnchorLeft = control.AnchorRight = x; control.AnchorTop = control.AnchorBottom = y;
        control.GrowHorizontal = x > .5f ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        control.GrowVertical = y > .5f ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        control.OffsetLeft = control.OffsetRight = x > .5f ? offset : -offset;
        control.OffsetTop = control.OffsetBottom = y > .5f ? offset : -offset;
        control.MouseFilter = Control.MouseFilterEnum.Ignore;
        return control;
    }

    /// <summary>A board's texture: a rounded square with an outline, a cream rim and speckled enamel, sliced so the rim stays put and the enamel tiles.</summary>
    private static StyleBoxTexture EnamelBox(int horizontal, int vertical) => new() {
        Texture = EnamelTexture,
        TextureMarginLeft = 24,
        TextureMarginRight = 24,
        TextureMarginTop = 24,
        TextureMarginBottom = 24,
        AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.TileFit,
        AxisStretchVertical = StyleBoxTexture.AxisStretchMode.TileFit,
        ContentMarginLeft = horizontal,
        ContentMarginRight = horizontal,
        ContentMarginTop = vertical,
        ContentMarginBottom = vertical
    };

    private static Texture2D MakeEnamel() {
        const int Size = 96; const float Radius = 18;
        var image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        var random = new Random(7);
        var speckles = new bool[Size * Size];
        for (int i = 0; i < 70; i++) speckles[random.Next(Size) + random.Next(Size) * Size] = true;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) {
                // Distance inside the rounded square's edge, so each band blends a pixel wide.
                float dx = Math.Max(Radius - x - .5f, x + .5f - (Size - Radius)), dy = Math.Max(Radius - y - .5f, y + .5f - (Size - Radius));
                float outside = dx > 0 && dy > 0 ? MathF.Sqrt(dx * dx + dy * dy) - Radius : Math.Max(dx, dy) - Radius;
                float depth = -outside;
                Color c = depth < 2 ? Line : depth < 6 ? Rim : speckles[x + y * Size] ? Enamel.Lerp(Colors.White, .22f) : Enamel;
                if (depth > 1.5f && depth < 2.5f) c = Line.Lerp(Rim, depth - 1.5f);
                if (depth > 5.5f && depth < 6.5f) c = Rim.Lerp(Enamel, depth - 5.5f);
                image.SetPixel(x, y, c with { A = Math.Clamp(depth + .5f, 0, 1) });
            }
        return ImageTexture.CreateFromImage(image);
    }
}

/// <summary>
/// A furnace's heat as a round dial, with optional working ranges for the bellows.
/// </summary>
public partial class HeatDial : Control {
    public Func<float> Level { get; set; } = () => 0;
    public bool Glass { get; set; }
    public bool ShowZones { get; init; } = true;
    private const float Sweep = Mathf.Pi * 1.5f, Start = Mathf.Pi * .75f;

    /// <summary>Bellows show the current temperature beside the dial. The melting pot has a marked dial instead.</summary>
    internal VBoxContainer AddTo(HBoxContainer row, LiveUpdates live, Func<int> celsius) {
        row.AddThemeConstantOverride("separation", 18);
        Name = "heat";
        CustomMinimumSize = new Vector2(132, 132);
        row.AddChild(this);
        var column = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        column.AddThemeConstantOverride("separation", 8);
        row.AddChild(column);
        if (ShowZones) {
            var degrees = Style.Heading("", 30);
            column.AddChild(degrees);
            live.Watch(celsius, value => { QueueRedraw(); degrees.Text = $"{value} °C"; });
        } else live.Watch(celsius, _ => QueueRedraw());
        return column;
    }

    public override void _Draw() {
        var centre = Size / 2;
        float radius = Math.Min(Size.X, Size.Y) / 2 - 3;
        DrawCircle(centre, radius, Style.SlotFill);
        DrawArc(centre, radius, 0, Mathf.Tau, 48, Style.Line, 3, true);
        float track = radius - 8;
        DrawArc(centre, track, Start, Start + Sweep, 40, new Color(Style.Line, .3f), 2, true);
        if (ShowZones) {
            float min = Glass ? GlassBlowing.MinHeat : World.SteelHeat, max = Glass ? GlassBlowing.MaxHeat : 100;
            DrawArc(centre, track, Start + Sweep * min / 100, Start + Sweep * max / 100, 12, Glass ? Style.Ready : Style.Brick, 8, true);
            if (Glass) DrawArc(centre, track, Start + Sweep * max / 100, Start + Sweep, 12, Style.Brick, 8, true);
        } else DrawScale(centre, track);
        float heat = Mathf.Clamp(Level(), 0, 100);
        float fraction = ShowZones ? heat / 100 : World.Celsius(heat) / ScaleMax;
        var direction = Vector2.FromAngle(Start + Sweep * fraction);
        DrawLine(centre, centre + direction * (ShowZones ? track - 4 : track - 35), Style.Enamel, 4, true);
        DrawCircle(centre, 6, Style.Enamel);
    }

    private const float ScaleMax = 1800;

    private void DrawScale(Vector2 centre, float track) {
        for (int degrees = 0; degrees <= ScaleMax; degrees += 100) {
            // Leave room for the line where steel melts, between the two nearest ticks.
            if (degrees is 1400 or 1500) continue;
            Mark(degrees, degrees switch { 0 => "0", 500 => "500", 1000 => "1000", 1800 => "1800", _ => null });
        }
        Mark(1450, "1450");
        DrawString(Style.Bold, centre + new Vector2(-16, 47), "°C", HorizontalAlignment.Center, 32, 14, Style.Ink);

        void Mark(float degrees, string? text) {
            var direction = Vector2.FromAngle(Start + Sweep * degrees / ScaleMax);
            DrawLine(centre + direction * (track - (text == null ? 2 : 4)), centre + direction * track, Style.Line, 1.5f, true);
            if (text == null) return;
            var at = centre + direction * (track - 19);
            DrawString(Style.Bold, at + new Vector2(-18, 4), text, HorizontalAlignment.Center, 36, 12, Style.Ink);
        }
    }
}

/// <summary>The road from the trading post to Town, with each cart drawn where it is on its trip.</summary>
public partial class CartRoad : Control {
    public Texture2D? Cart { get; set; }
    /// <summary>How far each cart on this road has gone, out and back, from 0 to 1.</summary>
    public readonly System.Collections.Generic.List<float> Trips = new();

    public override void _Draw() {
        float y = Size.Y / 2;
        for (float x = 0; x < Size.X; x += 10) DrawLine(new Vector2(x, y), new Vector2(Math.Min(x + 4, Size.X), y), new Color(Style.Rim, .5f), 3);
        if (Cart == null) return;
        foreach (float trip in Trips) {
            // A cart drives out over the first half of its trip and back over the second.
            float along = trip < .5f ? trip * 2 : 2 - trip * 2;
            DrawTextureRect(Cart, new Rect2((Size.X - 30) * along, y - 15, 30, 30), false);
        }
    }
}
