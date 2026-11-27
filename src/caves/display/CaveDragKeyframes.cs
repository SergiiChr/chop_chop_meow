using System;
using System.Globalization;
using Godot;

namespace ChopChopMeow;

/// <summary>Posed drag keyframes under review lights, separate from the playable den animation.</summary>
internal sealed partial class CaveDragKeyframes(string folder) : Node3D {
    private const float Start = 8;
    private static readonly Vector3 FirstBrace = new(.22f, .028f, 6.62f);
    private static readonly Vector3 WallGrip = new(-.68f, .21f, 6.72f);
    private static readonly Vector3 NextBrace = new(.12f, .028f, 6.97f);

    private readonly record struct Key(int Frame, string Label, string Contact, Vector3 Root, float Tilt, float Roll,
        float Look, Vector3 Left, Vector3 Right);

    // A planted hand stays at its first point as the hips move toward the den. After a grip slips, the other hand reaches.
    private static readonly Key[] Keys = [
        new(0, "Boot caught", "The ankle jerks back. Both hands reach forward.", new(0, .26f, 0),
            75, 4, 32, new(-.23f, .14f, 6.75f), new(.22f, .11f, 6.68f)),
        new(6, "Palm hits the floor", "The near hand takes weight. The far arm reaches sideways.", new(-.06f, .23f, .06f),
            82, 8, 20, new(-.43f, .14f, 6.73f), FirstBrace),
        new(12, "Fingers catch the wall", "The same palm stays planted as the far hand hooks a rock.", new(-.18f, .22f, .13f),
            85, 14, 14, WallGrip, FirstBrace),
        new(19, "The pull loads the grip", "The wall hand holds. The shoulder stretches and the floor hand peels up.",
            new(-.22f, .23f, .24f), 89, 19, 11, WallGrip, new(.16f, .085f, 6.72f)),
        new(26, "Grip slips", "The body straightens as the wall hand comes away.", new(-.10f, .23f, .33f),
            89, 8, 25, new(-.52f, .20f, 6.87f), new(.20f, .13f, 6.95f)),
        new(36, "Reach and brace again", "The near palm finds a new spot before the next tug.", new(-.03f, .24f, .43f),
            83, -5, 22, new(-.32f, .10f, 7.05f), NextBrace),
    ];

    private readonly ActorRig actor = new(ActorSkin.Player);
    private readonly WolfModel wolf = new(eyeShine: false);
    private Label number = null!, title = null!, contact = null!;

    public override async void _Ready() {
        try {
            System.IO.Directory.CreateDirectory(folder);
            MakeSet();
            MakeCaptions();
            for (int i = 0; i < Keys.Length; i++) {
                Show(Keys[i]);
                for (int frame = 0; frame < 3; frame++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                var error = image.SavePng(System.IO.Path.Combine(folder, $"{i:D3}.png"));
                if (error != Error.Ok) throw new InvalidOperationException($"Drag keyframe {Keys[i].Frame} was not saved: {error}");
            }
            GetTree().Quit();
        } catch (Exception error) {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private void MakeSet() {
        AddChild(new WorldEnvironment {
            Environment = new Godot.Environment {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("121817"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("cdd3d9"),
                AmbientLightEnergy = .44f,
                TonemapMode = Godot.Environment.ToneMapper.Agx,
                TonemapExposure = 1.24f
            }
        });
        CaveReviewSet.Tunnel(this, entrance: false, chamber: false, den: true);
        ModelKit.Sphere(this, .17f, new Vector3(-.83f, .23f, WallGrip.Z + .045f), ModelKit.Stone("817464"),
            new Vector3(.97f, .56f, 1.38f), 7);
        AddChild(actor.Root);
        AddChild(wolf.Root);
        AddChild(new OmniLight3D {
            Position = new Vector3(1.0f, 3.5f, 7.35f),
            LightColor = new Color("f4dcbb"),
            LightEnergy = 2.1f,
            OmniRange = 10,
            ShadowEnabled = true,
        });
        var camera = new Camera3D {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = 2.93f,
            Current = true,
        };
        AddChild(camera);
        var target = new Vector3(0, .12f, 7.95f);
        float pitch = Mathf.DegToRad(Math.Clamp(Launch.Number("--camera-pitch", 51), 15, 86));
        var line = new Vector3(4.8f, 0, -1.25f).Normalized();
        camera.Position = target + 6 * (line * Mathf.Cos(pitch) + Vector3.Up * Mathf.Sin(pitch));
        camera.LookAt(target, Vector3.Up);
    }

    private void MakeCaptions() {
        var canvas = new CanvasLayer();
        AddChild(canvas);
        var captions = new VBoxContainer { OffsetLeft = 48, OffsetTop = 32 };
        canvas.AddChild(captions);
        number = Caption(captions, 20, new Color("d9b187"));
        title = Caption(captions, 34, new Color("f8e7d4"));
        contact = Caption(captions, 25, new Color("e2d5c5"));
    }

    private static Label Caption(VBoxContainer captions, int size, Color color) {
        var label = new Label();
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        captions.AddChild(label);
        return label;
    }

    private void Show(Key key) {
        var rotation = new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, Mathf.DegToRad(key.Tilt))
            * new Basis(Vector3.Up, Mathf.DegToRad(key.Roll));
        var position = key.Root + Vector3.Back * Start;
        var root = new Transform3D(rotation, position);
        var pose = new Pose(Hips: .79f, Head: key.Look, Twist: key.Roll * -.55f,
            SwingL: -6, KneeL: 10, FootL: 18, SplayL: 3,
            SwingR: 14 + .26f * key.Frame, KneeR: 24 + .42f * key.Frame, FootR: 11, SplayR: 13);
        pose = ReachPad(pose, root, key.Left, left: true);
        pose = ReachPad(pose, root, key.Right, left: false);
        actor.Root.Transform = root;
        actor.Show(pose, null, false);
        actor.TipHead(key.Roll * .45f);

        var heel = root * actor.BootSole(true).Heel + new Vector3(0, .049f, .020f);
        wolf.Root.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi).Scaled(new Vector3(1, .86f, 1)),
            new Vector3(heel.X, 0, heel.Z + 1.08f));
        wolf.Tug(.16f + .015f * key.Frame, key.Frame / 60f, 1, heel.Y / .86f);
        var offset = heel - wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
        wolf.Root.Position += offset with { Y = 0 };

        number.Text = string.Create(CultureInfo.InvariantCulture, $"FRAME {key.Frame:D2}  /  {key.Frame / 60f:0.00} s");
        title.Text = key.Label;
        contact.Text = key.Contact;
        float leftGap = (root * actor.HandPad(true)).DistanceTo(key.Left), rightGap = (root * actor.HandPad(false)).DistanceTo(key.Right);
        GD.Print($"Drag key {key.Frame:D2}: left pad {leftGap * 100:0.0} cm, right pad {rightGap * 100:0.0} cm.");
    }

    private static Pose ReachPad(Pose pose, Transform3D root, Vector3 aim, bool left) {
        var (raise, outward, elbow, roll) = ArmReach.ArmTo(ArmReach.ToTrunk(pose, root.AffineInverse() * aim),
            left, new Vector3(left ? .35f : -.35f, -.18f, -.82f), ActorRig.Palm,
            forearm: ActorRig.Forearm + ActorRig.HandPadReach);
        pose = ArmReach.WithArm(pose, left, raise, outward, elbow, 1);
        return left ? pose with { ArmRollL = roll } : pose with { ArmRollR = roll };
    }
}
