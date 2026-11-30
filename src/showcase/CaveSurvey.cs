using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Developer review fixture for <c>--cave-survey</c>: stands the player every two metres along every passage of
/// the caves, in its middle and against each wall, and measures how brightly the light they carry shows the floor round
/// their feet.
/// It adds one line for each stand to <c>survey.csv</c> in its folder, with a small picture of each, and quits at the end.
/// </summary>
public sealed partial class CaveSurvey : Node {
    public World World = null!;
    public WorldView View = null!;
    /// <summary>The folder the list and the pictures go to.</summary>
    public string Folder = "";
    /// <summary>Metres between two stands along a passage.</summary>
    private const float Spacing = 2;
    /// <summary>Seconds a stand is drawn for before it is measured, for the figure's pose and the camera to settle.</summary>
    private const float Settle = .4f;
    /// <summary>Metres from the player at which the floor's brightness is measured.</summary>
    private static readonly float[] Rings = [.45f, .8f];

    private readonly record struct Stand(int Tunnel, float Metres, string Side, Vector2 At, float Floor, float Yaw);
    private readonly List<Stand> stands = new();
    private int next = -1;
    private float wait;

    private string List => Path.Combine(Folder, "survey.csv");

    public override void _Ready() {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(List, "picture,tunnel,metres,side,stance,x,z,floor_brightness,points\n");
        // Frames as fast as they can be drawn, also while the window is covered.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var map = ValleyCaves.Map;
        for (int t = 0; t < map.Tunnels.Length; t++) {
            var tunnel = map.Tunnels[t];
            for (float metres = 1; metres < tunnel.Length - .5f; metres += Spacing) {
                var middle = tunnel.At(metres);
                var at = ValleyCaves.Ground(middle);
                if (!map.Stand(at, middle.Y, out var spot)) continue;
                stands.Add(new Stand(t, metres, "middle", at, spot.Floor, spot.Ahead.Angle()));
                // Against each wall, facing it, where a carried light is nearest the rock.
                foreach (int side in (ReadOnlySpan<int>)[-1, 1]) {
                    var across = spot.Ahead.Orthogonal() * side;
                    var walker = at;
                    float floor = spot.Floor;
                    for (int step = 0; step < 60; step++) {
                        var to = map.Slide(walker, floor, across * .08f, out var under);
                        if (to.DistanceTo(walker) < .02f) break;
                        (walker, floor) = (to, under.Floor);
                    }
                    if (walker.DistanceTo(at) > .3f) stands.Add(new Stand(t, metres, side < 0 ? "left" : "right", walker, floor, across.Angle()));
                }
            }
        }
        GD.Print($"CAVE-SURVEY: {stands.Count} stands");
    }

    public override void _Process(double delta) {
        if ((wait -= (float)delta) > 0) return;
        if (next >= 0) Measure(stands[next]);
        if (++next >= stands.Count) {
            GD.Print($"CAVE-SURVEY: done, {List}");
            SetProcess(false);
            GetTree().Quit();
            return;
        }
        var stand = stands[next];
        World.Me.CaveFloor = stand.Floor;
        World.Me.CaveYaw = stand.Yaw;
        World.Me.Health = 100;
        World.Player = stand.At;
        wait = Settle;
    }

    /// <summary>Reads the picture on screen at points of the floor round the player and notes how bright the brighter of them are.</summary>
    private void Measure(Stand stand) {
        var image = GetViewport().GetTexture().GetImage();
        var scale = new Vector2(image.GetWidth(), image.GetHeight()) / GetViewport().GetVisibleRect().Size;
        var bright = new List<float>();
        foreach (float ring in Rings)
            for (int i = 0; i < 12; i++) {
                var p = stand.At + Vector2.FromAngle(i * Mathf.Tau / 12) * ring;
                if (!ValleyCaves.Map.Stand(p, stand.Floor, out var spot)) continue;
                var pixel = (Vector2I)(View.Screen(p, spot.Floor + .02f) * scale);
                if (pixel.X < 0 || pixel.Y < 0 || pixel.X >= image.GetWidth() || pixel.Y >= image.GetHeight()) continue;
                bright.Add(image.GetPixelv(pixel).Luminance);
            }
        bright.Sort();
        // The brighter points count: the player's own figure and shadow cover some of the floor.
        float floor = bright.Count == 0 ? -1 : bright[bright.Count * 3 / 4];
        string picture = $"{next:0000}.jpg";
        image.Resize(image.GetWidth() / 3, image.GetHeight() / 3, Image.Interpolation.Bilinear);
        image.SaveJpg(Path.Combine(Folder, picture), .8f);
        File.AppendAllText(List, string.Create(CultureInfo.InvariantCulture,
            $"{picture},{stand.Tunnel},{stand.Metres:0.0},{stand.Side},{World.Caves.Stance},{stand.At.X:0.00},{stand.At.Y:0.00},{floor:0.000},{bright.Count}\n"));
    }
}
