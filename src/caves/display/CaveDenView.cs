using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows only the den passage, with a second camera at the player's feet when a wolf comes out.</summary>
internal sealed partial class CaveDenView(World world, Sounds sounds, bool reviewLights = false) : CanvasLayer {
    private readonly ActorRig actor = new(ActorSkin.Player);
    private readonly WolfModel wolf = new(eyeShine: false), leftWolf = new(eyeShine: false), rightWolf = new(eyeShine: false);
    private static readonly Vector3 CameraOffset = new(4.8f, 8.0f, -2.6f);
    private Camera3D mainCamera = null!, wolfCamera = null!;
    private PanelContainer pip = null!;
    private SubViewport wolfView = null!;
    private float clock, lastWolf, turn, dragStart = float.NaN;
    private int torchBurns;
    private bool wolfWasVisible;

    public override void _Ready() {
        Layer = 0;
        var screen = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(screen);
        var tunnel = new SubViewport { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        screen.AddChild(tunnel);
        var worldRoot = new Node3D();
        tunnel.AddChild(worldRoot);
        worldRoot.AddChild(new WorldEnvironment {
            Environment = new Godot.Environment {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Colors.Black,
                AmbientLightSource = reviewLights ? Godot.Environment.AmbientSource.Color : Godot.Environment.AmbientSource.Disabled,
                AmbientLightColor = new Color("d0c6b8"),
                AmbientLightEnergy = reviewLights ? .46f : 0,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                SsilEnabled = true,
                SsaoEnabled = true,
                SsaoIntensity = 3,
                SsaoLightAffect = .4f,
                TonemapMode = Godot.Environment.ToneMapper.Agx,
                TonemapAgxContrast = 1.25f,
                TonemapExposure = 1.2f,
            }
        });
        if (reviewLights) {
            worldRoot.AddChild(new DirectionalLight3D {
                RotationDegrees = new Vector3(-52, -50, 0),
                LightEnergy = 1.10f,
                ShadowEnabled = true
            });
        }
        CaveReviewSet.Tunnel(worldRoot, entrance: false, chamber: false, den: true);
        worldRoot.AddChild(actor.Root);
        worldRoot.AddChild(wolf.Root);
        worldRoot.AddChild(leftWolf.Root);
        worldRoot.AddChild(rightWolf.Root);
        mainCamera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Near = .10f, Far = 25 };
        worldRoot.AddChild(mainCamera);
        mainCamera.MakeCurrent();
        MakeWolfView(tunnel);
        if (world.CaveDen is { } den) Draw(den, 1 / 60f);
    }

    private void MakeWolfView(SubViewport tunnel) {
        pip = new PanelContainer { OffsetLeft = 20, OffsetTop = 168, MouseFilter = Control.MouseFilterEnum.Ignore };
        pip.AddThemeStyleboxOverride("panel", Style.Plate);
        AddChild(pip);
        wolfView = new SubViewport {
            World3D = tunnel.FindWorld3D(),
            Size = new Vector2I(318, 174),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        pip.AddChild(wolfView);
        wolfCamera = new Camera3D { Fov = 63, Near = .075f, Far = 16 };
        wolfView.AddChild(wolfCamera);
        wolfCamera.MakeCurrent();
        pip.AddChild(new TextureRect {
            Texture = wolfView.GetTexture(),
            CustomMinimumSize = new Vector2(318, 174),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
    }

    public override void _Process(double delta) {
        if (world.CaveDen is not { } den) { QueueFree(); return; }
        float dt = Math.Clamp((float)delta, .001f, .1f);
        clock += dt;
        Draw(den, dt);
    }

    private void Draw(CaveDenEncounter den, float dt) {
        float z = den.PlayerAt;
        float kick = den.KickProgress < 0 ? 0 : Mathf.SmoothStep(.02f, .33f, den.KickProgress)
            * (1 - Mathf.SmoothStep(.37f, .95f, den.KickProgress));
        float crawl = Mathf.SmoothStep(.9f, CaveDenEncounter.CrawlStart, z);
        bool dragging = den.Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;
        turn = Mathf.MoveToward(turn, den.FacingInward ? 0 : Mathf.Pi, dt * 9);
        if (den.TorchBurns != torchBurns) {
            torchBurns = den.TorchBurns;
            sounds.PlayCaveTorchBurn();
        }
        bool lit = world.TorchLit;
        if (dragging) {
            if (float.IsNaN(dragStart)) dragStart = z;
            CaveDragMotion.Show(actor, z, z - dragStart, kick, den.Stage == CaveDenStage.Feeding, lit);
        } else {
            dragStart = float.NaN;
            actor.Root.Basis = new Basis(Vector3.Up, turn + CaveDenPath.Heading(z + .24f * Mathf.Cos(turn)));
            float recoil = 1 - Mathf.SmoothStep(.035f, .29f, den.BurnAge);
            float tuck = crawl * Mathf.SmoothStep(.025f, .69f, Mathf.Sin(turn));
            CaveReviewMotion.Show(actor, z, crawl, crawl, lit, recoil, kick, tuck);
            actor.Root.Position = CaveDenPath.Bend(actor.Root.Position);
        }

        actor.LightTorch(lit, clock, world.TorchFlare, darkness: 1);
        DrawWolf(den, dt);
        float center = Math.Min(z + (den.WolfVisible ? .54f : .71f), CaveDenEncounter.Inside - .22f);
        var target = CaveDenPath.Bend(new Vector3(0, .59f - .12f * crawl, center));
        mainCamera.Size = den.Stage == CaveDenStage.Feeding ? 3.8f : 3.55f;
        mainCamera.Position = target + CameraOffset;
        mainCamera.LookAt(target);

        bool inset = den.Stage is CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull or CaveDenStage.DragIn;
        if (pip.Visible != inset) {
            pip.Visible = inset;
            wolfView.RenderTargetUpdateMode = inset ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        }
        if (inset) {
            var jaws = wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
            var focus = jaws + new Vector3(0, .14f, .16f);
            float cameraZ = Math.Min(z + .22f, focus.Z - 1.03f);
            wolfCamera.Position = CaveDenPath.Bend(new Vector3(Math.Min(.52f, CaveDenPath.HalfWidth(cameraZ) - .062f),
                Math.Max(.59f, focus.Y + .15f), cameraZ));
            wolfCamera.LookAt(focus);
        }
    }

    private void DrawWolf(CaveDenEncounter den, float dt) {
        wolf.Root.Visible = den.WolfVisible;
        bool feeding = den.Stage == CaveDenStage.Feeding;
        leftWolf.Root.Visible = rightWolf.Root.Visible = feeding;
        float distance = wolfWasVisible ? Math.Abs(den.WolfAt - lastWolf) : 0;
        lastWolf = den.WolfAt;
        wolfWasVisible = den.WolfVisible;
        if (!den.WolfVisible) return;
        bool retreat = den.Stage == CaveDenStage.Retreat;
        wolf.Root.Position = CaveDenPath.Bend(new Vector3(0, 0, den.WolfAt));
        wolf.Root.Rotation = new Vector3(0, CaveDenPath.Heading(den.WolfAt) + (retreat ? 0 : Mathf.Pi), 0);
        wolf.Root.Scale = new Vector3(1, .86f, 1);
        if (den.Stagger > 0) wolf.Recoil(1 - den.Stagger / .40f, dt);
        else if (den.Stage is CaveDenStage.Pull or CaveDenStage.DragIn) {
            var boot = CaveDragMotion.BootGrip(actor);
            wolf.Tug(Mathf.PosMod(den.StageAge, 2.16f) / 2.16f, clock, dt, Math.Max(.07f, boot.Y / .86f));
            var shift = boot - wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
            wolf.Root.GlobalPosition += shift with { Y = Math.Max(-.018f, shift.Y) };
        } else if (feeding) {
            Feed(wolf, .02f, den.PlayerAt + .56f, new Vector3(.04f, .17f, den.PlayerAt - .12f), dt);
            Feed(leftWolf, -.52f, den.PlayerAt - .61f, new Vector3(-.08f, .20f, den.PlayerAt - 1.04f), dt);
            Feed(rightWolf, .53f, den.PlayerAt - .25f, new Vector3(.08f, .20f, den.PlayerAt - .79f), dt);
        } else if (den.Stage == CaveDenStage.Bite) {
            float strike = Mathf.Clamp(den.StageAge / CaveDenEncounter.BiteSeconds, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(.58f, 1, strike), 0, dt);
        } else if (distance > .001f) wolf.Move(distance, dt, chasing: true, wary: true);
        else wolf.Stand(clock, dt, wary: true);
    }

    private void Feed(WolfModel animal, float x, float z, Vector3 jaws, float dt) {
        animal.Root.Position = CaveDenPath.Bend(new Vector3(x, 0, z));
        jaws = CaveDenPath.Bend(jaws);
        float yaw = Mathf.Atan2(jaws.X - animal.Root.Position.X, jaws.Z - z);
        animal.Root.Rotation = new Vector3(0, yaw, 0);
        animal.Feed(clock + 2 * x, dt, false, jaws: animal.Root.ToLocal(jaws));
    }
}
