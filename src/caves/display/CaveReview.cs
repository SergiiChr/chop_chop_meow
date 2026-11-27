using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A staged, fixed-clock look at cave headroom and the finds that can lie at a dead end.</summary>
internal sealed partial class CaveReview(string scene, GameData data) : Node3D {
    private const float Warmup = .24f;
    private static readonly string? Screenshot = Launch.Value("--screenshot");
    private readonly bool entry = scene == "entry", motion = scene is "entry" or "heights" or "torch-burn";
    private int frames = (int)Launch.Number("--frames", 0);
    private float time;
    private bool captured, quitting;
    private Camera3D camera = null!;
    private ActorRig? actor;
    private Label action = null!;
    private CaveTorchReview? torchBurn;
    private OmniLight3D travellingLight = null!;

    public override void _Ready() {
        AddChild(new WorldEnvironment {
            Environment = new Godot.Environment {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("101412"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("b2afb1"),
                AmbientLightEnergy = .37f,
                SsaoEnabled = true,
                SsaoIntensity = 1.7f,
                TonemapMode = Godot.Environment.ToneMapper.Agx,
                TonemapExposure = 1.24f,
            }
        });
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Near = .08f, Far = 28, Current = true };
        AddChild(camera);
        CaveReviewSet.Tunnel(this, entry, !motion);
        // Daylight strikes the outside lip. Inside, the review lights only the strip the camera can see.
        Light(entry ? new Vector3(.9f, 2.9f, -2.8f) : new Vector3(1.18f, 2.5f, .35f),
            new Color(entry ? "c9dfd5" : "e4b58a"), entry ? 2.4f : 2.25f, entry ? 4.4f : 3.8f);
        travellingLight = Light(new Vector3(.48f, 1.3f, 1), new Color("ffd1a1"), 1.3f, 3.7f);
        if (motion) {
            actor = new ActorRig(ActorSkin.Player);
            AddChild(actor.Root);
        } else Objects();
        Caption();
        if (scene == "torch-burn") {
            torchBurn = new CaveTorchReview();
            AddChild(torchBurn);
        }
        DrawFrame(0);
    }

    private OmniLight3D Light(Vector3 at, Color color, float energy, float range) {
        var light = new OmniLight3D {
            Position = at,
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            OmniAttenuation = 1.6f,
            ShadowEnabled = true,
            ShadowBias = .012f
        };
        AddChild(light);
        return light;
    }

    public override void _Process(double delta) {
        if (quitting) return;
        float step = Math.Min((float)delta, .1f);
        time += step;
        DrawFrame(step);
        if (frames > 0 && --frames == 0) { Finish(0); return; }
        if (Screenshot != null && !captured && time > Launch.Number("--shot-delay", 1)) {
            captured = true;
            Capture(Screenshot);
        }
    }

    private void DrawFrame(float step) {
        if (actor is not { } player) {
            var target = scene switch {
                "skeleton" => new Vector3(.05f, .29f, .84f),
                "diary" => new Vector3(.025f, .15f, 1.01f),
                _ => new Vector3(.11f, .24f, .91f),
            };
            float size = scene == "skeleton" ? 2.65f : scene == "diary" ? 1.51f : 1.86f;
            PointCamera(target, new Vector3(3.4f, 3.8f, -2.65f), size);
            return;
        }
        var (z, bend, crawl) = CaveReviewMotion.At(scene, Math.Max(0, time - Warmup));
        float recoil = torchBurn?.Advance(step, crawl >= 1) ?? 0;
        bool lit = entry || torchBurn != null;
        CaveReviewMotion.Show(player, z, bend, crawl, lit, recoil);
        player.TorchLight.LightEnergy = lit ? 1.40f + .12f * Mathf.Sin(time * 43) + .52f * recoil : 0;
        player.Flame.Scale = Vector3.One * (1 + .055f * Mathf.Sin(time * 36) + .27f * recoil);
        travellingLight.Position = new Vector3(.92f, 1.18f - crawl * .47f, z + .27f);
        travellingLight.LightEnergy = entry ? .79f : torchBurn != null ? .75f : 2.0f;
        if (entry) {
            PointCamera(new Vector3(0, .53f, CaveReviewMotion.EntryCamera(z)),
                new Vector3(5.1f, 3.1f, -3.7f), 3.45f);
            action.Text = bend > .78f ? "Bent-over entrance" : "Approach to X1";
        } else {
            PointCamera(new Vector3(0, Mathf.Lerp(.69f, .37f, crawl), z + .33f),
                new Vector3(5.9f, 3.21f, -1.85f), 3.12f);
            action.Text = torchBurn != null
                ? crawl >= 1 ? "Crawling with a lit torch" : "Approaching the crawl space"
                : crawl > .68f ? "Crawl space" : bend > .56f ? "Bent-over passage" : "Full-height chamber";
        }
    }

    private void PointCamera(Vector3 target, Vector3 offset, float size) {
        float angle = Mathf.DegToRad(Launch.Number("--camera-turn", 0));
        if (Launch.Value("--camera-pitch") != null) {
            float tilt = Mathf.DegToRad(Mathf.Clamp(Launch.Number("--camera-pitch", 30), 3, 87));
            var ground = new Vector3(offset.X, 0, offset.Z).Normalized();
            offset = ground * 6 * Mathf.Cos(tilt) + Vector3.Up * 6 * Mathf.Sin(tilt);
        }
        camera.Size = size / Launch.Number("--zoom", 1);
        camera.Position = target + offset.Rotated(Vector3.Up, angle);
        camera.LookAt(target, Vector3.Up);
    }

    private void Objects() {
        switch (scene) {
            case "skeleton":
            case "diary":
                var remains = scene == "diary" ? CaveRemains.CurledSkeleton : CaveRemains.Skeleton;
                Place(WorldModels.BuildCaveRemains(remains), new Vector3(-.16f, 0, 1.06f),
                    Basis.FromEuler(new Vector3(0, -.25f, 0)));
                if (scene == "diary") Place(Diary(), new Vector3(.36f, 0, .95f),
                    Basis.FromEuler(new Vector3(0, -.37f, 0)));
                break;
            case "pickaxe":
                Place(WorldModels.BuildCaveRemains(CaveRemains.Bones), new Vector3(-.17f, 0, .94f),
                    Basis.FromEuler(new Vector3(0, .2f, 0)));
                Place(WorldModels.IconModel("steel_pick", false, data)!, new Vector3(.34f, 0, 1.21f),
                    new Basis(Vector3.Up, -.48f) * new Basis(Vector3.Back, Mathf.Pi / 2));
                break;
            case "torch":
                Place(WorldModels.BuildCaveRemains(CaveRemains.Skull), new Vector3(-.16f, 0, 1.16f),
                    Basis.FromEuler(new Vector3(0, 2.14f, 0)));
                var (torch, flame, _) = ActorRig.Torch();
                flame.Hide();
                Place(torch, new Vector3(.18f, 0, .81f), new Basis(Vector3.Up, .84f));
                break;
            default: throw new ArgumentException($"Unknown cave review: {scene}");
        }
        travellingLight.Position = new Vector3(.35f, .93f, .52f);
    }

    private void Place(Node3D prop, Vector3 at, Basis turn) {
        prop.Basis = turn;
        float underside = Lowest(prop, Transform3D.Identity);
        prop.Position = at + Vector3.Up * (.009f - underside);
        AddChild(prop);
    }

    private static float Lowest(Node3D part, Transform3D parent) {
        var place = parent * part.Transform;
        float low = part is MeshInstance3D { Mesh: { } mesh, Visible: true } ? (place * mesh.GetAabb()).Position.Y : float.PositiveInfinity;
        if (!part.Visible) return low;
        for (int i = 0; i < part.GetChildCount(); i++)
            if (part.GetChild(i) is Node3D child) low = Math.Min(low, Lowest(child, place));
        return low;
    }

    private static Node3D Diary() {
        var root = new Node3D();
        var cover = Cloth("4d2a20");
        var paper = Mat("ddc9a2");
        var ink = Mat("594835");
        for (int side = -1; side <= 1; side += 2) {
            var leaf = Pivot(root, Vector3.Zero, new Vector3(0, 0, side * 6));
            Box(leaf, new Vector3(.155f, .014f, .238f), new Vector3(side * .078f, .009f, 0), cover);
            Box(leaf, new Vector3(.138f, .020f, .212f), new Vector3(side * .073f, .025f, 0), paper);
            for (int line = 0; line < 8; line++) {
                float length = .059f + .029f * Thing.Variation(line + side * side, side + 52);
                float x = side * .072f - (.085f - length) / 2;
                Box(leaf, new Vector3(length, .0012f, .0029f), new Vector3(x, .0357f, -.077f + .021f * line), ink);
            }
        }
        Box(root, new Vector3(.023f, .026f, .246f), new Vector3(0, .011f, 0), cover);
        return root;
    }

    private void Caption() {
        var canvas = new CanvasLayer();
        AddChild(canvas);
        var text = new VBoxContainer { AnchorTop = 1, AnchorBottom = 1, OffsetLeft = 34, OffsetTop = -97, OffsetBottom = -26 };
        canvas.AddChild(text);
        var header = new Label { Text = scene is "entry" or "diary" ? (entry ? "X1  /  CAVE REVIEW" : "X2  /  CAVE REVIEW") : "CAVE REVIEW" };
        header.AddThemeFontSizeOverride("font_size", 14);
        header.AddThemeColorOverride("font_color", new Color("cdad80"));
        text.AddChild(header);
        action = new Label {
            Text = scene switch {
                "skeleton" => "Skeleton",
                "diary" => "Skeleton and diary",
                "pickaxe" => "Loose bones and steel pickaxe",
                "torch" => "Skull and unlit torch",
                _ => "",
            }
        };
        action.AddThemeFontSizeOverride("font_size", 25);
        action.AddThemeColorOverride("font_color", new Color("f3e8d3"));
        text.AddChild(action);
    }

    private async void Capture(string path) {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Screenshot: {path} ({error})");
        Finish(error == Error.Ok ? 0 : 1);
    }

    private async void Finish(int code) {
        quitting = true;
        if (torchBurn != null) {
            torchBurn.StopAudio();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GetTree().Quit(code);
    }
}
