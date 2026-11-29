using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Developer review fixture for <c>--cave-tour</c>: drives the player through every passage of the caves, end to end and
/// both ways, down its middle and near each wall, by holding the movement keys as a player does, frame by frame, through the game's own input and walking.
/// With the camera that turns with the player it holds W and turns with A and D; with the valley's camera it holds the
/// one or two keys nearest the way ahead.
/// Den wolves stay home and the player stays well throughout.
/// It notes, with a picture, every place the player stops getting on, writes <c>tour.csv</c> to its folder and quits.
/// </summary>
public sealed partial class CaveTour : Node {
    public World World = null!;
    public WorldView View = null!;
    /// <summary>The folder the list and the pictures go to.</summary>
    public string Folder = "";
    /// <summary>Only these walks, as "tunnel:back:lane" such as "11:0:0" or "0:1:0.5"; all when empty.</summary>
    public string Only = "";
    /// <summary>Milliseconds each frame is held up by, to walk as on a busy computer; 0 for none.</summary>
    public int Hitch;
    /// <summary>Seconds without getting on that count as a stop.</summary>
    private const float StopSeconds = .5f;
    /// <summary>Seconds a frame may take before the tour notes it as a hitch.</summary>
    private const float SlowFrame = .05f;
    /// <summary>Degrees off the way ahead within which the turning camera's player walks on while turning.</summary>
    private const float WalkWithin = 50;

    /// <summary>The lanes walked down each passage, as for <see cref="CaveMap.Lane"/>.</summary>
    private static readonly float[] Lanes = [-.5f, 0, .5f];

    private readonly List<(int Tunnel, bool Backward, float Lane)> walks = new();
    private readonly List<string> lines = new() { "tunnel,backward,lane,stance,x,z,seconds,result" };
    private readonly HashSet<Key> held = new(), wasHeld = new();
    private int lost;
    private readonly Queue<string> trail = new();
    private List<Vector2> way = new();
    private int walk = -1, next, stops;
    private float since, best, clock, settle;

    public override void _Ready() {
        Directory.CreateDirectory(Folder);
        for (int t = 0; t < ValleyCaves.Map.Tunnels.Length; t++)
            foreach (bool backward in (ReadOnlySpan<bool>)[false, true])
                foreach (float lane in Lanes)
                    if (Only == "" || Only.Split(',').Contains(string.Create(CultureInfo.InvariantCulture, $"{t}:{(backward ? 1 : 0)}:{lane}")))
                        walks.Add((t, backward, lane));
        Next();
    }

    private void Next() {
        Release();
        if (++walk >= walks.Count) {
            File.WriteAllLines(Path.Combine(Folder, "tour.csv"), lines);
            GD.Print($"CAVE-TOUR: done, {walks.Count} walks, {stops} stops, {lost} keys sent again");
            GetTree().Quit();
            return;
        }
        var (tunnel, backward, lane) = walks[walk];
        var bends = ValleyCaves.Map.Tunnels[tunnel].Bends;
        way = ValleyCaves.Map.Lane(tunnel, backward, lane, ValleyCaves.Ground);
        int first = Math.Min(2, way.Count - 1);
        var start = bends[backward ? bends.Length - 1 - first : first].Floor;
        World.Me.CaveFloor = start.Y;
        World.Player = way[first];
        World.Me.Health = 100;
        World.Me.CaveYaw = (way[Math.Min(first + 2, way.Count - 1)] - way[first]).Angle();
        next = first;
        (since, best, clock, settle) = (0, float.MaxValue, 0, .3f);
        trail.Clear();
    }

    public override void _Process(double delta) {
        if (walk >= walks.Count) return;
        float dt = (float)delta;
        if (Hitch > 0) OS.DelayMsec(Hitch);
        // The tour is about walking: den wolves stay home and the player stays well.
        World.Me.CaveHunt = null;
        (World.Me.Health, World.Me.Hunger, World.Me.Thirst, World.Me.RespawnIn) = (100, 100, 100, 0);
        if ((settle -= dt) > 0) return;
        clock += dt;
        if (dt > SlowFrame) Note($"slow frame {dt * 1000:0} ms");
        var at = World.Player;
        while (next < way.Count - 1 && at.DistanceTo(way[next]) < 1) next++;
        if (next == way.Count - 1 && at.DistanceTo(way[next]) < .6f) { Note("through"); Next(); return; }
        var target = way[Math.Min(next + 1, way.Count - 1)];
        var wanted = (target - at).Normalized();
        trail.Enqueue(string.Create(CultureInfo.InvariantCulture,
            $"  {clock:0.00} at {at.X:0.00},{at.Y:0.00} target {target.X:0.00},{target.Y:0.00} next {next} keys {string.Join("", held)} speed {World.PlayerSpeed:0.00} occupied {World.Occupied} downed {World.Downed} paused {GetTree().Paused} floor {World.Me.CaveFloor:0.00}"));
        if (trail.Count > 120) trail.Dequeue();
        if (View.TurnsWithPlayer) {
            float off = Mathf.RadToDeg(World.Caves.Heading.AngleTo(wanted));
            Hold(Key.W, Math.Abs(off) < WalkWithin);
            Hold(Key.D, off > 6);
            Hold(Key.A, off < -6);
        } else {
            int bestX = 0, bestY = 0;
            float nearest = -2;
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++) {
                    if (x == 0 && y == 0) continue;
                    float dot = PlayerControl.KeyDirection(x, y).Dot(wanted);
                    if (dot > nearest) (nearest, bestX, bestY) = (dot, x, y);
                }
            Hold(Key.D, bestX > 0); Hold(Key.A, bestX < 0); Hold(Key.S, bestY > 0); Hold(Key.W, bestY < 0);
        }
        float left = at.DistanceTo(target) + (way.Count - 1 - next) * 10;
        if (left < best - .02f) { best = left; since = 0; } else if ((since += dt) > StopSeconds || clock > 240) {
            stops++;
            string picture = $"stop-{stops:000}.png";
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Folder, picture));
            Note($"stopped {picture}");
            foreach (var line in trail) GD.Print(line);
            Next();
        }
    }

    private void Note(string result) {
        var (tunnel, backward, lane) = walks[walk];
        GD.Print($"CAVE-TOUR: walk {walk + 1}/{walks.Count} passage {tunnel}{(backward ? " back" : "")} lane {lane}: {result} after {clock:0.0} s");
        lines.Add(string.Create(CultureInfo.InvariantCulture,
            $"{tunnel},{backward},{lane},{ValleyCaves.Map.Tunnels[tunnel].Stance},{World.Player.X:0.00},{World.Player.Y:0.00},{clock:0.0},{result}"));
    }

    /// <summary>
    /// Holds a key down or lets it go. It sends the key again whenever the game reads it otherwise, since a key event
    /// sent to the game can be lost, which would leave a key the tour let go of held, or one it holds let go.
    /// </summary>
    private void Hold(Key key, bool down) {
        if (down) held.Add(key); else held.Remove(key);
        if (Input.IsPhysicalKeyPressed(key) == down) return;
        if (down == wasHeld.Contains(key)) { lost++; GD.Print($"CAVE-TOUR: the game read {key} as {(down ? "up" : "down")}, sent again"); }
        if (down) wasHeld.Add(key); else wasHeld.Remove(key);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });
    }

    private void Release() {
        foreach (var key in new List<Key>(held)) Hold(key, false);
    }
}
