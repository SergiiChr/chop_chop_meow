using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A window in the left third of the screen, three tenths of its width and 72% of its height, onto a picture drawn on
/// the side and shown as an old tape would.
/// The picture is drawn, and the window shown, only while something has asked for it this frame.
/// It is made once and kept, so showing it mid-game builds nothing.
/// </summary>
public partial class TapeWindow : TextureRect {
    private const string ShaderPath = "res://assets/environment/vhs/vhs.gdshader";
    /// <summary>The window's share of the screen's width and height, and where across the screen its middle is.</summary>
    private const float Width = .3f, Tall = .72f, Middle = 1f / 6;
    /// <summary>How coarse the tape is: its smears and jitters are this many to the picture's width and height.</summary>
    private static readonly Vector2 TapeLines = new(270, 365);
    /// <summary>How many pixels tall the picture is; its width follows the window's shape.</summary>
    public const int Height = 648;
    /// <summary>The picture, which whoever owns the window puts a camera and what it looks at into.</summary>
    protected internal SubViewport Picture { get; }
    private readonly bool ownWorld;
    /// <summary>Frames left of the window's first ones, in which it is drawn faintly to build its shader's pipeline.</summary>
    private int warmFrames = 4;
    /// <summary>How faintly the window is drawn in those frames: the least the renderer still draws.</summary>
    private static readonly Color Faint = new(1, 1, 1, .01f);
    /// <summary>Whether the picture was asked for this frame.</summary>
    public bool Showing { get; protected internal set; }

    /// <summary>A window whose picture is drawn in a world of its own, or in the game's world.</summary>
    public TapeWindow(string name, bool ownWorld) {
        this.ownWorld = ownWorld;
        Name = name; Visible = false; Modulate = Faint; MouseFilter = MouseFilterEnum.Ignore;
        AnchorLeft = Middle - Width / 2; AnchorRight = Middle + Width / 2; AnchorTop = (1 - Tall) / 2; AnchorBottom = (1 + Tall) / 2;
        Picture = new SubViewport { Size = new Vector2I(Height * 4 / 9, Height), OwnWorld3D = ownWorld, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        AddChild(Picture);
        Texture = Picture.GetTexture(); ExpandMode = ExpandModeEnum.IgnoreSize; StretchMode = StretchModeEnum.Scale; TextureFilter = TextureFilterEnum.Linear;
        var tape = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        tape.SetShaderParameter("vhs_resolution", TapeLines);
        tape.SetShaderParameter("noise_texture", Noise());
        // Builds the shader while loading, so the window's first frame mid-game doesn't stall on it.
        _ = tape.GetRid();
        Material = tape;
    }

    public override void _Ready() {
        if (!ownWorld) Picture.World3D = GetViewport().FindWorld3D();
    }

    /// <summary>
    /// Shows the window while the picture is drawn, and keeps the picture to the window's shape.
    /// For its first frames it is drawn all but see-through, which builds the tape shader's pipeline while loading
    /// rather than the first time it is needed.
    /// </summary>
    public override void _Process(double delta) {
        if (warmFrames > 0 && --warmFrames == 0) Modulate = Colors.White;
        bool show = Showing || warmFrames > 0;
        if (Visible != show) Visible = show;
        if (!Visible || Size.Y <= 0) return;
        var size = new Vector2I(Math.Max(16, Mathf.RoundToInt(Height * Size.X / Size.Y)), Height);
        if (Picture.Size != size) Picture.Size = size;
    }

    /// <summary>Draws the picture when it was asked for, and stops drawing it when not.</summary>
    protected internal void Render() {
        // A picture still on the one drawing it starts with is left to finish it.
        var mode = Showing ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (Picture.RenderTargetUpdateMode != mode && (Showing || Picture.RenderTargetUpdateMode == SubViewport.UpdateMode.Always)) Picture.RenderTargetUpdateMode = mode;
    }

    /// <summary>Coloured noise for the tape's grain and jitter, the same on every run.</summary>
    private static ImageTexture Noise() {
        const int side = 256;
        var grain = new byte[side * side * 4];
        new Random(1987).NextBytes(grain);
        var image = Image.CreateFromData(side, side, false, Image.Format.Rgba8, grain);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
