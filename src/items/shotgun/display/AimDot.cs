using Godot;

namespace ChopChopMeow;

/// <summary>
/// The red dot a player aims a shotgun with: it replaces the pointer over the world, and in first person, where the
/// pointer is hidden, it sits in the middle of the screen.
/// </summary>
public partial class AimDot : Control {
    private const int Across = 24, Radius = 5;
    private static readonly Color Red = new("e8352b"), Rim = new("2a0d0b");
    private readonly ImageTexture dot = ImageTexture.CreateFromImage(Disc());
    private readonly TextureRect middle;

    /// <summary>Whether the pointer is the red dot now.</summary>
    public bool Shown { get; private set; }
    /// <summary>Whether the dot sits in the middle of the screen now.</summary>
    public bool Centred => middle.Visible;

    public AimDot() {
        Name = "aim_dot"; MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        middle = new TextureRect { Texture = dot, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        middle.SetAnchorsPreset(LayoutPreset.Center);
        middle.Position = -Vector2.One * Across / 2;
        AddChild(middle);
    }

    /// <summary>A red disc with a dark rim, clear round it.</summary>
    private static Image Disc() {
        var image = Image.CreateEmpty(Across, Across, false, Image.Format.Rgba8);
        var centre = new Vector2(Across - 1, Across - 1) / 2;
        for (int y = 0; y < Across; y++)
            for (int x = 0; x < Across; x++) {
                float off = new Vector2(x, y).DistanceTo(centre);
                // One pixel of soft edge on the disc and on the rim round it.
                float inside = Mathf.Clamp(Radius + .5f - off, 0, 1), rim = Mathf.Clamp(Radius + 2 - off, 0, 1);
                image.SetPixel(x, y, new Color(Rim.Lerp(Red, inside), rim));
            }
        return image;
    }

    /// <summary>Shows the dot for a player who holds a shotgun ready: as the pointer, or in the middle of the screen in first person.</summary>
    public void Point(bool armed, bool firstPerson) {
        bool pointer = armed && !firstPerson;
        if (pointer != Shown) {
            Shown = pointer;
            Input.SetCustomMouseCursor(pointer ? dot : null, Input.CursorShape.Arrow, pointer ? Vector2.One * Across / 2 : Vector2.Zero);
        }
        bool centred = armed && firstPerson;
        if (middle.Visible != centred) middle.Visible = centred;
    }

    public override void _ExitTree() {
        if (Shown) Input.SetCustomMouseCursor(null);
    }
}
