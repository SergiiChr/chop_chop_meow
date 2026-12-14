using System;
using System.Linq;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Plays the real game window from a command file, so an agent can play without OS input tools.</summary>
/// <remarks>
/// `--drive` starts it with its folder.
/// It reads `cmd.txt` in its folder, runs each line through `Input.ParseInputEvent`, renames the file to `cmd-N.done` and writes `ready` to `status.txt`.
/// Waits count real seconds, whatever `Engine.TimeScale` is.
/// </remarks>
public partial class ReviewDrive : Node {
    public string Folder = "";
    /// <summary>The world played, whose player and wolves <c>track</c> writes down.</summary>
    public World? World;
    private System.IO.StreamWriter? track;
    private double tracked;
    private readonly Queue<string> queue = new();
    private readonly HashSet<Key> held = new();
    private double waitLeft, poll;
    private int batch;
    private string status = "";
    private Vector2 cursor;
    private MouseButtonMask buttons;

    public override void _Ready() {
        ProcessMode = ProcessModeEnum.Always;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        System.IO.Directory.CreateDirectory(Folder);
        Status("ready");
    }

    public override void _ExitTree() => track?.Dispose();

    public override void _Process(double delta) {
        double real = delta / Math.Max(Engine.TimeScale, 0.0001);
        if (track != null && World != null) {
            tracked += real;
            var at = World.Player;
            string wolves = string.Join(" ", World.Wolves.Select(w =>
                FormattableString.Invariant($"{w.Pos.DistanceTo(at):0.00}:{(w.Snap > 0 || w.Leap > 0 ? "bite" : w.Recover > 0 ? "missed" : w.Skid > 0 ? "skid" : "run")}")));
            track.WriteLine(FormattableString.Invariant($"{tracked:0.000},{at.X:0.000},{at.Y:0.000},{World.Health:0},{World.Me.Step},{string.Join("+", held)},{wolves}"));
        }
        if (waitLeft > 0) { waitLeft -= real; return; }
        if (queue.Count == 0) {
            // A batch that ended on a wait is done once the wait runs out.
            Status("ready");
            if ((poll -= real) > 0) return;
            poll = 0.1;
            string file = System.IO.Path.Combine(Folder, "cmd.txt");
            if (!System.IO.File.Exists(file)) return;
            // A caller sends another batch only when the command file is gone and the status is ready.
            Status("busy");
            foreach (string line in System.IO.File.ReadAllLines(file)) if (line.Trim() is { Length: > 0 } text && !text.StartsWith('#')) queue.Enqueue(text);
            System.IO.File.Move(file, System.IO.Path.Combine(Folder, $"cmd-{++batch}.done"), true);
        }
        while (queue.Count > 0 && waitLeft <= 0) Run(queue.Dequeue());
    }

    private void Run(string line) {
        string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        try {
            switch (p[0]) {
                case "key": Key(Parse(p[1]), p.Length < 3 ? "tap" : p[2]); break;
                case "hold": Key(Parse(p[1]), "down"); queue.Enqueue($"key {p[1]} up"); Requeue(); waitLeft = Number(p[2]); break;
                case "move": Move(new Vector2(Number(p[1]), Number(p[2]))); break;
                // A double click is two clicks on the spot within a double click's time; these come in the same frame.
                case "click": Click(p, true); Click(p, false); if (p.Contains("double")) { Click(p, true); Click(p, false); } break;
                case "down": Click(p, true); break;
                case "up": Click(p, false); break;
                case "wheel": Wheel(p); break;
                case "wait": waitLeft = Number(p[1]); break;
                case "scale": Engine.TimeScale = Number(p[1]); break;
                case "shot": Shot(p[1]); break;
                case "track":
                    track?.Dispose(); track = null;
                    if (p[1] != "off") {
                        track = new System.IO.StreamWriter(System.IO.Path.Combine(Folder, p[1] + ".csv"));
                        track.WriteLine("seconds,x,y,health,step,keys,wolves");
                        tracked = 0;
                    }
                    break;
                // The close request goes through the game's own quit, which leaves the server and stops the sounds first.
                case "quit": GetTree().Root.PropagateNotification((int)NotificationWMCloseRequest); break;
                default: throw new ArgumentException("unknown command");
            }
            Log($"ok {line}");
        } catch (Exception e) { Log($"failed {line}: {e.Message}"); }
    }

    /// <summary>Moves the key release queued by `hold` ahead of the commands still waiting.</summary>
    private void Requeue() {
        var rest = queue.ToArray(); queue.Clear();
        queue.Enqueue(rest[^1]);
        for (int i = 0; i < rest.Length - 1; i++) queue.Enqueue(rest[i]);
    }

    /// <summary>Numbers are written with a point, whatever the machine's language.</summary>
    private static float Number(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Digits are `Key4`, not `4`, which Godot would read as keycode 4.</summary>
    private static Key Parse(string name) => name.Length == 1 && char.IsDigit(name[0]) ? Enum.Parse<Key>("Key" + name) : Enum.Parse<Key>(name, true);

    private void Key(Key key, string how) {
        if (how is "tap" or "down") { Send(key, true); held.Add(key); }
        if (how is "tap" or "up") { Send(key, false); held.Remove(key); }
    }

    private void Send(Key key, bool pressed) => Input.ParseInputEvent(new InputEventKey {
        Keycode = key,
        PhysicalKeycode = key,
        Pressed = pressed,
        CtrlPressed = held.Contains(Godot.Key.Ctrl),
        ShiftPressed = held.Contains(Godot.Key.Shift),
    });

    /// <summary>`ParseInputEvent` does not move the OS cursor and the view reads `GetMousePosition()`, so warp it first. A drag needs the motion's `Relative` and `ButtonMask`.</summary>
    private void Move(Vector2 at) {
        Input.WarpMouse(at);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = at - cursor, ButtonMask = buttons });
        cursor = at;
    }

    /// <summary>`click|down|up X Y [left|right] [ctrl] [shift] [alt] [double]`.</summary>
    private void Click(string[] p, bool pressed) {
        var at = new Vector2(Number(p[1]), Number(p[2]));
        var rest = p.AsSpan(3);
        var mask = rest.Contains("right") ? MouseButtonMask.Right : MouseButtonMask.Left;
        Move(at);
        buttons = pressed ? buttons | mask : buttons & ~mask;
        Input.ParseInputEvent(new InputEventMouseButton {
            Position = at,
            GlobalPosition = at,
            Pressed = pressed,
            ButtonIndex = rest.Contains("right") ? MouseButton.Right : MouseButton.Left,
            ButtonMask = buttons,
            CtrlPressed = rest.Contains("ctrl"),
            ShiftPressed = rest.Contains("shift"),
            AltPressed = rest.Contains("alt") || held.Contains(Godot.Key.Alt),
        });
    }

    /// <summary>`wheel X Y up|down [steps]`.</summary>
    private void Wheel(string[] p) {
        var at = new Vector2(Number(p[1]), Number(p[2]));
        var button = p[3] == "up" ? MouseButton.WheelUp : MouseButton.WheelDown;
        for (int i = 0; i < (p.Length > 4 ? int.Parse(p[4]) : 1); i++) {
            Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = true });
            Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = false });
        }
    }

    private void Shot(string name) {
        var error = GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(Folder, name + ".png"));
        if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
    }

    private void Status(string text) {
        if (text == status) return;
        status = text;
        System.IO.File.WriteAllText(System.IO.Path.Combine(Folder, "status.txt"), text);
    }
    private void Log(string text) => System.IO.File.AppendAllText(System.IO.Path.Combine(Folder, "log.txt"), text + "\n");
}
