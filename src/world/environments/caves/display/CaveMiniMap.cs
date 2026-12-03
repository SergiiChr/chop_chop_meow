using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A small map of the caves round this window's player, for finding one's way while the caves are worked on: the
/// passages coloured by how a player has to move in them, and the player with the way they face.
/// It shows only underground, and only while its setting is on.
/// Up on it is up on the screen in the overhead view.
/// </summary>
internal sealed partial class CaveMiniMap : Control {
    /// <summary>Pixels along one side of the map, and pixels to a metre on it.</summary>
    private const float Side = 264, PixelsAMetre = 3;
    private static readonly Color Back = new(.05f, .08f, .07f, .82f), Me = new("ffffff"), Shadow = new("14231e");
    private readonly World world;
    private readonly WorldView view;
    private readonly CaveMapView caves = new();
    private readonly Label key = new();

    /// <summary>Whether the setting asks for the map.</summary>
    public bool On = Settings.CaveMiniMap;

    public CaveMiniMap(World world, WorldView view) {
        this.world = world; this.view = view;
        Name = "cave_minimap"; MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; Visible = false;
        AnchorLeft = AnchorRight = 1;
        OffsetLeft = -Side - 20; OffsetRight = -20; OffsetTop = 176; OffsetBottom = 176 + Side;
        key.Position = new Vector2(8, Side - 24);
        key.AddThemeFontSizeOverride("font_size", 13);
        AddChild(key);
    }

    public override void _Process(double delta) {
        bool show = On && world.Caves.Underground;
        if (Visible != show) Visible = show;
        if (!show) return;
        var stance = world.Caves.Stance;
        string text = stance switch { CaveStance.Crawling => "Crawl", CaveStance.Bent => "Bend", _ => "Stand" };
        if (key.Text != text) { key.Text = text; key.Modulate = CaveMapView.Colour(stance); }
        QueueRedraw();
    }

    public override void _Draw() {
        var frame = new Rect2(Vector2.Zero, Size);
        DrawRect(frame, Back);
        float along = PixelsAMetre * Mathf.Sqrt2 / 2;
        var right = view.OverheadCamera.RotateGround(new Vector2(along, -along));
        var down = view.OverheadCamera.RotateGround(new Vector2(along, along));
        Vector2 xAxis = new(right.X, down.X), zAxis = new(right.Y, down.Y);
        var middle = Size / 2;
        var origin = middle - xAxis * world.Player.X - zAxis * world.Player.Y;
        caves.Draw(this, frame, origin, xAxis, zAxis);
        var heading = world.Caves.Heading;
        var faces = (xAxis * heading.X + zAxis * heading.Y).Normalized();
        DrawLine(middle, middle + faces * 13, Shadow, 5, true);
        DrawLine(middle, middle + faces * 12, Me, 2.5f, true);
        DrawCircle(middle, 5.5f, Shadow, antialiased: true);
        DrawCircle(middle, 4, Me, antialiased: true);
        DrawRect(frame, Shadow, false, 2);
    }
}
