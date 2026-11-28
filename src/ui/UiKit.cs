using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace ChopChopMeow;

/// <summary>What ends or replaces the game in progress, for the menus and screens that offer it.</summary>
public interface IGameFlow {
    /// <summary>Starts a new game.</summary>
    void Restart();
    void Quit();
    void LoadSlot(int slot);
    void ShowStart();
    /// <summary>Renders at the given size and fits the window and the interface to it.</summary>
    void ApplyResolution(Vector2I size);
    /// <summary>Fills the whole screen with no window frame, or goes back to a window at the render size.</summary>
    void ApplyFullscreen(bool on);
    /// <summary>Shows or hides the frame rate counter.</summary>
    void ShowFrameRate(bool on);
    /// <summary>Draws the paint filter over the world, or turns it off.</summary>
    void ApplyPaintFilter(bool on);
    bool FirstPersonPreview { get; set; }
    bool CaveCameraTurns { get; set; }
    bool CaveMiniMap { get; set; }
    /// <summary>The server says this window's player owns the game, so it saves, loads and opens it to others.</summary>
    bool Owns { get; }
    /// <summary>The player is joining another game from their own: its server waits a while in case that fails.</summary>
    void StepAway();
    /// <summary>Goes back to the game a failed join stepped out of, saying why; false when no game is waiting.</summary>
    bool ReturnAfterFailedJoin(string reason);
}

/// <summary>
/// What the interface's parts work with: the world, how a player action runs, and the buttons that run one.
/// Every button runs its action through <see cref="Act"/> and then refreshes the screen.
/// </summary>
public sealed class UiKit(World world, Sounds sounds, Action<string> notify, Action refresh, Action<string> openRecipeMap) {
    public World World { get; } = world;
    public Sounds Sounds { get; } = sounds;
    private readonly List<Func<bool>> holds = new();

    /// <summary>A menu or overlay holds the player; only a game nobody else is in stops the world too.</summary>
    public bool Paused {
        get {
            foreach (var open in holds) if (open()) return true;
            return false;
        }
    }

    /// <summary>Adds what pauses the game while it is open, so no part writes or restores another's pause.</summary>
    public void HoldWhile(Func<bool> open) => holds.Add(open);


    /// <summary>Tells the player something through the game's message stack.</summary>
    public void Notify(string message) => notify(message);

    /// <summary>Brings everything on screen up to date with the world.</summary>
    public void Refresh() => refresh();

    /// <summary>Runs a player action, then brings the screen up to date.</summary>
    public void Run(Action action) { action(); Refresh(); }

    /// <summary>Runs a player action that gives a value back, such as how many items moved, then brings the screen up to date.</summary>
    public T Run<T>(Func<T> action) {
        T result = default!;
        Run(() => { result = action(); });
        return result;
    }

    /// <summary>Lets Alt-click look up the item shown by a slot without doing its usual action.</summary>
    public void LinkRecipeMap(ItemSlot slot, Func<string?> item) {
        slot.RecipeLink = () => { if (item() is { Length: > 0 } id) openRecipeMap(id); };
    }

    public Button Button(string text, Action action, bool disabled = false) {
        var b = new Button { Text = text, Disabled = disabled, MouseDefaultCursorShape = Control.CursorShape.PointingHand, CustomMinimumSize = new Vector2(0, 34), FocusMode = Control.FocusModeEnum.None };
        b.Pressed += () => Run(action); return b;
    }

    /// <summary>A wide rounded button for a page's main actions.</summary>
    public Button BigButton(string text, Color color, Action action) {
        var button = Button(text, action); button.CustomMinimumSize = new Vector2(0, 56); button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Style.SkinPill(button, color);
        button.AddThemeFontSizeOverride("font_size", 17);
        return button;
    }

    /// <summary>
    /// Makes <paramref name="screen"/> a window over the dimmed screen: a box at least <paramref name="width"/> wide and <paramref name="height"/> tall in the
    /// middle, holding a header of <paramref name="title"/> with a close button, over a column for what the window shows.
    /// Gives the shade, which a press beside the box lands on, and the column.
    /// </summary>
    public (ColorRect Shade, VBoxContainer Column) Window(Control screen, float width, StyleBox box, Label title, Action close, string closeName, int separation, float height = 0) {
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(Style.Line, .55f) };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); screen.AddChild(shade);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); screen.AddChild(center);
        var board = new PanelContainer { CustomMinimumSize = new Vector2(width, height) };
        board.AddThemeStyleboxOverride("panel", box); center.AddChild(board);
        var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", separation); board.AddChild(column);
        var header = new HBoxContainer(); column.AddChild(header);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; header.AddChild(title);
        header.AddChild(HeaderButton("close", "Close · Esc", close, Style.CloseRound, closeName));
        return (shade, column);
    }

    /// <summary>A round button in a panel's header, with a line icon.</summary>
    public Button HeaderButton(string glyph, string tooltip, Action action, (StyleBoxFlat Normal, StyleBoxFlat Hover) look, string name = "") =>
        HeaderButton(GD.Load<Texture2D>($"res://assets/ui/line_{glyph}.svg"), tooltip, action, look, name,
            look.Normal == Style.FilterRound.Normal ? Style.Ink : Style.Rim);

    /// <summary>A round button in a panel's header whose icon keeps its own colors unless tinted.</summary>
    public Button HeaderButton(Texture2D? icon, string tooltip, Action action, (StyleBoxFlat Normal, StyleBoxFlat Hover) look, string name, Color? tint) {
        var button = Button("", action); button.TooltipText = tooltip; button.CustomMinimumSize = new Vector2(38, 38); button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        if (name != "") button.Name = name;
        Style.Skin(button, look.Normal, look.Hover);
        button.Icon = icon; button.ExpandIcon = true; button.IconAlignment = HorizontalAlignment.Center;
        button.AddThemeConstantOverride("icon_max_width", 18);
        if (tint is Color color) {
            button.AddThemeColorOverride("icon_normal_color", color);
            button.AddThemeColorOverride("icon_hover_color", color);
        }
        return button;
    }
}

/// <summary>
/// What keeps an open page up to date: every update runs on each refresh, and a watched value is drawn only when it changes,
/// so an open panel allocates nothing while what it shows stays the same.
/// </summary>
public sealed class LiveUpdates {
    private readonly List<Action> updates = new();

    public void Add(Action update) => updates.Add(update);
    public void Clear() => updates.Clear();

    /// <summary>Runs the updates in the order they were added.</summary>
    public void Run() { foreach (var update in updates) update(); }

    /// <summary>Calls <paramref name="draw"/> on the first refresh and whenever <paramref name="read"/> gives something new.</summary>
    public void Watch<T>(Func<T> read, Action<T> draw) {
        bool first = true;
        T shown = default!;
        updates.Add(() => {
            T now = read();
            if (!first && EqualityComparer<T>.Default.Equals(now, shown)) return;
            first = false; shown = now; draw(now);
        });
    }

    /// <summary>
    /// Makes a tick box <paramref name="change"/> what <paramref name="read"/> gives, which the server decides.
    /// A click shows at once, and once the answer has had time to come the box shows what the server said, so a refused tick goes back.
    /// </summary>
    public void Tick(BaseButton box, Func<bool> read, Action<bool> change) {
        ulong trusted = 0;
        box.Toggled += on => { change(on); trusted = Time.GetTicksMsec() + (ulong)(Net.AnswerSeconds * 1000); };
        updates.Add(() => { if (Time.GetTicksMsec() >= trusted) box.SetPressedNoSignal(read()); });
    }

    /// <summary>Keeps a label's text to what <paramref name="write"/> writes on each refresh.</summary>
    public void Bind(Label label, Action<StringBuilder> write) => Bind(shown => label.Text = shown, write);

    /// <summary>Rebuilds text on each refresh and hands it to <paramref name="show"/> when it changes.</summary>
    public void Bind(Action<string> show, Action<StringBuilder> write) {
        var text = new LiveText(show);
        updates.Add(() => { write(text.Clear()); text.Show(); });
    }
}

/// <summary>
/// Text rebuilt on every refresh into a reused buffer and handed to Godot only when it differs from what is shown,
/// so an open panel allocates nothing while what it shows stays the same.
/// </summary>
public sealed class LiveText(Action<string> show) {
    private readonly StringBuilder text = new();
    private string? shown;
    public StringBuilder Clear() => text.Clear();
    public void Show() {
        if (shown != null && text.Equals(shown.AsSpan())) return;
        shown = text.ToString(); show(shown);
    }

    /// <summary>Text from a writer that panels also use live, for one-off labels and messages.</summary>
    public static string Of(Action<StringBuilder> write) {
        var text = new StringBuilder(); write(text); return text.ToString();
    }
}

/// <summary>
/// A window the player moves by dragging an empty spot on it.
/// It stays on screen, and <see cref="ResetPlace"/> puts it back where it opens.
/// </summary>
public abstract partial class MovableWindow : PanelContainer {
    /// <summary>Where on the window the held mouse grabbed it, or null while it is not being moved.</summary>
    private Vector2? grab;

    /// <summary>How far the player has moved the window from where it opens; code that places the window adds it to its offsets.</summary>
    protected Vector2 Moved { get; private set; }

    /// <summary>Puts the window back where it opens.</summary>
    public void ResetPlace() { Shift(-Moved); grab = null; }

    public override void _GuiInput(InputEvent ev) {
        // A press while an item is carried drops the item rather than grabbing the window.
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } click && !GetViewport().GuiIsDragging()) {
            grab = click.Pressed ? click.Position : null; AcceptEvent();
        } else if (ev is InputEventMouseMotion motion && grab is Vector2 held && (motion.ButtonMask & MouseButtonMask.Left) != 0) {
            var to = (Position + motion.Position - held).Clamp(Vector2.Zero, (GetParentAreaSize() - Size).Max(Vector2.Zero));
            Shift(to - Position); AcceptEvent();
        }
    }

    /// <summary>Moves the window by this much from where it is.</summary>
    protected void Shift(Vector2 by) {
        Moved += by;
        // Offsets rather than Position: setting Position would also pin the size, and the side panel hugs what it shows.
        OffsetLeft += by.X; OffsetRight += by.X; OffsetTop += by.Y; OffsetBottom += by.Y;
    }
}
