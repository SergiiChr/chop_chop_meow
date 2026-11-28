using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The main menu and the save, load, options and Controls screens shared with the pause menu.</summary>
public partial class StartMenu : ColorRect {
    /// <summary>Render sizes to pick from, 16:9 and 16:10.</summary>
    public static readonly Vector2I[] Resolutions = { new(1280, 720), new(1440, 900), new(1600, 900), new(1920, 1080), new(1920, 1200), new(2560, 1440), new(2560, 1600), new(3840, 2160), new(3840, 2400) };
    /// <summary>Frame rate caps offered in the options; 0 leaves the rate to vsync alone.</summary>
    private static readonly int[] FrameLimits = { 0, 60, 90 };
    private static readonly AntiAliasing[] AntiAliasings = { AntiAliasing.Off, AntiAliasing.FsrUpscale, AntiAliasing.FsrNative, AntiAliasing.Taa };
    private readonly UiKit kit;
    private readonly World world;
    private readonly Saves saves;
    private readonly Net net;
    private readonly SidePanel panel;
    private readonly Action hideMenu;
    private readonly IGameFlow flow;
    private Action? screenBack;
    private Label joinStatus = null!;
    private Label reconnectStatus = null!;

    /// <summary>The column the open screen's title and controls sit in.</summary>
    public VBoxContainer Screen { get; }
    /// <summary>Why the last joined game ended, shown once on the start menu.</summary>
    public string LeftReason { get; set; } = "";

    public StartMenu(UiKit kit, Saves saves, Net net, SidePanel panel, Action hideMenu, IGameFlow flow) {
        this.kit = kit; world = kit.World; this.saves = saves; this.net = net; this.panel = panel; this.hideMenu = hideMenu; this.flow = flow;
        Color = new Color(.07f, .12f, .09f, .86f); Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer(); center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(center);
        var box = new PanelContainer { CustomMinimumSize = new Vector2(460, 0) }; center.AddChild(box);
        Screen = new VBoxContainer(); box.AddChild(Screen);
        world.Replaced += Close;
        kit.HoldWhile(() => Visible);
    }

    /// <summary>Clears the column for a new screen under a title; <paramref name="back"/> is what Esc does there.</summary>
    public void Open(string heading, Action? back) {
        foreach (var child in Screen.GetChildren()) { Screen.RemoveChild(child); child.QueueFree(); }
        var title = Style.Wrapped(heading, 22); title.HorizontalAlignment = HorizontalAlignment.Center; Screen.AddChild(title);
        screenBack = back; Visible = true; hideMenu();
    }

    public void AddButton(string text, Action action, bool disabled = false) => Screen.AddChild(kit.Button(text, action, disabled));

    public void Close() { Visible = false; screenBack = null; }

    /// <summary>What Esc does on the open screen.</summary>
    public void Back() => screenBack?.Invoke();

    public void ShowStart() {
        panel.Close(); Open("CHOP CHOP MEOW", null);
        if (LeftReason != "") { var note = Style.Wrapped(LeftReason, 14, new Color("f2b38b")); note.HorizontalAlignment = HorizontalAlignment.Center; Screen.AddChild(note); LeftReason = ""; }
        int latest = Saves.Newest();
        AddButton("Continue", () => flow.LoadSlot(latest), latest < 0);
        AddButton("New game", flow.Restart);
        AddButton("Load game", () => ShowSlots(false, ShowStart));
        AddButton("Join game", () => ShowJoin(ShowStart, false));
        AddButton("Options", () => ShowOptions(ShowStart));
        AddButton("Controls", () => ShowControls(ShowStart));
        AddButton("Quit", flow.Quit);
    }

    public void ShowControls(Action back) {
        Open("CONTROLS", back);
        Screen.AddChild(new ControlsList());
        AddButton("Back · Esc", back);
    }

    public void ShowSlots(bool saving, Action back) {
        Open(saving ? "SAVE GAME" : "LOAD GAME", back);
        // The autosave is written by the game alone, so it is only offered for loading.
        for (int n = saving ? 1 : 0; n <= Saves.SlotCount; n++) {
            int target = n;
            AddButton(Saves.SlotLabel(n), () => { if (saving) { saves.Save(target); back(); } else flow.LoadSlot(target); }, !saving && !Saves.SlotUsed(n));
        }
        AddButton("Back · Esc", back);
    }

    public void ShowOptions(Action back) {
        Open("OPTIONS", back);
        var row = new HBoxContainer(); Screen.AddChild(row);
        var label = Style.Wrapped("Resolution"); label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(label);
        var smoothing = new OptionButton { Name = "anti_aliasing", CustomMinimumSize = new Vector2(180, 38), FocusMode = Control.FocusModeEnum.None };
        var picker = new OptionButton { Name = "resolution", CustomMinimumSize = new Vector2(180, 38), FocusMode = Control.FocusModeEnum.None };
        foreach (var size in Resolutions) picker.AddItem($"{size.X} × {size.Y}");
        picker.Selected = Array.IndexOf(Resolutions, Settings.Resolution);
        picker.ItemSelected += index => {
            Settings.Store("display", "resolution", Resolutions[index]);
            flow.ApplyResolution(Resolutions[index]);
            NameAntiAliasings(smoothing);
        };
        row.AddChild(picker);
        var limitRow = new HBoxContainer(); Screen.AddChild(limitRow);
        var limitLabel = Style.Wrapped("Frame rate limit"); limitLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; limitRow.AddChild(limitLabel);
        var limits = new OptionButton { Name = "frame_limit", CustomMinimumSize = new Vector2(180, 38), FocusMode = Control.FocusModeEnum.None };
        foreach (int fps in FrameLimits) limits.AddItem(fps == 0 ? "Off" : $"{fps} fps");
        limits.Selected = Math.Max(0, Array.IndexOf(FrameLimits, Settings.FrameLimit));
        limits.ItemSelected += index => {
            Settings.Store("display", "frame_limit", FrameLimits[index]);
            Engine.MaxFps = FrameLimits[index];
        };
        limitRow.AddChild(limits);
        var musicRow = new HBoxContainer(); Screen.AddChild(musicRow);
        var musicLabel = Style.Wrapped("Music volume"); musicLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; musicRow.AddChild(musicLabel);
        var slider = new HSlider { Name = "music", MaxValue = 100, Step = 5, Value = Settings.MusicVolume * 100, CustomMinimumSize = new Vector2(180, 38), FocusMode = Control.FocusModeEnum.None };
        slider.ValueChanged += value => {
            Settings.Store("audio", "music", value / 100);
            kit.Sounds.MusicVolume = (float)value / 100;
        };
        musicRow.AddChild(slider);
        var smoothingRow = new HBoxContainer(); Screen.AddChild(smoothingRow);
        var smoothingLabel = Style.Wrapped("Anti-aliasing"); smoothingLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; smoothingRow.AddChild(smoothingLabel);
        foreach (var _ in AntiAliasings) smoothing.AddItem("");
        NameAntiAliasings(smoothing);
        smoothing.Selected = Array.IndexOf(AntiAliasings, Settings.AntiAliasing);
        smoothing.ItemSelected += index => {
            Settings.Store("display", "anti_aliasing", (int)AntiAliasings[index]);
            Settings.ApplyAntiAliasing(GetViewport(), AntiAliasings[index]);
        };
        smoothingRow.AddChild(smoothing);
        Toggle("First-person preview", "first_person_preview", flow.FirstPersonPreview, on => flow.FirstPersonPreview = on);
        Toggle("Cave camera turns with you (trial)", "cave_camera_turns", flow.CaveCameraTurns, on => { Settings.Store("display", "cave_camera_turns", on); flow.CaveCameraTurns = on; });
        Toggle("Cave minimap (debug)", "cave_minimap", flow.CaveMiniMap, on => { Settings.Store("display", "cave_minimap", on); flow.CaveMiniMap = on; });
        Toggle("Paint filter", "paint_filter", Settings.PaintFilter, on => { Settings.Store("display", "paint_filter", on); flow.ApplyPaintFilter(on); });
        Toggle("Fullscreen", "fullscreen", Settings.Fullscreen, on => { Settings.Store("display", "fullscreen", on); flow.ApplyFullscreen(on); });
        Toggle("Frame rate counter", "fps", Settings.FrameRate, on => { Settings.Store("display", "fps", on); flow.ShowFrameRate(on); });
        AddButton("Back · Esc", back);
    }

    /// <summary>Names each anti-aliasing choice, with the size the FSR ones draw the world at for the current render size.</summary>
    private void NameAntiAliasings(OptionButton smoothing) {
        var render = GetWindow().ContentScaleSize; var upscale = Settings.FsrUpscaleSize(render);
        for (int i = 0; i < AntiAliasings.Length; i++) smoothing.SetItemText(i, AntiAliasings[i] switch {
            AntiAliasing.Off => "Off",
            AntiAliasing.FsrUpscale => $"FSR Upscale ({upscale.X} × {upscale.Y})",
            AntiAliasing.FsrNative => $"FSR Native ({render.X} × {render.Y})",
            _ => "TAA"
        });
    }

    /// <summary>A labelled switch on its own row, which applies its setting as it is toggled.</summary>
    private void Toggle(string text, string name, bool on, Action<bool> change) {
        var row = new HBoxContainer(); Screen.AddChild(row);
        var label = Style.Wrapped(text); label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(label);
        var toggle = new CheckButton { Name = name, ButtonPressed = on, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 38) };
        toggle.Toggled += value => change(value); row.AddChild(toggle);
    }

    /// <summary>The join popup: the host's address and port, which starts out as the port a host opens.</summary>
    /// <param name="inGame">Opened from the pause menu: a game this window started is autosaved before the host's world replaces it.</param>
    public void ShowJoin(Action back, bool inGame) {
        Open("JOIN A GAME", () => {
            if (net.Connecting) { net.Leave(); if (flow.ReturnAfterFailedJoin("Join cancelled.")) return; }
            back();
        });
        var address = new LineEdit { Name = "address", Text = Settings.Get("net", "address", ""), PlaceholderText = "Host address, such as 192.168.1.20", CustomMinimumSize = new Vector2(0, 38) };
        var port = new LineEdit { Name = "port", Text = Net.DefaultPort.ToString(), CustomMinimumSize = new Vector2(0, 38) };
        foreach (var (text, field) in new[] { ("Address", address), ("Port", port) }) {
            var row = new HBoxContainer(); Screen.AddChild(row);
            var label = Style.Wrapped(text); label.CustomMinimumSize = new Vector2(80, 0); row.AddChild(label);
            field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(field);
        }
        joinStatus = Style.Wrapped("", 14, Style.Beige); joinStatus.Name = "join_status"; Screen.AddChild(joinStatus);
        var join = kit.Button("Join", () => {
            if (!int.TryParse(port.Text.Trim(), out int number) || number is < 1 or > 65535) { joinStatus.Text = "The port is a number from 1 to 65535."; return; }
            if (address.Text.Trim() == "") { joinStatus.Text = "Enter the host's address."; return; }
            if (inGame && flow.Owns) { saves.Save(0); flow.StepAway(); }
            var error = net.Join(address.Text.Trim(), number);
            joinStatus.Text = error == Error.Ok ? "Connecting…" : $"Could not connect: {error}.";
            if (error != Error.Ok) flow.ReturnAfterFailedJoin(joinStatus.Text);
        });
        join.Name = "join"; Screen.AddChild(join);
        address.TextSubmitted += _ => join.EmitSignal(BaseButton.SignalName.Pressed);
        AddButton("Back · Esc", Back);
        address.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>Shown while this window waits for the game it started.</summary>
    public void ShowStarting() { Open("STARTING", null); Screen.AddChild(Style.Wrapped("Starting the game…", 14, Style.Beige)); }

    /// <summary>Shown while a dropped guest tries to get back in.</summary>
    public void ShowReconnecting() {
        Open("RECONNECTING", () => { net.Leave(); ShowStart(); });
        reconnectStatus = Style.Wrapped("", 14, Style.Beige); Screen.AddChild(reconnectStatus);
        AddButton("Stop · Esc", Back);
    }

    public void ShowRetry(int left) { if (IsInstanceValid(reconnectStatus)) reconnectStatus.Text = $"{Net.LostLine} Trying again for {left} more {(left == 1 ? "second" : "seconds")}."; }

    public void ShowJoinFailure(string reason) { if (IsInstanceValid(joinStatus)) joinStatus.Text = reason; }
}
