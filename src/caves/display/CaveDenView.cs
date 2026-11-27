using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows only the den passage, with a second camera at the player's feet when a wolf comes out.</summary>
internal sealed partial class CaveDenView(World world) : CanvasLayer {
    private readonly ActorRig actor = new(ActorSkin.Player);
    private readonly WolfModel wolf = new(), leftWolf = new(), rightWolf = new();
    private Camera3D mainCamera = null!, wolfCamera = null!;
    private PanelContainer pip = null!;
    private SubViewport wolfView = null!;
    private OmniLight3D light = null!;
    private float clock, lastWolf, turn;
    private CaveTorchAudio? torchAudio;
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
                BackgroundColor = new Color("0e100f"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("c3b9aa"),
                AmbientLightEnergy = .38f,
                SsaoEnabled = true,
                SsaoIntensity = 1.65f
            }
        });
        CaveReviewSet.Tunnel(worldRoot, entrance: false, chamber: false, den: true);
        worldRoot.AddChild(actor.Root);
        worldRoot.AddChild(wolf.Root);
        worldRoot.AddChild(leftWolf.Root);
        worldRoot.AddChild(rightWolf.Root);
        light = new OmniLight3D {
            LightColor = new Color("eac9a7"),
            LightEnergy = 1.6f,
            OmniRange = 5.4f,
            ShadowEnabled = true,
            OmniAttenuation = 1.25f
        };
        worldRoot.AddChild(light);
        mainCamera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Near = .10f, Far = 25 };
        worldRoot.AddChild(mainCamera);
        mainCamera.MakeCurrent();
        MakeWolfView(tunnel);
        if (world.TorchLit) {
            torchAudio = new CaveTorchAudio();
            AddChild(torchAudio);
        }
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
            torchAudio?.PlayHit();
        }
        if (dragging) Dragged(z, kick, den.Stage == CaveDenStage.Feeding);
        else {
            actor.Root.Basis = new Basis(Vector3.Up, turn);
            float recoil = 1 - Mathf.SmoothStep(.035f, .29f, den.BurnAge);
            bool lit = world.TorchLit;
            CaveReviewMotion.Show(actor, z, crawl, crawl, lit, recoil, kick);
            actor.TorchLight.LightEnergy = lit ? 1.12f + .39f * recoil + .11f * Mathf.Sin(clock * 38) : 0;
            actor.Flame.Scale = Vector3.One * (1 + .19f * recoil + .048f * Mathf.Sin(clock * 41));
        }

        DrawWolf(den, dt);
        light.Position = new Vector3(.55f, 1.23f - .30f * crawl, z + .12f);
        float center = Math.Min(z + (den.WolfVisible ? .54f : .71f), 9.55f);
        var target = new Vector3(0, .59f - .12f * crawl, center);
        mainCamera.Size = den.Stage == CaveDenStage.Feeding ? 3.8f : 3.55f;
        mainCamera.Position = target + new Vector3(5.1f, 2.65f, -2.15f);
        mainCamera.LookAt(target);

        bool inset = den.Stage is CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull or CaveDenStage.DragIn;
        if (pip.Visible != inset) {
            pip.Visible = inset;
            wolfView.RenderTargetUpdateMode = inset ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        }
        if (inset) {
            var jaws = wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
            var focus = jaws + new Vector3(0, .14f, .16f);
            wolfCamera.Position = new Vector3(.52f, Math.Max(.53f, focus.Y + .13f), Math.Min(z + .22f, focus.Z - 1.03f));
            wolfCamera.LookAt(focus);
        }
    }

    private void Dragged(float z, float kick, bool feeding) {
        float strain = feeding ? .16f : Mathf.Sin(clock * 9);
        actor.Root.Position = new Vector3(0, .26f + .013f * strain, z + .15f);
        actor.Root.Basis = new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, 1.48f);
        actor.Show(new Pose(Hips: .80f, Head: 29 + 7 * strain, Twist: 7 * strain,
            RaiseL: 155 - strain * 16, OutL: 15, ElbowL: 28 + strain * 14,
            RaiseR: 152 + strain * 16, OutR: 19, ElbowR: 30 - strain * 11,
            SwingL: 13 * kick, KneeL: 12 - 10 * kick, SwingR: 2 + strain * 9, KneeR: 7 + 12 * MathF.Abs(strain)),
            null, false);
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
        wolf.Root.Position = new Vector3(0, 0, den.WolfAt);
        wolf.Root.Rotation = new Vector3(0, retreat ? 0 : Mathf.Pi, 0);
        wolf.Root.Scale = new Vector3(1, .86f, 1);
        if (den.Stagger > 0) wolf.Recoil(1 - den.Stagger / .40f, dt);
        else if (den.Stage is CaveDenStage.Pull or CaveDenStage.DragIn) {
            wolf.Tug(Mathf.PosMod(den.StageAge, 2.16f) / 2.16f, clock, dt, .19f);
            var jaw = wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
            var shift = new Vector3(.11f, .17f, den.PlayerAt + .24f) - jaw;
            wolf.Root.GlobalPosition += shift with { Y = Math.Max(-.018f, shift.Y) };
        } else if (feeding) {
            Feed(wolf, .02f, den.PlayerAt + .56f, new Vector3(.04f, .17f, den.PlayerAt - .12f), dt);
            Feed(leftWolf, -.63f, den.PlayerAt - 1.06f, new Vector3(-.08f, .20f, den.PlayerAt - .70f), dt);
            Feed(rightWolf, .65f, den.PlayerAt - 1.17f, new Vector3(.08f, .20f, den.PlayerAt - .49f), dt);
        } else if (den.Stage == CaveDenStage.Bite) {
            float strike = Mathf.Clamp(den.StageAge / CaveDenEncounter.BiteSeconds, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(.58f, 1, strike), 0, dt);
        } else if (distance > .001f) wolf.Move(distance, dt, chasing: true, wary: true);
        else wolf.Stand(clock, dt, wary: true);
    }

    private void Feed(WolfModel animal, float x, float z, Vector3 jaws, float dt) {
        animal.Root.Position = new Vector3(x, 0, z);
        float yaw = Mathf.Atan2(jaws.X - x, jaws.Z - z);
        animal.Root.Rotation = new Vector3(0, yaw, 0);
        animal.Feed(clock + 2 * x, dt, false, jaws: animal.Root.ToLocal(jaws));
    }
}
