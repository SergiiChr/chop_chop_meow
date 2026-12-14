using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// Renders the simulation as a 3D scene under an orthographic isometric camera.
/// World (x, y) maps to 3D (x, 0, y); one tile is one unit and an adult is about 1.65 units tall.
/// </summary>
public partial class WorldView : Node3D {
    public World World = null!;
    public Selection Selection;
    public int Hover;
    /// <summary>What the remove selector points at, which shows red when it is in reach.</summary>
    public Removal Removal;
    public int HoverWorker;
    /// <summary>The building being placed, or a packed crate, or null when not placing.</summary>
    public ThingKind? Placing;
    public float PlacingRotation;
    public PipeShape PlacingPipeShape;
    public Layer Layer;
    public Vector2I? PointedPipe;
    public Vector2I? PipePreviewTile;
    private PipeLayerView pipeLayer = null!;
    private readonly List<Vector3> surfacePeople = new();
    /// <summary>The crate the player is lifting with a held right click, and how far along the lift is from 0 to 1.</summary>
    public int Lifting;
    public float LiftProgress;
    public Vector2 Mouse;
    public float Zoom = 1;
    public bool Gathering;
    public Thing? GatheringTarget;
    public Vector2? DiggingAt;
    public string? SelectedTool;
    public bool Paused;
    private bool worldReplaced;
    private readonly CombatReactions combatReactions = new();
    /// <summary>Where blows have just landed, and until when the bodies there hold their pose, as the game holds their place.</summary>
    private readonly List<(Vector2 At, float Until)> hitStops = new(4);

    /// <summary>Whether a body at <paramref name="at"/> holds still for a blow that has just landed by it (<see cref="World.HitStopSeconds"/>).</summary>
    private bool HitStopped(Vector2 at) {
        foreach (var stop in hitStops)
            if (Elapsed < stop.Until && stop.At.DistanceSquaredTo(at) < World.HitStopReach * World.HitStopReach) return true;
        return false;
    }
    private readonly LocalCombatWindup localWindup = new();
    private readonly Dictionary<(CombatantKind Kind, int Id), (HumanCorpseProp.Handoff Pose, float At)> corpseStarts = new(4);
    /// <summary>One model of everything, drawn behind the ground for the first frames: a pipeline is built on its first draw, which stalls that frame, up to a second on a machine that has not played yet.</summary>
    private Node3D? warmStage;
    private int warmFrames = 3;
    /// <summary>From the camera along its view: past the ground it looks at, by more than the tallest model, and still inside what it draws and casts shadows for.</summary>
    private const float WarmStageDepth = 85;
    public bool AnimationReview;
    /// <summary>A fixed daylight landscape view with the lake and sea waves held at one moment, for <c>--environment-review</c>; set before the view enters the tree.</summary>
    public bool EnvironmentReview;
    public bool EnvironmentReviewFog;
    /// <summary>An overhead review of the whole valley with stable labels for its cave entrance and wolf den mouths.</summary>
    public bool MapReview;
    /// <summary>Whether to hide the world markers with the interface in a showcase.</summary>
    public bool HideMarkers { get; init; }
    public Vector2? EnvironmentCenter;
    public float EnvironmentCameraDistance = 60;
    public float Elapsed;
    public bool PanelOpen;
    public Sounds? Sounds;
    // A 30° pitch keeps the old 2:1 isometric footprint; this ortho height matches the old 85 px actor scale at zoom 1.
    private const float Pitch = 30, BaseSize = 14.5f, OverheadFar = 200;
    /// <summary>Metres from the top of the picture to its bottom at a zoom of one.</summary>
    internal const float OverheadSize = BaseSize;
    /// <summary>Degrees the camera is turned round the player from where the game puts it, and its pitch in place of the game's, for a review from another side.</summary>
    public float CameraTurn;
    /// <summary>A spot the camera keeps on in place of the player, for a review scene whose subject is away from them.</summary>
    public Vector2? CameraOn;
    internal Vector2? ReviewMovement { get; set; }
    /// <summary>The way a review scene aims the player's shotgun, in place of the pointer.</summary>
    internal (Vector2 Way, float Pitch)? ReviewAim { get; set; }
    internal float ReviewCameraLift;
    internal bool ReviewPlayerHidden;
    public float? CameraPitch;
    private Camera3D camera = null!;
    internal OverheadCameraTurn OverheadCamera { get; } = new();

    /// <summary>Turns the overhead camera without changing the first-person view.</summary>
    internal void TurnOverheadCamera(int quarters) {
        if (!FirstPerson) OverheadCamera.Turn(quarters);
    }

    private readonly FirstPersonCamera firstPerson = new();
    public bool FirstPersonPreview, MouseLook;
    /// <summary>Cabin scenes, downed players and pipe work under the ground keep the overhead camera.</summary>
    public bool FirstPerson => FirstPersonPreview && !Warming && Layer == Layer.Surface && !World.Downed && World.Sheltered == 0;
    private bool SurfaceFirstPerson => FirstPerson && !World.Caves.Underground;
    public Vector2 FirstPersonForward => firstPerson.Forward;
    public Vector2 FirstPersonMove(Vector2 keys) => firstPerson.GroundDirection(keys);
    public void Look(Vector2 motion) {
        firstPerson.Look(motion);
        if (World.Caves.Underground) World.Caves.Face(firstPerson.Forward);
    }
    internal void Face(Vector2 direction) => firstPerson.Face(direction);
    private DirectionalLight3D sun = null!;
    private TerrainView terrainView = null!;
    private Godot.Environment environment = null!;
    /// <summary>Never drawn: its light from above and bounce from below is the ambient light, so a roof and a wall differ in shade.</summary>
    private ProceduralSkyMaterial skylight = null!;
    private Sky overheadSky = null!;
    private FirstPersonSky? previewSky;
    private Node3D scene = null!, valleyGround = null!;
    private BeehiveCokeOvenView cokeOvens = null!;
    private BadlandsView badlands = null!;
    private TunnelView tunnelView = null!;
    private TunnelLightView tunnelLight = null!;
    private bool tunnelShown;
    private int mineCutaway;
    private BadlandsWildlifeView badlandsWildlife = null!;
    private BlastView blasts = null!;
    private ShotgunView shotguns = null!;
    private DenView dens = null!;
    private bool badlandsShown, caveDaylightShown, caveFogShown;
    public bool EntranceDaylight => caves.EntranceDaylight;
    /// <summary>The players' figures, which stay in view when the valley is hidden for someone in the caves.</summary>
    private Node3D people = null!;
    /// <summary>The placement preview, which shows over the cave floor as it does over the valley's ground.</summary>
    private Node3D marks = null!;
    private MeshInstance3D tunnelOutline = null!;
    private Vector3[] tunnelOutlineTrace = null!;
    private CaveView caves = null!;
    private readonly CaveDenView denView = new();
    /// <summary>What a player in a crawl sees of the den's wolf on them, in a window of the interface.</summary>
    public TapeWindow CaveDenWindow => denView.Window;
    private readonly CaveMapView caveMap = new();
    private bool belowShown;
    /// <summary>Lights the whole cave evenly, for looking at its rock in a review.</summary>
    public bool CaveReviewLight;
    private const float SurfaceExposure = 1.2f, CaveExposure = 2;
    /// <summary>Seconds the view takes to go dark between the valley and the caves, and to come back.</summary>
    private const float ShadeIn = .16f, ShadeOut = .34f;
    private ColorRect shade = null!;
    /// <summary>The height of the cave floor the camera looks at, which eases after the player's own.</summary>
    private float caveCameraFloor;
    private Overlay overlay = null!;
    private readonly Dictionary<int, Prop> props = new();
    private readonly StrikePoints strikes = new();
    private readonly ActorState player = new();
    private readonly StrawBedView playerSleep = new();
    private readonly CaveGait playerGait = new();
    private float burnAge = 1;
    internal bool RisingFromStrawBed => playerSleep.Rising(World.Me);
    private (float PullL, float PullR) playerArmPull;
    private ActorRig playerRig = null!;
    private string playerShirt = "";
    /// <summary>The other players in the game, keyed by their id.</summary>
    private readonly Dictionary<int, Avatar> others = new();
    /// <summary>Draws players at cabin doors.</summary>
    private readonly DoorwayView doorways;
    /// <summary>What a player inside a cabin sees of a wolf forcing its door, in a window of the interface.</summary>
    public InsideDoorPOV InsideDoorPOV { get; } = new();
    /// <summary>Draws wolves tugging players out of cabin doorways.</summary>
    private readonly TugView tugs;

    public WorldView() {
        doorways = new DoorwayView(() => World, StateOf);
        tugs = new TugView(() => World, StateOf, DrawsAt);
    }
    // The host keeps the original teal; each guest keeps the first one free when it joined.
    internal static readonly string[] Shirts = { "2f7f86", "a8473a", "7a5c9e", "c9a23b" };
    private readonly Dictionary<int, (ActorRig Rig, ActorState State, LocalClock WorkClock, TunnelCrewView Tunnel)> crew = new();
    private FerryView ferries = null!;
    /// <summary>Whether a spot is in view, kept as one delegate so handing it to the ferries every frame allocates nothing.</summary>
    private Func<Vector2, bool>? drawsAt;
    /// <summary>Workers who were in the air off a ferry's ramp on the last frame, who splash as they land.</summary>
    private readonly HashSet<int> hopping = new();
    private readonly Dictionary<Wolf, WolfModel> wolves = new();
    private readonly Dictionary<TradeOrder, WorldModels.CartModel> carts = new();
    /// <summary>Town's carts no order holds, built while loading and reused for every trip.</summary>
    private readonly Stack<WorldModels.CartModel> idleCarts = new();
    private readonly Dictionary<int, float> pumping = new();
    private readonly Dictionary<int, Thing> blowing = new();
    private readonly List<(ActorRig Rig, ActorState Actor, Thing Pump, CombatReactions.Reaction Reaction)> pumpOperators = new();
    private readonly Dictionary<int, (ActorRig Rig, ActorState Actor, CombatReactions.Reaction Reaction)> glassBellows = new(), leverPressers = new();
    private readonly Dictionary<int, float> openBungs = new();
    /// <summary>The cooking tables whose mortar is in someone's hands this frame, so it is off the counter.</summary>
    private readonly HashSet<int> grinding = new();
    /// <summary>The stations whose slotted hammer is in someone's hands this frame, so it is off the station's top.</summary>
    private readonly HashSet<int> swung = new(), cuttingStoneBricks = new();
    /// <summary>Build-mode ghosts by building kind, made hidden while loading; mines have one per cliff ore instead.</summary>
    private readonly Dictionary<ThingKind, Prop> ghosts = new(), mineGhosts = new();
    private Prop? ghost;
    private MeshInstance3D playerRing = null!, placeTile = null!;
    private CoastView coast = null!;
    private const float PlacementSize = 1.4f;
    /// <summary>The red on what the remove selector points at.</summary>
    private RemovalMark removalMark = null!;
    private float pulseRemaining;
    private ActorAction pulseAction;
    private Vector2 pulseTarget;
    private float night;
    private float downedFor;
    private Vector2 mauledFrom;
    private readonly Font font = ThemeDB.FallbackFont;
    private static readonly StandardMaterial3D GhostValid = PlacementTint(new Color(.55f, .95f, .45f, .45f));
    private static readonly StandardMaterial3D GhostBlocked = PlacementTint(new Color(1, .35f, .3f, .5f));
    private static readonly StandardMaterial3D TunnelOutlineValid = PlacementTint(new Color(.55f, .95f, .45f, .9f));
    private static readonly StandardMaterial3D TunnelOutlineBlocked = PlacementTint(new Color(1, .35f, .3f, .84f));
    private static readonly StandardMaterial3D NightGlass = Mat("ffd58a", .3f, 0, 1.6f);
    private static readonly StandardMaterial3D Sparks = Flat(new Color("ffd27a"));
    private static readonly StandardMaterial3D GatherDust = Flat(new Color(.8f, .78f, .7f, .45f));
    private static readonly StandardMaterial3D Soil = Mat("5a4330", .95f);
    private static readonly StandardMaterial3D Splash = Flat(new Color(.7f, .88f, .95f, .8f));
    private static readonly StandardMaterial3D Embers = Flat(new Color("ffb347"));
    private static readonly StandardMaterial3D FallDust = Flat(new Color(.7f, .66f, .52f, .45f));
    private static readonly StandardMaterial3D Cinders = Flat(new Color("ff9a3a"));
    private static readonly StandardMaterial3D DayGlass = Mat("8fb4c4", .15f, .2f);
    private static readonly Color TagText = new Color("f5ecd1");
    private static readonly Color BarTrack = new Color("2b4135");
    private static readonly Color BarFill = new Color("e5bf68");
    private static readonly Color HeatReady = new Color("f0a03c");
    private static readonly Color HeatLow = new Color("8a5a46");
    private static readonly Color HeatHigh = new Color("ec552f");
    private static readonly Color HeatTick = new Color("f2e8cf");
    private readonly ShaderMaterial fog = new() { Shader = new Shader { Code = FogShader }, RenderPriority = (int)Material.RenderPriorityMax - 1 };
    private MeshInstance3D fogCover = null!;
    private Image explored = null!;
    private ImageTexture exploredTexture = null!;
    private int exploredRevision = -1;
    // Covers the world beneath placement previews: black where never explored, a grey wash over remembered ground, clear inside the sight circle.
    // Each pixel's place comes from the depth buffer, so swaying leaves and grass and cut-out leaf cards are covered exactly as drawn.
    // Texel centres sit on whole tiles, matching where the simulation measures sight.
    private const string FogShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
        uniform sampler2D depth : hint_depth_texture, filter_nearest;
        uniform sampler2D explored : filter_linear, repeat_disable;
        uniform vec2 player;
        uniform float radius;
        uniform float map_size;
        uniform vec3 memory : source_color;
        void vertex() {
            POSITION = vec4(VERTEX.xy, 1.0, 1.0);
        }
        void fragment() {
            float depth_at = texture(depth, SCREEN_UV).r;
            // OpenGL's depth runs from -1 to 1 like its screen coordinates; Vulkan's runs from 0 to 1.
            #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
            vec3 ndc = vec3(SCREEN_UV, depth_at) * 2.0 - 1.0;
            #else
            vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth_at);
            #endif
            vec4 view = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
            vec2 at = (INV_VIEW_MATRIX * vec4(view.xyz / view.w, 1.0)).xz;
            float seen = texture(explored, (at + 0.5) / map_size).r;
            float live = 1.0 - smoothstep(radius - 1.5, radius, distance(at, player));
            ALBEDO = memory * seen;
            ALPHA = (1.0 - live) * mix(1.0, 0.62, seen);
        }
        """;

    internal static Vector3 To3(Vector2 p, float y = 0) => new(p.X, y, p.Y);

    internal static Vector3 StandsAt(Vector2 p, float rise = 0) => To3(p, rise + (BadlandsTerrain.Contains(p) ? BadlandsTerrain.Height(p) : -Terrain.BedDepth(p)));

    /// <summary>
    /// Where a thing's model stands: on the lake bed for one lying in the shallows, and on the ground everywhere else.
    /// A corpse rests at the walking height, including on a deck.
    /// A page floats on the water instead, a firebug flies above it and a pump's intake is built into it.
    /// </summary>
    private Vector3 RestsAt(Thing t) {
        if (t.CaveFloor is float floor) return To3(t.Pos, floor);
        if (t.Kind == ThingKind.HumanCorpse) return To3(t.Pos, World.WalkingHeight(t.Pos));
        if (t.IsPage || t.Roams || t.Kind is ThingKind.Pump or ThingKind.Pier or ThingKind.Boat or ThingKind.Tunnel or ThingKind.TunnelSpot or ThingKind.TunnelFuse)
            return To3(t.Pos);
        return World.Tunnel.Stands(t.Pos) ? To3(t.Pos, TunnelTerrain.Floor) : StandsAt(t.Pos);
    }

    // Some actions put down the whole rig themselves, including pouring water.
    private void PlaceSpecialPose(ActorRig rig, ActorState state) {
        if (state.Surface.Ready) return;
        var p = rig.Root.Position;
        var at = new Vector2(p.X, p.Z);
        if (World.WalkingSurfaces.HeightAt(at, out _) is float height)
            rig.Root.Position = p with { Y = p.Y - StandsAt(at).Y + height };
    }

    public override void _Ready() {
        World.Replaced += () => {
            combatReactions.Clear(); localWindup.Clear(); corpseStarts.Clear();
            worldReplaced = true; Footpaths.Clear(); counterHits.Clear(); playerSleep.Clear();
            foreach (var other in others.Values) other.Sleep.Clear();
        };
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = BaseSize, Near = 1, Far = OverheadFar, Current = true };
        AddChild(camera);
        // Half energy puts the sky's light at DayAmbientEnergy.
        skylight = new ProceduralSkyMaterial { SkyEnergyMultiplier = .5f, GroundEnergyMultiplier = .5f };
        // Two flat colours need no detail in the sky's light map.
        overheadSky = new Sky { SkyMaterial = skylight, RadianceSize = Sky.RadianceSizeEnum.Size64 };
        environment = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("879c69"),
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            Sky = overheadSky,
            AmbientLightEnergy = DayAmbientEnergy,
            VolumetricFogDensity = 0,
            // Entrance dust scatters light over the rock, not over the empty cave background.
            VolumetricFogSkyAffect = 0,
            VolumetricFogTemporalReprojectionEnabled = false,
            VolumetricFogAmbientInject = 0,
            VolumetricFogLength = 85,
            VolumetricFogDetailSpread = 1,
            // Light bounced from what is on screen, such as firelight off the ground onto nearby walls.
            SsilEnabled = true,
            // Contact shade under and between things; it darkens the sun's light too, since the sun is most of the light.
            SsaoEnabled = true,
            SsaoIntensity = 3,
            SsaoLightAffect = .4f,
            // AgX keeps hues as light brightens and adds contrast of its own.
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapAgxContrast = 1.25f,
            TonemapExposure = SurfaceExposure,
        };
        AddChild(new WorldEnvironment { Environment = environment });
        // UpdateLighting moves it along the day's arc.
        // One shadow map covers the whole view: split maps leave a seam across this tilted overhead view and their soft edges jump as the camera moves.
        // Shadows this soft need the Ultra filter set in project.godot: lower qualities break their wide edges into a hatched pattern that flickers.
        // The blur has one width everywhere: a penumbra that widens with the caster's height is shaded per pixel, and at low sun the trees' long shadows cost 20 ms a frame at 1440p.
        // The sun lights the scene directly and stays out of the sky, so its turning does not rebuild the sky's light.
        sun = new DirectionalLight3D {
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = 90,
            // Below this offset the ground shades itself in thin stripes across the sun's path, seen up close in first person.
            // A larger one lifts the shadow off feet and low props.
            ShadowBias = .05f,
            ShadowNormalBias = .7f,
            ShadowBlur = 1,
            LightEnergy = DaySun,
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
        };
        AddChild(sun);
        scene = new Node3D(); AddChild(scene);
        cokeOvens = new BeehiveCokeOvenView(this, scene);
        WorkerSafetyIncidentShown += cokeOvens.ShowFall;
        people = new Node3D(); AddChild(people);
        marks = new Node3D(); AddChild(marks);
        caves = new CaveView(); AddChild(caves);
        denView.Attach(people);
        var behindInterface = new CanvasLayer { Layer = -1 }; AddChild(behindInterface);
        shade = new ColorRect { Color = new Color(0, 0, 0, 0), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        behindInterface.AddChild(shade);
        explored = Image.CreateFromData(Terrain.Size, Terrain.Size, false, Image.Format.L8, World.S.Explored);
        exploredTexture = ImageTexture.CreateFromImage(explored);
        fog.SetShaderParameter("explored", exploredTexture);
        fog.SetShaderParameter("map_size", Terrain.Size);
        // A screen-sized quad on the camera; its shader places it over the whole view, so it is never culled and casts no shadow.
        fogCover = new MeshInstance3D {
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            MaterialOverride = fog,
            Position = new Vector3(0, 0, -2),
            ExtraCullMargin = 16384,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        camera.AddChild(fogCover);
        warmStage = new Node3D();
        CaveMouthLight.Warm(warmStage);
        valleyGround = new Node3D(); scene.AddChild(valleyGround);
        BuildGround(valleyGround, warmStage);
        badlands = new BadlandsView { Visible = false }; scene.AddChild(badlands);
        badlandsWildlife = new BadlandsWildlifeView(badlands);
        tunnelView = new TunnelView(World.Tunnel) { Visible = false }; scene.AddChild(tunnelView);
        CaveMouthLight.Receive(tunnelView);
        tunnelLight = new TunnelLightView(); AddChild(tunnelLight);
        tunnelView.Warm(warmStage);
        TunnelCrewView.Warm(warmStage);
        dens = new DenView(scene, people, terrainView);
        BadlandsView.Warm(warmStage);
        BadlandsWildlifeView.Warm(warmStage);
        BuildLook();
        // Effects hang beside the valley's scene, not in it, so a burst shows underground too: only what a player sees makes one.
        BuildEffects(this);
        WarmImpactBlood(warmStage);
        blasts = new BlastView(this, this);
        BlastView.Warm(warmStage);
        shotguns = new ShotgunView(this, scene);
        ShotgunView.Warm(warmStage);
        WoundView.Warm(warmStage);
        PileShape.Warm(World.Data);
        DoorCheckView.Warm();
        WorldModels.Warm(warmStage); PileShape.Stage(warmStage, World.Data); LakeDressing.Warm(warmStage);
        scene.AddChild(warmStage);
        BuildGhosts();
        tunnelOutline = Add(marks, TunnelShape.PlacementOutline(out tunnelOutlineTrace), TunnelOutlineValid, Vector3.Zero);
        tunnelOutline.Name = "TunnelPlacementOutline";
        tunnelOutline.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        tunnelOutline.Visible = false;
        Add(warmStage, new PlaneMesh { Size = Vector2.One * .2f }, TunnelOutlineValid, Vector3.Zero);
        Add(warmStage, new PlaneMesh { Size = Vector2.One * .2f }, TunnelOutlineBlocked, Vector3.Zero);
        for (int i = 0; i < Carts.Count; i++) idleCarts.Push(NewCart());
        ferries = new FerryView(scene);
        warmStage.AddChild(new FerryModel().Root);
        playerShirt = Shirts[0];
        playerRig = MakePlayerRig(playerShirt, true);
        playerRing = Torus(scene, .9f, 1, Vector3.Zero, Flat(new Color(.95f, .88f, .57f, .6f)));
        playerRing.Scale = new Vector3(.42f, 1, .42f);
        playerRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        playerRing.Visible = false;
        placeTile = Add(marks, new PlaneMesh { Size = Vector2.One * PlacementSize }, GhostValid, Vector3.Zero);
        placeTile.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        placeTile.Visible = false;
        removalMark = new RemovalMark(scene, id => props.GetValueOrDefault(id)?.Root);
        RemovalMark.Warm(warmStage);
        player.Position = World.Player;
        pipeLayer = new PipeLayerView(); AddChild(pipeLayer);
        overlay = new Overlay { Paint = PaintOverlay }; AddChild(overlay);
        World.PlayerActed += PlayerActed;
        World.CombatImpacted += ShowCombatImpact;
        World.ShotFired += ShowShot;
    }

    private ActorRig MakePlayerRig(string shirt, bool local) {
        var rig = new ActorRig(ActorSkin.Player, shirt);
        if (local) FirstPersonCamera.SetHeadLayer(rig.Head);
        CaveMouthLight.Receive(rig.Root);
        people.AddChild(rig.Root);
        return rig;
    }

    public override void _ExitTree() {
        World.PlayerActed -= PlayerActed;
        World.CombatImpacted -= ShowCombatImpact;
        World.ShotFired -= ShowShot;
    }

    /// <summary>Shows a shot fired within sight on the window's own level: its flash, smoke and pellets.</summary>
    public void ShowShot(Shot shot) {
        if (shot.CaveFloor.HasValue != World.Caves.Underground ||
            shot.CaveFloor is float floor && Math.Abs(floor - World.Caves.Floor) >= CaveMap.StepHeight ||
            World.Player.DistanceSquaredTo(shot.From) > 4 * World.Data.SightRadius * World.Data.SightRadius) return;
        shotguns.Show(shot);
        ShotsShown++;
    }

    /// <summary>
    /// Whether a player's figure aims their shotgun at the pointer: they hold it ready, stand upright on open ground
    /// and do nothing else but stand or move.
    /// </summary>
    private static bool AimsShotgun(PlayerState who, ActorAction action, ActorState state, bool atDoor) =>
        Shotguns.Aims(who) && who.Backpack[who.Selected] > 0 && !atDoor && !state.Surface.Crossing && who.PierShed == 0
        && Caves.StanceOf(who) == CaveStance.Standing
        && action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Brake;

    /// <summary>Shows a blow where it landed in this scene, as the struck actor starts to move with it.</summary>
    internal void ShowCombatImpact(CombatImpact hit) {
        if (hit.CaveFloor.HasValue != World.Caves.Underground ||
            hit.CaveFloor is float floor && Math.Abs(floor - World.Caves.Floor) >= CaveMap.StepHeight ||
            World.Player.DistanceSquaredTo(hit.At) > World.Data.SightRadius * World.Data.SightRadius) return;
        if (hit.Fatal) RememberCorpseStart(hit.Kind, hit.Id, hit.At);
        combatReactions.Hit(hit, Elapsed);
        hitStops.Add((hit.At, Elapsed + World.HitStopSeconds));
        if (!hit.Blood) return;
        var away = To3(hit.Direction);
        var contact = To3(hit.At, hit.Height) - away * .16f;
        float ground = hit.CaveFloor ?? World.WalkingHeight(hit.At);
        int droplets = hit.Fatal ? 19 : 10 + (int)Math.Min(hit.Damage, 6);
        Burst(contact, ImpactBlood, droplets, hit.Fatal ? 3.3f : 2.6f, .65f, 10, .055f,
            floor: ground, push: away * .85f);
        // A shot from close by that tears the body throws blood and scraps on past it.
        if (hit.Wound == Wound.None) return;
        Burst(contact, ImpactBlood, 26, 5.2f, .8f, 10, .07f, floor: ground, push: away * 1.6f);
        Burst(contact, WoundView.Flesh, 7, 4.2f, .9f, 12, .05f, floor: ground, push: away * 1.3f);
    }

    /// <summary>Machine views can play their own animation when the incident happens within surface sight.</summary>
    internal event Action<WorkerSafetyIncident>? WorkerSafetyIncidentShown;

    internal void ShowWorkerSafetyIncident(WorkerSafetyIncident incident) {
        if (World.Caves.Underground || World.Player.DistanceSquaredTo(incident.At) > World.Data.SightRadius * World.Data.SightRadius) return;
        WorkerSafetyIncidentShown?.Invoke(incident);
    }

    // Made once: passing a plain string converts it to a new StringName on every call.
    private static readonly StringName FogPlayer = "player", FogRadius = "radius", FogMemory = "memory";

    private void UpdateFog() {
        bool visible = !FirstPerson && !belowShown && !badlandsShown && !TunnelView.Inside(World);
        if (fogCover.Visible != visible) fogCover.Visible = visible;
        if (!visible) return;
        bool clearReview = AnimationReview || filming || EnvironmentReview && !EnvironmentReviewFog;
        fog.SetShaderParameter(FogPlayer, World.Player);
        fog.SetShaderParameter(FogRadius, clearReview ? 1e6f : World.Data.SightRadius);
        fog.SetShaderParameter(FogMemory, new Color(.38f, .4f, .42f).Lerp(new Color(.07f, .08f, .11f), night));
        if (exploredRevision == World.ExploredRevision) return;
        exploredRevision = World.ExploredRevision;
        explored.SetData(Terrain.Size, Terrain.Size, false, Image.Format.L8, World.S.Explored);
        exploredTexture.Update(explored);
    }

    private void PlayerActed(ActorAction action, Vector2 target) => Acted(World.S.Actor.Id, action, target);

    internal void RequestWindup(int order, Command command) {
        bool swinging = Swings.IsSwing(player.Action);
        if (Paused || World.Occupied || World.Sheltered != 0 || World.Me.SurfaceCrossing.Crossing != null ||
            swinging && player.Time < ActorAnimation.Contact(player.Action)) return;
        localWindup.Request(World, order, command);
    }

    internal void ConfirmWindup(int order, ActorAction action, Vector2 aim) => localWindup.Confirm(order, action, aim);
    internal void RejectWindup(int order) => localWindup.Reject(order);

    /// <summary>
    /// Plays an action on the player who made it, here or at another machine.
    /// A swing carries its fixed aim, and other actions carry a position.
    /// </summary>
    public void Acted(int id, ActorAction action, Vector2 target) {
        if (id == World.Me.Id) {
            localWindup.Acted(action, target);
            StartPulse(player, action, target, ref pulseAction, ref pulseTarget, ref pulseRemaining);
        } else if (others.TryGetValue(id, out var other))
            StartPulse(other.State, action, target, ref other.Pulse, ref other.PulseTarget, ref other.PulseRemaining);
    }

    private static void StartPulse(ActorState actor, ActorAction action, Vector2 target,
        ref ActorAction pulse, ref Vector2 pulseAt, ref float remaining) {
        float duration = ActorAnimation.Duration(action);
        if (remaining > 0 && action == ActorAction.Pump && pulse == action && pulseAt == target && actor.Action == ActorAction.PumpWater) {
            // Queue one more visible stroke without rewinding the current one or building up a backlog.
            remaining = Math.Max(remaining, duration * (2 - ActorAnimation.Phase(actor.Action, actor.Time)));
            return;
        }
        (pulse, pulseAt, remaining) = (action, target, duration);
        if (Swings.IsSwing(action)) {
            if (actor.Action == action) actor.RestartSwing();
        } else if (actor.Action != ActorAction.Kindle) actor.Time = 0;
    }

    private sealed class Avatar(ActorRig rig, string shirt) {
        public readonly ActorRig Rig = rig;
        public readonly string Shirt = shirt;
        public readonly ActorState State = new();
        public readonly StrawBedView Sleep = new();
        public readonly CaveGait Gait = new();
        public (float PullL, float PullR) ArmPull;
        public ActorAction Pulse;
        public Vector2 PulseTarget;
        public float PulseRemaining;
        /// <summary>Seconds since a wolf knocked this player down, zero while they stand.</summary>
        public float DownedFor;
    }

    public bool ShowsPlayer(int id) => others.ContainsKey(id);

    private static string ShirtOf(PlayerState p) => Shirts[p.Shirt % Shirts.Length];
    /// <summary>The shirt colour of a player by id, or the first colour for one who has left.</summary>
    internal string ShirtOfPlayer(int id) => World.PlayerById(id) is PlayerState player ? ShirtOf(player) : Shirts[0];

    public ActorAction PlayerAnimation => player.Action;
    /// <summary>Whether a player's figure shows a shotgun in its hands.</summary>
    public bool ShotgunShown(int id) => shotguns.Muzzle(id) != null;
    /// <summary>Where the muzzles of a player's shotgun are drawn and the way its barrels point, or null when it is not in their hands.</summary>
    public (Vector3 Muzzle, Vector3 Way)? ShotgunBarrels(int id) => shotguns.Barrels(id);
    /// <summary>How many shots this window has drawn.</summary>
    public int ShotsShown { get; private set; }
    public float PlayerAnimationTime => player.Time;
    /// <summary>The window's own player's rig, as last posed.</summary>
    public ActorRig PlayerRig => playerRig;
    /// <summary>Where the window's own player's blow lands, or null when it lands on nothing.</summary>
    public Vector3? PlayerMark => player.Mark;
    public ActorAction OtherAnimation(int id) => others.TryGetValue(id, out var other) ? other.State.Action : ActorAction.Idle;
    internal ActorRig WorkerRig(int id) => crew[id].Rig;
    public ActorAction WorkerAnimation(int id) => crew.TryGetValue(id, out var entry) ? entry.State.Action : ActorAction.Idle;
    /// <summary>The tool a worker's figure shows in hand, or null for none.</summary>
    public string? WorkerTool(int id) => crew.TryGetValue(id, out var entry) ? entry.Rig.ToolShown : null;

    // ---------- Camera and picking ----------

    /// <summary>How far below the middle of the screen the player stands, as a share of the screen's height.</summary>
    private const float BelowMiddle = .02f;
    private Vector2? outsideShed;

    /// <summary>Keeps the camera on the player; called before any projection so input sees the current frame.</summary>
    private void SyncCamera() {
        var followed = World.Player;
        float seated = 1;
        if (World.Me.BoatId != 0 && PropOf(World.Me.BoatId) is BoatProp) {
            var feet = playerRig.Root.GlobalPosition;
            followed = new Vector2(feet.X, feet.Z);
            if (World.Me.BoatStep != BoatStep.None)
                seated = Mathf.SmoothStep(.69f, 1, Boats.SeatShare(World.Me, World.Time));
        }
        if (World.Me.PierShed == 0) outsideShed = followed;
        else if (World.Find(World.Me.PierShed) is Thing pier) {
            followed = outsideShed ?? PierSite.Door(pier);
            if (pier.BoatBuilder != World.Me.Id) {
                var deck = pier.ToWorld(PierSite.OpenDeck);
                float distance = PierSite.OpenDeck.DistanceTo(PierSite.PushStand(1));
                followed = followed.Lerp(deck, 1 - Mathf.SmoothStep(0, distance, World.Player.DistanceTo(deck)));
            }
        }
        if (FirstPerson) {
            if (camera.Projection != Camera3D.ProjectionType.Perspective) {
                if (World.Caves.Underground) firstPerson.Face(World.Caves.Heading);
                SetFirstPersonBackground(!belowShown && !tunnelShown);
                foreach (var prop in props.Values) {
                    if (prop is not TreeProp tree || tree.Fade == 0) continue;
                    tree.Fade = 0; SetFade(tree.SwayParts, 0);
                }
            }
            if (belowShown) {
                firstPerson.Frame(camera, playerRig.EyePosition);
                return;
            }
            var at = followed;
            float floor = World.Me.BoatId != 0
                ? CoastView.LevelAtTide(World.Beach.Tide) + LakeAppearance.SeaHeight(at) - LakeAppearance.Level - .58f
                : player.Surface.Ready && World.Me.PierShed == 0 ? player.Surface.Height : World.WalkingHeight(at);
            if (World.Me.BoatStep != BoatStep.None)
                floor = playerRig.Root.GlobalPosition.Y - (BoatShape.FloorTop + BoatShape.Freeboard + .58f) * seated;
            if (World.Me.BoatId == 0 && World.Me.PierShed == 0) at += player.Surface.Offset;
            firstPerson.Frame(camera, firstPerson.StandingEye(at, floor));
            return;
        }
        if (camera.Projection != Camera3D.ProjectionType.Orthogonal) {
            camera.SetOrthogonal(BaseSize, 1, OverheadFar);
            camera.CullMask |= FirstPersonCamera.HeadLayer;
            SetFirstPersonBackground(false);
        }
        camera.Size = (AnimationReview ? (ReviewWolfClip >= 0 ? 3.2f : ReviewClip >= 0 ? 2.6f : WaterReview != null ? 3.4f : 11) / ReviewZoom : BaseSize) / Zoom;
        float pitch = Mathf.DegToRad(AnimationReview ? ReviewPitch : CameraPitch ?? Pitch), across = MathF.Cos(pitch) * Mathf.Sqrt2 / 2;
        float turn = AnimationReview && WaterReview != null ? CameraTurn - ReviewTurn : CameraTurn;
        var back = To3(OverheadCamera.RotateGround(new Vector2(across, across)), MathF.Sin(pitch))
            .Rotated(Vector3.Up, Mathf.DegToRad(turn));
        var target = AnimationReview ? ReviewCenter + To3(reviewActor.Position, WaterReview != null ? reviewActor.Lift : 0)
            : To3(EnvironmentReview ? EnvironmentCenter ?? World.Player : CameraOn ?? followed, ReviewCameraLift + caveCameraFloor);
        if (badlandsShown && !World.Tunnel.Stands(followed)) target.Y += BadlandsTerrain.Height(followed);
        camera.Basis = Basis.LookingAt(-back, Vector3.Up);
        camera.Position = target + back * (EnvironmentReview ? EnvironmentCameraDistance : 60);
        if (EnvironmentReview && EnvironmentCameraDistance > 60) {
            sun.DirectionalShadowMaxDistance = EnvironmentCameraDistance + 40;
            camera.Far = Math.Max(OverheadFar, EnvironmentCameraDistance * 2);
        }
        camera.VOffset = BelowMiddle * camera.Size;
    }

    private void SetFirstPersonBackground(bool show) {
        if (show) previewSky ??= new FirstPersonSky(this);
        previewSky?.Show(show);
        environment.Sky = show ? previewSky!.Background : overheadSky;
        environment.BackgroundMode = show ? Godot.Environment.BGMode.Sky : Godot.Environment.BGMode.Color;
    }

    /// <summary>Whether the models drawn while loading are still in the scene.</summary>
    public bool Warming => warmStage != null;

    private void ShowWarmStage() {
        if (warmStage == null) return;
        warmStage.Position = camera.Position - camera.Basis.Z * WarmStageDepth;
        denView.Warm(camera.GlobalTransform);
        if (--warmFrames > 0) return;
        warmStage.QueueFree(); warmStage = null;
    }

    private float PixelsPerUnit => GetViewport().GetVisibleRect().Size.Y / camera.Size;
    public Vector2 Screen(Vector2 p) => Screen(p, 0);
    public Vector2 Screen(Vector2 p, float height) { SyncCamera(); return camera.UnprojectPosition(To3(p, height)); }

    private static readonly Hit[] WolfHit = [new(.3f, 0, .85f)];

    /// <summary>
    /// The spot in the world a gun's aim dot is on, at a point of the screen or, in first person, at its middle: in the
    /// nearest wolf, worker or other player the line of sight passes through, else on the ground or the water it meets,
    /// else, looking over the horizon, as far off as the player sees.
    /// </summary>
    public Vector3 AimPoint(Vector2 screen) {
        SyncCamera();
        if (FirstPerson) screen = GetViewport().GetVisibleRect().Size / 2;
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        float? cave = World.Me.CaveFloor;
        float nearest = float.MaxValue;
        void Try(Vector2 at, Hit[] body) {
            float floor = cave ?? World.WalkingHeight(at);
            if (RayHits(origin - Vector3.Up * floor, direction, at, body, out float distance) && distance < nearest) nearest = distance;
        }
        if (cave != null) {
            if (World.CaveDens.Hunt is { Stage: CaveDenStage.Standing } hunt) Try(hunt.Wolf, WolfHit);
        } else {
            foreach (var wolf in World.S.Wolves) {
                if (!World.Sees(wolf.Pos)) continue;
                var (tail, nose) = WolfBodies.Body(wolf);
                for (int i = 0; i < 4; i++) Try(tail.Lerp(nose, i / 3f), WolfHit);
            }
            foreach (var worker in World.Workers) if (World.Sees(worker)) Try(worker.Pos, PersonHit);
        }
        foreach (var other in World.Players)
            if (other != World.Me && other.RespawnIn <= 0 && other.CaveFloor.HasValue == cave.HasValue && other.Pos.DistanceTo(World.Player) <= World.Data.SightRadius)
                Try(other.Pos, PersonHit);
        // A little way into the body, so the shot goes through it and not past its edge.
        if (nearest < float.MaxValue) return origin + direction * (nearest + .15f);
        if (direction.Y > -1e-4f) return origin + direction * World.Data.SightRadius;
        float ground = cave ?? World.WalkingHeight(World.Player);
        var spot = origin;
        // The ground is not level everywhere: look for it again at the height found where the sight line came down.
        for (int tries = 0; tries < 3; tries++) {
            spot = origin + direction * ((ground - origin.Y) / direction.Y);
            if (cave != null) break;
            var on = new Vector2(spot.X, spot.Z);
            float there = World.WalkingHeight(on) + World.WaterDepth(on);
            if (Math.Abs(there - ground) < .02f) break;
            ground = there;
        }
        return spot;
    }

    public Vector2 ToWorld(Vector2 screen, float? height = null) {
        TryGroundPoint(screen, out var at, height);
        return at;
    }

    /// <summary>
    /// Where the ray meets the ground: the valley's, or the cave floor the player stands on while they are shown underground,
    /// unless a height is given.
    /// Aiming up still gives tools a direction to swing, but no ground to click.
    /// </summary>
    public bool TryGroundPoint(Vector2 screen, out Vector2 at, float? height = null, bool raisedSand = false, bool tunnelPlan = false) {
        SyncCamera();
        if (tunnelPlan && PointsAtTunnelOutline(screen)) { at = TunnelProject.Marker; return true; }
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        if (raisedSand && sandIsland.Visible && SandIslandView.RaySurface(origin, direction, out at)) return true;
        return GroundPoint(origin, direction, height ?? (belowShown ? World.Caves.Floor : 0), out at);
    }

    private bool PointsAtTunnelOutline(Vector2 screen) {
        if (!tunnelOutline.Visible) return false;
        const float cursorReach = 8;
        for (int i = 1; i < tunnelOutlineTrace.Length; i++) {
            var from = tunnelOutlineTrace[i - 1]; var to = tunnelOutlineTrace[i];
            if (camera.IsPositionBehind(from) || camera.IsPositionBehind(to)) continue;
            var start = camera.UnprojectPosition(from); var end = camera.UnprojectPosition(to);
            if (Geometry2D.GetClosestPointToSegment(screen, start, end).DistanceSquaredTo(screen) <= cursorReach * cursorReach) return true;
        }
        return false;
    }

    private bool GroundPoint(Vector3 origin, Vector3 direction, float height, out Vector2 at) {
        if (Math.Abs(direction.Y) >= 1e-5f) {
            float distance = (height - origin.Y) / direction.Y;
            var hit = origin + direction * distance;
            at = new Vector2(hit.X, hit.Z);
            if (!FirstPerson || distance > 0 && (belowShown ? World.Player.DistanceTo(at) <= World.Data.SightRadius : World.Sees(at))) return true;
        }
        at = FirstPerson ? World.Player + new Vector2(direction.X, direction.Z).Normalized() * World.Data.SightRadius : World.Player;
        return !FirstPerson;
    }

    private Hit[] HitsOf(Thing t) => props.TryGetValue(t.Id, out var prop) && prop.Kind == t.Kind ? prop.Hits : WorldModels.Hits(t);

    private static bool RayCylinder(Vector3 origin, Vector3 direction, Vector2 center, Hit hit, out float distance) {
        distance = float.MaxValue;
        float r2 = hit.Radius * hit.Radius;
        if (Math.Abs(direction.Y) > 1e-5f) {
            float face = direction.Y < 0 ? hit.Top : hit.Bottom;
            float cap = (face - origin.Y) / direction.Y;
            var p = origin + direction * cap;
            if (cap > 0 && (p.X - center.X) * (p.X - center.X) + (p.Z - center.Y) * (p.Z - center.Y) <= r2) distance = cap;
        }
        float ox = origin.X - center.X, oz = origin.Z - center.Y;
        float a = direction.X * direction.X + direction.Z * direction.Z, b = 2 * (ox * direction.X + oz * direction.Z), c = ox * ox + oz * oz - r2;
        float disc = b * b - 4 * a * c;
        if (a > 1e-8f && disc >= 0) {
            float side = (-b - MathF.Sqrt(disc)) / (2 * a), y = origin.Y + direction.Y * side;
            if (side > 0 && y >= hit.Bottom && y <= hit.Top && side < distance) distance = side;
        }
        return distance < float.MaxValue;
    }

    private static bool RayHits(Vector3 origin, Vector3 direction, Vector2 at, ReadOnlySpan<Hit> hits, out float distance) {
        distance = float.MaxValue;
        foreach (var hit in hits)
            if (RayCylinder(origin, direction, at, hit, out float d)) distance = Math.Min(distance, d);
        return distance < float.MaxValue;
    }

    private bool RayPier(Vector3 origin, Vector3 direction, Thing pier, out float distance) {
        var into = new Basis(Vector3.Up, pier.Rotation);
        origin = into * (origin - To3(pier.Pos));
        direction = into * direction;
        distance = float.MaxValue;
        if (pier.PierStage != PierStage.Open) {
            RayBox(origin, direction, PierProp.PlanPick, out distance);
            if (pier.PierStage != PierStage.Supplied || PropOf(pier.Id) is not PierProp { ShowsDeck: true } model)
                return distance < float.MaxValue;
            if (model.ShowsShed && RayBox(origin, direction, PierProp.ShedPick, out float shed))
                distance = Math.Min(distance, shed);
        } else RayBox(origin, direction, PierProp.ShedPick, out distance);
        foreach (var deck in PierProp.DeckPicks)
            if (RayBox(origin, direction, deck, out float hit)) distance = Math.Min(distance, hit);
        return distance < float.MaxValue;
    }

    private static bool RayBoat(Vector3 origin, Vector3 direction, BoatProp boat, out float distance) {
        var into = boat.Hull.GlobalTransform.AffineInverse();
        return RayBox(into * origin, into.Basis * direction, BoatProp.PickBox, out distance);
    }

    private static bool RayMangroveCut(Vector3 origin, Vector3 direction, MeshInstance3D roots, out float distance) {
        var into = roots.GlobalTransform.AffineInverse();
        var cut = new Hit(MangroveShape.Foot.Radius, MangroveShape.CutHeight, MangroveShape.CutHeight);
        return RayCylinder(into * origin, into.Basis * direction, Vector2.Zero, cut, out distance);
    }

    private static bool RayBlockage(Vector3 origin, Vector3 direction, CaveBlockageProp blockage, out float distance) {
        var into = blockage.Body.GlobalTransform.AffineInverse();
        return RayBox(into * origin, into.Basis * direction, CaveBlockageProp.PickBox, out distance);
    }

    private bool RayFarm(Vector3 origin, Vector3 direction, Thing farm, out float distance) {
        origin -= To3(farm.Pos);
        RayBox(origin, direction, Farms.HalfSize, .16f, out distance);
        float height = World.Farms.CropLook(farm) switch { 2 => .23f, 3 => .62f, 4 => .95f, _ => 0 };
        if (height > 0 && RayBox(origin, direction, 2.6f, height, out float crop)) distance = Math.Min(distance, crop);
        return distance < float.MaxValue;
    }

    /// <summary>Picks the moving hardware with three pixels of clearance around narrow rods and pins.</summary>
    private bool RayPump(Vector3 origin, Vector3 direction, Thing pump, WaterPumpShape model, out float distance) {
        distance = float.MaxValue;
        // A pump and its fully extended lever fit inside this cylinder at every turn and stroke.
        if (!RayCylinder(origin, direction, pump.Pos, new Hit(2.5f, -.3f, 2.1f), out _)) return false;
        float ppu = PixelsPerUnit;
        if (FirstPerson) {
            float halfDepth = Mathf.Tan(Mathf.DegToRad(camera.Fov / 2)) * Mathf.Max(camera.Near, origin.DistanceTo(To3(pump.Pos)));
            ppu = GetViewport().GetVisibleRect().Size.Y / (2 * halfDepth);
        }
        float clearance = 3 / ppu;
        foreach (var (part, bounds) in model.Picking) {
            var into = part.GlobalTransform.AffineInverse();
            if (RayBox(into * origin, into.Basis * direction, bounds.Grow(clearance), out float hit))
                distance = Math.Min(distance, hit);
        }
        return distance < float.MaxValue;
    }

    private static bool RayBox(Vector3 origin, Vector3 direction, float half, float height, out float distance) =>
        RayBox(origin, direction, new Aabb(new Vector3(-half, 0, -half), new Vector3(2 * half, height, 2 * half)), out distance);

    /// <summary>Finds the point where a ray enters a box in its own frame.</summary>
    internal static bool RayBox(Vector3 origin, Vector3 direction, Aabb bounds, out float distance) {
        var low = bounds.Position; var high = bounds.End;
        float enter = 0, exit = float.MaxValue;
        bool hit = Clip(origin.X, direction.X, low.X, high.X, ref enter, ref exit) &&
            Clip(origin.Z, direction.Z, low.Z, high.Z, ref enter, ref exit) &&
            Clip(origin.Y, direction.Y, low.Y, high.Y, ref enter, ref exit);
        distance = hit ? enter : float.MaxValue;
        return hit;

        static bool Clip(float start, float step, float low, float high, ref float enter, ref float exit) {
            if (Math.Abs(step) < 1e-5f) return start >= low && start <= high;
            float a = (low - start) / step, b = (high - start) / step;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
            return enter <= exit;
        }
    }

    /// <summary>The laid pipe under the cursor in explored ground.</summary>
    public Vector2I? PickPipe(Vector2 screen) {
        SyncCamera();
        return pipeLayer.Pick(World.SteelPipes, camera.ProjectRayOrigin(screen), camera.ProjectRayNormal(screen));
    }

    private readonly List<Thing> picking = new();
    private const float StumpHeight = 1.3f;
    /// <summary>On a work click the rendered rock face acts as the moving target of the tunnel site.</summary>
    internal Thing? PickTunnelFace(Vector2 screen) {
        if (World.Caves.Underground || World.Tunnel.Site is not { TunnelStage: TunnelStage.UtilityTunnel } site) return null;
        if (!World.Sees(World.Tunnel.DigFace)) return null;
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen);
        var ray = camera.ProjectRayNormal(screen);
        var axis = To3(TunnelTerrain.Inward);
        float across = ray.Dot(axis);
        if (Math.Abs(across) < .0001f) return null;
        var face = To3(World.Tunnel.DigFace);
        float depth = (face - origin).Dot(axis) / across;
        if (depth <= 0) return null;
        var hit = origin + ray * depth - face;
        return hit.Y >= 0 && hit.Y <= TunnelTerrain.NarrowCeiling
            && Math.Abs(hit.Dot(To3(TunnelTerrain.Side))) <= TunnelTerrain.NarrowHalfWidth ? site : null;
    }

    private static readonly Aabb MineFacePick = new(new Vector3(-MinePassage.HalfWidth, 0, -.05f),
        new Vector3(2 * MinePassage.HalfWidth, MinePassage.Ceiling, MineShape.FaceThickness + .05f));

    /// <summary>The rock face under the cursor in an open mine.</summary>
    internal Thing? PickMineFace(Vector2 screen, out float distance) {
        distance = float.MaxValue;
        if (belowShown || tunnelShown) return null;
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        foreach (var mine in World.ThingsOf(ThingKind.Mine)) {
            if (mine.MineStage != MineStage.Open || !FirstPerson && mine.Id != mineCutaway) continue;
            var passage = new MinePassage(mine);
            if (!World.Sees(passage.Face) || FirstPerson && passage.Depth(World.Player) < -2.5f) continue;
            var right = To3(passage.Right);
            var inward = To3(passage.Inward);
            var offset = origin - To3(passage.Face);
            var start = new Vector3(offset.Dot(right), offset.Y, offset.Dot(inward));
            var ray = new Vector3(direction.Dot(right), direction.Y, direction.Dot(inward));
            if (RayBox(start, ray, MineFacePick, out distance)) return mine;
        }
        distance = float.MaxValue;
        return null;
    }

    private bool ShowsMineDeposit(Thing deposit) {
        if (deposit.MineDepositOf == 0 || deposit.MineDepositOf == mineCutaway) return true;
        if (!FirstPerson || World.Mines.DepositPassage(deposit) is not MinePassage passage) return false;
        float depth = passage.Depth(World.Player);
        return depth >= -2.5f && depth < passage.OpenLength && Math.Abs(passage.Across(World.Player)) <= MinePassage.HalfWidth;
    }

    /// <summary>The visible object nearest the camera under the cursor, tested against the models' hit shapes.</summary>
    public Thing? Pick(Vector2 screen) => Pick(screen, out _);

    internal Thing? Pick(Vector2 screen, out float nearest) {
        SyncCamera();
        // One ray for the whole pick: asking the camera again for every thing is most of what a pick costs.
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        Thing? best = null, wideTreeBase = null;
        nearest = float.MaxValue;
        float wideTreeBaseDistance = float.MaxValue;
        if (!belowShown && !tunnelShown && World.Tunnel.Site is Thing site
            && World.Sees(badlandsShown ? TunnelTerrain.BadlandsEnd : TunnelTerrain.ValleyEnd)
            && tunnelView.PickEntrance(origin, direction, badlandsShown, out nearest)) best = site;
        // Hits follow what is drawn, including memories, but only things that still exist can be picked.
        World.CollectKnown(picking);
        bool firstPerson = FirstPerson;
        foreach (var drawn in picking) {
            if (tunnelShown && (drawn.CaveFloor != null || !InTunnelView(drawn.Pos))) continue;
            if (!ShowsMineDeposit(drawn)) continue;
            if (drawn.Remaining <= 0 && drawn.IsResource && drawn.Kind is not (ThingKind.Berries or ThingKind.Tree) || World.Find(drawn.Id) is not Thing t) continue;
            // The first-person view shows the valley, but its pointer works on nearby live objects.
            if (firstPerson && drawn != t) continue;
            // The lake has no raised model. Its shore is picked behind the objects standing there.
            if (t.Kind == ThingKind.Water) continue;
            var hits = HitsOf(drawn);
            // Only the foot of a tree's trunk, its first hit, picks the tree, so a right-click among the crowns of a forest reaches the ground and swings.
            if (t.Kind == ThingKind.Tree) {
                if (hits.Length == 0) continue;
                var trunk = hits[0];
                float growth = TreePlanting.GrowthScale(drawn.TreeStage);
                var trunkAt = t.Pos;
                var trunkOrigin = origin;
                if (PropOf(drawn.Id)?.MangroveRoots is { } roots) {
                    var center = roots.GlobalPosition;
                    trunkAt = new Vector2(center.X, center.Z);
                    trunkOrigin -= Vector3.Up * center.Y;
                }
                // The added reach of a wide trunk is selectable when no ground object is under the pointer.
                var foot = growth > 1 ? trunk with { Radius = trunk.Radius / growth, Top = trunk.Top / growth } : trunk;
                if (RayCylinder(trunkOrigin, direction, trunkAt, TrunkPickHeight(foot, firstPerson), out float s)) {
                    if (s < nearest) { nearest = s; best = t; }
                } else {
                    if (growth > 1 && RayCylinder(trunkOrigin, direction, trunkAt, TrunkPickHeight(trunk, firstPerson), out s) && s < wideTreeBaseDistance)
                        (wideTreeBase, wideTreeBaseDistance) = (t, s);
                    PickMangroveRoots(drawn, t);
                }
                continue;
            }
            bool hit = t.Kind == ThingKind.Farm ? RayFarm(origin, direction, drawn, out float d)
                : t.Kind == ThingKind.Pump && PropOf(drawn.Id) is WaterPumpProp pump
                    ? RayPump(origin, direction, drawn, pump.Pump, out d)
                    : t.Kind == ThingKind.Pier ? RayPier(origin, direction, drawn, out d)
                    : t.Kind == ThingKind.Stump && PropOf(drawn.Id)?.MangroveRoots is { } stumpRoots
                        ? RayMangroveCut(origin, direction, stumpRoots, out d)
                    : PropOf(drawn.Id) is BoatProp boat ? RayBoat(origin, direction, boat, out d)
                    : PropOf(drawn.Id) is CaveBlockageProp blockage ? RayBlockage(origin, direction, blockage, out d)
                    : (t.Kind is ThingKind.Tunnel or ThingKind.TunnelSpot) && PropOf(drawn.Id) is TunnelMarkerProp marker
                        ? marker.Pick(origin, direction, out d)
                        : RayHits(origin - Vector3.Up * RestsAt(t).Y, direction, World.Diary.At(t), hits, out d);
            if (hit && d < nearest) {
                nearest = d;
                best = t;
            } else if (t.Kind == ThingKind.Stump) PickMangroveRoots(drawn, t);
        }
        if (best != null) return World.Caves.PageOn(best) ?? best;
        if (wideTreeBase != null) { nearest = wideTreeBaseDistance; return wideTreeBase; }
        if (GroundPoint(origin, direction, 0, out var point) && Terrain.WaterRing(point) && World.Sees(point)) {
            foreach (var thing in World.ThingsOf(ThingKind.Water)) {
                nearest = origin.DistanceTo(To3(point));
                return thing;
            }
        }
        return null;

        // Roots are selectable when the pointer misses the usual targets. The ground between them stays open.
        void PickMangroveRoots(Thing drawn, Thing live) {
            if (PropOf(drawn.Id)?.MangroveRoots is not { Visible: true } roots) return;
            int variant = WorldModels.TreeLook(drawn.OfTree != 0 ? drawn.OfTree : drawn.Id).Variant;
            if (MangroveShape.PickRoots(variant, roots.GlobalTransform, origin, direction) is not float hit || hit >= wideTreeBaseDistance) return;
            var at = origin + direction * hit;
            if (at.Y >= StandsAt(new Vector2(at.X, at.Z)).Y) (wideTreeBase, wideTreeBaseDistance) = (live, hit);
        }
    }

    private static Hit TrunkPickHeight(Hit trunk, bool firstPerson) =>
        firstPerson ? trunk : trunk with { Top = Math.Min(trunk.Top, StumpHeight) };

    private static readonly Hit[] PersonHit = { new(.38f, 0, 1.75f) };
    public Worker? PickWorker(Vector2 screen, float thingDistance = float.MaxValue) {
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        // Overhead clicks prefer workers. From eye level the object in front takes the click.
        Worker? best = null; float nearest = FirstPerson ? thingDistance : float.MaxValue;
        foreach (var w in World.Workers) {
            if (!World.Sees(w) || tunnelShown && !InTunnelPassage(w.Pos)) continue;
            var feet = WorkerFeet(w);
            if (RayHits(origin - Vector3.Up * feet.Y, direction, new Vector2(feet.X, feet.Z), PersonHit, out float d) && d < nearest) {
                nearest = d; best = w;
            }
        }
        return best;
    }

    /// <summary>How near the pointer's line of sight has to pass the drawn wolf to be on it, in metres: a finger's width of forgiveness.</summary>
    private const float PointerOnWolf = .06f;

    /// <summary>The wolf whose drawn body the pointer is over (<see cref="WolfBodies.GapTo"/>), the nearest to the camera when it is over several.</summary>
    public Wolf? PickWolf(Vector2 screen) {
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        Wolf? best = null; float nearest = float.MaxValue;
        foreach (var wolf in World.Wolves) {
            if (!World.Sees(wolf.Pos)) continue;
            float ground = World.WalkingHeight(wolf.Pos);
            // Along the line of sight where it passes the wolf, a few centimetres at a time.
            float middle = (To3(wolf.Pos, ground + .5f) - origin).Dot(direction);
            for (float along = middle - 1.6f; along <= middle + 1.6f; along += .04f) {
                var point = origin + direction * along;
                if (along >= nearest || WolfBodies.GapTo(wolf, new Vector2(point.X, point.Z), point.Y - ground) > PointerOnWolf) continue;
                nearest = along; best = wolf;
                break;
            }
        }
        return best;
    }

    private Vector3 WorkerFeet(Worker worker) =>
        crew.TryGetValue(worker.Id, out var entry) ? entry.Rig.Root.Position : To3(worker.Pos);

    // The camera is orthogonal, so where a point shows on screen is a straight-line function of where it is in the world.
    // Read once a frame, it places every tree, building and head on screen without asking the camera for each.
    private Vector2 screenOrigin, screenX, screenZ, screenUp, towardCamera;
    private void ReadScreenAxes() {
        screenOrigin = camera.UnprojectPosition(Vector3.Zero);
        screenX = camera.UnprojectPosition(Vector3.Right) - screenOrigin;
        screenZ = camera.UnprojectPosition(Vector3.Back) - screenOrigin;
        screenUp = camera.UnprojectPosition(Vector3.Up) - screenOrigin;
        var back = camera.Basis.Z;
        towardCamera = new Vector2(back.X, back.Z);
    }
    /// <summary>Where a world position shows on screen, by the axes last read.</summary>
    private Vector2 OnScreen(Vector2 at, float height = 0) => screenOrigin + screenX * at.X + screenZ * at.Y + screenUp * height;

    /// <summary>The screen rectangle of one hit cylinder, used to decide when a canopy hides something.</summary>
    private Rect2 ScreenRect(Vector2 at, Hit hit, float ppu) {
        var bottom = OnScreen(at, hit.Bottom); var top = OnScreen(at, hit.Top);
        float half = hit.Radius * ppu;
        return new Rect2(bottom.X - half, top.Y - half * .5f, half * 2, bottom.Y - top.Y + half);
    }

    internal Prop? PropOf(int id) => props.GetValueOrDefault(id);
    /// <summary>How many models of things that left the world are still playing their way out.</summary>
    internal int Departing => leaving.Count;

    internal bool TreeCanopyCoversThing(Thing tree, Thing thing) {
        SyncCamera(); ReadScreenAxes();
        return Covers(tree, thing, PixelsPerUnit);
    }

    private bool Covers(Thing tree, Thing thing, float ppu) {
        // Depth decides which object is in front; projected volumes must then actually overlap.
        if ((tree.Pos - thing.Pos).Dot(towardCamera) <= 0) return false;
        var thingHits = HitsOf(thing);
        Span<Rect2> thingRects = stackalloc Rect2[thingHits.Length];
        for (int i = 0; i < thingHits.Length; i++) thingRects[i] = ScreenRect(thing.Pos, thingHits[i], ppu);
        foreach (var hit in HitsOf(tree)) {
            var rect = ScreenRect(tree.Pos, hit, ppu);
            foreach (var other in thingRects) if (rect.Intersects(other)) return true;
        }
        return false;
    }

    private bool TreeCoversPerson(Thing tree, Vector2 person, float ppu) {
        if ((tree.Pos - person).Dot(towardCamera) <= 0) return false;
        var head = OnScreen(person, 1.2f);
        foreach (var hit in HitsOf(tree)) if (ScreenRect(tree.Pos, hit, ppu).HasPoint(head)) return true;
        return false;
    }

    // ---------- Frame update ----------

    public override void _Process(double delta) {
        // The film moves everything by its own clock.
        if (World == null || filming) return;
        float dt = Paused ? 0 : Math.Min((float)delta, .1f);
        Elapsed += dt;
        combatReactions.Expire(Elapsed);
        for (int i = hitStops.Count - 1; i >= 0; i--) if (Elapsed >= hitStops[i].Until) hitStops.RemoveAt(i);
        SyncCamera();
        ShowWarmStage();
        // The review camera follows its actor to where it moved this frame.
        if (AnimationReview) { UpdateReview(dt); SyncCamera(); UpdateFog(); overlay.QueueRedraw(); return; }
        // A menu holds everyone still, but what a replaced world had goes at once, or the start menu would show it.
        bool moved = dt > 0 || worldReplaced;
        if (moved || EnvironmentReview) {
            RememberCorpseStarts();
            ferries.Sync(World, dt, CoastView.LevelAtTide(World.Beach.Tide), EnvironmentReview, drawsAt ??= DrawsAt);
            UpdateActors(dt);
        }
        ShowCaves(dt);
        SyncThings(dt);
        cokeOvens.Tick(dt, worldReplaced);
        if (World.Me.BoatId != 0 || FirstPerson) SyncCamera();
        if (moved) { SyncWolves(dt); SyncCarts(dt); }
        SyncInsideDoorPOV();
        playerRig.Lanterns?.FollowHand(playerRig, player);
        caves.Bounce(playerRig);
        foreach (var other in others.Values) other.Rig.Lanterns?.FollowHand(other.Rig, other.State);
        if (worldReplaced) blasts.Reset(World);
        blasts.Update(World, dt);
        shotguns.Update(dt);
        dens.Update(World);
        worldReplaced = false;
        UpdateCounterHits(dt);
        UpdateEffects(dt);
        UpdateMarkers();
        coast.Update(World.Beach, World.GravelPaths, terrainView);
        if (Layer == Layer.Underground) {
            surfacePeople.Clear();
            AddFooting(playerRig);
            foreach (var entry in crew.Values) AddFooting(entry.Rig);
            foreach (var other in others.Values) AddFooting(other.Rig);
        }
        pipeLayer.Update(World, known, surfacePeople, camera, Layer == Layer.Underground, PipePreviewTile,
            PlacingRotation, PlacingPipeShape, removalMark.Shown.Pipe);
        // The sun and the light move every frame by the window's own clock, which each server update corrects.
        UpdateLighting(LitAt ?? Clocked(dayClock, World.Time, true, dt));
        UpdateLook(dt);
        bool mountainCutaway = !OverheadCamera.AtStartingAngle && !FirstPerson && !belowShown && !badlandsShown;
        terrainView.SetOverheadMountainCutaway(mountainCutaway);
        UpdateFog();
        overlay.QueueRedraw();
    }

    /// <summary>
    /// The hammer model for a hammering action: the grade in hand, carried or slotted in the worked station, and steel
    /// for someone with none.
    /// </summary>
    private static string? Grade(string? tool, string? held, Inventory? carried) =>
        tool != "hammer" ? tool
        : held is "wood_hammer" or "steel_hammer" ? held
        : carried != null && carried["wood_hammer"] > 0 && carried["steel_hammer"] == 0 ? "wood_hammer" : "steel_hammer";

    private static string? HeldTool(string? selected, Inventory backpack) =>
        selected != null && backpack[selected] > 0 &&
        (selected is "steel_axe" or "steel_pick" or "bug_net" || WeaponSwing.ForItem(selected)?.CarriesUpright == true)
            ? selected : null;

    private void AddFooting(ActorRig rig) {
        if (rig.Root.Visible) surfacePeople.Add(rig.Root.GlobalPosition);
    }

    private void PosePier(PierProp model, Thing pier, float dt, bool live) {
        float share = Math.Clamp(Clocked(model.Building, pier.Progress, live, dt) / World.Piers.StageSeconds, 0, 1);
        float seaLevel = CoastView.LevelAtTide(World.Beach.Tide);
        float progress = Math.Clamp(Clocked(model.BoatWork, pier.BoatProgress, live, dt), 0, 1);
        model.Sync(pier, World.Data, live, share, progress, seaLevel);
        int builder = pier.BoatBuilder;
        if (!live || pier.BoatBerth == 0 || builder == 0) return;
        ActorRig? rig = builder > 0 ? RigOf(builder) : crew.TryGetValue(-builder, out var worker) ? worker.Rig : null;
        if (rig == null || !rig.Root.Visible) return;
        PierWorkView.Show(model, pier, rig, progress, seaLevel);
    }

    private void PoseBoat(BoatProp model, Thing boat, float dt) {
        PlayerState? rower = null, passenger = null;
        float time = World.Remote ? model.CrewClock.Follow(World.Time, World.Time, dt) : World.Time;
        foreach (var player in World.Players) {
            if (player.BoatId != boat.Id) continue;
            if (player.BoatSeat == 0) rower = player; else passenger = player;
        }
        float oarsOut = rower == null ? 0 : rower.BoatStep == BoatStep.None ||
            rower.BoatStep == BoatStep.Leaving && passenger?.BoatStep == BoatStep.None ? 1 :
            Mathf.SmoothStep(.72f, .99f, Boats.SeatShare(rower, time));
        bool occupied = rower != null || passenger != null;
        model.Sync(World.Boats, boat, dt, World.Time, World.Remote, occupied, oarsOut, CoastView.LevelAtTide(World.Beach.Tide), EnvironmentReview);
        if (!occupied) return;
        foreach (var player in World.Players) {
            if (player.BoatId != boat.Id || RigOf(player.Id) is not ActorRig rig || !rig.Root.Visible) continue;
            float floor = player.BoatStep == BoatStep.None ? 0 : World.Piers.Height(player.BoatShore) ?? -Terrain.BedDepth(player.BoatShore);
            float atOars = player.BoatSeat == 0 ? 1 : player.BoatStep == BoatStep.None ? Boats.HandoffShare(rower, time) : player.BoatHandoff;
            model.Hull.ShowRider(rig, atOars, player, time, floor);
        }
    }

    private void UpdateActors(float dt) {
        localWindup.Step(World, dt);
        pumping.Clear(); pumpOperators.Clear(); glassBellows.Clear(); leverPressers.Clear(); grinding.Clear(); swung.Clear(); cuttingStoneBricks.Clear(); openBungs.Clear();
        blowing.Clear();
        foreach (var forge in World.ThingsOf(ThingKind.Reinforced))
            if (forge.GlassBlower != 0) blowing[forge.GlassBlower] = forge;
        if (ShirtOf(World.Me) != playerShirt) {
            playerShirt = ShirtOf(World.Me); playerRig.Root.QueueFree(); shotguns.Forget(World.Me.Id);
            playerRig = MakePlayerRig(playerShirt, true);
        }
        bool moving = World.Me.SurfaceCrossing.LandingMovement ?? (World.Player.DistanceSquaredTo(player.Position) > .000001f);
        ActorAction action = ActorAnimation.PlayerAction(GatheringTarget?.Kind, Gathering, moving, World.S.Backpack, World.Me.Sprinting, World.CraftRate > 0 ? HandRecipe(World.Me) : null, Fitting(GatheringTarget));
        Thing? subject = Gathering ? GatheringTarget : null;
        Vector2 target = GatherFacing(subject, World.Player);
        // Under a low ceiling nobody jogs.
        if (World.Caves.Low && action is ActorAction.Jog or ActorAction.Run) action = ActorAction.Walk;
        player.Wade(WadingAt(World.Me), dt);
        action = ActorAnimation.InWater(action, player.Wading);
        if (pulseRemaining > 0 && (!moving || ActorAnimation.SwingsOnTheMove(pulseAction))) {
            action = pulseAction; target = pulseTarget;
            subject = ActorAnimation.SwingsOnTheMove(action) ? null : ThingAt(target);
        } else if (ShowsKindling(World.Me, moving)) {
            action = ActorAction.Kindle; target = World.Player; subject = null;
        }
        Thing? worked = action == ActorAction.Idle ? StationToHammer(World.Me) : null;
        if (worked != null) { action = ActorAnimation.StationAction(worked, World.Data); target = worked.Pos; subject = worked; }
        action = ActorAnimation.InStep(action, World.Me.Step, World.Me.Sprinting);
        if (blowing.TryGetValue(World.Me.Id, out var glass)) {
            action = ActorAction.Glassblow; target = glass.Pos; subject = glass;
        }
        if (!moving && PourPoint(World.Me) is Vector2 pour) { action = ActorAction.PourWater; target = pour; subject = null; }
        if (World.Mauled) {
            bool fallsBack = FallsBack(World.Me.Id);
            mauledFrom = PinningWolf(World.Me.Id)?.Pos ?? (downedFor == 0 ? World.Player + Vector2.Down : mauledFrom);
            // Facing the wolf, the player goes over backwards with it on top; one yanked out of a doorway falls back still facing the door.
            action = World.Dead ? ActorAction.Devoured : downedFor < ActorAnimation.FallBackSeconds ? ActorAction.FallBack : ActorAction.Mauled;
            // It falls the way the game has it go over, which the wolves on it are placed by.
            target = World.Me.DownedToward != Vector2.Zero ? World.Player + World.Me.DownedToward
                : fallsBack ? World.Player - World.Doorways.OutOfDoorAt(World.Me.DoorCabin) : mauledFrom; subject = null;
            downedFor += dt;
        } else downedFor = 0;
        if (World.Me.PierShed != 0 || World.Me.BoatId != 0) {
            action = World.Piers.WalkingOut(World.Me) ? ActorAction.Walk : ActorAction.Idle;
            subject = null;
        }
        var at = World.Player;
        var door = doorways.AtDoor(World.Me, player);
        if (door is DoorShown shown) {
            at = shown.At; target = shown.Facing; action = shown.Action; subject = null;
            if (ActorAnimation.SwingsOnTheMove(pulseAction)) pulseRemaining = 0;
        }
        action = WorkPose(action, subject);
        bool aims = AimsShotgun(World.Me, action, player, door != null);
        if (aims) { action = ActorAction.Aim; target = at + Vector2.FromAngle(World.Me.Aim); subject = null; }
        bool stopped = HitStopped(World.Player);
        // By a blow that has just landed the body holds its pose, drawn where the game has it.
        player.Update(at, action, target, stopped ? 0 : dt, aims || (door?.Backing ?? false),
            ActorAnimation.SwingsOnTheMove(action) ? target : null, playedTime: KindlingTime(action, World.Me));
        if (FirstPerson && door == null &&
            action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Brake or ActorAction.Halt or ActorAction.Kindle or ActorAction.Aim) {
            // In first person the body faces the view, including while walking sideways or backward.
            player.Yaw = ActorAnimation.Yaw(FirstPersonForward, player.Yaw);
            player.Turning.Hold(player.Yaw);
        }
        player.Mark = Mark(subject, player, action);
        pulseRemaining = Math.Max(0, pulseRemaining - dt);
        string? tool = ActorAnimation.Tool(action) ?? (Carries(player) ? HeldTool(SelectedTool, World.S.Backpack) : null);
        PosePlayer(playerRig, player, World.Me, ref playerArmPull, downedFor, Grade(tool, StationHammer(tool, worked, World.Me) ?? SelectedTool, World.S.Backpack), door, playerSleep, playerGait, dt);
        if (player.Action == ActorAction.PourWater) ShowPour(playerRig, player, World.Me);
        if (SwingsSlottedHammer(tool, worked, World.Me)) swung.Add(worked!.Id);
        playerRig.Root.Visible = !ReviewPlayerHidden && (!World.Dead || World.Mauled) && World.Sheltered == 0;
        if (FootLanded(player, playerGait)) Sounds?.Play(Footsteps.Sound(World, World.Player));
        Torch(playerRig, player, World.Me, null);
        FuseSparks(player, pulseTarget, null);
        Work(player, subject, playerRig, CombatantKind.Player, World.Me.Id);
        Groan(World.Me, null);
        UpdateOthers(dt);
        foreach (var worker in World.Workers) {
            if (!crew.TryGetValue(worker.Id, out var entry)) {
                var rig = new ActorRig(ActorSkin.Worker);
                entry = (rig, new ActorState { Position = worker.Pos }, new LocalClock(.25f), new TunnelCrewView(rig));
                CaveMouthLight.Receive(rig.Root);
                scene.AddChild(entry.Rig.Root); crew.Add(worker.Id, entry);
            }
            var state = entry.State;
            if (worldReplaced) { state.Surface = default; entry.Tunnel.Reset(); }
            // Someone standing on a ferry's deck is carried along without taking a step.
            var deck = ferries.Stand(World, worker, out float hop);
            bool aboard = worker.Passage == Passage.Aboard;
            bool walking = !aboard && worker.Pos.DistanceSquaredTo(state.Position) > .000001f;
            var assignment = World.Find(worker.Assignment);
            var work = hop >= 0 ? ActorAction.Hop : ActorAnimation.WorkerAction(worker, assignment, walking, World.Data);
            if (deck != null) state.Surface = default;
            if (hop < 0 && hopping.Remove(worker.Id) && worker.Passage == Passage.GettingOff) SplashAt(worker.Pos);
            if (hop >= 0) hopping.Add(worker.Id);
            if (blowing.TryGetValue(-worker.Id, out var glassForge)) {
                work = ActorAction.Glassblow; assignment = glassForge;
            }
            if (work is ActorAction.Hammer or ActorAction.Pack or ActorAction.Grind or ActorAction.TwistRope && assignment?.Processing != true && assignment?.Kind is not (ThingKind.Mine or ThingKind.Pier or ThingKind.Tunnel)) work = ActorAction.Idle;
            var campfire = work is ActorAction.Sit or ActorAction.Perch ? CampfireMusicView.At(World, Sounds, worker) : default;
            // A protester turns the sign toward the camera.
            var facing = work == ActorAction.Protest ? worker.Pos + (FirstPerson ? Vector2.One : OverheadCamera.RotateGround(Vector2.One))
                : work is ActorAction.Sit or ActorAction.Perch ? worker.Pos + Vector2.FromAngle(worker.LunchHeading) : work == ActorAction.Pack && assignment?.Kind == ThingKind.Packer ? worker.Pos + Vector2.Down.Rotated(assignment.Rotation)
                : assignment is { Kind: ThingKind.Mine } mine ? Mines.Facing(mine, worker.Pos) : assignment?.Pos ?? worker.Pos;
            bool atRubble = assignment?.Kind == ThingKind.Tunnel && worker.TunnelPile != 0 &&
                worker.WorkState is WorkerWorkState.TunnelShoveling or WorkerWorkState.TunnelStepping or WorkerWorkState.TunnelPicking;
            if (atRubble && worker.WorkState == WorkerWorkState.TunnelPicking)
                facing = World.Tunnel.RubblePile(assignment!, worker.TunnelPile);
            else if (assignment is { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.BuildLining } && work == ActorAction.Hammer) {
                var brick = TunnelProject.LiningStrike(worker.Pos);
                facing = new Vector2(brick.X, brick.Z);
            } else if (assignment is { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.BuildLining } && work == ActorAction.Walk)
                facing = worker.Pos;
            else if (atRubble || assignment?.Kind == ThingKind.Tunnel && work is ActorAction.Mine or ActorAction.SteelMine or ActorAction.Dig)
                facing = worker.Pos + TunnelTerrain.Inward;
            else if (worker.TunnelStone && work == ActorAction.Carry) facing = worker.Pos;
            if (assignment is { Kind: ThingKind.Pier, PierStage: not PierStage.Open }) facing = PierSite.ConstructionTarget(assignment);
            // A passenger looks the way the ferry's bow points: at the landing.
            if (aboard && World.Ferries.Find(worker.Ferry) is FerryState ridden) facing = worker.Pos + World.Ferries.PoseOf(ridden).Bow;
            bool sameAction = state.Action == work;
            bool pickingTunnel = work == ActorAction.SteelMine && assignment?.Kind == ThingKind.Tunnel;
            state.Wade(deck == null ? Wading.Share(World.WaterDepth(worker.Pos)) : 0, dt);
            state.Update(worker.Pos, work, facing, dt, backing: aboard || atRubble, swingAim: pickingTunnel ? TunnelTerrain.Inward : null,
                eating: campfire.Eating, playedTime: hop >= 0 ? hop * Ferries.HopSeconds : null);
            if (pickingTunnel || assignment?.Kind == ThingKind.Tunnel && work == ActorAction.Hammer) {
                float swing = Clocked(entry.WorkClock, worker.TunnelWorkClock, sameAction, dt);
                state.Time = Math.Clamp(swing, 0, ActorAnimation.Duration(work));
            }
            state.Mark = Mark(assignment, state, work);
            bool waterTool = BarrelHaul.Vessel(worker.Tool);
            var toolUnit = waterTool ? worker.ToolSlot.Object(worker.Tool) : null;
            string? vessel = waterTool ? Vessels.LookOf(World.Data, worker.Tool, toolUnit) : null;
            bool filled = waterTool && Vessels.LitersIn(toolUnit) > 0;
            var waterTarget = worker.WaterAction is WorkerWaterAction.None or WorkerWaterAction.WalkFarm ? null : World.Find(worker.WaterTarget);
            var reaction = combatReactions.At(CombatantKind.Worker, worker.Id, Elapsed);
            if (atRubble) {
                entry.Tunnel.ShowWork(World, worker, assignment!, state, dt, Sounds);
                state.Surface = default;
            } else if (waterTarget != null && vessel != null && waterTool) {
                var point = waterTarget.Kind switch {
                    ThingKind.Barrel when worker.WaterAction == WorkerWaterAction.Fill => To3(waterTarget.Pos) + VesselShape.BarrelSpout.Rotated(Vector3.Up, -waterTarget.Rotation),
                    ThingKind.Barrel => To3(waterTarget.Pos) + VesselShape.BarrelFillOpening.Rotated(Vector3.Up, -waterTarget.Rotation),
                    ThingKind.Farm => To3(BarrelHaul.FarmPourPoint(waterTarget, worker.FarmWaterStop)) + Vector3.Up * .03f,
                    ThingKind.Water => To3(Terrain.WaterPoint(worker.Pos) - (worker.Pos - Terrain.Lake).Normalized() * .45f),
                    _ => To3(waterTarget.Pos)
                };
                float progress = Math.Clamp(Clocked(entry.WorkClock, worker.WaterProgress, sameAction, dt), 0, 1);
                bool watering = waterTarget.Kind == ThingKind.Farm;
                state.Surface = default;
                WorkerWaterView.Show(entry.Rig, worker.Pos, point, worker.WaterAction, waterTarget.Kind == ThingKind.Hut, progress, vessel, filled,
                    ground: watering, facing: watering ? state.Yaw : null, rotation: waterTarget.Rotation, reaction: reaction);
                if (waterTarget.Kind == ThingKind.Barrel && worker.WaterAction == WorkerWaterAction.Pour) {
                    float opening = Mathf.SmoothStep(0, .28f, progress) * (1 - Mathf.SmoothStep(.73f, 1, progress));
                    openBungs[waterTarget.Id] = Math.Max(openBungs.GetValueOrDefault(waterTarget.Id), opening);
                }
            } else {
                // A worker works a station with the hammer slotted there, never one of their own, so that is the one they swing.
                string? slotted = ActorAnimation.Tool(work) == "hammer" && assignment?.Tools != null ? World.BenchTool(assignment, "hammer") : null;
                if (work == ActorAction.Carry && worker.Bag.First() is string load && Water.IsBottle(load)) {
                    var loadUnit = worker.Bag.Object(load);
                    vessel = Vessels.LookOf(World.Data, load, loadUnit);
                    filled = Vessels.LitersIn(loadUnit) > 0;
                }
                var held = assignment?.Kind == ThingKind.Tunnel && worker.WorkState == WorkerWorkState.TunnelStepping
                    ? worker.Tool : ActorAnimation.Tool(work);
                Pose(entry.Rig, state, Grade(held, slotted ?? worker.Tool, assignment?.Tools),
                    surface: deck == null ? World : null, dt: dt, barrel: work == ActorAction.Carry && Barrel.In(worker.Bag) != null,
                    vessel: work is ActorAction.Idle or ActorAction.Walk or ActorAction.Carry ? vessel : null, filled: filled,
                    motion: World.Remote ? null : worker.SurfaceCrossing, report: World.ReportedCrossings.GetValueOrDefault(-worker.Id),
                    reaction: work == ActorAction.PumpWater ? default : reaction);
                if (slotted != null) swung.Add(assignment!.Id);
            }
            if (deck is Vector3 onDeck) entry.Rig.Root.Position = onDeck; else if (!atRubble) PlaceSpecialPose(entry.Rig, state);
            if (!atRubble) entry.Tunnel.Carry(worker.TunnelStone && work == ActorAction.Carry && !state.Surface.StowsProps);
            entry.Rig.AnimateCampfireMusic(campfire.Instrument, campfire.Playing, campfire.Nodding, campfire.Beat);
            entry.Rig.Root.Visible = DrawsWorker(worker) && !cokeOvens.Falling(worker.Id);
            entry.Rig.Headlamp?.Light(!World.Ferries.Hides(worker) && (TunnelView.Contains(World, worker.Pos) || World.Mines.PassageAt(worker.Pos) != null));
