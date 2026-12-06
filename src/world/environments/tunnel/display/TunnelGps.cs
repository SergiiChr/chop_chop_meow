using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Points to the valley marking spot in the view, or towards it from the edge of the screen.</summary>
internal sealed partial class TunnelGps : Control {
    private readonly World world;
    private readonly WorldView view;
    private readonly Label caption;
    private bool lookingForUnmarked;
    private int lastMetres = -1;
    /// <summary>The caption for each distance in whole metres, made the first time it shows.</summary>
    private string?[] captions = new string?[256];
    private Vector2 heading;
    private bool atEdge;

    public TunnelGps(World world, WorldView view) {
        this.world = world; this.view = view;
        Name = "tunnel_gps";
        MouseFilter = MouseFilterEnum.Ignore;
        caption = Style.Text("", 16, Colors.White);
        caption.AddThemeConstantOverride("outline_size", 4);
        caption.AddThemeColorOverride("font_outline_color", Colors.Black);
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.MouseFilter = MouseFilterEnum.Ignore;
        caption.Position = new Vector2(-80, 11);
        caption.Size = new Vector2(160, 25);
        AddChild(caption);
        Visible = false;
        world.Replaced += Hide;
    }

    public void PointToSite() {
        lookingForUnmarked = world.Tunnel.Stage == TunnelStage.Unmarked;
        Show();
        _Process(0);
    }

    public override void _Process(double delta) {
        if (!Visible) return;
        if (world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Hidden || lookingForUnmarked && world.Tunnel.Site != null) { Hide(); return; }
        var site = TunnelProject.Marker;
        var rect = GetViewportRect();
        var center = rect.GetCenter();
        var projected = view.Screen(site, world.WalkingHeight(site));
        var direction = projected - center;
        bool behind = view.FirstPerson && (site - world.Player).Dot(view.FirstPersonForward) < 0;
        if (behind) direction = direction.LengthSquared() < 1 ? Vector2.Down : -direction;
        var limit = center - new Vector2(86, 80);
        float scale = Math.Max(Math.Abs(direction.X) / Math.Max(1, limit.X), Math.Abs(direction.Y) / Math.Max(1, limit.Y));
        atEdge = behind || scale > 1;
        Position = atEdge && scale > 0 ? center + direction / scale : projected;
        heading = direction.Normalized();
        int metres = Mathf.RoundToInt(world.Player.DistanceTo(site));
        if (metres != lastMetres) { lastMetres = metres; caption.Text = Caption(metres); }
        QueueRedraw();
    }

    private string Caption(int metres) {
        if (metres >= captions.Length) Array.Resize(ref captions, metres * 2);
        return captions[metres] ??= $"Tunnel site · {metres} m";
    }

    public override void _Draw() {
        DrawCircle(Vector2.Zero, 8, Style.Ink);
        DrawArc(Vector2.Zero, 7, 0, Mathf.Tau, 24, Style.Mustard, 3, true);
        if (!atEdge) { DrawCircle(Vector2.Zero, 2.5f, Colors.White); return; }
        var tip = heading * 20;
        DrawLine(heading * 8, tip, Colors.White, 3, true);
        DrawLine(tip, heading * 13 + heading.Orthogonal() * 5, Colors.White, 3, true);
        DrawLine(tip, heading * 13 - heading.Orthogonal() * 5, Colors.White, 3, true);
    }
}
