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
    internal bool RodInHand;
    public bool Paused;
    private bool worldReplaced;
    private readonly CombatReactions combatReactions = new();
    private readonly List<(CombatImpact Hit, Pose Start)> mineDeaths = new();
    private MineCaveInView? mineCaveIn;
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
    private Node3D geologistTent = null!;
    private Vector2? dressedTent;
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
    /// <summary>The time the view draws at: the game's own, which every motion drawn on a clock reads, or the intro film's.</summary>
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
    private FishNetView fishNets = null!;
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
    private IndustrialCokeFurnaceView cokeFurnaces = null!;
    private BadlandsView badlands = null!;
    private TunnelView tunnelView = null!;
    private TunnelLightView tunnelLight = null!;
    private CaveMouthLight mineLight = null!;
    private bool tunnelShown;
    private MinePassage? mineShown;
    private bool PassageShown => tunnelShown || mineShown.HasValue;
    private bool CoveredView => belowShown || PassageShown;
    private BadlandsWildlifeView badlandsWildlife = null!;
    private ValleyDeerView valleyDeer = null!;
    private BlastView blasts = null!;
    private ShotgunView shotguns = null!;
    private RainView rain = null!;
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
    private BatView bats = null!;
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
    private TimberSupportFittingView playerTimber = null!;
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
    private readonly Dictionary<int, (ActorRig Rig, ActorState State, TunnelCrewView Tunnel, SulfurQuarryCrewView Quarry, TimberSupportFittingView MineSupport)> crew = new();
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
    private MountainStairSegment? stairGhostSegment;
    private Node3D? stairGhostSteps;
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
    internal static readonly StandardMaterial3D Splash = Flat(new Color(.7f, .88f, .95f, .8f));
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
    private static readonly ShaderMaterial CliffPlayerReveal = new() {
        Shader = new Shader { Code = """
            shader_type spatial;
            render_mode unshaded, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled;
            uniform sampler2D scene_depth : hint_depth_texture, filter_nearest;
            void fragment() {
                float depth = texture(scene_depth, SCREEN_UV).r;
                #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
                depth = 2.0 * depth - 1.0;
                #endif
                vec4 seen = INV_PROJECTION_MATRIX * vec4(0.0, 0.0, depth, 1.0);
                // The margin keeps nearer parts of the figure from revealing themselves through its own surface.
                if (seen.z / seen.w - VERTEX.z < 0.9) discard;
                float edge = 1.0 - max(0.0, dot(NORMAL, VIEW));
                ALBEDO = mix(vec3(0.60, 0.48, 0.29), vec3(0.97, 0.86, 0.65), edge);
                ALPHA = 0.87;
            }
            """ },
        RenderPriority = (int)Material.RenderPriorityMax,
    };
    private ActorRig? cliffRevealedPlayer;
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
    internal Vector3 RestsAt(Thing t) {
        if (t.CaveFloor is float floor) return To3(t.Pos, floor);
        if (t.Kind == ThingKind.MountainStairs) return To3(t.Pos, t.MountainStairBaseHeight);
        if (t.Kind == ThingKind.HumanCorpse) return To3(t.Pos, World.WalkingHeight(t.Pos));
        if (t.IsPage || t.Roams || t.Kind is ThingKind.Pump or ThingKind.Pier or ThingKind.Boat or ThingKind.Tunnel or ThingKind.TunnelSpot or ThingKind.TunnelFuse)
            return To3(t.Pos);
        if (World.Tunnel.Stands(t.Pos)) return To3(t.Pos, TunnelTerrain.Floor);
        if (World.LakeIce.Covered(t.Pos)) return To3(t.Pos, LakeIce.Level);
        return MountainFloor(t.Pos) is float height ? To3(t.Pos, height) : StandsAt(t.Pos);
    }

    private float? MountainFloor(Vector2 at) => VolcanoCrater.FloorAt(at).HasValue
        ? World.WalkingHeight(at) : World.MountainStairs.FloorAt(at, out _);

    // Some actions put down the whole rig themselves, including pouring water.
    private void PlaceSpecialPose(ActorRig rig, ActorState state) {
        if (state.Surface.Ready) return;
        var p = rig.Root.Position;
        var at = new Vector2(p.X, p.Z);
        if (World.LakeIce.Covered(at))
            rig.Root.Position = p with { Y = p.Y - StandsAt(at).Y + LakeIce.Level };
        else if (World.WalkingSurfaces.HeightAt(at, out _) is float height)
            rig.Root.Position = p with { Y = p.Y - StandsAt(at).Y + height };
    }

    public override void _Ready() {
        World.Replaced += () => {
            combatReactions.Clear(); localWindup.Clear(); corpseStarts.Clear(); mineDeaths.Clear();
            logSplitting.Clear();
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
        cokeFurnaces = new IndustrialCokeFurnaceView(this);
        WorkerSafetyIncidentShown += cokeFurnaces.Incident;
        WorkerSafetyIncidentShown += ShowMineCaveIn;
        people = new Node3D(); AddChild(people);
        marks = new Node3D(); AddChild(marks);
        caves = new CaveView(); AddChild(caves);
        bats = new BatView(this);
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
        BatView.Warm(warmStage);
        valleyGround = new Node3D(); scene.AddChild(valleyGround);
        BuildGround(valleyGround, warmStage);
        valleyDeer = new ValleyDeerView(valleyGround);
        World.Replaced += valleyDeer.Reset;
        badlands = new BadlandsView { Visible = false }; scene.AddChild(badlands);
        badlandsWildlife = new BadlandsWildlifeView(badlands);
        tunnelView = new TunnelView(World.Tunnel) { Visible = false }; scene.AddChild(tunnelView);
        CaveMouthLight.Receive(tunnelView);
        tunnelLight = new TunnelLightView(); AddChild(tunnelLight);
        mineLight = new CaveMouthLight(Vector2.Zero, Vector2.Up, MineShape.Daylight(), skyDepth: 0);
        AddChild(mineLight);
        tunnelView.Warm(warmStage);
        TunnelCrewView.Warm(warmStage);
        dens = new DenView(valleyGround, people, terrainView);
        BadlandsView.Warm(warmStage);
        BadlandsWildlifeView.Warm(warmStage);
        ValleyDeerView.Warm(warmStage);
        BuildLook();
        // Effects hang beside the valley's scene, not in it, so a burst shows underground too: only what a player sees makes one.
        BuildEffects(this);
        WarmImpactBlood(warmStage);
        LogSplitMotion.Warm(warmStage);
        blasts = new BlastView(this, this);
        BlastView.Warm(warmStage);
        shotguns = new ShotgunView(this, scene);
        ShotgunView.Warm(warmStage);
        rain = new RainView(scene, warmStage);
        FishingRodView.Warm(warmStage);
        FishNetHandlingView.Warm(warmStage);
        FishNetView.Warm(warmStage);
        fishNets = new FishNetView(this, NetSplash);
        WoundView.Warm(warmStage);
        PileShape.Warm(World.Data);
        DoorCheckView.Warm();
        WorldModels.Warm(warmStage); PileShape.Stage(warmStage, World.Data); LakeDressing.Warm(warmStage);
        warmStage.AddChild(GeologistTent.Make());
        geologistTent = GeologistTent.Make();
        geologistTent.Visible = false;
        scene.AddChild(geologistTent);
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
        if (local) {
            FirstPersonCamera.SetHeadLayer(rig.Head);
            playerTimber = new(rig);
        }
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
        if (mineShown.HasValue && hit is { Fatal: true, Blood: false, Kind: CombatantKind.Worker })
            mineDeaths.Add((hit, crew.TryGetValue(hit.Id, out var worker) ? worker.Rig.ShownPose : new Pose()));
        combatReactions.Hit(hit, Elapsed);
        hitStops.Add((hit.At, Elapsed + World.HitStopSeconds));
        if (hit.BoarCharge) Sounds?.Play("wolf_hit", hit.Id == World.Me.Id ? null : hit.At, pitch: .78f);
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
        if (!World.Caves.Underground && World.Player.DistanceSquaredTo(incident.At) <= World.Data.SightRadius * World.Data.SightRadius)
            WorkerSafetyIncidentShown?.Invoke(incident);
        mineDeaths.Clear();
    }

    private void ShowMineCaveIn(WorkerSafetyIncident incident) {
        if (incident.Kind == ThingKind.Mine && incident.Cue == MineCaveIns.Cue && World.Find(incident.StationId) is Thing mine
            && mineShown is MinePassage passage && IsShownMine(mine)) {
            mineCaveIn?.Clear();
            // The reliable hits precede the incident even when the update removing the workers has already arrived.
            int supports = PropOf(mine.Id)?.Look.MineTimberSupports ?? 0;
            mineCaveIn = new MineCaveInView(this, scene, passage, supports, PropOf(mine.Id)?.Look.MineSteelSupports ?? 0, sawFrom, incident.At, mineDeaths);
        }
    }

    // Made once: passing a plain string converts it to a new StringName on every call.
    private static readonly StringName FogPlayer = "player", FogRadius = "radius", FogMemory = "memory";

    private void UpdateFog() {
        bool visible = !FirstPerson && !CoveredView && !badlandsShown;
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
        public readonly TimberSupportFittingView Timber = new(rig);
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
    internal ActorRig WorkerRig(int id) => mineCaveIn?.RigOf(id) ?? crew[id].Rig;
    public ActorAction WorkerAnimation(int id) => crew.TryGetValue(id, out var entry) ? entry.State.Action : ActorAction.Idle;
    /// <summary>The tool a worker's figure shows in hand, or null for none.</summary>
    public string? WorkerTool(int id) => crew.TryGetValue(id, out var entry) ? entry.Rig.ToolShown : null;

    // ---------- Camera and picking ----------

    /// <summary>How far below the middle of the screen the player stands, as a share of the screen's height.</summary>
    private const float BelowMiddle = .02f;
    private Vector2? outsideShed;
    private float VolcanoOverheadShare => !CoveredView && !badlandsShown && Layer == Layer.Surface && CameraOn == null && !EnvironmentReview
        ? VolcanoCrater.OverheadViewShare(World.Player) : 0;

    private float OverheadPitch() {
        float approach = VolcanoOverheadShare;
        if (approach == 0) return Pitch;
        // Show more of the basin as the player leaves the upper tread and enters the crater.
        float basin = 1 - Mathf.SmoothStep(5.25f, 8.5f, World.Player.DistanceTo(VolcanoCrater.Center));
        var back = OverheadCamera.RotateGround(Terrain.Seaward);
        float facingRock = -VolcanoCrater.TowardValley.Dot(back);
        float climb = Mathf.Lerp(60, 77, Mathf.SmoothStep(0, .8f, facingRock));
        return Mathf.Lerp(Pitch, Mathf.Lerp(climb, 68, basin), approach);
    }

    /// <summary>Keeps the camera on the player; called before any projection so input sees the current frame.</summary>
    private void SyncCamera() {
        var followed = World.Me.IceFall?.At(World.Player, World.Time) ?? World.Player;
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
                SetFirstPersonBackground(!CoveredView);
                foreach (var prop in props.Values) {
                    if (prop is not TreeProp tree || tree.Fade == 0) continue;
                    tree.Fade = 0; SetFade(tree.SwayParts, 0);
                }
            }
            if (belowShown || World.Me.Shove.HasValue) {
                firstPerson.Frame(camera, playerRig.EyePosition);
                return;
            }
            var at = followed;
            float floor = World.Me.BoatId != 0
                ? CoastView.LevelAtTide(World.Beach.Tide) + LakeAppearance.SeaHeight(at) - LakeAppearance.Level - .58f
                : player.Surface.Ready && World.Me.PierShed == 0 ? player.Surface.Height : World.WalkingHeight(at);
            if (World.Me.BoatStep != BoatStep.None)
                floor = playerRig.Root.GlobalPosition.Y - (BoatShape.FloorTop + BoatShape.Freeboard + .58f) * seated;
            firstPerson.Frame(camera, firstPerson.StandingEye(at, floor));
            return;
        }
        if (mineCaveIn != null && !worldReplaced) followed = mineCaveIn.Follow(followed);
        if (camera.Projection != Camera3D.ProjectionType.Orthogonal) {
            camera.SetOrthogonal(BaseSize, 1, OverheadFar);
            camera.CullMask |= FirstPersonCamera.HeadLayer;
            SetFirstPersonBackground(false);
        }
        camera.Size = (AnimationReview ? (ReviewWolfClip >= 0 ? 3.2f : ReviewClip >= 0 ? 2.6f : WaterReview != null ? 3.4f : 11) / ReviewZoom : BaseSize) / Zoom;
        float pitch = Mathf.DegToRad(AnimationReview ? ReviewPitch : CameraPitch ?? OverheadPitch());
        float across = MathF.Cos(pitch) * Mathf.Sqrt2 / 2;
        float turn = AnimationReview && WaterReview != null ? CameraTurn - ReviewTurn : CameraTurn;
        var back = To3(OverheadCamera.RotateGround(new Vector2(across, across)), MathF.Sin(pitch))
            .Rotated(Vector3.Up, Mathf.DegToRad(turn));
        var target = AnimationReview ? ReviewCenter + To3(reviewActor.Position, WaterReview != null ? reviewActor.Lift : 0)
            : To3(EnvironmentReview ? EnvironmentCenter ?? World.Player : CameraOn ?? followed, ReviewCameraLift + caveCameraFloor);
        if (badlandsShown && !World.Tunnel.Stands(followed)) target.Y += BadlandsTerrain.Height(followed);
        else if (!belowShown && MountainFloor(CameraOn ?? followed) is float mountain) target.Y += mountain;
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
    /// nearest animal, worker or other player the line of sight passes through, else on the ground or the water it meets,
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
        foreach (var wolf in World.S.Wolves) {
            if (!Shotguns.Level(cave, wolf.CaveFloor) || cave == null && !World.Sees(wolf.Pos)) continue;
            var (tail, nose) = WolfBodies.Body(wolf);
            for (int i = 0; i < 4; i++) Try(tail.Lerp(nose, i / 3f), WolfHit);
        }
        if (cave == null && BadlandsTerrain.Contains(World.Player)) {
            foreach (int index in BadlandsWildlife.BoarIndices) {
                var boar = World.BadlandsAnimalAt(index);
                if (boar.Mode == BoarMode.Dead || !World.Sees(boar.Position)) continue;
                for (int section = 0; section < BadlandsBoars.Sections; section++) {
                    var (at, radius, top) = BadlandsBoars.Body(boar, section);
                    float floor = World.WalkingHeight(at);
                    if (RayCylinder(origin - Vector3.Up * floor, direction, at, new Hit(radius, 0, top), out float distance))
                        nearest = Math.Min(nearest, distance);
                }
            }
        }
        if (cave == null) {
            foreach (var worker in World.Workers) if (World.Sees(worker)) Try(worker.Pos, PersonHit);
            if (World.GeologicalSurveys.Outside is Worker geologist && World.Sees(geologist)) Try(geologist.Pos, PersonHit);
            PickDeer(origin, direction, ref nearest, livingOnly: true);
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

    internal int PickFishNet(Vector2 screen) {
        SyncCamera();
        return fishNets.Pick(camera, screen);
    }

    /// <summary>The point under the pointer on lake water, lake ice or the sea at its current tide.</summary>
    internal bool TryFishingPoint(Vector2 screen, out Vector2 at) {
        if (TryGroundPoint(screen, out at, World.LakeIce.Frozen ? LakeIce.Level : Terrain.LakeLevel) && Terrain.InLake(at)) return true;
        return TryGroundPoint(screen, out at, Beach.LevelAtTide(World.Beach.Tide));
    }

    /// <summary>
    /// Where the ray meets the ground: the valley's, the crater floor in overhead play, or the cave floor shown underground,
    /// unless a height is given.
    /// Aiming up still gives tools a direction to swing, but no ground to click.
    /// </summary>
    public bool TryGroundPoint(Vector2 screen, out Vector2 at, float? height = null, bool raisedSand = false, bool tunnelPlan = false, bool mountainStairPlan = false) {
        SyncCamera();
        if (tunnelPlan && PointsAtTunnelOutline(screen)) { at = TunnelProject.Marker; return true; }
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        if (raisedSand && sandIsland.Visible && SandIslandView.RaySurface(origin, direction, out at)) return true;
        if (mountainStairPlan && !belowShown) {
            float nearest = MountainStairSegment.HalfWidth * MountainStairSegment.HalfWidth;
            Vector2? landingAt = null;
            foreach (var site in World.ThingsOf(ThingKind.MountainStairs)) {
                if (site.MountainStairStage != MountainStairStage.Built) continue;
                var segment = MountainStairSegment.Of(site);
                if (World.Player.DistanceSquaredTo(segment.Landing) > 9 || !GroundPoint(origin, direction, segment.LandingHeight, out var onLanding)) continue;
                float off = onLanding.DistanceSquaredTo(segment.Landing);
                if (off < nearest) { nearest = off; landingAt = segment.Landing; }
            }
            if (landingAt is Vector2 landing) { at = landing; return true; }
            if (!GroundPoint(origin, direction, World.WalkingHeight(World.Player), out at)) return false;
            at = at.Round();
            return true;
        }
        if (height == null && PickingCraterFloor && VolcanoCrater.RayFloor(origin, direction, World.SulfurQuarry.Site, out at)) return true;
        return GroundPoint(origin, direction, height ?? (belowShown ? World.Caves.Floor : 0), out at);
    }

    private bool PickingCraterFloor => !belowShown && !FirstPerson && VolcanoCrater.FloorAt(World.Player).HasValue;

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

    private static bool RaySulfur(Vector3 origin, Vector3 direction, SulfurDepositProp deposit, out float distance) {
        var foot = deposit.Root.Position;
        RayHits(origin - Vector3.Up * foot.Y, direction, new Vector2(foot.X, foot.Z), deposit.Hits, out distance);
        foreach (var local in deposit.CrustCenters) {
            var crust = foot + local;
            if (RayCylinder(origin, direction, new Vector2(crust.X, crust.Z), new Hit(.36f, crust.Y - .08f, crust.Y + .14f), out float hit))
                distance = Math.Min(distance, hit);
        }
        return distance < float.MaxValue;
    }

    private bool RayQuarry(Vector3 origin, Vector3 direction, Thing quarry, out float distance) {
        origin -= Vector3.Up * RestsAt(quarry).Y;
        float bottom = SulfurQuarry.Rise(quarry, SulfurQuarry.Pallet);
        var pallet = new Hit(SulfurQuarry.PalletRadius, bottom, bottom + PileShape.PalletTop + (quarry.Output?[SulfurDeposit.Item] > 0 ? .44f : 0));
        RayCylinder(origin, direction, quarry.ToWorld(SulfurQuarry.Pallet), pallet, out distance);
        foreach (var rock in SulfurQuarry.RockCenters) {
            float scale = SulfurQuarryProp.BankScale(Mathf.RadToDeg(Vector2.Up.AngleTo(rock)));
            var bank = new Hit(SulfurQuarry.RockRadius, 0, SulfurQuarryProp.CutHeight * scale);
            if (RayCylinder(origin, direction, quarry.ToWorld(rock), bank, out float hit)) distance = Math.Min(distance, hit);
        }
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
        float height = World.Farms.CropLook(farm) switch { 2 or Farms.CottonShoot => .23f, 3 or Farms.CottonPlant => .62f, Farms.RipeLook or Farms.RipeCotton => .95f, >= Farms.FirstRemainsLook => .4f, _ => 0 };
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
        if (World.Caves.Underground || mineShown.HasValue || World.Tunnel.Site is not { TunnelStage: TunnelStage.UtilityTunnel } site) return null;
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

    /// <summary>The rock face under the cursor in an open mine.</summary>
    internal Thing? PickMineFace(Vector2 screen, out float distance) {
        distance = float.MaxValue;
        if (belowShown || tunnelShown) return null;
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        foreach (var mine in World.ThingsOf(ThingKind.Mine)) {
            if (mine.MineStage != MineStage.Open || !FirstPerson && !IsShownMine(mine)) continue;
            var passage = new MinePassage(mine);
            if (!World.Sees(passage.Face) || FirstPerson && passage.Depth(World.Player) < -2.5f) continue;
            var right = To3(passage.Right);
            var inward = To3(passage.Inward);
            var offset = origin - To3(passage.Face);
            var start = new Vector3(offset.Dot(right), offset.Y, -offset.Dot(inward));
            var ray = new Vector3(direction.Dot(right), direction.Y, -direction.Dot(inward));
            if (RayBox(start, ray, mine.MineRubble > 0 ? MinePassageView.RubbleBounds : MinePassageView.FaceBounds, out distance)) return mine;
        }
        distance = float.MaxValue;
        return null;
    }

    private static readonly Aabb MineEntrancePick = new(new Vector3(-1.65f, -.05f, -.6f), new Vector3(3.3f, 2.3f, 1.4f));

    /// <summary>The visible portal under a Steel beam delivery order.</summary>
    internal Thing? PickMineEntrance(Vector2 screen) {
        if (belowShown || tunnelShown) return null;
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        Thing? nearest = null;
        float distance = float.MaxValue;
        foreach (var mine in World.ThingsOf(ThingKind.Mine)) {
            if (!MineSteelSupports.CanSupply(mine)) continue;
            var passage = new MinePassage(mine);
            if (!World.Sees(passage.Mouth)) continue;
            var right = To3(passage.Right);
            var inward = To3(passage.Inward);
            var offset = origin - To3(passage.Mouth);
            var start = new Vector3(offset.Dot(right), offset.Y, offset.Dot(inward));
            var ray = new Vector3(direction.Dot(right), direction.Y, direction.Dot(inward));
            if (RayBox(start, ray, MineEntrancePick, out float hit) && hit < distance) (nearest, distance) = (mine, hit);
        }
        return nearest;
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
        if (!CoveredView && World.Tunnel.Site is Thing site
            && World.Sees(badlandsShown ? TunnelTerrain.BadlandsEnd : TunnelTerrain.ValleyEnd)
            && tunnelView.PickEntrance(origin, direction, badlandsShown, out nearest)) best = site;
        // Hits follow what is drawn, including memories, but only things that still exist can be picked.
        CollectDrawnThings(picking, everything: false);
        bool firstPerson = FirstPerson;
        foreach (var drawn in picking) {
            if (HiddenInMine(drawn)) continue;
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
                    : drawn is { Kind: ThingKind.MountainStairs, MountainStairStage: MountainStairStage.Built }
                        ? MountainStairProp.PickSteps(drawn, origin, direction, out d)
                    : t.Kind == ThingKind.Pier ? RayPier(origin, direction, drawn, out d)
                    : PropOf(drawn.Id) is WorkshopProp workshop ? workshop.Pick(origin, direction, out d)
                    : t.Kind == ThingKind.Stump && PropOf(drawn.Id)?.MangroveRoots is { } stumpRoots
                        ? RayMangroveCut(origin, direction, stumpRoots, out d)
                    : PropOf(drawn.Id) is SawingStationProp saw ? saw.Pick(origin, direction, out d)
                    : PropOf(drawn.Id) is HeavyCarryProp load ? load.Pick(origin, direction, out d)
                    : PropOf(drawn.Id) is SulfurDepositProp sulfur ? RaySulfur(origin, direction, sulfur, out d)
                    : drawn.Kind == ThingKind.SulfurQuarry ? RayQuarry(origin, direction, drawn, out d)
                    : PropOf(drawn.Id) is FallenTrunkProp fallen ? fallen.Pick(origin, direction, out d)
                    : PropOf(drawn.Id) is LooseProp { PickBounds: Aabb bounds } loose ? RayLoose(origin, direction, loose, bounds, out d)
                    : PropOf(drawn.Id) is TentProp tent ? tent.Pick(origin, direction, out d)
                    : PropOf(drawn.Id) is IndustrialCokeFurnaceProp furnace ? furnace.Pick(origin, direction, out d)
                    : PropOf(drawn.Id) is BoatProp boat ? RayBoat(origin, direction, boat, out d)
                    : PropOf(drawn.Id) is CaveBlockageProp blockage ? RayBlockage(origin, direction, blockage, out d)
                    : (t.Kind is ThingKind.Tunnel or ThingKind.TunnelSpot) && PropOf(drawn.Id) is TunnelMarkerProp marker
                        ? marker.Pick(origin, direction, out d)
                        : RayHits(origin - Vector3.Up * RestsAt(t).Y, direction, PointerAnchor(t), hits, out d);
            // The stump's exposed cut stays selectable where the nearby fallen trunk overlaps it in the camera.
            if (hit && (IsStumpOfTrunk(t, best) || d < nearest && !IsStumpOfTrunk(best, t))) {
                nearest = d;
                best = t;
            } else if (t.Kind == ThingKind.Stump) PickMangroveRoots(drawn, t);
        }
        if (best != null) return World.Caves.PageOn(best) ?? best;
        if (wideTreeBase != null) { nearest = wideTreeBaseDistance; return wideTreeBase; }
        if (!CoveredView && GroundPoint(origin, direction, World.LakeIce.Frozen ? LakeIce.Level : 0, out var point)
            && (Terrain.WaterRing(point) || World.LakeIce.Frozen && Terrain.InLake(point)) && World.Sees(point)) {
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

    private static bool RayLoose(Vector3 origin, Vector3 direction, LooseProp prop, Aabb bounds, out float distance) {
        var into = prop.Body.GlobalTransform.AffineInverse();
        return RayBox(into * origin, into.Basis * direction, bounds, out distance);
    }

    private static bool IsStumpOfTrunk(Thing? stump, Thing? trunk) => stump is { Kind: ThingKind.Stump, OfTree: > 0 }
        && trunk is { Kind: ThingKind.FallenTrunk } && stump.OfTree == trunk.OfTree;

    private static Hit TrunkPickHeight(Hit trunk, bool firstPerson) =>
        firstPerson ? trunk : trunk with { Top = Math.Min(trunk.Top, StumpHeight) };

    private static readonly Hit[] PersonHit = { new(.38f, 0, 1.75f) };
    public Worker? PickWorker(Vector2 screen, float thingDistance = float.MaxValue) {
        SyncCamera();
        float nearest = FirstPerson ? thingDistance : float.MaxValue;
        return PickWorker(camera.ProjectRayOrigin(screen), camera.ProjectRayNormal(screen), ref nearest);
    }

    /// <summary>Overhead clicks prefer workers. From eye level the closest animal, worker or scenery takes the click.</summary>
    internal (Worker? Worker, ValleyDeer? Deer) PickWorkerOrDeer(Vector2 screen, float thingDistance, bool livingOnly = false) =>
        PickWorkerOrDeer(screen, ref thingDistance, livingOnly);

    internal (Worker? Worker, ValleyDeer? Deer) PickWorkerOrDeer(Vector2 screen, ref float thingDistance, bool livingOnly = false) {
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        bool firstPerson = FirstPerson;
        float nearest = firstPerson ? thingDistance : float.MaxValue;
        var worker = PickWorker(origin, direction, ref nearest);
        if (!firstPerson && worker != null) return (worker, null);
        if (!firstPerson) nearest = thingDistance;
        var deer = PickDeer(origin, direction, ref nearest, livingOnly);
        if (deer == null) return (worker, null);
        thingDistance = nearest;
        return (null, deer);
    }

    private Worker? PickWorker(Vector3 origin, Vector3 direction, ref float nearest) {
        Worker? best = null;
        foreach (var w in World.Workers) {
            if (!World.Sees(w) || PassageShown && !InShownPassage(w.Pos)) continue;
            var feet = WorkerFeet(w);
            if (RayHits(origin - Vector3.Up * feet.Y, direction, new Vector2(feet.X, feet.Z), PersonHit, out float d) && d < nearest) {
                nearest = d; best = w;
            }
        }
        return best;
    }

    internal PlayerState? PickCollapsedPlayer(Vector2 screen, float nearest) {
        if (belowShown || tunnelShown || World.Occupied) return null;
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        PlayerState? found = null;
        foreach (var p in World.Players) {
            if (p == World.Me || p.RescueCarrier != 0 || !TemperatureRescue.CanBeLifted(p) ||
                !others.TryGetValue(p.Id, out var entry) || !entry.Rig.Root.Visible) continue;
            var chest = entry.Rig.Chest.GlobalPosition;
            var head = entry.Rig.Head.GlobalPosition;
            Point(chest, .42f, p);
            Point(head, .28f, p);
        }
        return found;

        void Point(Vector3 at, float radius, PlayerState p) {
            float distance = (at - origin).Dot(direction);
            if (distance < 0 || distance >= nearest || (origin + direction * distance).DistanceSquaredTo(at) > radius * radius) return;
            nearest = distance;
            found = p;
        }
    }

    /// <summary>How near the pointer's line of sight has to pass the drawn wolf to be on it, in metres: a finger's width of forgiveness.</summary>
    private const float PointerOnWolf = .06f;

    /// <summary>The wolf whose drawn body the pointer is over (<see cref="WolfBodies.GapTo"/>), the nearest to the camera when it is over several.</summary>
    public Wolf? PickWolf(Vector2 screen, float nearest = float.MaxValue) {
        SyncCamera();
        var origin = camera.ProjectRayOrigin(screen); var direction = camera.ProjectRayNormal(screen);
        Wolf? best = null;
        foreach (var wolf in World.Wolves) {
            if (!Shotguns.Level(World.Me.CaveFloor, wolf.CaveFloor) || wolf.CaveFloor == null && !World.Sees(wolf.Pos)) continue;
            float ground = World.Footing.Of(wolf);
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

    /// <summary>The valley deer under the pointer, when it is closer than the object behind it.</summary>
    internal ValleyDeer? PickDeer(Vector2 screen, float nearest, bool livingOnly = false) {
        SyncCamera();
        return PickDeer(camera.ProjectRayOrigin(screen), camera.ProjectRayNormal(screen), ref nearest, livingOnly);
    }

    private ValleyDeer? PickDeer(Vector3 origin, Vector3 direction, ref float nearest, bool livingOnly) =>
        belowShown || !valleyGround.Visible ? null : valleyDeer.Pick(World, origin, direction, ref nearest, livingOnly);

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
        // Everything drawn on a clock runs on the game's own time. A world that starts again earlier, such as one loaded,
        // ends the hits and holds of the one before.
        if (World.Time < Elapsed) { combatReactions.Clear(); hitStops.Clear(); }
        Elapsed = World.Time;
        combatReactions.Expire(Elapsed);
        for (int i = hitStops.Count - 1; i >= 0; i--) if (Elapsed >= hitStops[i].Until) hitStops.RemoveAt(i);
        SyncCamera();
        ShowWarmStage();
        // The review camera follows its actor to where it moved this frame.
        if (AnimationReview) { UpdateReview(dt); SyncCamera(); UpdateFog(); overlay.QueueRedraw(); return; }
        SyncPassageView();
        if (mineCaveIn != null && (worldReplaced || mineShown?.Cliff != mineCaveIn.Passage.Cliff || mineCaveIn.Advance(dt))) {
            mineCaveIn.Clear();
            mineCaveIn = null;
        }
        // A menu holds everyone still, but what a replaced world had goes at once, or the start menu would show it.
        bool moved = dt > 0 || worldReplaced;
        if (moved || EnvironmentReview) {
            RememberCorpseStarts();
            AdvanceLogSplits(dt);
            ferries.Sync(World, dt, CoastView.LevelAtTide(World.Beach.Tide), EnvironmentReview, drawsAt ??= DrawsAt);
            UpdateActors(dt);
        }
        ShowCaves(dt);
        SyncSeason();
        if (worldReplaced) fishNets.ResetLandings();
        lakeIce.Sync(World);
        SyncThings(dt);
        if (moved) {
            ratBurrowView.Sync(World, scene, dt, worldReplaced, drawsAt ??= DrawsAt);
            owlView.Sync(World, scene, dt, worldReplaced, drawsAt);
            crushedAnimals.Sync(World, scene, drawsAt);
        }
        if (moved) { ShowRescueCarry(dt); ShowHeavyCarryHands(dt); ShowJointSawHands(dt); }
        cokeOvens.Tick(dt, worldReplaced);
        if (World.Me.BoatId != 0 || FirstPerson) SyncCamera();
        rain.Update(belowShown || tunnelShown || Layer != Layer.Surface ? Precipitation.None : World.Weather.Rain,
            To3(player.Position, player.Ground), Elapsed, this);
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
        fishNets.Update(World, Layer == Layer.Surface, EnvironmentReview, coast);
        if (Layer == Layer.Underground || World.SteelPipes.Bursts.Count > 0) {
            surfacePeople.Clear();
            AddFooting(playerRig);
            foreach (var entry in crew.Values) AddFooting(entry.Rig);
            foreach (var other in others.Values) AddFooting(other.Rig);
        }
        pipeLayer.Update(World, known, surfacePeople, camera, Layer == Layer.Underground, !CoveredView && !EnvironmentReview, PipePreviewTile,
            PlacingRotation, PlacingPipeShape, Placing == ThingKind.InsulatedPipe, removalMark.Shown.Pipe);
        // The sun and the light follow the game's own time.
        UpdateLighting(LitAt ?? World.Time);
        lakeFish.Sync(World.FishSchools, World.Time);
        coast.Fish.Sync(World.FishSchools, World.Time);
        bats.Update(World, World.Time, belowShown, tunnelShown || Layer == Layer.Underground);
        UpdateLook(dt);
        bool volcanoPlayerReveal = !FirstPerson && VolcanoOverheadShare > 0;
        bool mountainCutaway = !OverheadCamera.AtStartingAngle && !FirstPerson && !CoveredView && !badlandsShown && !volcanoPlayerReveal;
        terrainView.SetOverheadMountainCutaway(mountainCutaway);
        RevealCliffPlayer(volcanoPlayerReveal ? playerRig : null);
        UpdateFog();
        overlay.QueueRedraw();
    }

    /// <summary>Shows the obscured parts of the player without opening a hole in the cliff.</summary>
    private void RevealCliffPlayer(ActorRig? rig) {
        if (rig == cliffRevealedPlayer) return;
        if (cliffRevealedPlayer is ActorRig old && GodotObject.IsInstanceValid(old.Root)) SetOverride(old.Root, null);
        if (rig != null) SetOverride(rig.Root, CliffPlayerReveal);
        cliffRevealedPlayer = rig;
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
        (selected is "steel_axe" or "steel_pick" or "bug_net" or HandheldSaw.Item || WeaponSwing.ForItem(selected)?.CarriesUpright == true)
            ? selected : null;

    private void AddFooting(ActorRig rig) {
        if (rig.Root.Visible) surfacePeople.Add(rig.Root.GlobalPosition);
    }

    private ActorRig? VisibleRig(int id) {
        var rig = id > 0 ? RigOf(id) : crew.TryGetValue(-id, out var worker) ? worker.Rig : null;
        return rig?.Root.Visible == true ? rig : null;
    }

    private void PosePier(PierProp model, Thing pier, float dt, bool live) {
        float share = Math.Clamp(pier.Progress / World.Piers.StageSeconds, 0, 1);
        float seaLevel = CoastView.LevelAtTide(World.Beach.Tide);
        float progress = Math.Clamp(pier.BoatProgress, 0, 1);
        model.Sync(pier, World.Data, live, share, progress, seaLevel);
        int builder = pier.BoatBuilder;
        if (!live || pier.BoatBerth == 0 || builder == 0) return;
        if (VisibleRig(builder) is { } rig) PierWorkView.Show(model, pier, rig, progress, seaLevel);
    }

    private void PoseBoat(BoatProp model, Thing boat) {
        PlayerState? rower = null, passenger = null;
        float time = World.Time;
        foreach (var player in World.Players) {
            if (player.BoatId != boat.Id) continue;
            if (player.BoatSeat == 0) rower = player; else passenger = player;
        }
        float oarsOut = rower == null ? 0 : rower.BoatStep == BoatStep.None ||
            rower.BoatStep == BoatStep.Leaving && passenger?.BoatStep == BoatStep.None ? 1 :
            Mathf.SmoothStep(.72f, .99f, Boats.SeatShare(rower, time));
        var rowerHandling = rower == null ? null : World.FishNets.Handling(rower);
        bool rowerFishing = rowerHandling == null && rower is { BoatStep: BoatStep.None } && boat.Boat is { Thrust: 0, Helm: 0 }
            && FishingRodView.HoldsRod(rower, rower == World.Me ? SelectedTool : rower.Selected);
        float rowerHandsFree = rowerHandling is { } working ? FishNetHandlingView.HandsFree(working, time) : rowerFishing ? 1 : 0;
        oarsOut *= 1 - rowerHandsFree;
        var fishingWorker = World.Boats.FishingWorker(boat);
        var trip = fishingWorker?.FishingTrip;
        float workerShare = trip == null ? 0 : Boats.SeatShare(trip.Step, trip.CrossingStarted, time);
        var workerHandling = trip == null ? null : World.FishNets.Handling(trip);
        float workerHandsFree = workerHandling is { } workingNet ? FishNetHandlingView.HandsFree(workingNet, time) : 0;
        if (trip != null) oarsOut = trip.Step == BoatStep.None ? 1 - workerHandsFree : Mathf.SmoothStep(.72f, .99f, workerShare);
        bool occupied = rower != null || passenger != null || trip != null;
        float? recovery = rower is { BoatStep: BoatStep.Recovering } ? Boats.SeatShare(rower, time) : null;
        model.Sync(boat, time, oarsOut, CoastView.LevelAtTide(World.Beach.Tide), EnvironmentReview, recovery);
        if (!occupied) return;
        if (trip != null && crew.TryGetValue(fishingWorker!.Id, out var worker) && worker.Rig.Root.Visible) {
            float floor = trip.Step == BoatStep.None ? 0 : World.Boats.ShoreHeight(trip.Shore);
            worker.Rig.PrepareFishNetHandling();
            ShowRider(worker.Rig, 1, 0, trip.Step, workerShare, trip.Shore, trip.CrossesLeft, floor, workerHandsFree, workerHandling);
        }
        foreach (var player in World.Players) {
            if (player.BoatId != boat.Id || RigOf(player.Id) is not ActorRig rig || !rig.Root.Visible) continue;
            float floor = player.BoatStep == BoatStep.None ? 0 : World.Boats.StepStartHeight(player, LakeAppearance.WaveTime(EnvironmentReview));
            float atOars = player.BoatSeat == 0 ? 1 : player.BoatStep == BoatStep.None ? Boats.HandoffShare(rower, time) : player.BoatHandoff;
            var handling = player == rower ? rowerHandling : World.FishNets.Handling(player);
            ShowRider(rig, atOars, player.BoatSeat, player.BoatStep, Boats.SeatShare(player, time), player.BoatShore,
                player.BoatStepLeft, floor, player == rower ? rowerHandsFree : 0, handling);
            rig.Fishing?.Sync(World, player, player == World.Me ? SelectedTool : player.Selected, rig,
                usingOars: handling.HasValue || player == rower && !rowerFishing);
        }

        void ShowRider(ActorRig rig, float atOars, int seat, BoatStep step, float share, Vector2 shore, bool crossesLeft,
            float floor, float handsFree, FishNetHandling? handling) {
            if (handling == null) rig.NetHandling?.Hide();
            var netWater = handling is { } net ? FishNetView.FloatPose(World, net.Position, EnvironmentReview) : Transform3D.Identity;
            model.Hull.ShowRider(rig, atOars, seat, step, share, shore, crossesLeft, floor, time, handsFree, handling, netWater);
            if (Layer == Layer.Surface && !World.Caves.Underground && handling is { Collecting: false } cast && rig.NetHandling?.Flight is { } flight)
                fishNets.ObserveCast(cast, flight, World, EnvironmentReview);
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
        ActorAction action = ActorAnimation.PlayerAction(GatheringTarget?.Kind, Gathering, moving, World.S.Backpack, World.Me.Sprinting, World.CraftRate > 0 ? HandRecipe(World.Me) : null, Fitting(GatheringTarget), World.Me.Selected, GatheringTarget is { MineRubble: > 0 });
        Thing? subject = Gathering ? GatheringTarget : null;
        int iceOrder = subject?.Kind == ThingKind.Water ? World.Me.LakeIceGatherOrder : 0;
        if (!moving && iceOrder < 0) action = ActorAction.SteelMine;
        Vector2 target = iceOrder != 0 ? LakeIce.Center(LakeIce.SiteOfOrder(iceOrder)) : GatherFacing(subject, World.Player, action);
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
        } else if (World.Me.TemperatureCollapsed && World.Me.BoatId == 0) {
            action = ActorAction.FallBack; target = World.Player + ActorAnimation.Forward(player.Yaw); subject = null;
            downedFor = worldReplaced || World.Me.RescueCarrier != 0 ? TemperatureCollapseView.Settled : downedFor + dt;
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
        var heavy = World.HeavyCarry.InHands(World.Me.HeavyCarryId);
        if (heavy != null) { action = moving ? ActorAction.Walk : ActorAction.Idle; target = heavy.Pos; subject = null; }
        var patient = World.Rescue.PatientOf(World.Me);
        if (patient != null) { action = moving ? ActorAction.Walk : ActorAction.Idle; target = StateOf(patient.Id)?.RescueCarry?.PickupAt ?? at; subject = null; }
        action = WorkPose(action, subject);
        if (World.Me.Shove.HasValue) { action = ActorAction.Idle; subject = null; pulseRemaining = 0; }
        if (heavy == null && patient == null && !World.Me.Shove.HasValue && action == ActorAction.Idle && FishingRodView.TargetOnFoot(World.Me) is Vector2 fishing) target = fishing;
        var saw = heavy == null && door == null && !World.Downed && !World.Me.Shove.HasValue ? JointSawOf(World.Me.Id, at) : null;
        if (saw != null) { action = ActorAction.SawAtStation; target = saw.Pos; subject = null; }
        bool aims = heavy == null && patient == null && AimsShotgun(World.Me, action, player, door != null);
        if (aims) { action = ActorAction.Aim; target = at + Vector2.FromAngle(World.Me.Aim); subject = null; }
        var split = heavy == null && door == null && !World.Downed && !World.Me.Shove.HasValue
            ? FinishLogSwing(World.Me.Id, at, ref action, ref target, ref subject) : null;
        var timber = !World.Downed && !World.Me.Shove.HasValue && World.Me.IceFall == null ? World.Mines.FittingSite(World.Me) : null;
        if (timber is MineSupports.Site site) {
            action = ActorAction.PickUp;
            target = TimberSupportFittingView.PostAt(site.Passage, site.Depth, at);
            subject = null;
            aims = false;
        }
        at = split?.StandAt(at) ?? at;
        bool stopped = HitStopped(World.Player);
        // By a blow that has just landed the body holds its pose, drawn where the game has it.
        player.Update(at, action, target, stopped ? 0 : dt, heavy != null || aims || split != null || (door?.Backing ?? false),
            ActorAnimation.SwingsOnTheMove(action) ? target : null, playedTime: saw != null ? JointSawTime(saw, World.Me.Id) : split?.SwingTime ?? KindlingTime(action, World.Me),
            paced: door == null && heavy == null ? SurfaceStep.Paced(at, World.Me.SurfaceCrossing, default) : null);
        if (FirstPerson && door == null && heavy == null &&
            action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Brake or ActorAction.Halt or ActorAction.Kindle or ActorAction.Aim) {
            // In first person the body faces the view, including while walking sideways or backward.
            player.Yaw = ActorAnimation.Yaw(FirstPersonForward, player.Yaw);
            player.Turning.Hold(player.Yaw);
        }
        player.Mark = subject?.Kind == ThingKind.Water && action == ActorAction.SteelMine ? To3(target, LakeIce.Level)
            : split == null ? Mark(subject, player, action) : LogSplitMark(player, split);
        pulseRemaining = Math.Max(0, pulseRemaining - dt);
        string? tool = ActorAnimation.Tool(action) ?? (Carries(player) ? HeldTool(SelectedTool, World.S.Backpack) : null);
        PosePlayer(playerRig, player, World.Me, ref playerArmPull, downedFor, Grade(tool, StationHammer(tool, worked, World.Me) ?? SelectedTool, World.S.Backpack), door, playerSleep, playerGait, dt, timber, playerTimber);
        ShowSaw(playerRig, player, subject);
        if (player.Action == ActorAction.PourWater) ShowPour(playerRig, player, World.Me);
        if (SwingsSlottedHammer(tool, worked, World.Me)) swung.Add(worked!.Id);
        playerRig.Root.Visible = !ReviewPlayerHidden && (!World.Dead || World.Mauled) && World.Sheltered == 0;
        if (World.Me.BoatId == 0) {
            playerRig.Fishing?.Sync(World, World.Me, SelectedTool, playerRig);
            playerRig.NetHandling?.Hide();
        }
        if (FootLanded(player, playerGait)) Sounds?.Play(Footsteps.Sound(World, World.Player));
        Torch(playerRig, player, World.Me, null);
        FuseSparks(player, pulseTarget, null);
        Work(player, subject, playerRig, CombatantKind.Player, World.Me.Id);
        Groan(World.Me, null);
        UpdateOthers(dt);
        var tent = World.GeologicalSurveys.Tent;
        if (dressedTent != tent) { dressedTent = tent; RefreshDressing(); }
        geologistTent.Visible = tent is Vector2 camp && DrawsAt(camp) && !belowShown;
        if (geologistTent.Visible) geologistTent.Position = StandsAt(tent!.Value);
        var workers = World.Workers;
        var geologist = World.GeologicalSurveys.Outside;
        int people = workers.Count + (geologist == null ? 0 : 1);
        for (int i = 0; i < people; i++) {
            var worker = i < workers.Count ? workers[i] : geologist!;
            var skin = worker == geologist ? ActorSkin.Geologist : ActorSkin.Worker;
            // Loading another settlement can give the same id to a different person.
            if (!crew.TryGetValue(worker.Id, out var entry) || entry.Rig.Skin != skin) {
                entry.Rig?.Root.QueueFree();
                var rig = new ActorRig(skin);
                entry = (rig, new ActorState { Position = worker.Pos }, new TunnelCrewView(rig), new SulfurQuarryCrewView(rig), new TimberSupportFittingView(rig));
                CaveMouthLight.Receive(rig.Root);
                scene.AddChild(entry.Rig.Root); crew[worker.Id] = entry;
            }
            if (worker == geologist) {
                ShowGeologist(worker, entry.Rig, entry.State, dt);
                continue;
            }
            var state = entry.State;
            if (worldReplaced) { state.Surface = default; entry.Tunnel.Reset(); }
            if (worker.FishingTrip != null) {
                entry.MineSupport.Hide();
                state.Surface = default;
                state.Position = worker.Pos;
                entry.Rig.Root.Visible = DrawsWorker(worker);
                entry.Rig.Headlamp?.Light(false);
                continue;
            }
            if (worker.Shove is { } shove) {
                state.Surface = default;
                entry.Quarry.Hide(); entry.Tunnel.Reset();
                (state.Shove ??= new()).Show(entry.Rig, state, World, shove, lit: false, dt);
                entry.Rig.Root.Visible = DrawsWorker(worker);
                continue;
            }
            state.Shove?.End();
            entry.Rig.NetHandling?.Hide();
            if (mineCaveIn?.RigOf(worker.Id) != null) { entry.Rig.Root.Hide(); continue; }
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
            if (worker.WorkState != WorkerWorkState.Repairing && work is (ActorAction.Hammer or ActorAction.Pack or ActorAction.Grind or ActorAction.TwistRope) && assignment?.Processing != true && assignment?.Kind is not (ThingKind.Mine or ThingKind.Pier or ThingKind.Tunnel or ThingKind.MountainStairs)) work = ActorAction.Idle;
            Vector2? excavation = null;
            if (work == ActorAction.Hammer && worker.RepairPipeIndex is int pipe && World.SteelPipes.Broken(pipe)) {
                excavation = World.SteelPipes.ExcavationAt(pipe);
                work = World.SteelPipes.StageOf(pipe) switch {
                    SteelPipes.RepairStage.Digging => ActorAction.Dig,
                    SteelPipes.RepairStage.Backfilling => ActorAction.BackfillPipe,
                    _ => ActorAction.RepairPipe
                };
            }
            var campfire = work is ActorAction.Sit or ActorAction.Perch ? CampfireMusicView.At(World, Sounds, worker) : default;
            // A protester turns the sign toward the camera.
            var facing = work == ActorAction.Protest ? worker.Pos + (FirstPerson ? Vector2.One : OverheadCamera.RotateGround(Vector2.One))
                : work is ActorAction.Sit or ActorAction.Perch ? worker.Pos + Vector2.FromAngle(worker.LunchHeading) : work == ActorAction.Pack && assignment?.Kind == ThingKind.Packer ? worker.Pos + Vector2.Down.Rotated(assignment.Rotation)
                : excavation is Vector2 openedAt ? openedAt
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
            if (assignment?.Kind == ThingKind.Water && worker.WorkState == WorkerWorkState.Gathering && World.LakeIce.HoleInReach(worker.Pos) is Vector2 gatheringHole) facing = gatheringHole;
            if (assignment is { Kind: ThingKind.Pier, PierStage: not PierStage.Open }) facing = PierSite.ConstructionTarget(assignment);
            if (assignment is { Kind: ThingKind.MountainStairs } && work is ActorAction.Hammer or ActorAction.SteelMine) facing = GatherFacing(assignment, worker.Pos);
            // A passenger looks the way the ferry's bow points: at the landing.
            if (aboard && World.Ferries.Find(worker.Ferry) is FerryState ridden) facing = worker.Pos + World.Ferries.PoseOf(ridden).Bow;
            var carried = World.HeavyCarry.InHands(worker.HeavyCarryId);
            if (carried != null) { work = walking ? ActorAction.Walk : ActorAction.Idle; facing = carried.Pos; assignment = null; }
            var fittingMine = carried == null && deck == null && worker.WorkState == WorkerWorkState.Hammering && worker.MineSupportFor != 0
                ? World.Find(worker.MineSupportFor) : null;
            int fittingDepth = fittingMine is { Kind: ThingKind.Mine } ? MineSupports.NeededAt(fittingMine) : 0;
            var fittingPassage = fittingMine == null ? default : new MinePassage(fittingMine);
            bool fittingSupport = fittingDepth > 0 && Math.Abs(fittingPassage.Depth(worker.Pos) - fittingDepth) <= 1;
            if (fittingSupport) {
                facing = TimberSupportFittingView.PostAt(fittingPassage, fittingDepth, worker.Pos);
                work = ActorAction.PickUp;
            } else entry.MineSupport.Hide();
            var sawStation = assignment is { Kind: ThingKind.SawingStation } station && AtJointSaw(station, -worker.Id, worker.Pos) ? station : null;
            if (sawStation != null) { work = ActorAction.SawAtStation; facing = sawStation.Pos; }
            var workerSplit = carried == null && deck == null && !atRubble
                ? FinishLogSwing(-worker.Id, worker.Pos, ref work, ref facing, ref assignment) : null;
            var workerAt = workerSplit?.StandAt(worker.Pos) ?? worker.Pos;
            bool quarryWork = assignment?.Kind == ThingKind.SulfurQuarry && work is ActorAction.SteelMine or ActorAction.PickUp;
            bool quarryDrop = quarryWork && SulfurQuarry.DroppingAtPallet(worker);
            bool quarryCarry = assignment?.Kind == ThingKind.SulfurQuarry && SulfurQuarry.CarryingToPallet(worker) && work == ActorAction.Carry;
            int sulfurLoad = work == ActorAction.Carry ? worker.Bag[SulfurDeposit.Item] : 0;
            if (quarryCarry) facing = worker.Pos;
            if (quarryWork) facing = quarryDrop ? assignment!.ToWorld(SulfurQuarry.Pallet) : SulfurQuarry.Strike(assignment!, worker.Pos);
            bool pickingTunnel = work == ActorAction.SteelMine && assignment?.Kind == ThingKind.Tunnel;
            state.Wade(deck == null ? Wading.Share(World.WaterDepth(worker.Pos)) : 0, dt);
            state.Update(workerAt, work, facing, dt, backing: carried != null || aboard || atRubble || workerSplit != null, swingAim: pickingTunnel ? TunnelTerrain.Inward : null,
                eating: campfire.Eating, playedTime: sawStation != null ? JointSawTime(sawStation, -worker.Id) : workerSplit?.SwingTime ?? (hop >= 0 ? hop * Ferries.HopSeconds : null),
                paced: carried == null ? SurfaceStep.Paced(workerAt, World.Remote ? null : worker.SurfaceCrossing, World.ReportedCrossings.GetValueOrDefault(-worker.Id)) : null);
            if (pickingTunnel || assignment?.Kind == ThingKind.Tunnel && work == ActorAction.Hammer) {
                float swing = worker.TunnelWorkClock;
                state.Time = Math.Clamp(swing, 0, ActorAnimation.Duration(work));
            }
            float collection = 0;
            if (quarryWork) {
                float seconds = worker.Timer;
                collection = quarryDrop ? Math.Clamp((seconds - SulfurQuarry.CarryStart) / SulfurQuarry.DropSeconds, 0, 1)
                    : Math.Clamp((seconds - SulfurQuarry.BreakSeconds) / SulfurQuarry.CollectSeconds, 0, 1);
                state.Time = work == ActorAction.PickUp ? collection * ActorAnimation.Duration(work) : Math.Clamp(seconds, 0, SulfurQuarry.BreakSeconds);
            }
            state.Mark = workerSplit == null ? Mark(assignment, state, work) : LogSplitMark(state, workerSplit);
            if (excavation is Vector2 workSite) {
                float height = World.WalkingHeight(workSite);
                if (work == ActorAction.RepairPipe) {
                    var nearEdge = workSite.MoveToward(worker.Pos, .21f);
                    state.Mark = To3(nearEdge, height - PipeExcavations.Depth + SteelPipeShape.CenterHeight + SteelPipeShape.OuterRadius + .05f);
                } else state.Mark = To3(workSite, height);
            }
            if (!(quarryWork && work == ActorAction.PickUp) && !quarryCarry && sulfurLoad == 0) entry.Quarry.Hide();
            bool waterTool = BarrelHaul.Vessel(worker.Tool);
            var toolUnit = waterTool ? worker.ToolSlot.Object(worker.Tool) : null;
            string? vessel = waterTool ? Vessels.LookOf(World.Data, worker.Tool, toolUnit) : null;
            bool filled = waterTool && Vessels.LitersIn(toolUnit) > 0;
            var waterTarget = worker.WaterAction is WorkerWaterAction.None or WorkerWaterAction.WalkFarm ? null : World.Find(worker.WaterTarget);
            var reaction = combatReactions.At(CombatantKind.Worker, worker.Id, Elapsed);
            if (fittingSupport) {
                StandingPose(entry.Rig, state, World, dt);
                entry.MineSupport.Fit(state, fittingPassage, facing, worker.Timer, reaction);
            } else if (atRubble) {
                entry.Tunnel.ShowWork(World, worker, assignment!, state, dt, Sounds);
                state.Surface = default;
            } else if (quarryWork && work == ActorAction.PickUp) {
                if (quarryDrop) entry.Quarry.Drop(World, assignment!, state, collection);
                else entry.Quarry.Collect(World, assignment!, state, collection);
                state.Surface = default;
            } else if (waterTarget != null && vessel != null && waterTool) {
                var point = waterTarget.Kind switch {
                    ThingKind.Barrel when worker.WaterAction == WorkerWaterAction.Fill => To3(waterTarget.Pos) + VesselShape.BarrelSpout.Rotated(Vector3.Up, -waterTarget.Rotation),
                    ThingKind.Barrel => To3(waterTarget.Pos) + VesselShape.BarrelFillOpening.Rotated(Vector3.Up, -waterTarget.Rotation),
                    ThingKind.Farm => To3(BarrelHaul.FarmPourPoint(waterTarget, worker.FarmWaterStop)) + Vector3.Up * .03f,
                    ThingKind.Water when World.LakeIce.HoleInReach(worker.Pos) is Vector2 hole => To3(hole, Terrain.LakeLevel),
                    ThingKind.Water => To3(Terrain.WaterPoint(worker.Pos) - (worker.Pos - Terrain.Lake).Normalized() * .45f),
                    _ => To3(waterTarget.Pos)
                };
                float progress = Math.Clamp(worker.WaterProgress, 0, 1);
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
            if (deck is Vector3 onDeck) entry.Rig.Root.Position = onDeck; else if (!atRubble && !(quarryWork && work == ActorAction.PickUp)) PlaceSpecialPose(entry.Rig, state);
            if (quarryCarry || sulfurLoad > 0) {
                if (state.Surface.StowsProps) entry.Quarry.Hide();
                else entry.Quarry.Carry(sulfurLoad);
            }
            if (!atRubble) entry.Tunnel.Carry(worker.TunnelStone && work == ActorAction.Carry && !state.Surface.StowsProps);
            entry.Rig.AnimateCampfireMusic(campfire.Instrument, campfire.Playing, campfire.Nodding, campfire.Beat);
            entry.Rig.Root.Visible = DrawsWorker(worker) && !cokeOvens.Falling(worker.Id);
            entry.Rig.Headlamp?.Light(!World.Ferries.Hides(worker) && (World.Tunnel.HasRoofAt(worker.Pos) || World.Mines.PassageAt(worker.Pos) != null));
            if (!atRubble && !fittingSupport) Work(state, work is ActorAction.Idle or ActorAction.Walk or ActorAction.Carry or ActorAction.Sit or ActorAction.Perch or ActorAction.Protest
                or ActorAction.ClimbLadder or ActorAction.PourWater or ActorAction.FillVessel ? null : assignment,
                entry.Rig, CombatantKind.Worker, worker.Id);
        }
        foreach (var (rig, actor, pump, reaction) in pumpOperators) {
            float pressed = pumping[pump.Id];
            var origin = To3(pump.Pos);
            var turn = new Basis(Vector3.Up, -pump.Rotation);
            rig.HoldPumpHandle(origin + turn * WaterPumpShape.GripAt(pressed, true),
                origin + turn * WaterPumpShape.GripAt(pressed, false), Mathf.SmoothStep(0, .1f, actor.Time), reaction);
        }
        // Removing while walking a dictionary is allowed, so no copy of its keys is needed.
        foreach (var (id, entry) in crew) {
            if (HasWorker(id)) continue;
            entry.Rig.Root.QueueFree(); crew.Remove(id); hopping.Remove(id);
        }
    }

    private static bool HugsBarrel(ActorAction action, Inventory backpack) =>
        action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Brake or ActorAction.Halt && Barrel.In(backpack) != null;

    /// <summary>
    /// Whether a player shows the tool they have selected: standing or moving about, once their arms have come down from an
    /// action that put it away, such as knocking on a door.
    /// </summary>
    private static bool Carries(ActorState state) =>
        state.Action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Brake or ActorAction.Halt
        && (state.Blend >= 1 || state.From is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Brake or ActorAction.Halt || ActorAnimation.Tool(state.From) != null);

    /// <summary>
    /// A worked station near an idle player with a batch in progress and nobody from the crew working it.
    /// A player holding on to a gather target is busy with that, even with a pose that shows no gathering.
    /// A station whose recipe waits for a tool that is neither slotted nor carried by the player is not worked.
    /// </summary>
    private Thing? StationToHammer(PlayerState p) {
        if (p.GatherTarget != 0) return null;
        using var acting = World.ActAs(p);
        foreach (var kind in World.WorkedKinds)
            foreach (var t in World.ThingsOf(kind)) if (World.Worked(t) && (WeaponService.Active(t) || t.Processing && Tooled(t)) && World.AtStation(t) && !World.CrewHammers(t)) return t;
        return null;
    }

    /// <summary>
    /// The hammer a player swinging <paramref name="tool"/> works a station with tool slots with: the faster of the one
    /// slotted there and the one they carry; null for another tool, away from such a station, or with no hammer at hand.
    /// </summary>
    private string? StationHammer(string? tool, Thing? station, PlayerState p) {
        if (tool != "hammer" || station?.Tools == null) return null;
        using var acting = World.ActAs(p);
        // A recipe made with a hammer names the hammers that will do; any other work at the station is shown with whichever hammer is there.
        return World.Data.Recipes.TryGetValue(station.Recipe, out var r) && r.Tool == "hammer" ? World.ToolInUse(station, r) : World.ToolInUse(station, "hammer", 0);
    }

    /// <summary>Whether a player swinging <paramref name="tool"/> at a station swings the hammer slotted there.</summary>
    private bool SwingsSlottedHammer(string? tool, Thing? station, PlayerState p) {
        if (tool != "hammer" || station?.Tools == null) return false;
        using var acting = World.ActAs(p);
        return World.Data.Recipes.TryGetValue(station.Recipe, out var r) && r.Tool == "hammer" ? World.WorksWithSlotted(station, r) : World.WorksWithSlotted(station, "hammer");
    }

    /// <summary>Whether the acting player has the tool a station's recipe needs: slotted, carried or none.</summary>
    private bool Tooled(Thing t) => t.Tools == null || !World.Data.Recipes.TryGetValue(t.Recipe, out var r) || World.HasToolFor(t, r);

    /// <summary>How high a flame leaps at <paramref name="phase"/>, from 0 to 1 and back twice a turn, smoothly at both ends.</summary>
    private static float Rising(float phase) => MathF.Sin(phase) * MathF.Sin(phase);

    /// <summary>Shows the strikes while the torch is being lit, including while walking bent over.</summary>
    private static bool ShowsKindling(PlayerState who, bool moving) =>
        who.TorchKindling > 0 && !who.Sprinting && (!moving || Caves.StanceOf(who) == CaveStance.Bent);

    /// <summary>How far toward knee-deep the water a player on foot stands in is; none underground, aboard a boat or inside a building.</summary>
    private float WadingAt(PlayerState who) =>
        who.CaveFloor != null || who.BoatId != 0 || who.PierShed != 0 || who.Sheltered != 0 ? 0 : Wading.Share(World.WaterDepth(who.Pos));

    private static float? KindlingTime(ActorAction action, PlayerState who) =>
        action == ActorAction.Kindle ? Math.Max(0, World.KindleSeconds - who.TorchKindling) : null;

    private static bool FootLanded(ActorState actor, CaveGait gait) => actor.Action switch {
        ActorAction.Kindle => gait.FootLanded,
        ActorAction.Walk or ActorAction.Jog or ActorAction.Run => actor.Struck(.25f) || actor.Struck(.75f),
        _ => false,
    };

    /// <summary>The flame of a torch in hand, fanned by a swing, and the sparks of each strike while it is being lit.</summary>
    private void Torch(ActorRig rig, ActorState state, PlayerState who, Vector2? at) {
        rig.LightTorch(who.TorchLit && (!state.Surface.Crossing || rig.TorchShown), World.Time, who.TorchFlare, night);
        // Each strike of steel on flint throws a few sparks from the torch head.
        if (state.Action != ActorAction.Kindle || !(state.Struck(.1875f) || state.Struck(.4375f)
            || state.Struck(.6875f) || state.Struck(.9375f))) return;
        if (rig.Root.Visible && rig.TorchShown && who.CaveFloor.HasValue == belowShown)
            Burst(rig.Flame.GlobalPosition, Sparks, 7, 2.2f, .3f, 6, .022f, floor: who.CaveFloor.HasValue ? state.Ground : 0);
        Sounds?.Play("flint_strike", at);
    }

    /// <summary>The sparks each strike of steel on flint throws onto the fuse of the charge a player squats by.</summary>
    private void FuseSparks(ActorState state, Vector2 charge, Vector2? heardAt) {
        if (state.Action != ActorAction.KindleFuse || !(state.Struck(.1875f) || state.Struck(.4375f) || state.Struck(.6875f) || state.Struck(.9375f))) return;
        var foot = ThingAt(charge) is Thing thing ? RestsAt(thing) : StandsAt(charge);
        Burst(foot + Vector3.Up * (ChargeShape.Height + ChargeShape.FuseLength), Sparks, 7, 2.2f, .3f, 6, .022f);
        Sounds?.Play("flint_strike", heardAt);
    }

    /// <summary>
    /// The other players, posed from what their machines report:
    /// walking, the resource they work on, the station they stand at, the tool in hand and their swings.
    /// </summary>
    private void UpdateOthers(float dt) {
        var me = World.Me;
        foreach (var p in World.Players) {
            if (p == me) continue;
            if (!others.TryGetValue(p.Id, out var other) || other.Shirt != ShirtOf(p)) {
                other?.Rig.Root.QueueFree();
                other = others[p.Id] = new Avatar(MakePlayerRig(ShirtOf(p), false), ShirtOf(p));
                other.State.Position = p.Pos;
                if (p.TemperatureCollapsed && !p.Mauled) other.DownedFor = TemperatureCollapseView.Settled;
            }
            var state = other.State;
            var report = World.ReportedCrossings.GetValueOrDefault(p.Id);
            bool moving = state.Surface.LandingMovement is bool landing
                ? (report.Valid ? report.MovingOn : landing)
                : p.Pos.DistanceSquaredTo(state.Position) > .000001f;
            var target = World.Find(p.GatherTarget) ?? GroundHoles.AnimationTarget(p);
            int iceOrder = target?.Kind == ThingKind.Water ? p.LakeIceGatherOrder : 0;
            var iceAt = iceOrder != 0 ? LakeIce.Center(LakeIce.SiteOfOrder(iceOrder)) : (Vector2?)null;
            bool gathering = target != null && (HandheldSaw.Selected(target, p.Selected)
                ? target is { HeavyOrderBy: 0, HeavyCarried: false } && HandheldSaw.DryFooting(World, p.Pos)
                    && HandheldSaw.Stand(World, target, p.Pos) is Vector2 stand && p.Pos.DistanceTo(stand) <= HandheldSaw.ServerReach
                : p.Pos.DistanceTo(iceAt ?? World.GatherAt(target, p.Pos)) <= (iceOrder < 0 ? LakeIce.PickReach : LakeIce.Reach));
            var action = gathering && !moving && iceOrder < 0 ? ActorAction.SteelMine
                : ActorAnimation.PlayerAction(target?.Kind, gathering, moving, p.Backpack, p.Sprinting, HandRecipe(p), Fitting(target), p.Selected, target is { MineRubble: > 0 });
            var subject = gathering ? target : null;
            var facing = gathering && iceAt is Vector2 hole ? hole : GatherFacing(subject, p.Pos, action);
            if (other.PulseRemaining > 0 && (!moving || ActorAnimation.SwingsOnTheMove(other.Pulse))) {
                action = other.Pulse; facing = other.PulseTarget;
                subject = ActorAnimation.SwingsOnTheMove(action) ? null : ThingAt(facing);
            } else if (ShowsKindling(p, moving)) {
                action = ActorAction.Kindle; facing = p.Pos; subject = null;
            }
            Thing? worked = action == ActorAction.Idle ? StationToHammer(p) : null;
            if (worked != null) { action = ActorAnimation.StationAction(worked, World.Data); facing = worked.Pos; subject = worked; }
            action = ActorAnimation.InStep(action, p.Step, p.Sprinting);
            if (blowing.TryGetValue(p.Id, out var glass)) { action = ActorAction.Glassblow; facing = glass.Pos; subject = glass; }
            if (!moving && PourPoint(p) is Vector2 pour) { action = ActorAction.PourWater; facing = pour; subject = null; }
            if (p.Mauled) {
                subject = null;
                bool fallsBack = FallsBack(p.Id);
                action = p.RespawnIn > 0 ? ActorAction.Devoured : other.DownedFor < ActorAnimation.FallBackSeconds ? ActorAction.FallBack : ActorAction.Mauled;
                facing = p.DownedToward != Vector2.Zero ? p.Pos + p.DownedToward
                    : fallsBack ? p.Pos - World.Doorways.OutOfDoorAt(p.DoorCabin) : PinningWolf(p.Id)?.Pos ?? p.Pos + Vector2.Down;
                other.DownedFor += dt;
            } else if (p.TemperatureCollapsed && p.BoatId == 0) {
                action = ActorAction.FallBack; facing = p.Pos + ActorAnimation.Forward(state.Yaw); subject = null;
                other.DownedFor = worldReplaced || p.RescueCarrier != 0 ? TemperatureCollapseView.Settled : other.DownedFor + dt;
            } else other.DownedFor = 0;
            if (p.PierShed != 0 || p.BoatId != 0) {
                action = World.Piers.WalkingOut(p) ? ActorAction.Walk : ActorAction.Idle;
                subject = null;
            }
            var at = p.Pos;
            var door = doorways.AtDoor(p, state);
            if (door is DoorShown shown) {
                at = shown.At; facing = shown.Facing; action = shown.Action; subject = null;
                if (ActorAnimation.SwingsOnTheMove(other.Pulse)) other.PulseRemaining = 0;
            }
            var heavy = World.HeavyCarry.InHands(p.HeavyCarryId);
            if (heavy != null) { action = moving ? ActorAction.Walk : ActorAction.Idle; facing = heavy.Pos; subject = null; }
            var patient = World.Rescue.PatientOf(p);
            if (patient != null) { action = moving ? ActorAction.Walk : ActorAction.Idle; facing = StateOf(patient.Id)?.RescueCarry?.PickupAt ?? at; subject = null; }
            action = WorkPose(action, subject);
            if (p.Shove.HasValue) { action = ActorAction.Idle; subject = null; other.PulseRemaining = 0; }
            var saw = heavy == null && door == null && !p.Mauled && p.RespawnIn <= 0 && !p.TemperatureCollapsed && !p.Shove.HasValue ? JointSawOf(p.Id, at) : null;
            if (saw != null) { action = ActorAction.SawAtStation; facing = saw.Pos; subject = null; }
            state.Wade(WadingAt(p), dt);
            action = ActorAnimation.InWater(action, state.Wading);
            if (heavy == null && patient == null && !p.Shove.HasValue && action == ActorAction.Idle && FishingRodView.TargetOnFoot(p) is Vector2 fishing) facing = fishing;
            bool steered = p.CaveFloor != null && action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Kindle;
            if (steered) {
                if (action is ActorAction.Jog or ActorAction.Run && Caves.StanceOf(p) != CaveStance.Standing) action = ActorAction.Walk;
                facing = p.Pos + Vector2.FromAngle(p.CaveYaw);
            }
            bool aims = heavy == null && patient == null && AimsShotgun(p, action, state, door != null);
            if (aims) { action = ActorAction.Aim; facing = at + Vector2.FromAngle(p.Aim); subject = null; }
            var split = heavy == null && door == null && !p.Mauled && p.RespawnIn <= 0 && !p.TemperatureCollapsed && !p.Shove.HasValue
                ? FinishLogSwing(p.Id, at, ref action, ref facing, ref subject) : null;
            var timber = other.DownedFor == 0 && !p.Shove.HasValue && p.IceFall == null ? World.Mines.FittingSite(p) : null;
            if (timber is MineSupports.Site site) {
                action = ActorAction.PickUp;
                facing = TimberSupportFittingView.PostAt(site.Passage, site.Depth, at);
                subject = null;
                aims = false;
            }
            at = split?.StandAt(at) ?? at;
            bool stopped = HitStopped(p.Pos);
            state.Update(at, action, facing, stopped ? 0 : dt, heavy != null || aims || split != null || (door?.Backing ?? steered),
                ActorAnimation.SwingsOnTheMove(action) ? facing : null, playedTime: saw != null ? JointSawTime(saw, p.Id) : split?.SwingTime ?? KindlingTime(action, p),
                paced: door == null && heavy == null ? SurfaceStep.Paced(at, null, World.ReportedCrossings.GetValueOrDefault(p.Id)) : null);
            state.Mark = subject?.Kind == ThingKind.Water && action == ActorAction.SteelMine ? To3(facing, LakeIce.Level)
                : split == null ? Mark(subject, state, action) : LogSplitMark(state, split);
            other.PulseRemaining = Math.Max(0, other.PulseRemaining - dt);
            string? tool = ActorAnimation.Tool(action) ?? (Carries(state) ? HeldTool(p.Selected, p.Backpack) : null);
            PosePlayer(other.Rig, state, p, ref other.ArmPull, other.DownedFor, Grade(tool, StationHammer(tool, worked, p) ?? p.Selected, p.Backpack), door, other.Sleep, other.Gait, dt, timber, other.Timber);
            ShowSaw(other.Rig, state, subject);
            if (state.Action == ActorAction.PourWater) ShowPour(other.Rig, state, p);
            if (SwingsSlottedHammer(tool, worked, p)) swung.Add(worked!.Id);
            // A player in the caves is seen only from the caves, and one outside only from outside.
            bool sameSide = p.CaveFloor != null ? World.Caves.Underground && p.Pos.DistanceTo(World.Player) <= World.Data.SightRadius : DrawsAt(p.Pos);
            other.Rig.Root.Visible = (p.RespawnIn <= 0 || p.Mauled) && p.Sheltered == 0 && sameSide;
            if (p.BoatId == 0) {
                other.Rig.Fishing?.Sync(World, p, p.Selected, other.Rig);
                other.Rig.NetHandling?.Hide();
            }
            if (FootLanded(state, other.Gait)) Sounds?.Play(Footsteps.Sound(World, p.Pos), p.Pos);
            Torch(other.Rig, state, p, p.Pos);
            FuseSparks(state, other.PulseTarget, p.Pos);
            Work(state, subject, other.Rig, CombatantKind.Player, p.Id);
            Groan(p, p.Pos);
        }
        foreach (var (id, other) in others)
            if (!HasPlayer(id)) { other.Rig.Root.QueueFree(); others.Remove(id); shotguns.Forget(id); }
    }

    private static void ShowSaw(ActorRig rig, ActorState state, Thing? subject) {
        if (state.Action != ActorAction.SawLog || state.Mark is not Vector3 cut || subject == null) return;
        var along = HandheldSaw.Along(subject, state.Position);
        rig.SawAt(cut, along, ActorAnimation.Phase(state.Action, state.Time), Mathf.SmoothStep(0, 1, state.Blend));
    }

    private bool HasWorker(int id) {
        if (World.GeologicalSurveys.Outside?.Id == id) return true;
        foreach (var w in World.Workers) if (w.Id == id) return true;
        return false;
    }

    /// <summary>Set aside the notebook for the chase and fall with the wolf holding the geologist down.</summary>
    private void ShowGeologist(Worker visitor, ActorRig rig, ActorState state, float dt) {
        rig.Root.Visible = DrawsWorker(visitor);
        var visit = World.GeologicalSurveys.Visit;
        var reaction = combatReactions.At(CombatantKind.Worker, visitor.Id, Elapsed);
        if (visitor.Shove is { } shove) {
            rig.Fieldwork!.Hide();
            state.Surface = default;
            (state.Shove ??= new()).Show(rig, state, World, shove, lit: false, dt);
            return;
        }
        state.Shove?.End();
        if (visit.Escape is not GeologistEscape escape) {
            rig.Root.Position = StandsAt(visitor.Pos);
            rig.Fieldwork!.Show(rig, GeologistWalk.Clock(World), visit.Camp?.Side ?? 0, World.Dusk, reaction);
            state.Update(visitor.Pos, ActorAction.Idle, visitor.Pos, dt);
            state.Yaw = rig.Root.Rotation.Y;
            state.Turning.Hold(state.Yaw);
            return;
        }
        rig.Fieldwork!.Hide();
        if (escape.PinYaw != null) {
            float down = escape.DownedFor;
            if (worldReplaced) {
                state.Yaw = ActorAnimation.Yaw(escape.Toward, state.Yaw);
                state.Turning.Hold(state.Yaw);
            }
            state.Update(visitor.Pos, down < ActorAnimation.FallBackSeconds ? ActorAction.FallBack : ActorAction.Mauled,
                visitor.Pos + escape.Toward, dt, backing: true);
            state.Surface = default;
            FallBackView.FallBack(rig, state, state.Pose, down, false, HoldingOffGeologist(), StandsAt(visitor.Pos));
            return;
        }
        bool moving = state.Position.DistanceSquaredTo(visitor.Pos) > .000001f;
        var action = !moving ? ActorAction.Idle : escape.Running ? ActorAction.Run : ActorAction.Walk;
        state.Wade(Wading.Share(World.WaterDepth(visitor.Pos)), dt);
        state.Update(visitor.Pos, ActorAnimation.InWater(action, state.Wading), visitor.Pos, dt);
        Pose(rig, state, null, dt: dt, surface: World, motion: World.Remote ? null : visitor.SurfaceCrossing,
            report: World.ReportedCrossings.GetValueOrDefault(-visitor.Id), reaction: reaction);
    }

    private WolfModel? HoldingOffGeologist() {
        foreach (var wolf in World.Wolves)
            if (wolf.Mode == WolfMode.Geologist && wolf.Pinning) return ModelOf(wolf);
        return null;
    }

    private bool HasPlayer(int id) {
        foreach (var p in World.Players) if (p.Id == id) return true;
        return false;
    }

    /// <summary>Where a pouring player's bucket pours: the plot or sapling they water, or their spot on open ground; null while they do not pour.</summary>
    private Vector2? PourPoint(PlayerState p) => p.PourAttempt == 0 ? null : World.Find(p.PourTarget)?.Pos ?? BucketPouring.Position(p);

    /// <summary>Share of the worker's pouring motion at which the bucket is fully tipped, where a player's held pour stays until it ends.</summary>
    private const float PourHold = .52f;

    /// <summary>A player pouring out their bucket in the worker's pouring motion, tipping it onto the ground just ahead toward where it pours.</summary>
    private void ShowPour(ActorRig rig, ActorState state, PlayerState who) {
        if (PourPoint(who) is not Vector2 to || !Bucket.Is(who.Selected)) return;
        var toward = to - state.Position;
        var ahead = toward.LengthSquared() > .01f ? toward.Normalized() : ActorAnimation.Forward(state.Yaw);
        var point = To3(state.Position + ahead * Math.Min(toward.Length(), .55f)) + Vector3.Up * .03f;
        float progress = Math.Min(state.Time / BarrelHaul.PourSeconds, PourHold);
        var unit = who.Backpack.Object(who.Selected);
        WorkerWaterView.Show(rig, state.Position, point, WorkerWaterAction.Pour, roof: false, progress,
            Vessels.LookOf(World.Data, who.Selected, unit), Vessels.LitersIn(unit) > 0, ground: true, jam: Vessels.LiquidIn(unit) == BerryJam.Liquid);
        PlaceSpecialPose(rig, state);
    }

    /// <summary>The shared pump event keeps its network action, while the water pump has its own pose.</summary>
    private static ActorAction WorkPose(ActorAction action, Thing? subject) =>
        action == ActorAction.Pump && subject?.Kind == ThingKind.Pump ? ActorAction.PumpWater : action;

    private Thing? ThingAt(Vector2 at) {
        foreach (var t in World.Things) if (t.Pos == at) return t;
        return null;
    }

    /// <summary>A player's arms follow the wolves holding them and ease free as the player stands or falls.</summary>
    private void PosePlayer(ActorRig rig, ActorState state, PlayerState who, ref (float PullL, float PullR) pull,
        float downed, string? tool, DoorShown? door, StrawBedView sleep, CaveGait gait, float dt,
        MineSupports.Site? timber, TimberSupportFittingView timberView) {
        if (timber is MineSupports.Site site && who.TimberFitting is { } fit) {
            StandingPose(rig, state, World, dt, motion: who == World.Me ? who.SurfaceCrossing : null,
                report: World.ReportedCrossings.GetValueOrDefault(who.Id));
            var post = TimberSupportFittingView.PostAt(site.Passage, site.Depth, state.Position);
            timberView.Fit(state, site.Passage, post, fit.Seconds, combatReactions.At(CombatantKind.Player, who.Id, Elapsed));
            rig.Lanterns?.Sync(World, who, null, false, 0, state);
            shotguns.Hide(who.Id);
            return;
        }
        timberView.Hide();
        string? equipped = Lanterns.InHand(who);
        if (who.IceFall is { } fall) {
            (state.IceFall ??= new()).Show(rig, state, who, fall, this);
            rig.Lanterns?.Sync(World, who, null, false, 0, state);
            shotguns.Hide(who.Id);
            return;
        }
        if (who.Shove is { } hit && downed == 0) {
            (state.Shove ??= new()).Show(rig, state, World, hit, who.TorchLit && !who.TorchStowed, dt);
            rig.Lanterns?.Sync(World, who, equipped, false, ActorRig.TorchLightEnergy(night), state);
            shotguns.Hide(who.Id);
            return;
        }
        state.Shove?.End();
        bool holdLantern = false;
        ShotgunView.Hold? gun = null;
        float ground = who.CaveFloor ?? 0;
        // The figure takes the floor's small steps smoothly, and a change of level, as through the cave's mouth, at once.
        state.Ground = Math.Abs(ground - state.Ground) > CaveMap.StepHeight / 2 ? ground : Mathf.Lerp(state.Ground, ground, 1 - MathF.Exp(-16 * dt));
        gait.Step(state.Position, state.Yaw, Caves.StanceOf(who), dt);
        bool sleeping = sleep.Show(rig, state, who, World.Find(who.SleepingAt), dt);
        // Underground the figure stands on the cave floor rather than on the valley's ground and what is built on it.
        bool walking = !sleeping && downed == 0 && who.BoatId == 0 && who.PierShed == 0 && door == null && who.CaveFloor == null;
        if (!walking || worldReplaced) state.Surface = default;
        float? windupYaw = null;
        if (state == player) {
            localWindup.RememberYaw(null);
            if (!sleeping && downed == 0 && door == null && gait.Crawl < .5f && Swings.IsSwing(state.Action))
                windupYaw = localWindup.Heading(state.Yaw);
        }
        if (!sleeping) {
            var standing = downed > 0 ? state.Pose : StandingPose(rig, state, walking ? World : null, dt,
                keepFacing: FirstPerson && state == player, underground: who.CaveFloor.HasValue,
                motion: who == World.Me ? who.SurfaceCrossing : null, report: World.ReportedCrossings.GetValueOrDefault(who.Id), drawnYaw: windupYaw);
            var pose = tugs.PulledArms(standing, who, ref pull, dt);
            bool torch = who.Torch > 0 && !who.TorchStowed && who.RespawnIn <= 0 && (who.TorchLit || who.TorchKindling > 0 || equipped == null);
            if (downed > 0) {
                var feet = To3(state.Position, who.CaveFloor ?? World.WalkingHeight(state.Position));
                if (who.TemperatureCollapsed && !who.Mauled) TemperatureCollapseView.Draw(rig, state, feet, downed, torch);
                else FallBackView.FallBack(rig, state, pose, downed, torch, who.RespawnIn > 0 ? null : HoldingOff(who.Id), feet);
            } else {
                string? vessel = Carries(state) && Water.IsBottle(who.Selected) && who.Backpack[who.Selected] > 0 ? Vessels.LookOf(World.Data, who.Backpack, who.Selected) : null;
                bool barrel = HugsBarrel(state.Action, who.Backpack);
                holdLantern = !state.Surface.StowsProps && state.Surface.HandStepBraceLeft != true && equipped != null && who.Health > 0 && who.Sheltered == 0 && !torch && !barrel && vessel == null
                    && door == null && pull.PullL <= 0 && state.Action is not (ActorAction.SawLog or ActorAction.SawAtStation) && (Carries(state) || UsesTool(state.Action, who, tool));
                if (state.Action is ActorAction.SawLog or ActorAction.SawAtStation) torch = false;
                if (holdLantern && state.Action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run)
                    pose = pose with { RaiseL = 30, OutL = 18, ElbowL = 60 };
                // Under a low ceiling the figure bends or crawls, and nothing is carried in a hand that is on the floor.
                float flinch = 1 - Mathf.SmoothStep(.035f, .29f, who.CaveBurnAge);
                var hunter = World.CaveDens.HunterOf(who);
                var denHunt = hunter?.DenHunt;
                // A kick or punch reaches for the wolf as the game has the limb reach for it.
                Vector3? blowAt = hunter == null ? null : CrawlBlows.Target(hunter, who.Pos, Vector2.FromAngle(who.CaveYaw),
                    World.Footing.Of(who), World.Footing.Of(hunter), denHunt!.Front);
                if (gait.Low) pose = gait.Pose(pose, state, tool, torch, holdLantern, flinch, CaveDenView.Punch(denHunt), blowAt);
                bool freeHands = tool == null && !torch && !holdLantern && !barrel && vessel == null && !gait.Low
                    && pull.PullL <= 0 && pull.PullR <= 0 && door == null;
                if (state.Action is ActorAction.Walk or ActorAction.Jog or ActorAction.Run || ActorAnimation.IsStep(state.Action))
                    pose = pose with { Lean = pose.Lean + state.SurgeLean };
                if (state.Action != ActorAction.PumpWater)
                    pose = combatReactions.At(CombatantKind.Player, who.Id, Elapsed).Apply(pose, state.Yaw, freeHands);
                var windup = state == player && door == null && !barrel && vessel == null && gait.Crawl < .5f && !state.Surface.Crossing
                    ? localWindup.Shown(gait.Low) : default;
                // A shotgun takes both hands, at the shoulder while aiming and across the body in a sprint, or the right
                // hand alone while the left holds a torch.
                float aimYaw = ActorAnimation.Yaw(Vector2.FromAngle(who.Aim), state.Yaw);
                if (state.Action is ActorAction.Aim or ActorAction.Run && ShotgunView.InHands(who, state.Action) && !gait.Low && door == null
                    && !barrel && vessel == null && !state.Surface.Crossing && pull.PullL <= 0 && pull.PullR <= 0) {
                    gun = shotguns.HoldOf(who.Id, rig);
                    float reloading = Shotguns.Reloading(who) ? who.ReloadTime : 0;
                    pose = shotguns.Pose(gun, rig, pose, who, state, rig.Root.Rotation.Y, aimYaw, dt, reloading, torch);
                    holdLantern = false;
                }
                ShowStanding(rig, state, pose, gait.Crawl > .5f ? null : tool, torch, door, dt, barrel, vessel,
                    leftHeld: holdLantern || pull.PullL > 0, rightHeld: pull.PullR > 0, gait: gait.Low ? gait : null, windup: windup);
                if (gun != null) {
                    shotguns.Place(gun, rig, who, state, World, aimYaw, rig.Root.Rotation.Y);
                    if (gun.Gait.Landed) Sounds?.Play(Footsteps.Sound(World, state.Position), who == World.Me ? null : state.Position);
                }
                if (windup.Active && !ReviewPlayerHidden) localWindup.RememberYaw(rig.Root.Rotation.Y);
                gait.Finish(rig, torch, flinch, CaveDenView.Kick(denHunt), CaveDenView.Punch(denHunt), blowAt);
            }
        }
        // A wolf that has a player in its jaws drags them along the floor, alive or dead.
        if (World.CaveDens.HunterOf(who) is { } guard && CaveDenView.Dragged(guard.DenHunt)) CaveDenView.Drag(rig, guard, To3(state.Position, state.Ground), who.TorchLit);
        rig.Lanterns?.Sync(World, who, equipped, holdLantern, ActorRig.TorchLightEnergy(night), state);
        if (downed == 0) PlaceSpecialPose(rig, state);
        if (gun == null) shotguns.Hide(who.Id);
    }

    private bool UsesTool(ActorAction action, PlayerState who, string? tool) {
        if (tool != null || action is ActorAction.Pump or ActorAction.PumpWater or ActorAction.Glassblow) return true;
        return action == ActorAction.Craft && HandRecipe(who) is { Tool: not "" };
    }

    /// <summary>The hand recipe a player is making, else the first they have waiting, or null.</summary>
    private RecipeDef? HandRecipe(PlayerState who) {
        string? recipe = who.Making != "" ? who.Making : who.Crafting.Count > 0 ? who.Crafting[0].Recipe : null;
        return recipe != null && World.Data.Recipes.TryGetValue(recipe, out var r) ? r : null;
    }

    private static void Pose(ActorRig rig, ActorState state, string? tool, bool torch = false, DoorShown? door = null,
        float dt = 0, bool barrel = false, string? vessel = null, bool filled = false, World? surface = null,
        CrossingMotion? motion = null, CrossingRange report = default, CombatReactions.Reaction reaction = default) =>
        ShowStanding(rig, state, reaction.Apply(StandingPose(rig, state, surface, dt, motion: motion, report: report),
            state.Yaw, tool == null && !barrel && vessel == null && state.Action is ActorAction.Idle or ActorAction.Walk),
            tool, torch, door, dt, barrel, vessel, filled);

    /// <summary>Places the upright rig so the pose can aim at the actor's mark in its own frame.</summary>
    private static Pose StandingPose(ActorRig rig, ActorState state, World? surface, float dt, bool keepFacing = false,
        bool underground = false, CrossingMotion? motion = null, CrossingRange report = default, float? drawnYaw = null) {
        var pose = state.Pose;
        float yaw = drawnYaw ?? state.Yaw;
        if (underground) rig.Root.Position = To3(state.Position, state.Ground);
        else if (surface == null) rig.Root.Position = StandsAt(state.Position, state.Ground);
        else {
            pose = state.Surface.Stand(surface, pose, state.Position, yaw, dt, keepFacing, motion, report);
            rig.Root.Position = To3(state.Position, state.Surface.Height);
        }
        // The body leans about its feet into a turn, and the head looks ahead of it.
        rig.Root.Rotation = new Vector3(0, surface == null ? yaw : state.Surface.Yaw,
            state.Surface.Crossing ? 0 : state.Turning.Bank);
        state.MarkInRig = state.Mark is Vector3 mark ? rig.Root.Transform.AffineInverse() * mark : null;
        return pose;
    }

    /// <summary>Draws the actor in its standing pose, settling its feet onto the steps while at a cabin door.</summary>
    private static void ShowStanding(ActorRig rig, ActorState state, Pose pose, string? tool, bool torch,
        DoorShown? door, float dt, bool barrel, string? vessel, bool filled = false,
        bool leftHeld = false, bool rightHeld = false, CaveGait? gait = null, LocalCombatWindup.Drawing windup = default) {
        Vector3? jamb = null;
        if (door is DoorShown at) {
            (pose, jamb) = DoorwayView.StandAt(pose, state, at, state.OnSteps ? dt : StairSteps.Settle);
            rig.Root.Position += Vector3.Up * state.Lift;
            state.OnSteps = true;
        } else { state.Lift = 0; state.LiftSpeed = 0; state.OnSteps = false; }
        // A barrel needs both arms, so no crossing that stows or braces is ever made while carrying one.
        if (state.Surface.StowsProps) { tool = vessel = null; torch = false; } else if (state.Surface.UsesOneHand) {
            bool? braceLeft = state.Surface.HandStepBraceLeft;
            if (braceLeft == null) {
                // Keep the bottle upright in the right hand. Otherwise keep a burning torch in the left when possible.
                bool keepTorch = torch && vessel == null;
                braceLeft = state.Surface.ChooseBraceHand(!leftHeld && !keepTorch,
                    !rightHeld && (leftHeld || keepTorch || (tool == null && vessel == null)))
                    ?? state.Surface.ChooseBraceHand(!leftHeld, !rightHeld);
            }
            if (braceLeft == true) torch = false;
            else if (braceLeft == false) tool = vessel = null;
        }
        if (tool != null && Carries(state)) pose = state.Surface.CarryTool(pose);
        // Between actions the torch arm stays raised with the forearm level, which is the angle the flame is built for.
        if (gait == null && torch && state.Action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run) pose = pose with { RaiseL = 30, OutL = 4, ElbowL = 60 };
        if (!barrel)
            pose = state.Surface.Brace(pose, rig.Root.Transform, leftFree: !leftHeld && !torch, rightFree: !rightHeld && tool == null && vessel == null);
        WeaponSwing.Frame? windupGrip = null;
        if (windup.Active) {
            pose = windup.Apply(pose, rig.Root.Rotation.Y, leftHeld || torch && !windup.Torch, rightHeld, out windupGrip);
            if (!windup.Accepted && !rightHeld && windup.Axe != null) tool = windup.Axe;
        }
        state.HipHeight = pose.HipHeight;
        if (!state.Surface.Crossing && WeaponSwing.Of(state.Action) is WeaponSwing weapon && (windup.Accepted || windupGrip == null)) {
            if (!windup.Active && gait == null && weapon.CarriesUpright && state.Blend < 1) pose = weapon.FollowGrip(pose, state.Time);
            rig.Show(pose, null, false, lit: torch);
            // A two-handed shaft tips with the bent shoulders so its second grip stays under the other fist.
            rig.ShowWeapon(weapon, state.Time, gait?.WeaponTilt, weapon == windup.Weapon ? windupGrip : null, windup.Weight);
        } else if (!windup.Accepted && windupGrip is WeaponSwing.Frame previewGrip && windup.Weapon is WeaponSwing preview) {
            rig.Show(pose, null, false, lit: torch);
            rig.ShowWeapon(preview, 0, gait?.WeaponTilt, previewGrip, windup.Weight);
        } else if (barrel) rig.HugBarrel(pose, torch);
        else if (vessel != null) WorkerWaterView.Carry(rig, pose, vessel, filled, torch);
        else if (tool != null && Carries(state) && WeaponSwing.ForItem(tool) is { CarriesUpright: true } ready) {
            rig.Show(gait == null ? ready.FollowGrip(pose, 0) : pose, null, false, lit: torch);
            rig.ShowWeapon(ready, 0, gait?.WeaponTilt);
        } else rig.Show(pose, tool, state.Action == ActorAction.Carry && !state.Surface.StowsProps, state.Action == ActorAction.Perch, torch);
        if (gait?.RightGrip is Basis aim) rig.AimRightGrip(aim);
        state.Surface.PlaceBoots(rig);
        if (state.From == ActorAction.PumpWater && state.Action == ActorAction.Idle && state.Blend < 1 && !barrel && vessel == null)
            rig.ReleasePumpHandle(1 - Ease(state.Blend));
        if (jamb is Vector3 frame) DoorwayView.HandOnFrame(rig, pose, frame, door!.Value.Grip, tool, torch);
        if (state.Turning.Look != 0) rig.Head.Rotation += new Vector3(0, state.Turning.Look, 0);
    }

    /// <summary>The sound of hands closing on a gathered thing: plants rustle and a carcass tears, while stone and water make none.</summary>
    private static string? GrabSound(ThingKind kind) => kind switch {
        ThingKind.Tree or ThingKind.Berries or ThingKind.LeafSpot or ThingKind.Farm => "rustle",
        ThingKind.WolfCorpse => "butcher_carcass",
        _ => null
    };

    /// <summary>
    /// A player stung by what they pick groans for as long as it stings, at their own spot or, for another player, at
    /// <paramref name="at"/>.
    /// A world held still by a menu keeps the last tick's sting, but stings nobody, so nobody groans.
    /// </summary>
    private void Groan(PlayerState player, Vector2? at) {
        if (!Paused && player.Stung) Sounds?.Hold("sting_groan", player.Id, at);
    }

    /// <summary>Whether the supplied building is ready for hammer work.</summary>
    private static bool Fitting(Thing? target) =>
        target is { Kind: ThingKind.Mine, MineStage: MineStage.Supplied } or { Kind: ThingKind.Pier, PierStage: PierStage.Supplied }
        or { Kind: ThingKind.MountainStairs, MountainStairStage: MountainStairStage.Supplied };

    /// <summary>Actors face into a leaf spot even when it extends under them.</summary>
    private Vector2 GatherFacing(Thing? subject, Vector2 from, ActorAction action = ActorAction.Idle) => subject switch {
        null => from,
        { Kind: ThingKind.Log } when action == ActorAction.SawLog => from + HandheldSaw.Along(subject, from),
        { Kind: ThingKind.LeafSpot or ThingKind.FallenTrunk or ThingKind.Log } => subject.Pos,
        { Kind: ThingKind.Pier } => PierSite.ConstructionTarget(subject),
        { Kind: ThingKind.Mine } => Mines.Facing(subject, from),
        { Kind: ThingKind.MountainStairs } => subject.Pos + MountainStairSegment.Of(subject).Up,
        _ => World.GatherAt(subject, from)
    };

    /// <summary>Where the rake, shovel or other tool aims during work.</summary>
    private Vector3? Mark(Thing? subject, ActorState state, ActorAction action) {
        state.PickingWall = subject is { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.UtilityTunnel } or { Kind: ThingKind.Mine, MineStage: MineStage.Open }
            or { Kind: ThingKind.MountainStairs, MountainStairStage: MountainStairStage.Marked };
        if (subject?.Kind == ThingKind.SulfurQuarry && action == ActorAction.SteelMine)
            return To3(SulfurQuarry.Strike(subject, state.Position), World.WalkingHeight(subject.Pos) + SulfurQuarry.StrikeHeight);
        if (subject is { Kind: ThingKind.MountainStairs } stair) {
            var segment = MountainStairSegment.Of(stair);
            return action == ActorAction.Hammer ? To3(segment.At(.35f), segment.BaseHeight + MountainStairSegment.TreadRise)
                : To3(segment.At(.7f), segment.BaseHeight + .65f);
        }
        if (subject == null) return null;
        if (action == ActorAction.Rake) return To3(subject.Pos);
        if (action == ActorAction.SawLog) {
            var load = HeavyLoad.Of(ThingKind.Log)!.Value;
            var along = HandheldSaw.Along(subject, state.Position);
            return To3(subject.Pos - along * (load.HalfLength - SawStroke.CutFromEnd), World.WalkingHeight(subject.Pos) + load.Height - .012f);
        }
        if (action == ActorAction.CutGroundedWood) return PropOf(subject.Id) is FallenTrunkProp trunk
            ? trunk.AxeMark : RestsAt(subject) + Vector3.Up * HeavyLoad.Of(ThingKind.Log)!.Value.Height;
        if (subject.Kind == ThingKind.Mine) {
            var passage = new MinePassage(subject);
            if (action is ActorAction.Mine or ActorAction.SteelMine) return To3(passage.StrikeFrom(state.Position), .95f);
            if (action == ActorAction.Dig) return To3(passage.StrikeFrom(state.Position));
            if (action == ActorAction.Hammer) return To3(passage.At(-.05f, passage.Across(state.Position) < 0 ? -.83f : .83f), 1.2f);
        }
        if (action == ActorAction.Hammer && subject.Kind == ThingKind.Tunnel) return TunnelProject.LiningStrike(state.Position);
        if (subject.Kind == ThingKind.Tunnel && action is ActorAction.Mine or ActorAction.SteelMine) {
            if (tunnelView.PickStrike(state.Position) is Vector3 contact) return contact;
            const float height = .95f;
            float side = Math.Clamp(TunnelTerrain.Across(state.Position), -.78f, .78f);
            return To3(TunnelTerrain.At(World.Tunnel.OpenLength + TunnelShape.FaceDepth(side, height), side), height);
        }
        if (subject is { Kind: ThingKind.Hole, Id: 0 } && action == ActorAction.Dig)
            return To3(subject.Pos, SandIsland.Dry(subject.Pos) ? SandIsland.Height(subject.Pos) : 0);
        if (!props.TryGetValue(subject.Id, out var prop)) return null;
        if (action == ActorAction.CutStoneBricks && prop is BenchProp bench) {
            var stone = bench.StoneBrickBlank;
            if (cuttingStoneBricks.Add(subject.Id) && !stone.Visible) {
                var near = bench.Body.ToLocal(To3(state.Position));
                stone.Position = new Vector3(Math.Clamp(near.X * .5f, -.35f, .35f), stone.Position.Y,
                    Math.Clamp(near.Z * .5f, -.18f, .18f));
            }
            return bench.StoneBrickCut(BrickworkProgress(subject));
        }
        return strikes.At(subject, state.Position, action, prop);
    }

    private float BrickworkProgress(Thing bench) => bench.Progress / World.Data.Recipes["stone_brick"].Seconds;

    /// <summary>Where in a grinding loop the pestle comes down and its sound plays.</summary>
    private const float GrindStrike = .03f;

    /// <summary>Feeds an actor's work into the object it works on: bellows travel, impact shakes, chips and sparks.</summary>
    private void Work(ActorState actor, Thing? subject, ActorRig rig, CombatantKind kind = default, int id = 0) {
        var action = actor.Action;
        // Grinding from the backpack works on no station: only its sound plays, where the grinder stands.
        if (subject == null) {
            if (action == ActorAction.Grind && actor.Struck(GrindStrike)) Sounds?.Play("grind_mortar", AnimationReview ? null : actor.Position);
            return;
        }
        if (action == ActorAction.PumpWater) {
            pumping[subject.Id] = Math.Max(pumping.GetValueOrDefault(subject.Id), ActorAnimation.WaterPumpPress(actor.Time));
            pumpOperators.Add((rig, actor, subject, combatReactions.At(kind, id, Elapsed)));
        } else if (action == ActorAction.Pump) {
            pumping[subject.Id] = Math.Max(pumping.GetValueOrDefault(subject.Id), Math.Clamp((ActorAnimation.PoseAt(action, actor.Time, false).Lean - 16) / 16, 0, 1));
            if (GlassBlowing.IsRecipe(subject)) glassBellows[subject.Id] = (rig, actor, combatReactions.At(kind, id, Elapsed));
        }
        if (action == ActorAction.PressLever) leverPressers[subject.Id] = (rig, actor, combatReactions.At(kind, id, Elapsed));
        if (action == ActorAction.Grind) grinding.Add(subject.Id);
        if (action == ActorAction.SawLog) {
            if (actor.Struck(SawStroke.PushEnds) && actor.Mark is Vector3 cut && World.Sees(subject.Pos))
                Burst(cut, Mat("d9b07a"), 5, 1.28f, .39f, 8, .025f);
            return;
        }
        // Hands close on what they gather twice a loop, and a rake rustles the leaves as it starts its pull.
        // Packing digs into the heap, grinding plays once a loop and a dig throws its soil aside once.
        string? handSound = action switch {
            ActorAction.Gather when actor.Struck(.22f) || actor.Struck(.72f) => GrabSound(subject.Kind),
            ActorAction.Pack when actor.Struck(.04f) => "rustle",
            ActorAction.Grind when actor.Struck(GrindStrike) => "grind_mortar",
            ActorAction.Dig when actor.Struck(ActorAnimation.DigToss) => "dig_toss",
            ActorAction.Rake when actor.Struck(RakeStroke.Contact) => "rake_leaves",
            _ => null
        };
        if (handSound != null) Sounds?.Play(handSound, AnimationReview ? null : subject.Pos);
        // The soil a dig throws aside flies off the blade.
        if (handSound == "dig_toss" && World.Sees(actor.Position)) Burst(rig.Root.Transform * rig.ShovelTip, Soil, 5, 1.6f, .5f, 9, .06f);
        float impact = ActorAnimation.StrikeShare(action) ?? action switch {
            ActorAction.Pump => .35f,
            ActorAction.PumpWater => ActorAnimation.WaterPumpBottom,
            ActorAction.Gather => .1f,
            _ => -1
        };
        if (impact < 0 || !actor.Struck(impact)) return;
        props.TryGetValue(subject.Id, out var prop);
        if (prop == null && subject is not { Kind: ThingKind.Hole, Id: 0 } and not { Kind: ThingKind.Tunnel }) return;
        var impactAt = subject.Kind is ThingKind.Tunnel or ThingKind.SulfurQuarry && actor.Mark is Vector3 hit
            ? new Vector2(hit.X, hit.Z) : World.GatherAt(subject, actor.Position);
        // What is out of sight is drawn as it was last seen, so nothing there shakes or throws chips.
        bool inSight = World.Sees(subject.Kind is ThingKind.Tunnel or ThingKind.Mine ? impactAt : subject.Pos);
        if (inSight && prop != null && action != ActorAction.CutStoneBricks && subject.Kind is not (ThingKind.Tunnel or ThingKind.Mine or ThingKind.SulfurQuarry)) prop.Shake = 1;
        // A recipe with a sound of its own is heard in place of its station's.
        string? sound = action == ActorAction.CutGroundedWood ? "chop_tree"
            : action is ActorAction.Mine or ActorAction.SteelMine || action == ActorAction.Hammer && subject.Kind == ThingKind.Tunnel ? "mine_ore"
            : action == ActorAction.Dig ? "dig_earth"
            : action is ActorAction.Pump or ActorAction.PumpWater ? "bellows_pump"
            : World.Data.Recipes.GetValueOrDefault(subject.Making)?.Sound is { Length: > 0 } made ? made
            : subject.Kind is ThingKind.Anvil or ThingKind.WeaponStation ? "anvil_work"
            : subject.Kind is ThingKind.Bench or ThingKind.Mine or ThingKind.Pier ? "bench_work"
            : subject.Kind == ThingKind.Tree && action != ActorAction.Gather ? "chop_tree"
            : null;
        if (sound != null) Sounds?.Play(sound, subject.Kind is ThingKind.Tunnel or ThingKind.Mine ? impactAt : subject.Pos);
        if (!inSight) return;
        var toward = (actor.Position - impactAt).Normalized();
        var side = To3(impactAt + toward * .35f);
        // Chips and soil fly from where the blow lands, or from the side of what is worked toward the worker where no blow is aimed.
        Vector3 Hit(float height) => actor.Mark is Vector3 mark ? mark + Vector3.Up * (height < .2f ? height : 0) : side + Vector3.Up * height;
        switch (subject.Kind) {
            case ThingKind.Tunnel when action == ActorAction.Hammer:
                Burst(Hit(1), Stone("99988d", .94f), 3, 1.2f, .45f, 9, .025f);
                break;
            case ThingKind.Bench when action == ActorAction.CutStoneBricks && prop is BenchProp bench:
                Burst(Hit(1), Stone("99988d", .94f), 4, 1.5f, .6f, 9, .034f - .005f * bench.StoneBrickStage);
                break;
            case ThingKind.FallenTrunk or ThingKind.Log: Burst(Hit(.3f), Mat("d9b07a"), 7, 2.6f, .55f, 9, .06f); break;
            case ThingKind.Tree when prop is TreeProp tree:
                Burst(Hit(1.1f), Mat("d9b07a"), 7, 2.6f, .55f, 9, .06f);
                Burst(To3(subject.Pos, 3.6f * TreePlanting.BaseScale(subject.Id) * tree.GrowthScale), Mat("5d8a3c"), 3, .6f, 1.8f, 1.2f, .09f);
                break;
            case ThingKind.SulfurQuarry:
                Burst(Hit(.5f), Mat(SulfurDeposit.Color), 6, 2.1f, .5f, 9, .055f);
                Burst(Hit(.4f), GatherDust, 3, .5f, .8f, -.3f, .13f, 1.5f);
                break;
            case ThingKind.Stone or ThingKind.Iron or ThingKind.Coal or ThingKind.Tin or ThingKind.Saltpeter or ThingKind.Mine or ThingKind.Tunnel or ThingKind.MountainStairs:
                Burst(Hit(.5f), Mat(RockColor(subject.Kind)), 6, 2.4f, .5f, 9, .07f);
                Burst(Hit(.4f), GatherDust, 3, .5f, .9f, -.3f, .16f, 1.5f);
                if (action == ActorAction.SteelMine) Burst(Hit(.5f), Sparks, 5, 3.2f, .3f, 4, .025f);
                break;
            case ThingKind.Stump or ThingKind.Bush or ThingKind.Hole:
                // The blade goes in at the foot of it and throws up soil, and a bush sheds leaves as it is rocked.
                Burst(Hit(.08f), Soil, 6, 2, .5f, 9, .06f);
                Burst(Hit(.1f), GatherDust, 2, .4f, .8f, -.3f, .14f, 1.5f);
                if (subject.Kind == ThingKind.Bush) Burst(To3(subject.Pos, .5f), Mat("5d8a3c"), 3, 1.2f, .7f, 5, .06f);
                break;
            case ThingKind.WolfCorpse: Burst(side + Vector3.Up * .3f, Mat("7a1414", .6f), 5, 1.4f, .45f, 8, .04f); break;
            case ThingKind.Berries: Burst(To3(subject.Pos, .7f), Mat("5d8a3c"), 3, 1.2f, .7f, 5, .06f); break;
            case ThingKind.Water: Burst(side + Vector3.Up * .05f, Splash, 6, 1.6f, .45f, 7, .045f); break;
            case ThingKind.Anvil when prop is AnvilProp anvil: Burst(anvil.Body.ToGlobal(anvil.Vent), Sparks, 10, 3, .35f, 5, .025f); break;
            case ThingKind.Reinforced when prop != null:
                if (subject.Heat > 10) Burst(prop.Body.ToGlobal(new Vector3(0, .9f, .5f)), Embers, 6, 1.4f, .6f, -1, .03f);
                break;
        }
    }

    /// <summary>The way a felled tree goes over: as its stump has it, or for a tree that left no stump, the way its model faces.</summary>
    private float FellToward(TreeProp tree) {
        foreach (var stump in World.ThingsOf(ThingKind.Stump)) if (stump.OfTree == tree.Id) return stump.FellToward;
        return -Mathf.DegToRad(tree.Body.RotationDegrees.Y) + MathF.PI / 2;
    }
    /// <summary>How fast a shake from a blow dies away, its share a second.</summary>
    private const float ShakeFades = 2.5f;
    /// <summary>A tree's turn as it shakes from a blow, a share <paramref name="shake"/> of the full shake.</summary>
    private Basis TreeShake(float shake) => Basis.FromEuler(new Vector3(Mathf.DegToRad(shake * MathF.Sin(Elapsed * 34) * 3), 0, Mathf.DegToRad(shake * 2 * MathF.Cos(Elapsed * 29))));
    /// <summary>
    /// Seconds a felled tree lies where it landed before its crown starts to fade, and seconds the crown takes to fade away.
    /// An axed tree's trunk stays, and sinks to the ground meanwhile.
    /// </summary>
    private const float TreeLiesSeconds = .15f, TreeFadeSeconds = .9f, TreeSinkSeconds = .7f;
    private static float TreeFallFade(TreeProp tree) => Math.Clamp((tree.Lying - TreeLiesSeconds) / TreeFadeSeconds, 0, 1);
    /// <summary>How small a rock or deposit has grown as it is mined down to its last piece, and the seconds it then takes to crumble away.</summary>
    private const float MinedSize = .55f, CrumbleSeconds = .2f;
    /// <summary>How tall a tree stands (<see cref="TreePlanting.Tallness"/>) before it tears at length as it goes over rather than cracks.</summary>
    private const float TearsFrom = .7f;
    /// <summary>How much lower a trunk thuds on a building than an axe on wood.</summary>
    private const float RoofThudPitch = .55f;
    /// <summary>How much lower and slower a tree's sounds play the taller it stands.</summary>
    private static float TreePitch(float tall) => 1.1f - .2f * tall;
    private readonly HashSet<int> seen = new();
    private readonly List<Thing> known = new();
    private readonly List<int> gone = new();
    // Models of things that left the world in front of the player, shown until they have played their way out.
    private readonly List<int> departed = new();
    private readonly List<Prop> leaving = new();
    private SaveState? builtFor;
    // How many things the world held, and the newest of them, when models were last cleared away: a tree swapped for its stump changes only the second.
    private int thingsCounted = -1, newestThing, groundedCounted = -1, newestGrounded;
    private static readonly Vector2 Nowhere = new(-1e6f, -1e6f);
    // Where the player stood when things were last drawn.
    private Vector2 sawFrom = Nowhere;
    /// <summary>Seconds a thing going out of sight is moved on by, enough to finish whatever it was doing: a tree falling, a chip flying, a door swinging.</summary>
    private const float SettleSeconds = 10;
    /// <summary>
    /// Whether a spot was in the player's sight when things were last drawn, so that a thing which has no model yet appeared there in front of them.
    /// One that appeared out of sight, or is first seen as the player walks up, shows as it now is without flying in or landing in dust.
    /// </summary>
    private bool Watched(Vector2 at) => at.DistanceTo(sawFrom) <= World.Data.SightRadius;
    /// <summary>Dark enough for cabin windows to be lit, which is all that night changes in a thing drawn as last seen.</summary>
    private bool Dark => night > .45f;

    private bool InTunnelPassage(Vector2 at) {
        float along = TunnelTerrain.Along(at);
        return along >= 0 && along <= TunnelTerrain.Length
            && (!tunnelShown || along >= tunnelView.VisibleFloor.X && along <= tunnelView.VisibleFloor.Y)
            && TunnelTerrain.OnBed(at, World.Tunnel.HalfWidthAt(at));
    }

    private bool InShownPassage(Vector2 at) => mineShown?.Contains(at) ?? InTunnelPassage(at);

    private bool DrawsAt(Vector2 at) => PassageShown ? World.Sees(at) && InShownPassage(at) : SurfaceFirstPerson || World.Sees(at);
    private bool IsShownMine(Thing t) => t.Kind == ThingKind.Mine && t.Pos == mineShown?.Cliff.MineSpot;
    private bool HiddenInMine(Thing t) => t.MineDepositOf != 0 && !mineShown.HasValue || World.Mines.CaveIns.Buried(t);
    private Vector2 PointerAnchor(Thing t) => mineShown is MinePassage passage && IsShownMine(t) ? passage.Mouth : World.Diary.At(t);
    private bool DrawsPassageThing(Thing t) => t.CaveFloor == null && (IsShownMine(t) || DrawsAt(t.Pos));
    /// <summary>Whether this window's player sees a thing now: in the valley from the valley, in the caves from its level of them.</summary>
    private bool InSight(Thing t) => t.CaveFloor != null ? World.Caves.Sees(t) : World.Sees(t.Pos);
    private bool DrawsWorker(Worker w) => PassageShown
        ? World.Sees(w) && InShownPassage(w.Pos)
        : SurfaceFirstPerson ? !World.Ferries.Hides(w) : World.Sees(w);

    private void CollectDrawnThings(List<Thing> into, bool everything) {
        if (!everything && !mineShown.HasValue) {
            World.CollectKnown(into);
            if (tunnelShown) into.RemoveAll(t => !DrawsPassageThing(t));
            return;
        }
        into.Clear();
        var me = World.Me;
        bool above = SurfaceFirstPerson && !belowShown;
        foreach (var thing in World.Things) {
            if (PassageShown ? !DrawsPassageThing(thing) : above && thing.CaveFloor != null) continue;
            if (Diary.ShowsTo(me, thing)) into.Add(thing);
        }
    }

    private readonly RatBurrowView ratBurrowView = new();
    private readonly OwlView owlView = new();
    private readonly CrushedAnimalsView crushedAnimals = new();

    private void SyncThings(float dt) {
        // Every model is built while a world loads, hidden until the player first sees it, so exploring builds nothing mid-game.
        // Another world, loaded or started, starts from fresh models: the old ones carry the state of things with the same ids.
        if (builtFor != World.S) {
            builtFor = World.S;
            thingsCounted = groundedCounted = -1;
            // Nothing in a world just loaded appeared in front of the player.
            sawFrom = Nowhere;
            foreach (var (_, old) in props) old.Root.QueueFree();
            props.Clear();
            foreach (var old in leaving) old.Root.QueueFree();
            leaving.Clear();
            foreach (var t in World.Things) Show(PropFor(t), false);
        }
        seen.Clear();
        bool firstPerson = SurfaceFirstPerson;
        bool everything = firstPerson || filming || EnvironmentReview && EnvironmentCenter.HasValue;
        CollectDrawnThings(known, everything);
        bool dark = Dark;
        foreach (var t in known) {
            if (HiddenInMine(t)) continue;
            seen.Add(t.Id);
            var prop = PropFor(t);
            if (RecoveryBoxObscuresFall(t)) { Show(prop, false); continue; }
            // Most of an explored valley is out of sight, drawn as it was last seen.
            // That only changes when it is seen again, by this player or another, or when night falls or lifts,
            // so such a thing is settled once and then left alone: only what is in sight is drawn every frame.
            bool live = everything || IsShownMine(t) || InSight(t);
            // The look records details remembered in fog and whether a cabin's windows light up at night.
            float progress = t.Kind == ThingKind.SawingStation ? t.Sawing.LogWood
                : t.Kind is ThingKind.Tree or ThingKind.LeafSpot ? t.TreeStage
                : t.Kind is ThingKind.Mine or ThingKind.Pier or ThingKind.WolfCorpse || t.IsDug ? t.Progress : t.Kind == ThingKind.MountainStairs ? (int)t.MountainStairStage : 0;
            int crop = t.Kind == ThingKind.Farm ? World.Farms.CropLook(t) : 0;
            var look = (t.Pos, t.Remaining, progress, t.MineStage, MinePassage.Length(t), t.MineTimberSupports, t.MineSteelSupports,
                MineCaveIns.DaysSinceIncident(t, World.Day), t.PierStage, crop,
                t.Compost, t.Kind == ThingKind.Hut && dark, live);
            // Hoofprints can fade with the clock even when the crop is drawn as last seen.
            if (prop is FarmProp farm) {
                var marks = firstPerson && !InSight(t) ? World.Remembered(t.Id) : t;
                if (marks != null && World.Farms.HasHoofprints(marks)) {
                    var at = marks.BoarHoofprintsSpot is int spot ? Farms.CropSpotOffset(marks, spot) : Vector2.Zero;
                    farm.ShowHoofprints(true, marks.BoarHoofprintsFacing - t.Rotation, at);
                } else farm.ShowHoofprints(false, 0);
            }
            if (!live && prop.Seen && prop.Look == look && prop is not FallenTrunkProp { Awaited: true }) continue;
            Show(prop, true);
            if (prop is HeavyCarryProp carried) carried.Place(World, t, live, dt);
            else if (prop is FallenTrunkProp trunk && (!prop.Seen || trunk.Awaited || prop.Look.Pos != t.Pos)) trunk.Place(World, t);
            else if (prop is not BoatProp && prop.Look.Pos != t.Pos) prop.Root.Position = RestsAt(t);
            // A change plays out only where the player was already watching, not on a thing first seen or seen again this frame.
            bool watched = live && prop.Seen && prop.Look.Live;
            // Preview distant shapes and positions without replacing the small details the overhead view remembers.
            bool closeDetails = live && (!firstPerson || World.Sees(t.Pos));
            if (prop is TentProp tent) tent.OpenRoof(!FirstPerson && !belowShown && Tent.Covers(t, World.Player));
            Animate(prop, t, live ? dt : SettleSeconds, closeDetails, watched && closeDetails);
            prop.Look = look;
        }
        // The loose stack can be drawn before or after the station. Move it once both models have been placed.
        foreach (var station in World.ThingsOf(ThingKind.SawingStation))
            if (PropOf(station.Id) is SawingStationProp { Shown: true, Sliding: true } saw) saw.ShowOutput(World, this, station);
        sawFrom = World.Player;
        departed.Clear();
        foreach (var (id, prop) in props) {
            if (seen.Contains(id) || !prop.Shown) continue;
            if (World.Find(id) != null) { Show(prop, false); continue; }
            // What was in sight a moment ago and has left the world may show how it went; anything else is cleared away below.
            if (prop.Look.Live && Departs(prop)) departed.Add(id); else Show(prop, false);
        }
        foreach (int id in departed) { leaving.Add(props[id]); props.Remove(id); }
        foreach (var felled in World.TreeFalls.Falling)
            if ((everything || DrawsAt(felled.Pos)) && !Toppling(felled.Id)) leaving.Add(MidFall(felled));
        for (int i = leaving.Count - 1; i >= 0; i--) {
            if (Depart(leaving[i], dt)) continue;
            leaving[i].Root.QueueFree(); leaving.RemoveAt(i);
        }
        // Things come and go rarely, so the models of those that left are looked for only when the count or the newest thing changes.
        int newest = World.Things.Count > 0 ? World.Things[World.Things.Count - 1].Id : 0;
        if (thingsCounted != World.Things.Count || newestThing != newest) {
            (thingsCounted, newestThing) = (World.Things.Count, newest);
            // A firebug or a diary page marks nothing on the ground, so the dressing is drawn again only when something else has come or gone.
            int last = World.Things.Count - 1;
            while (last >= 0 && !World.Things[last].TakesGround) last--;
            int grounded = 0;
            foreach (var t in World.Things) if (t.TakesGround) grounded++;
            int newestOnGround = last >= 0 ? World.Things[last].Id : 0;
            if (groundedCounted != grounded || newestGrounded != newestOnGround) {
                (groundedCounted, newestGrounded) = (grounded, newestOnGround);
                RefreshDressing();
            }
            gone.Clear();
            foreach (var (id, _) in props) if (!seen.Contains(id) && World.Find(id) == null) gone.Add(id);
            foreach (int id in gone) { props[id].Root.QueueFree(); props.Remove(id); }
        }
        FadeCanopies(dt);
    }

    private static bool AtJointSaw(Thing station, int id, Vector2 at) =>
        station.Sawing.Cutting && station.Sawing.End(id) is int end && end >= 0 &&
        at.DistanceSquaredTo(SawingStation.Stand(station, end)) < .27f * .27f;

    private Thing? JointSawOf(int id, Vector2 at) {
        foreach (var station in World.ThingsOf(ThingKind.SawingStation))
            if (AtJointSaw(station, id, at)) return station;
        return null;
    }

    private static float JointSawTime(Thing station, int id) =>
        (station.Sawing.Seconds + (station.Sawing.First == id ? 0 : SawingStation.StrokeSeconds / 2)) % SawingStation.StrokeSeconds;

    private void ShowJointSawHands(float dt) {
        foreach (var station in World.ThingsOf(ThingKind.SawingStation)) {
            if (PropOf(station.Id) is not SawingStationProp { Shown: true } saw) continue;
            for (int end = 0; end < 2; end++) {
                int id = saw.Operator(end);
                if (id == 0 || CarryingAnotherPlayer(id) || id > 0 && World.PlayerById(id) is not { Health: > 0, RespawnIn: <= 0, Mauled: false, TemperatureCollapsed: false, Shove: null, HeavyCarryId: 0 }) continue;
                if (id == World.Me.Id) saw.Grip(playerRig, player, end, World, dt);
                else if (id < 0 && crew.TryGetValue(-id, out var worker)) saw.Grip(worker.Rig, worker.State, end, World, dt);
                else if (id > 0 && others.TryGetValue(id, out var other)) saw.Grip(other.Rig, other.State, end, World, dt);
            }
        }
    }

    private void ShowRescueCarry(float dt) {
        foreach (var p in World.Players) {
            var fallen = StateOf(p.Id);
            if (fallen == null) continue;
            if (worldReplaced) fallen.RescueCarry = null;
            if (!TemperatureRescue.CanBeLifted(p) || RigOf(p.Id) is not { Root.Visible: true } patient) {
                fallen.RescueCarry = null;
                continue;
            }
            var carry = fallen.RescueCarry ??= new RescueCarryView();
            int id = p.RescueCarrier != 0 ? p.RescueCarrier : carry.Carrier;
            if (id == 0) { carry.RememberGround(patient); continue; }
            var carrier = VisibleRig(id);
            // A rescuer can start another action as soon as the server releases the player.
            // Finish lowering the patient without reaching back with hands that are busy again.
            if (p.RescueCarrier == 0) {
                var state = id > 0 ? StateOf(id) : crew.GetValueOrDefault(-id).State;
                if (state?.Action is not (ActorAction.Idle or ActorAction.Walk) || CarryingAnotherPlayer(id)) carrier = null;
            } else if (carrier == null) { fallen.RescueCarry = null; continue; }
            carry.Show(patient, carrier, p.RescueCarrier, dt);
        }
    }

    private bool CarryingAnotherPlayer(int id) {
        foreach (var p in World.Players) if (p.RescueCarrier == id) return true;
        return false;
    }

    private void ShowHeavyCarryHands(float dt) {
        Hold(playerRig, player, World.Me.HeavyCarryId);
        foreach (var worker in World.Workers)
            if (crew.TryGetValue(worker.Id, out var drawn)) Hold(drawn.Rig, drawn.State, worker.HeavyCarryId);
        foreach (var person in World.Players)
            if (person != World.Me && others.TryGetValue(person.Id, out var other)) Hold(other.Rig, other.State, person.HeavyCarryId);

        void Hold(ActorRig rig, ActorState state, int id) {
            var load = World.HeavyCarry.InHands(id);
            // The order finishes before the last few frames of lowering the beam and letting go.
            if (id == 0 && state.CarriedBeam != 0 && !worldReplaced && state.Action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run &&
                World.Find(state.CarriedBeam) is { HeavyCarried: false } resting && PropOf(resting.Id) is HeavyCarryProp { Shown: true })
                load = resting;
            if (!rig.Root.Visible || load == null || PropOf(load.Id) is not HeavyCarryProp model) {
                state.CarriedBeam = 0;
                if (rig.Root.Visible && !worldReplaced && state.CarriedLog != 0 && id == 0) {
                    foreach (var station in World.ThingsOf(ThingKind.SawingStation)) {
                        if (PropOf(station.Id) is not SawingStationProp { Shown: true } saw || saw.DeliveryId != state.CarriedLog) continue;
                        saw.Guide(rig, state, state.FarEnd, dt, World);
                        return;
                    }
                }
                state.CarriedLog = 0;
                state.HeavyCarryFeet?.Reset(); return;
            }
            bool far = id == 0 ? state.FarEnd : (state.Position - load.Pos).Dot(Vector2.FromAngle(load.Rotation)) > 0;
            state.CarriedLog = load.Kind == ThingKind.Log ? id : 0;
            state.CarriedBeam = load.Kind == ThingKind.SteelBeam ? load.Id : 0;
            state.FarEnd = far;
            model.Hold(World, rig, state, far, id == 0, dt);
        }
    }

    private static void Show(Prop prop, bool shown) {
        if (prop.Shown == shown) return;
        prop.Shown = shown; prop.Root.Visible = shown;
    }

    /// <summary>The model drawn for a thing, built when it has none or its kind changed.</summary>
    private Prop PropFor(Thing t) {
        if (props.TryGetValue(t.Id, out var prop) && prop.Kind == t.Kind) return prop;
        // A building or crate put down in front of the player lands with a puff of dust; a kind changing in place, such as a dug mine, does not.
        bool appeared = Watched(t.Pos);
        if (prop == null && appeared && (t.Kind is ThingKind.Crate or ThingKind.Barrel or ThingKind.Lantern or ThingKind.ExplosiveCharge || World.Data.Buildings.ContainsKey(t.Kind))) Plop(t.Pos, World.Footprint(t.Kind));
        if (prop != null) prop.Root.QueueFree();
        prop = WorldModels.Build(t, falling: t.Kind == ThingKind.FallenTrunk && World.TreeFalls.Find(t.OfTree) != null);
        if (!filming && prop is TreeProp tree) ShowSeason(tree, World.Season);
        // What lies in the caves stays in view when the valley is hidden.
        if (t.CaveFloor != null || t.Kind is ThingKind.Mine or ThingKind.Tunnel or ThingKind.TunnelSpot or ThingKind.TunnelFuse || InTunnelPassage(t.Pos))
            CaveMouthLight.Receive(prop.Root);
        (t.CaveFloor != null ? caves : scene).AddChild(prop.Root);
        props[t.Id] = prop;
        prop.Root.Position = RestsAt(t);
        if (prop is HumanCorpseProp body && t.HumanCorpse is { VisibleAfter: 0 } corpse) {
            body.LandAt(World.CombatCorpses.Landing(t, corpse.FallYaw));
            if (corpse.Kind != HumanCorpseKind.Courier && corpseStarts.Remove(CorpseActor(corpse), out var start)) body.StartFrom(start.Pose, prop.Root.Position);
        }
        // A fresh carcass keeps the heading of the wolf model it replaces.
        // It also waits for the killing blow to land, and is thrown back from where the wolf stood.
        if (prop is CarcassProp carcass && Dying(t.Pos) is { } dying) {
            prop.Body.Rotation = new Vector3(0, dying.Yaw, 0);
            carcass.From = dying.Root.Position - prop.Root.Position; carcass.HitIn = SwingLands(dying.Last).In;
            carcass.Wolf.FallFrom(dying);
        }
        if (prop is CarcassProp shot && t.Wound != Wound.None) {
            if (t.Wound == Wound.Crushed) { shot.Crushed = new CrushedBody(shot.Body, .9f, t.Id); shot.HitIn = 0; shot.Pool.Visible = false; }
            shot.Wolf.ShowWound(t.Wound == Wound.Crushed ? Wound.Torso : t.Wound);
            if (t.Wound.TakesLimb()) {
                // The leg flies on the way the shot threw the wolf, or lies to a side its id picks when nobody saw it fall.
                var back = new Vector2(shot.From.X, shot.From.Z);
                var away = back.LengthSquared() > .0001f ? -back.Normalized() : Vector2.FromAngle(Thing.Variation(t.Id, 36) * Mathf.Tau);
                shot.Severed = new SeveredLimb(prop.Root, WoundView.WolfLeg(), shot.From + Vector3.Up * .45f, away, t.Id);
                shot.Severed.Show(appeared ? 0 : WoundView.FlightSeconds);
            }
        }
        // A chip that appears in front of the player was knocked off the rock beside it, and flies from there.
        // Casings that appear in front of the player have just dropped out of a shotgun's opened barrels.
        if (prop is CasingsProp dropped && appeared && BreechOver(t) is Vector3 breech) dropped.Eject(dropped.Count, breech);
        if (prop is LooseProp chip && appeared) {
            if (ShotgunParts.Is(t.Kind)) {
                chip.From = To3(-ShotgunParts.Scatter(t.Id), Shotguns.MuzzleHeight);
                chip.Flight = 0;
            } else if (ChippedFrom(t) is Thing rock) {
                chip.From = To3(rock.Pos) - prop.Root.Position + Vector3.Up * .7f;
                chip.Flight = 0;
            }
        }
        // A page that appears in front of its player has just come off the tree beside it, and flutters down from its crown.
        if (prop is PageProp page && t.Kind == ThingKind.FallenPage && appeared) { page.Fall = 0; Sounds?.Play("paper_fall", t.Pos); }
        return prop;
    }

    private static (CombatantKind Kind, int Id) CorpseActor(HumanCorpse corpse) =>
        (corpse.Kind == HumanCorpseKind.Player ? CombatantKind.Player : CombatantKind.Worker, corpse.ActorId);

    private bool HumanInCamera(ActorRig rig) =>
        rig.Root.IsVisibleInTree() &&
        (camera.IsPositionInFrustum(rig.EyePosition) ||
            camera.IsPositionInFrustum(rig.Root.ToGlobal(Vector3.Up * PersonHit[0].Top * .5f)) ||
            camera.IsPositionInFrustum(rig.Root.GlobalPosition));

    /// <summary>Keeps a visible actor's last drawn pose at a fatal hit, before its live rig is removed.</summary>
    private void RememberCorpseStart(CombatantKind kind, int id, Vector2 at) {
        if (id == 0 || corpseStarts.ContainsKey((kind, id))) return;
        var rig = kind switch { CombatantKind.Player => RigOf(id), CombatantKind.Worker => crew.GetValueOrDefault(id).Rig, _ => null };
        if (rig == null || !HumanInCamera(rig)) return;
        var shown = rig.Root.GlobalTransform;
        // A stale rig from before a warp is not the body that just took the blow.
        if (new Vector2(shown.Origin.X, shown.Origin.Z).DistanceSquaredTo(at) > .64f) return;
        corpseStarts[(kind, id)] = (new(rig.ShownPose, new Transform3D(shown.Basis.Orthonormalized(), shown.Origin)), Elapsed);
    }

    /// <summary>Takes the same pose when a network snapshot reaches the window before its hit event.</summary>
    private void RememberCorpseStarts() {
        foreach (var (id, stored) in corpseStarts)
            if (Elapsed - stored.At > HumanCorpseProp.FallSeconds) corpseStarts.Remove(id);
        if (worldReplaced) return;
        foreach (var thing in World.ThingsOf(ThingKind.HumanCorpse)) {
            if (thing.HumanCorpse is not { VisibleAfter: 0 } corpse ||
                World.Time - corpse.DiedAt > HumanCorpseProp.RecoveryBoxSeconds || props.ContainsKey(thing.Id)) continue;
            var (kind, id) = CorpseActor(corpse);
            RememberCorpseStart(kind, id, thing.Pos);
        }
    }

    /// <summary>The linked surface bag appears once the new body has cleared its landing.</summary>
    private bool RecoveryBoxObscuresFall(Thing thing) =>
        thing.HumanCorpseId != 0 && thing.CaveFloor == null && Watched(thing.Pos) &&
        World.Find(thing.HumanCorpseId)?.HumanCorpse is { VisibleAfter: 0 } corpse &&
        World.Time - corpse.DiedAt < (corpse.ImpalingStag > 0 ? DeerDefense.ImpaleSeconds : HumanCorpseProp.RecoveryBoxSeconds);

    /// <summary>Whether a felled tree, split Log or dug-out stump or bush plays its way out.</summary>
    private bool Departs(Prop prop) => prop is TreeProp or HeavyCarryProp { Splitting: not null } || prop is DugProp && !BuiltOver(prop.Look.Pos);

    private readonly List<LogSplitMotion> logSplitting = new();

    private void AdvanceLogSplits(float dt) {
        if (worldReplaced) return;
        foreach (var split in World.RecentLogSplits) {
            if (World.Time - split.At > LogSplit.FreshFor
                || PropOf(split.Log) is not HeavyCarryProp { Shown: true, Look.Live: true, Splitting: null } log || !DrawsAt(log.Center)) continue;
            var cutter = split.Cutter < 0 ? crew.TryGetValue(-split.Cutter, out var worker) ? worker.State : null
                : split.Cutter == World.Me.Id ? player : others.GetValueOrDefault(split.Cutter)?.State;
            float start = cutter?.Action == ActorAction.CutGroundedWood
                ? ActorAnimation.Phase(ActorAction.CutGroundedWood, cutter.Time) * ActorAnimation.Duration(ActorAction.CutGroundedWood) : 0;
            if (start >= LogSplitMotion.Strike) { start = 0; cutter?.RestartSwing(); }
            float windup = cutter == null ? 0 : Math.Clamp(LogSplitMotion.Strike - start, .035f, .29f);
            log.Splitting = new LogSplitMotion(log, split.Cutter, cutter?.Position, start, windup);
            logSplitting.Add(log.Splitting);
        }
        for (int i = logSplitting.Count - 1; i >= 0; i--) {
            var motion = logSplitting[i];
            motion.Advance(dt);
            if (motion.Finished) logSplitting.RemoveAt(i);
        }
    }

    private LogSplitMotion? FinishLogSwing(int cutter, Vector2 at, ref ActorAction action, ref Vector2 facing, ref Thing? subject) {
        if (action is not (ActorAction.CutGroundedWood or ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Carry)) return null;
        for (int i = logSplitting.Count - 1; i >= 0; i--) {
            var motion = logSplitting[i];
            if (motion.Cutter != cutter || !motion.FinishingSwing || at.DistanceSquaredTo(motion.Center) > 1.5f * 1.5f) continue;
            action = ActorAction.CutGroundedWood;
            facing = motion.Center;
            subject = null;
            return motion;
        }
        return null;
    }

    private static Vector3 LogSplitMark(ActorState actor, LogSplitMotion motion) {
        actor.PickingWall = false;
        actor.Time = motion.SwingTime;
        if (motion.AtAimedStrike) actor.Blend = 1;
        return motion.AxeMark;
    }

    /// <summary>Whether a thing is a rock or ore deposit, mined down piece by piece until it breaks apart.</summary>
    internal static bool Mined(ThingKind kind) => kind is ThingKind.Stone or ThingKind.Iron or ThingKind.Coal or ThingKind.Tin or ThingKind.Saltpeter;

    /// <summary>The colour of a rock's chips, by the stone or ore it is.</summary>
    private static string RockColor(ThingKind kind) =>
        kind switch { ThingKind.Iron => "a35a2e", ThingKind.Tin => "b9bbb4", ThingKind.Coal => "26282b", ThingKind.Saltpeter => "ded9c8", _ => "9a9d99" };

    /// <summary>Whether a building, yard, crate or gravel path tile now lies over a spot, having cleared away the stump or bush that was there.</summary>
    private bool BuiltOver(Vector2 at) {
        if (World.GravelPaths.Laid(Terrain.TileAt(at))) return true;
        foreach (var kind in World.Structures)
            foreach (var t in World.ThingsOf(kind)) if (World.Clears(t, at)) return true;
        return false;
    }

    /// <summary>
    /// Moves on a model whose thing has left the world, and tells whether it still has more to show.
    /// A felled tree topples, raises dust where its crown lands and fades away over the stump it left.
    /// A dug out stump or bush is thrown up out of a spray of soil, tumbling over, and shrinks away as it comes down.
    /// </summary>
    private bool Depart(Prop prop, float dt) {
        switch (prop) {
            case HeavyCarryProp { Splitting: LogSplitMotion split }:
                if (!split.ShowingPieces) {
                    var rig = split.Cutter < 0 ? crew.TryGetValue(-split.Cutter, out var worker) ? worker.Rig : null
                        : split.Cutter == World.Me.Id ? playerRig : others.GetValueOrDefault(split.Cutter)?.Rig;
                    if (split.Contact(rig) is Vector3 hit) {
                        Sounds?.Play("chop_tree", split.Center);
                        Burst(hit, Mat("d9b07a"), 8, 2.6f, .48f, 9, .06f);
                    }
                }
                return split.ShowPieces(World);
            case TreeProp tree:
                // The wood gives as the tree starts to go: the tearing of a tall tree lasts about as long as its fall.
                if (tree.Falling == null) {
                    StartFall(tree);
                    Sounds?.Play(tree.Tall >= TearsFrom ? "tree_bend" : "tree_crack", prop.Look.Pos, pitch: TreePitch(tree.Tall));
                }
                var fall = tree.Falling!;
                bool clear = !fall.OnBuilding, landed = fall.Advance(dt);
                if (clear && fall.OnBuilding) Sounds?.Play("chop_tree", prop.Look.Pos, pitch: RoofThudPitch);
                if (landed) {
                    tree.Lying = 0;
                    Burst(tree.Sway.GlobalTransform * new Vector3(0, 3.5f, 0) + Vector3.Up * .3f, FallDust, 8, 1.2f, 1.1f, -.2f, .3f, 1.5f);
                    Sounds?.Play("tree_crash", prop.Look.Pos, pitch: TreePitch(tree.Tall));
                } else if (tree.Lying >= 0) tree.Lying += dt;
                // The last blow's shake carries on as it goes over.
                prop.Shake = Math.Max(0, prop.Shake - dt * ShakeFades);
                var fallen = GodotObject.IsInstanceValid(tree.FallenTrunk?.Root) ? tree.FallenTrunk : null;
                if (tree.Lying > 0 && fallen != null) tree.Sway.GlobalTransform = fallen.Sink(Mathf.SmoothStep(0, TreeSinkSeconds, tree.Lying));
                else {
                    tree.Sway.Transform = fall.Turn * tree.Swayed(TreeShake(prop.Shake));
                    fallen?.Ride(tree.Sway.GlobalTransform);
                }
                SetFade(tree.SwayParts, TreeFallFade(tree));
                return tree.Lying < TreeLiesSeconds + TreeFadeSeconds;
            case DugProp dug:
                if (dug.Out < 0) {
                    dug.Out = 0; dug.Launch = prop.Body.Transform;
                    var foot = prop.Root.Position + dug.Seat;
                    Burst(foot + Vector3.Up * .1f, Soil, 10, 2.4f, .6f, 9, .07f);
                    Burst(foot + Vector3.Up * .15f, GatherDust, 4, .6f, .9f, -.3f, .2f, 1.5f);
                    if (prop.Kind == ThingKind.Bush) Burst(foot + Vector3.Up * .5f, Mat("5d8a3c"), 6, 1.6f, .8f, 5, .06f);
                }
                dug.Out = Math.Min(Thrown.DugOutSeconds, dug.Out + dt);
                // Thrown up from the lean digging left it at.
                prop.Body.Transform = Thrown.DugOut(dug.Launch, dug.Middle, dug.Out);
                return dug.Out < Thrown.DugOutSeconds;
            default: return false;
        }
    }

    /// <summary>Whether a felled tree is drawn on its way down already, or is about to be.</summary>
    private bool Toppling(int tree) {
        foreach (var prop in leaving) if (prop is TreeProp felled && felled.Id == tree) return true;
        return false;
    }

    /// <summary>The model of a tree that was already on its way down when it came into view, such as after a load, where it has got to.</summary>
    private TreeProp MidFall(FallingTree felled) {
        var tree = (TreeProp)PropFor(new Thing { Id = felled.Id, Kind = ThingKind.Tree, TreeStage = felled.Stage, Pos = felled.Pos });
        props.Remove(felled.Id);
        Show(tree, true);
        tree.Look = tree.Look with { Pos = felled.Pos };
        StartFall(tree);
        if (tree.Falling!.Advance(World.Time - felled.StartedAt)) tree.Lying = 0;
        return tree;
    }

    /// <summary>Takes a felled tree off its stump and sets it falling the way the game has it fall, with its trunk inside it.</summary>
    private void StartFall(TreeProp tree) {
        tree.MangroveRoots?.Hide(); // The rooted stump takes over at the cut.
        var felled = World.TreeFalls.Find(tree.Id);
        float angle = felled?.Heading ?? FellToward(tree), swing = felled?.Swing ?? 0;
        foreach (var trunk in World.ThingsOf(ThingKind.FallenTrunk)) {
            if (trunk.OfTree != tree.Id) continue;
            tree.FallenTrunk = PropFor(trunk) as FallenTrunkProp;
            tree.FallenTrunk?.Place(World, trunk);
            break;
        }
        tree.Falling = WorldModels.Topple(tree.Id, tree.Scale, tree.MangroveRoots != null, angle,
            felled is { Building: not 0 } ? felled.Rests : float.PositiveInfinity, swing);
    }

    /// <summary>The opened breech of the shotgun whose reload threw these casings out: that of the reloading player nearest them.</summary>
    private Vector3? BreechOver(Thing casings) {
        Vector3? breech = null; float nearest = 4;
        foreach (var p in World.Players) {
            float off = p.Pos.DistanceSquaredTo(casings.Pos);
            if (off < nearest && shotguns.Breech(p.Id) is Vector3 at) { breech = at; nearest = off; }
        }
        return breech;
    }

    /// <summary>What a newly appeared loose piece came off, or null when no source is close enough.</summary>
    private Thing? ChippedFrom(Thing chip) {
        Thing? rock = null; float nearest = (GatherRules.ChipReach + .5f) * (GatherRules.ChipReach + .5f);
        foreach (var t in World.Things) {
            bool source = GatherRules.Of(t.Kind)?.Chip == chip.Kind || chip.Kind == ThingKind.Acorn && t.Kind == ThingKind.Stump && t.OfTree != 0;
            if (source && t.Pos.DistanceSquaredTo(chip.Pos) <= nearest) { rock = t; nearest = t.Pos.DistanceSquaredTo(chip.Pos); }
        }
        return rock;
    }

    /// <summary>Find the last visible pose of a delivered Log before its model leaves the scene.</summary>
    private void PoseSawingStation(SawingStationProp saw, Thing t, float dt, bool watched) {
        HeavyCarryProp? carried = null;
        int load = 0;
        if (watched && saw.Look.Progress == 0 && t.Sawing.LogWood > 0) {
            var drop = SawingStation.Drop(t);
            foreach (var (id, previous) in props) {
                if (previous is not HeavyCarryProp { Kind: ThingKind.Log, Shown: true, Lift: > 0 } log ||
                    log.Center.DistanceSquaredTo(drop) > .5f * .5f || World.Find(id) != null) continue;
                (carried, load) = (log, id);
                break;
            }
        }
        float floor = t.Sawing.LogWood == 0 && (saw.Look.Progress != 0 || saw.Sliding)
            ? World.WalkingHeight(t.ToWorld(SawingStation.OutputOffset)) - saw.Root.Position.Y : 0;
        saw.Step(t.Sawing, dt, watched, carried, load, floor);
        if (saw.SawdustEnd != 0)
            Burst(saw.Body.ToGlobal(new Vector3(0, 1.05f, 1.32f * saw.SawdustEnd)), Mat("d9b07a"), 8, 1.7f, .45f, 8, .029f);
    }

    /// <summary>
    /// Moves a thing's model on by <paramref name="dt"/> and shows the state of <paramref name="t"/>.
    /// A thing that is not <paramref name="live"/> is out of sight: it is drawn as remembered, with nothing that only shows while someone watches.
    /// A change plays out only when the player <paramref name="watched"/> the thing before it; otherwise the thing shows as it now is.
    /// </summary>
    private void Animate(Prop prop, Thing t, float dt, bool live, bool watched) {
        bool first = !prop.Seen, shaking = prop.Shake > 0;
        prop.Plumbing?.Show(t.ShowsPlumbing);
        // Most things in sight stand still: one that is neither shaking nor holding more or less than when last drawn needs no writing to.
        bool still = !first && !shaking && prop.Look.Remaining == t.Remaining;
        prop.Seen = true;
        prop.Shake = Math.Max(0, prop.Shake - dt * ShakeFades);
        float wobble = prop.Shake * MathF.Sin(Elapsed * 34);
        float flicker = MathF.Sin(World.Time * 13 + t.Id) * .5f + MathF.Sin(World.Time * 7.3f + t.Id * 3) * .5f;
        switch (prop) {
            case SawingStationProp saw:
                PoseSawingStation(saw, t, dt, watched);
                break;
            case CaveBlockageProp blockage:
                blockage.Pose(t, dt, watched, World.Time);
                break;
            case PierProp pier:
                PosePier(pier, t, dt, live);
                break;
            case WorkshopProp workshop:
                workshop.Sync(t, World.Workshops, live, live && t.WorkshopWork is { Builder: not 0 } work ? VisibleRig(work.Builder) : null);
                break;
            case BoatProp boat:
                PoseBoat(boat, t);
                break;
            case LanternProp lantern:
                lantern.Model.Sync(live ? Lanterns.BugCount(t.Lantern) : 0, ActorRig.TorchLightEnergy(night));
                break;
            case MountainStairProp stairs:
                stairs.Show(t.MountainStairStage);
                break;
            case TunnelMarkerProp marker when t.Kind == ThingKind.TunnelSpot:
                marker.ShowCharge(t.Remaining == 1);
                break;
            case ChargeProp charge:
                charge.Show(t, World.Time);
                break;
            case TreeProp tree:
                bool grew = tree.Stage != t.TreeStage;
                if (grew) WorldModels.ShowTreeStage(tree, t.TreeStage);
                if (first || shaking || grew)
                    tree.Sway.Transform = tree.Swayed(TreeShake(prop.Shake));
                break;
            case FirebugProp bug:
                FirebugShape.Fly(bug, t.Id, World.Firebugs.At(t), Elapsed, dt, World.TreeFalls.Downed(StruckAnimalKind.Firebug, t.Id) != null);
                break;
            case DugProp dug:
                float worked = t.Progress;
                if (still && worked == dug.Drawn) break;
                dug.Drawn = worked;
                // Digging works it loose: it leans further over with the work done, and rocks as each push of the shovel lands.
                float loose = Ease(Math.Clamp(worked / GatherRules.DigSeconds, 0, 1));
                prop.Body.RotationDegrees = new Vector3(loose * 16 + wobble * 5, dug.Yaw, wobble * 3);
                prop.Body.Position = dug.Seat + new Vector3(wobble * .02f, loose * .07f, 0);
                break;
            case CaveFindProp find:
                // Its page lies there until this player has taken it.
                if (find.Page != null) find.Page.Visible = Diary.Left(World.Me, t.Kind == ThingKind.CaveAshes ? DiaryFind.Ashes : DiaryFind.Droppings);
                break;
            case PageProp page when t.Kind == ThingKind.FloatingPage:
                var drift = World.Diary.At(t);
                prop.Root.Position = To3(drift);
                PageShape.Float(page, t.Id, Elapsed, World.LakeIce.Covered(drift));
                break;
            case PageProp page when page.Fall < PageShape.FallSeconds:
                PageShape.Fly(page, t.Id, dt);
                break;
            case CasingsProp casings when casings.Count != t.Remaining:
                // More casings on a heap have just been thrown out of a shotgun opened beside it.
                int more = t.Remaining - casings.Count;
                casings.Show(t.Remaining);
                if (more > 0 && BreechOver(t) is Vector3 opened) casings.Eject(more, opened);
                break;
            case CasingsProp casings when casings.Flying:
                casings.Fly(dt);
                break;
            case LooseProp { Sliding: true } stack:
                stack.Body.Transform = Transform3D.Identity;
                stack.Sliding = false;
                break;
            case LooseProp chip when chip.Flight < WorldModels.ChipFlight + WorldModels.ChipSettle:
                // An arc under gravity from the rock, spinning steadily round its middle, then a short skid to a stop where it lies.
                chip.Flight += dt;
                float way = Thrown.ChipWay(chip.Flight, WorldModels.ChipFlight, WorldModels.ChipSettle);
                var spin = Movement.About(new Basis(Vector3.Up, MathF.Tau * WorldModels.ChipTurns * way), chip.Middle);
                var along = new Vector3(chip.From.X, 0, chip.From.Z) * (1 - way)
                    + Vector3.Up * Thrown.ChipHeight(chip.Flight, WorldModels.ChipFlight, chip.From.Y);
                prop.Body.Transform = spin.Translated(along) * new Transform3D(chip.Rest, Vector3.Zero);
                break;
            case SulfurQuarryProp quarry when live:
                quarry.ShowStock(t.Output?[SulfurDeposit.Item] ?? 0, World.Data);
                break;
            case SulfurDepositProp deposit when !still:
                deposit.ShowStock(t.Remaining);
                break;
            case Prop rock when Mined(rock.Kind):
                // Its last piece mined while watched, the rock breaks into chips with a puff of dust and crumbles away.
                if (t.Remaining <= 0 && watched && prop.Look.Remaining > 0) {
                    rock.Crumbled = 0;
                    var middle = rock.Body.GlobalTransform * WorldModels.Bounds(rock.Body).GetCenter();
                    Burst(middle, Mat(RockColor(rock.Kind)), 14, 2.6f, .6f, 9, .08f);
                    Burst(middle + Vector3.Down * .1f, GatherDust, 7, .8f, 1.2f, -.3f, .3f, 1.6f);
                }
                if (rock.Crumbled >= 0 && rock.Crumbled < CrumbleSeconds) {
                    rock.Crumbled += dt;
                    rock.Body.Scale = Vector3.One * MinedSize * (1 - Mathf.SmoothStep(0, CrumbleSeconds, rock.Crumbled));
                    rock.Body.Visible = rock.Crumbled < CrumbleSeconds;
                    break;
                }
                if (still) break;
                if (t.Remaining > 0) rock.Crumbled = -1;
                rock.Body.Visible = t.Remaining > 0;
                rock.Body.Scale = Vector3.One * (t.Kind == ThingKind.Saltpeter ? Saltpeter.Size(t.Remaining)
                    : (MinedSize + (1 - MinedSize) * Math.Clamp(WorldModels.Fullness(t), 0, 1)) * (t.MineDepositOf != 0 ? .7f : 1));
                rock.Body.Position = new Vector3(wobble * .03f, 0, 0);
                break;
            case Prop when t.IsLoose || t.Kind is ThingKind.LeafSpot:
                if (still && prop.Look.Progress == t.TreeStage) break;
                prop.Body.Visible = t.Remaining > 0;
                float fullness = MinedSize + (1 - MinedSize) * Math.Clamp(WorldModels.Fullness(t), 0, 1);
                float width = fullness;
                if (t.Kind == ThingKind.LeafSpot) {
                    width *= TreePlanting.GrowthScale(t.TreeStage);
                    prop.Hits[0] = WorldModels.LeafSpotHit(t.TreeStage);
                }
                prop.Body.Scale = new Vector3(width, fullness, width);
                prop.Body.Position = new Vector3(wobble * .03f, 0, 0);
                break;
            case HumanCorpseProp body when !body.Settled && t.HumanCorpse is { } corpse:
                float age = Math.Max(0, World.Time - corpse.DiedAt);
                float shown = age;
                if (first && !Watched(t.Pos) && age >= corpse.VisibleAfter)
                    shown = Math.Max(shown, corpse.ImpalingStag == 0 ? HumanCorpseProp.FallSeconds : DeerDefense.ImpaleSeconds);
                var tine = corpse.ImpalingStag == 0 || shown >= DeerDefense.ImpaleSeconds ? null : valleyDeer.ImpaleTine(corpse.ImpalingStag);
                if (tine is { } worldTine) {
                    var origin = body.Root.GlobalPosition;
                    tine = (worldTine.Current - origin, worldTine.Release - origin);
                }
                body.ShowAge(shown, corpse.VisibleAfter, tine);
                break;
            case CarcassProp carcass:
                // Thrown, the carcass covers the knockback while it is in the air and stays where it lands.
                float since = t.Progress - carcass.HitIn, dying = Math.Clamp(since / WolfModel.FallSeconds, 0, 1), thrown = Math.Min(1, dying / WolfModel.ThrowShare);
                // The killing blow thuds as it lands, heard only where the player saw the wolf fall.
                if (!carcass.Landed && since >= 0) { carcass.Landed = true; if (watched) Sounds?.Play("wolf_hit", t.Pos); }
                carcass.Body.Position = carcass.From * (1 - thrown);
                carcass.Wolf.Fall(carcass.Crushed == null ? dying : Math.Min(1, dying * 2));
                if (watched || carcass.Landed) carcass.Severed?.Show(Math.Max(0, since));
                // Butchering flattens the carcass while the blood pool spreads out from under it.
                carcass.Wolf.Root.Scale = new Vector3(1, .6f + .4f * WorldModels.Fullness(t), 1) * (carcass.Crushed == null ? Vector3.One : CrushedBody.Squash(since));
                carcass.Crushed?.Show(since);
                carcass.Wolf.Root.Position = new Vector3(wobble * .03f, 0, 0);
                carcass.Pool.Scale = Vector3.One * (.2f + .8f * Ease(dying)) * (1.25f - .25f * WorldModels.Fullness(t));
                break;
            case BushProp bush:
                if (still) break;
                int berryStage = WorldModels.BerryStage(t);
                bush.Fruit.Visible = berryStage > 0;
                if (berryStage > 0) bush.Fruit.Mesh = bush.Stages[berryStage - 1];
                prop.Body.Scale = new Vector3(1 + wobble * .04f, 1 - wobble * .03f, 1 + wobble * .04f);
                break;
            case IndustrialCokeFurnaceProp casting:
                float castingHeat = casting.Heat(t, live, dt);
                ShowGlow(casting.Glow, castingHeat);
                casting.Light.LightEnergy = castingHeat * (1.6f + flicker * .24f) * (.45f + night);
                Smoke(casting, castingHeat > 0, dt, FurnaceSmoke);
                (ActorRig?, ActorState?) person = (null, null);
                if (live && t.Casting is { OperatorId: > 0 } run) {
                    if (run.Worker && crew.TryGetValue(run.OperatorId, out var operatorWorker)) person = (operatorWorker.Rig, operatorWorker.State);
                    else if (!run.Worker && run.OperatorId == World.Me.Id) person = (playerRig, player);
                    else if (!run.Worker && others.TryGetValue(run.OperatorId, out var guest)) person = (guest.Rig, guest.State);
                }
                cokeFurnaces.Update(t, casting, person, dt, watched);
                break;
            case BeehiveCokeOvenProp oven:
                float coking = oven.Burning(live && t.Processing, dt);
                ShowGlow(oven.Glow, coking);
                oven.Light.LightEnergy = coking * (1.12f + flicker * .13f) * (.45f + night);
                Smoke(oven, coking > 0 && t.Progress >= CokeOvenMotion.FirstPieceLands, dt, CokeOvenSmoke);
                ActorRig? loader = live && t.CokeOvenLoading is { } load
                    ? load.Worker ? crew.GetValueOrDefault(load.OperatorId).Rig
                        : load.OperatorId == World.Me.Id ? playerRig : others.GetValueOrDefault(load.OperatorId)?.Rig
                    : null;
                if (loader?.Root.Visible == true && t.CokeOvenLoading is { } loading) cokeOvens.Load(t, oven, loader, loading.Progress);
                else if (live && t.Processing && t.Progress < CokeOvenMotion.PourEnds) cokeOvens.FinishPour(t, oven);
                else if (oven.Pan.Root.Visible) oven.Pan.Root.Hide();
                if (live && t.CokeOvenRaking is { OperatorId: > 0 } rake && VisibleRig(rake.Worker ? -rake.OperatorId : rake.OperatorId) is { } operatorRig)
                    cokeOvens.Rake(t, oven, operatorRig, rake);
                else oven.CloseWindow();
                break;
            case FurnaceProp furnace:
                if (live) WorldModels.SyncFuel(furnace, t, World.Data);
                float smelting = furnace.Burning(t.Burn > 0, dt);
                ShowGlow(furnace.Glow, smelting);
                furnace.Light.LightEnergy = smelting * (1.1f + flicker * .25f) * (.5f + night);
                Smoke(furnace, smelting > 0, dt, FurnaceSmoke);
                break;
            case StoveProp stove:
                float cooking = stove.Burning(t.Burn > 0, dt);
                ShowGlow(stove.Glow, cooking);
                stove.Light.LightEnergy = cooking * (.9f + flicker * .25f) * (.5f + night);
                if (stove.Mortar != null && live) stove.Mortar.Visible = t.Tools != null && World.BenchTool(t, "mortar") != null && !grinding.Contains(t.Id);
                Smoke(stove, cooking > 0, dt, FurnaceSmoke);
                break;
            case WaterPumpProp pump:
                pump.ShowStroke(pumping.TryGetValue(t.Id, out float stroke) ? stroke : null, dt);
                if (live) pump.Pump.SetPressure(t.Pressure / 100);
                break;
            case ForgeProp forge:
                ShowBlowing(forge, t, live, dt);
                float heat = t.Heat / 100;
                float forging = forge.Burning(t.Burn > 0, dt);
                // Hot coals glow on their own, as the fire over them dies down.
                ShowGlow(forge.Glow, Math.Max(forging, Math.Clamp(heat / HotCoals, 0, 1)));
                forge.Light.LightEnergy = (heat * 1.5f + forging * .4f) * (1 + flicker * .15f) * (.5f + night);
                forge.Needle.RotationDegrees = new Vector3(0, 0, Mathf.Lerp(forge.Needle.RotationDegrees.Z, WorldModels.Gauge(heat), 1 - MathF.Exp(-6 * dt)));
                // Let go, the board rises back as the body that pressed it blends out of pumping.
                if (pumping.TryGetValue(t.Id, out float pressed)) (forge.Press, forge.Released) = (pressed, 0);
                else forge.Released += dt;
                float lift = 18 * (1 - forge.Press * (1 - Mathf.SmoothStep(0, 1, forge.Released / ActorAnimation.BlendSeconds)));
                forge.Lever.RotationDegrees = new Vector3(0, 0, lift);
                if (live && glassBellows.TryGetValue(t.Id, out var bellows)) {
                    var (rig, actor, reaction) = bellows;
                    float weight = Mathf.SmoothStep(0, .12f, actor.Time);
                    var pose = ActorAnimation.GlassBellows(actor.Pose, 1 - lift / 18, weight);
                    var handle = forge.Lever.GlobalTransform;
                    var spread = Vector3.Back * ForgeShape.BellowsGrip;
                    rig.Show(pose, null, false);
                    rig.HoldPumpHandle(handle * (ForgeShape.BellowsHandle + spread),
                        handle * (ForgeShape.BellowsHandle - spread), weight, reaction);
                }
                for (int i = 0; i < forge.Pleats.Length; i++) forge.Pleats[i].RotationDegrees = new Vector3(0, 0, lift * (i + 1) / (forge.Pleats.Length + 1));
                Smoke(forge, forging > 0 || heat > .3f, dt, ForgeSmoke);
                break;
            case CampfireProp campfire:
                bool burning = t.Burn > 0;
                // Out of fuel, the flames sink and shrink as the fire dies down.
                float flames = campfire.Burning(burning, dt);
                campfire.Fire.Visible = flames > 0;
                campfire.Fire.Scale = new Vector3(1 + flicker * .08f, .85f + Rising(World.Time * 9 + t.Id) * .3f, 1 - flicker * .08f) * flames;
                campfire.Fire.RotationDegrees = new Vector3(0, Elapsed * 40, 0);
                campfire.Light.LightEnergy = flames * (1.2f + flicker * .3f) * (.35f + night * 1.4f);
                if (burning && dt > 0 && Jitter() < dt * 3) Burst(RestsAt(t) + Vector3.Up * .55f, Cinders, 1, .5f, 1.1f, -1.4f, .025f);
                Smoke(campfire, flames > 0, dt, CampfireSmoke);
                break;
            case AnvilProp anvil:
                if (live) anvil.Hammer.Show(swung.Contains(t.Id) ? null : World.BenchTool(t, "hammer"));
                break;
            case WeaponStationProp station:
                if (!live) break;
                station.Chisel.Show(World.BenchTool(t, "chisel"));
                station.Hammer.Show(swung.Contains(t.Id) ? null : World.BenchTool(t, "hammer"));
                if (leverPressers.TryGetValue(t.Id, out var presser)) {
                    // The press turns to whoever works it. Its lever comes down as a shell starts, is held, and comes up as the shell is done.
                    var (rig, actor, reaction) = presser;
                    float share = t.Progress / Shotguns.PressSeconds;
                    float weight = Mathf.SmoothStep(0, .15f, actor.Time);
                    station.Face(actor.Position);
                    station.Press(ActorAnimation.LeverPressed(share) * weight, t.Processing);
                    rig.Show(ActorAnimation.LeverPress(actor.Pose, station.Pressed, weight), null, false);
                    rig.HoldPumpHandle(station.BelowKnob, station.KnobAt, weight, reaction);
                } else if (station.Pressed > 0) station.Press(Mathf.MoveToward(station.Pressed, 0, dt * 3));
                break;
            case BenchProp bench:
                // Slotted tools lie on the bench top, but for a hammer in someone's hands.
                if (!live) break;
                bool cutting = cuttingStoneBricks.Contains(t.Id);
                bench.StoneBrickBlank.Visible = cutting || t.Making == "stone_brick";
                if (!cutting && bench.StoneBrickBlank.Visible) bench.StoneBrickCut(BrickworkProgress(t));
                bench.Chisel.Show(cutting && World.BenchTool(t, "chisel") == "steel_chisel" ? null : World.BenchTool(t, "chisel"));
                bench.Hammer.Show(swung.Contains(t.Id) ? null : World.BenchTool(t, "hammer"));
                bench.Mortar.Visible = World.BenchTool(t, "mortar") != null && !grinding.Contains(t.Id);
                prop.Body.Position = new Vector3(wobble * .02f, 0, 0);
                break;
            case PileProp pile:
                // The border can be remembered, but the inventory must not be read again from outside sight.
                if (live) WorldModels.SyncPile(pile, t, World.Data);
                else pile.ShowCompostBorder(SurfaceFirstPerson ? World.Remembered(t.Id)?.Compost == true : t.Compost);
                break;
            case FarmProp farm:
                farm.Plumbing!.Water(live && t.PlumbingInstalled && t.ReceivingWater, Elapsed);
                // In first person the distant thing is live, so look up its last seen crop separately.
                var seenCrop = !live && SurfaceFirstPerson ? World.Remembered(t.Id) : t;
                int look = seenCrop == null ? 0 : World.Farms.CropLook(seenCrop);
                farm.ShowCrop(look, live ? World.Farms.WaterLevel(t) : null);
                break;
            case PackerProp packer:
                // Remembered stations carry no inventory, so they keep the crates they had when last seen.
                if (!live) break;
                for (int i = 0; i < packer.Crates.Length; i++) packer.Crates[i].Visible = i < t.Inventory["crate"];
                packer.Packing.Visible = t.Processing;
                // The heap grows toward a full one at a crate's worth.
                packer.Stock.Fill(t.Packs, t.Packs == "" ? 0 : t.Inventory[t.Packs] / (float)World.Data.CrateCapacity, World.Data);
                break;
            case RackProp rack:
                if (!live) break;
                // Each peg shows the tool in its slot.
                var layout = t.Inventory.Layout;
                for (int slot = 0; slot < rack.Pegs.Length; slot++) {
                    string held = slot < layout.Count ? layout[slot].Item : "";
                    string kind = World.ToolKind(held);
                    foreach (var (tool, hook) in rack.Pegs[slot]) hook.Visible = tool == kind;
                    if (kind == Water.BottleTool) {
                        // A bottle filled or drunk keeps its key, so the gauge follows its look.
                        string shows = Vessels.LookOf(World.Data, held, layout[slot].Units?[0]);
                        if (shows == rack.BottleLooks[slot]) continue;
                        BottleShape.SetGauge(rack.Pegs[slot][kind].GetChild<Node3D>(0), shows);
                        rack.BottleLooks[slot] = shows;
                    }
                }
                break;
            case BoxProp box:
                // Remembered boxes carry no inventory, so the lid stays as it was last seen.
                if (!live) break;
                int count = t.Inventory.Count;
                if (watched && count != box.LastCount) box.Puff = .9f;
                box.LastCount = count;
                box.Puff = Math.Max(0, box.Puff - dt);
                bool open = box.Puff > 0 || t.Id == Selection.Thing && PanelOpen && World.Reaches(t);
                if (dt > 0 && open && box.Open == 0) { Sounds?.Play("open_chest", t.Pos); box.ShutCue = null; }
                // The lid's sound is heard as it shuts, so it starts as far ahead as its loudest moment is into it.
                if (dt > 0 && !open && box.Open == 1) box.ShutCue = Sounds?.Next("close_chest");
                box.Open = Mathf.MoveToward(box.Open, open ? 1 : 0, dt / LidSeconds);
                if (box.ShutCue is Sounds.Cue shut && box.Open * LidSeconds <= Sounds.Lead(shut)) { Sounds?.Play(shut, t.Pos); box.ShutCue = null; }
                box.Lid.RotationDegrees = new Vector3(-80 * Ease(box.Open), 0, 0);
                if (box.Marker != null) {
                    box.Marker.Position = new Vector3(0, 1.2f + .08f * MathF.Sin(Elapsed * 2.5f), 0);
                    box.Marker.Rotation = new Vector3(0, Elapsed * 1.5f, 0);
                }
                // A crate being lifted rises and rocks before it goes into the backpack; let go, it drops back under gravity.
                if (t.Kind == ThingKind.Crate) {
                    float lifted = t.Id == Lifting ? Ease(LiftProgress) * CrateLift : 0;
                    if (lifted >= box.Raised) (box.Raised, box.Dropping) = (lifted, 0);
                    else { box.Dropping += Movement.Gravity * dt; box.Raised = Math.Max(lifted, box.Raised - box.Dropping * dt); }
                    float rocking = box.Raised / CrateLift;
                    prop.Body.Position = new Vector3(0, box.Raised, 0);
                    prop.Body.RotationDegrees = new Vector3(rocking * 9 * MathF.Sin(Elapsed * 18), 0, rocking * 6 * MathF.Cos(Elapsed * 15));
                }
                break;
            case BarrelProp barrel:
                if (live) {
                    barrel.SetBungOpen(openBungs.GetValueOrDefault(t.Id));
                    float barrelLift = t.Id == Lifting ? Ease(LiftProgress) : 0;
                    prop.Body.Position = Vector3.Up * (.22f * barrelLift);
                    prop.Body.RotationDegrees = new Vector3(-8 * barrelLift, 0, 3 * MathF.Sin(Elapsed * 12) * barrelLift);
                }
                break;
            case HutProp hut:
                if (live) hut.RoofBarrel.Visible = Barrel.In(t.Inventory) != null;
                // The door stands open while someone steps in or out, and shuts behind them: swung shut after a walk, slammed after a run.
                // A wolf forcing the door holds it as far open as its body has pushed it.
                if (live && World.DoorCheck.AtDoor(t.Id) is { DoorCheck: <= DoorCheckStage.Launching } caller) DoorwayView.PushDoor(hut, DoorCheckView.DoorDegrees(DoorCheckClock(caller)));
                else {
                    var through = live ? doorways.Passing(t.Id) : null;
                    if (through != null) hut.Slam = through.DoorRush;
                    if (dt > 0 && through is { DoorRush: false } && hut.Open == 0) Sounds?.Play("hut_door_normal", t.Pos);
                    // A runner's slam is picked as they start through, also when they follow straight after someone else.
                    if (dt > 0 && through is { DoorRush: true } && hut.Through != through.Id) hut.SlamCue = Sounds?.Next("hut_door_escaping");
                    if (dt > 0) hut.Through = through?.Id;
                    bool slams = through == null && hut.Slam;
                    DoorwayView.SwingDoor(hut, through != null, dt, slams ? DoorwayView.SlamSeconds : Doorways.ShutSeconds, slams);
                    // The slam is heard as the door hits its frame, so its sound starts that far ahead: for a sound that builds up longer than the slam, while the runner is still in the doorway.
                    float untilShut = through != null ? Doorways.DoorSeconds(through) - through.DoorTime + DoorwayView.SlamSeconds : hut.Open * DoorwayView.SlamSeconds;
                    if (dt > 0 && hut.SlamCue is Sounds.Cue slam && hut.Slam && untilShut <= Sounds.Lead(slam)) { Sounds?.Play(slam, t.Pos); hut.SlamCue = null; }
                }
                bool lit = Dark;
                if (lit != hut.Lit) {
                    hut.Lit = lit;
                    hut.Window.MaterialOverride = lit ? NightGlass : DayGlass;
                    hut.Light.LightEnergy = lit ? .9f : 0;
                }
                break;
            case MineProp mine:
                float stageShare = t.MineStage == MineStage.Supplied ? Math.Clamp(t.Progress / World.Mines.StageSeconds, 0, 1) : 0;
                bool finished = t.MineStage == MineStage.Open;
                bool inside = IsShownMine(t);
                var passage = new MinePassage(t);
                mine.Passage.Update(passage.OpenLength, inside && !FirstPerson, inside, t.MineTimberSupports, t.MineSteelSupports, MinePassage.ExcavatedLength(t),
                    inside ? mineCaveIn : null,
                    t.MineFittingBeam != 0 && World.Find(t.MineFittingBeam) is { Progress: > 0 } beam
                        ? new SteelSupportFitting(passage, MineSupports.NeededAt(t), beam.Progress) : null);
                int days = MineCaveIns.DaysSinceIncident(t, World.Day);
                if (mine.ShownIncidentDays != days) {
                    mine.ShownIncidentDays = days;
                    mine.IncidentBoard.Text = MineCaveIns.BoardText(days, onBoard: true);
                }
                mine.Outline.Visible = !finished && !inside;
                mine.Supplies.Visible = t.MineStage == MineStage.Supplied && !inside;
                mine.SupplyTimber.Visible = mine.Supplies.Visible || finished && live && t.Inventory[MineSupports.Timber] > 0;
                mine.Frame.Visible = finished || stageShare > 0;
                mine.Frame.Scale = new Vector3(1, finished ? 1 : Math.Max(.05f, stageShare), 1);
                mine.Fire.Visible = finished && live;
                mine.Light.LightEnergy = mine.Fire.Visible ? (.6f + flicker * .15f) * (.3f + night * 1.3f) : 0;
                break;
            case SignpostProp sign:
                bool waiting = live && OrderAt(t.Id);
                sign.Open = Mathf.MoveToward(sign.Open, waiting ? 1 : 0, dt * 3);
                sign.Flag.RotationDegrees = new Vector3(-90 * (1 - Ease(sign.Open)), 0, 0);
                break;
        }
    }

    internal static float Ease(float t) => t * t * (3 - 2 * t);

    /// <summary>Finds the pose of the blower the simulation chose, or shows a melt with nobody at the pipe.</summary>
    private void ShowBlowing(ForgeProp forge, Thing thing, bool live, float dt) {
        int blower = thing.GlassBlower;
        if (!live) { forge.Blowing.Hide(); return; }
        if (blower < 0 && crew.TryGetValue(-blower, out var worker))
            forge.Blowing.Show(thing, worker.Rig, worker.State);
        else if (blower == World.Me.Id)
            forge.Blowing.Show(thing, playerRig, player);
        else if (blower > 0 && others.TryGetValue(blower, out var guest))
            forge.Blowing.Show(thing, guest.Rig, guest.State);
        else forge.Blowing.Unattended(thing);
    }

    /// <summary>Metres a crate rises as it is lifted.</summary>
    private const float CrateLift = .35f;
    /// <summary>Seconds a chest's or crate's lid takes to open or shut.</summary>
    private const float LidSeconds = .25f;

    /// <summary>A station's glowing fire, shown as brightly as it burns, from 0 out to 1 fully, fading as it dies down.</summary>
    private static void ShowGlow(MeshInstance3D glow, float burning) {
        glow.Visible = burning > 0;
        glow.Transparency = 1 - burning;
    }

    /// <summary>The forge's heat, from 0 to 1, at which its coals glow fully on their own.</summary>
    private const float HotCoals = .05f;

    // Lookups that would otherwise capture the thing in a lambda, which allocates on every call for every thing drawn.
    private WolfModel? Dying(Vector2 at) {
        foreach (var (wolf, model) in wolves) if (!World.Wolves.Contains(wolf) && model.Last.DistanceTo(at) < 2) return model;
        return null;
    }
    /// <summary>Whether a player is pinned by a wolf beside them, which tugged them back out of a doorway, so they fall back rather than turn to it.</summary>
    private bool FallsBack(int player) => PinningWolf(player) is { LungeFrom: var lungeFrom } && lungeFrom != Vector2.Zero;
    private Wolf? PinningWolf(int player) {
        foreach (var w in World.Wolves) if (w.Pinning && w.Target == player) return w;
        return null;
    }
    private Vector2 Hunted(Wolf wolf) {
        if (wolf.Mode == WolfMode.Geologist && World.GeologicalSurveys.Outside is Worker visitor) return visitor.Pos;
        foreach (var p in World.Players) if (p.Id == wolf.Target) return p.Pos;
        return World.Player;
    }
    private bool HuntedTorchLit(Wolf wolf) {
        foreach (var p in World.Players) if (p.Id == wolf.Target) return p.TorchLit;
        return false;
    }
    /// <summary>When the blade reaches <paramref name="at"/> and where the nearest swinger stands.</summary>
    private (float In, Vector2 From) SwingLands(Vector2 at) {
        var from = World.Player;
        var (action, aim, remaining) = (pulseAction, pulseTarget, pulseRemaining);
        float best = remaining > 0 ? from.DistanceSquaredTo(at) : float.MaxValue;
        foreach (var (_, other) in others) {
            if (other.PulseRemaining <= 0) continue;
            float distance = other.State.Position.DistanceSquaredTo(at);
            if (distance >= best) continue;
            best = distance; from = other.State.Position;
            (action, aim, remaining) = (other.Pulse, other.PulseTarget, other.PulseRemaining);
        }
        float lands = remaining > 0
            ? ActorAnimation.UntilContact(action, remaining, aim, at - from, WolfBodies.WolfHalfWidth) : 0;
        return (lands, from);
    }
    private bool OrderAt(int signpost) {
        foreach (var o in World.Orders) if (o.Signpost == signpost) return true;
        return false;
    }

    // Campfire, furnace and reinforced furnace smoke: the coal forge's plume is darker, denser and wider.
    private readonly record struct SmokeStyle(float Every, Color Color, float Size, float Grow);
    private static readonly SmokeStyle CampfireSmoke = new(.5f, new Color(.62f, .62f, .6f, .38f), .14f, 2.2f);
    private static readonly SmokeStyle FurnaceSmoke = new(.3f, new Color(.58f, .58f, .56f, .42f), .14f, 2.4f);
    private static readonly SmokeStyle CokeOvenSmoke = new(.12f, new Color(.42f, .39f, .35f, .16f), .095f, 3.4f);
    private static readonly SmokeStyle ForgeSmoke = new(.16f, new Color(.36f, .36f, .36f, .55f), .2f, 2.8f);

    private void Smoke(HearthProp prop, bool active, float dt, SmokeStyle smoke) {
        // Seen from the ground by the film's camera, the puffs are flat discs.
        if (!active || dt <= 0 || filming) return;
        prop.Smoke -= dt;
        if (prop.Smoke > 0) return;
        prop.Smoke = smoke.Every;
        Burst(prop.Body.ToGlobal(prop.Vent), Flat(smoke.Color), 1, .25f, 2.4f, -.45f, smoke.Size, smoke.Grow);
    }

    private readonly List<Thing> structures = new();
    /// <summary>Trees in front of a person or a structure turn see-through instead of hiding them.</summary>
    private void FadeCanopies(float dt) {
        // The film's camera stands among the trees, where nothing needs seeing through.
        if (filming || FirstPerson) return;
        var screen = GetViewport().GetVisibleRect();
        var bounds = screen.Grow(300);
        float ppu = screen.Size.Y / camera.Size;
        ReadScreenAxes();
        structures.Clear();
        foreach (var kind in World.Structures)
            foreach (var o in World.ThingsOf(kind))
                if (bounds.HasPoint(OnScreen(o.Pos)) && seen.Contains(o.Id)) structures.Add(o);
        foreach (var t in World.ThingsOf(ThingKind.Tree)) {
            if (t.Remaining <= 0 || !bounds.HasPoint(OnScreen(t.Pos)) || !seen.Contains(t.Id) || props.GetValueOrDefault(t.Id) is not TreeProp tree) continue;
            float fade = Mathf.MoveToward(tree.Fade, tree.Canopy is not { Visible: false } && CoversSomething(t, ppu) ? .68f : 0, dt * 3);
            if (Math.Abs(fade - tree.Fade) < .001f) continue;
            tree.Fade = fade; SetFade(tree.SwayParts, fade);
        }
    }

    private bool CoversSomething(Thing tree, float ppu) {
        if (!World.Dead && TreeCoversPerson(tree, World.Player, ppu)) return true;
        if (World.GeologicalSurveys.Outside is Worker geologist && World.Sees(geologist) && TreeCoversPerson(tree, geologist.Pos, ppu)) return true;
        foreach (var w in World.Workers) if (World.Sees(w) && TreeCoversPerson(tree, w.Pos, ppu)) return true;
        foreach (var p in World.Players) if (p != World.Me && p.RespawnIn <= 0 && World.Sees(p.Pos) && TreeCoversPerson(tree, p.Pos, ppu)) return true;
        foreach (var o in structures) if (Covers(tree, o, ppu)) return true;
        return false;
    }

    private readonly List<(Vector2 At, float In)> counterHits = new(4);

    /// <summary>
    /// Shows a first-hit reaction at the local swing's contact, even if the wolf's wince update was lost.
    /// </summary>
    internal void WolfCounterHit(Vector2 at) => counterHits.Add((at, SwingLands(at).In));

    private void UpdateCounterHits(float dt) {
        for (int i = counterHits.Count - 1; i >= 0; i--) {
            var (at, left) = counterHits[i];
            if (left > dt) { counterHits[i] = (at, left - dt); continue; }
            counterHits.RemoveAt(i);
            if (DrawsAt(at)) FurAndEmbers(To3(at, .6f));
            Sounds?.Play("wolf_hit", at);
        }
    }

    /// <summary>The walkable height under a wolf's paw, made once and shared by every wolf's model.</summary>
    private Func<Vector2, float>? walkingGround;

    /// <summary>
    /// Where a wolf is drawn on the ground, which can be away from its place in the world while it turns round where it
    /// stands or hops back from a blow; null before it is drawn.
    /// </summary>
    internal Vector2? DrawnAt(Wolf wolf) => wolves.TryGetValue(wolf, out var model) ? new Vector2(model.Root.Position.X, model.Root.Position.Z) : null;

    private void SyncWolves(float dt) {
        foreach (var wolf in World.Wolves) {
            if (!wolves.TryGetValue(wolf, out var model)) {
                model = new WolfModel { Last = wolf.Pos, Yaw = ActorAnimation.Yaw(Hunted(wolf) - wolf.Pos, 0), Ground = walkingGround ??= p => World.WalkingHeight(p) };
                wolves[wolf] = model;
            }
            // A wolf in the caves is drawn with the caves, which stay in view underground; one in the valley with the valley.
            var region = wolf.CaveFloor == null ? scene : people;
            if (model.Root.GetParent() != region) {
                model.Root.GetParent()?.RemoveChild(model.Root);
                region.AddChild(model.Root);
                // Out of a crawl it stands its full height.
                model.Root.Scale = Vector3.One;
            }
            if (wolf.CaveFloor is float floor) {
                model.Root.Visible = World.Caves.Sees(wolf.Pos, floor);
                CaveDenView.Pose(model, wolf, floor, wolf.Pos.DistanceTo(model.Last), Elapsed + wolf.Id % 7, dt);
                model.Last = wolf.Pos;
                continue;
            }
            // A wolf at a blow that has just landed holds its pose, and stays drawn where the game has it, which holds it too.
            if (HitStopped(wolf.Pos)) {
                model.Root.Position = new Vector3(wolf.Pos.X, model.Root.Position.Y, wolf.Pos.Y);
                model.Last = wolf.Pos;
                continue;
            }
            var hunted = Hunted(wolf);
            var moved = wolf.Pos - model.Last;
            model.Last = wolf.Pos;
            if (wolf.DoorCheck is >= DoorCheckStage.Scratching and <= DoorCheckStage.Launching && World.Find(wolf.DoorCheckCabin) is Thing) {
                DoorCheckView.Show(wolf, model, Elapsed + wolf.Id % 7, dt, DrawsAt(wolf.Pos));
                continue;
            }
            if (wolf.Tugging && tugs.ShowTugging(wolf, model, Elapsed, dt)) continue;
            if (wolf.Side != 0 && tugs.ShowHolding(wolf, model, RigOf(wolf.Target), Elapsed, dt)) continue;
            model.Steps = null;
            if (wolf.Toppled) { ShowWolfToppled(wolf, model); continue; }
            if (wolf.Jump is { RunUp: WolfRunUp.None } jump) { ShowWolfJump(wolf, model, jump, dt); continue; }
            if (WolfCounter.Active(wolf)) { ShowWolfCounter(wolf, model, hunted, moved, dt); continue; }
            model.CounterStage = WolfCounterStage.None; model.CounterHitIn = 0;
            if (wolf.Pinning && wolf.LungeFrom != Vector2.Zero && tugs.ShowLunging(wolf, model, Elapsed, dt)) continue;
            // A blow lands and the wolf recoils: the game hops it back while it is in the air, at an even pace, so its paws never slide.
            if (wolf.Stagger > model.Stagger) {
                model.Recoiling = WolfModel.RecoilSeconds; moved = Vector2.Zero;
                FurAndEmbers(To3(wolf.Pos, .6f)); Sounds?.Play("wolf_hit", wolf.Pos);
            } else model.Recoiling = Math.Max(0, model.Recoiling - dt);
            model.Stagger = wolf.Stagger;
            bool fire = wolf.Target != 0 && World.FireDeters(wolf, hunted);
            bool follows = wolf.Following || fire;
            // A circling wolf turns its head to its player now and then.
            bool glances = (wolf.Follow == FollowStage.Circling || fire) && wolf.Flee <= 0 && (Elapsed + wolf.Id * WolfModel.GlanceApart) % WolfModel.GlanceEvery < WolfModel.GlanceSeconds;
            float glance = glances ? Math.Clamp(Mathf.AngleDifference(model.Yaw, ActorAnimation.Yaw(hunted - wolf.Pos, model.Yaw)), -WolfModel.MaxGlance, WolfModel.MaxGlance) : 0;
            model.Glance = Mathf.MoveToward(model.Glance, glance, dt * WolfModel.GlanceRate);
            bool landed = WolfSnap.Landed(wolf, model.WasAttacking) || wolf.Recover > model.Recover;
            if (landed) {
                model.LandedFor = 0;
                Sounds?.Play(Footsteps.Sound(World, wolf.Pos), wolf.Pos, pitch: .78f);
                if (World.Sees(wolf.Pos)) Burst(To3(wolf.Pos, .08f), FallDust, 3, .4f, .8f, -.25f, .14f, 1.4f);
            } else model.LandedFor += dt;
            model.WasAttacking = WolfSnap.Active(wolf);
            model.Recover = wolf.Recover;
            bool skidding = wolf.Skid > 0;
            bool committed = landed || WolfSnap.Active(wolf) || wolf.Recover > 0 || wolf.Pinning || skidding;
            bool struck = model.Recoiling > 0, fast = WolfTurns.Fast(wolf), threatening = wolf.Threaten > 0;
            // The body faces the way the game has turned it, eased between updates as its place is; the head turns ahead of
            // it toward the way the wolf means to go, and it leans into the turn.
            float faced = model.Yaw, facingYaw = ActorAnimation.Yaw(Vector2.FromAngle(wolf.Facing), model.Yaw);
            bool braking = false;
            // On its way to a cabin's door it looks the way it walks: its heading stays the one it patrols on after, and
            // where it stands still a moment its head stays as it is.
            float headYaw = wolf.DoorCheck != DoorCheckStage.Coming ? ActorAnimation.Yaw(Vector2.FromAngle(wolf.Heading), model.Yaw)
                : moved.Length() > dt * WolfTurns.MovesFrom ? ActorAnimation.Yaw(moved.Normalized(), model.Yaw) : model.Yaw + model.Turning.Look;
            if (committed || threatening || struck) {
                model.Yaw = committed || threatening ? facingYaw : Mathf.LerpAngle(model.Yaw, facingYaw, 1 - MathF.Exp(-dt * Net.GlideRate));
                model.Turning.Hold(model.Yaw); model.Root.Rotation = new Vector3(0, model.Yaw, 0);
                if (!struck) model.Glance = 0;
            } else braking = model.Face(Mathf.LerpAngle(model.Yaw, facingYaw, 1 - MathF.Exp(-dt * Net.GlideRate)),
                headYaw, moved, dt, fast, wolf.Jump?.RunUp == WolfRunUp.BackingUp);
            float turned = Mathf.AngleDifference(faced, model.Yaw);
            // Turning where it stands, it comes round about its hips, or its middle on its way to a door: the game swings its
            // middle round them or leaves it be, which is no stride.
            var swung = (ActorAnimation.Forward(model.Yaw) - ActorAnimation.Forward(faced)) * WolfTurns.HipsBehind;
            bool pivots = !fast && !committed && !struck && Math.Min((moved - swung).Length(), moved.Length()) <= dt * WolfTurns.MovesFrom;
            // Moves are judged by their pace, not by how far one frame took the wolf, so it moves alike at any frame rate.
            bool running = !pivots && moved.Length() > dt * WolfTurns.MovesFrom && !wolf.Feeding && !struck;
            bool backing = running && (wolf.Target != 0 || wolf.Mode == WolfMode.Geologist) && World.WolfTurns.Backs(wolf, moved, hunted, dt);
            float walked = moved.Length();
            // Reversing at a gallop, its body still faces the old way for a moment: it brakes rather than running backward.
            braking &= running && !backing;
            // A howling wolf has turned already and keeps its paws planted.
            bool stepsRound = pivots && wolf.Howl <= 0 && Math.Abs(turned) > WolfModel.StepsRoundFrom * dt;
            model.Root.Visible = DrawsAt(wolf.Pos);
            bool wary = follows || HuntedTorchLit(wolf);
            bool striding = WolfSnap.Winding(wolf);
            float flight = WolfSnap.FlightOf(wolf), left = WolfSnap.Remaining(wolf);
            float drive = striding ? 0 : 1 - left / flight;
            float rise = 0;
            if (!wolf.Pinning) model.Pinned = 0;
            if (model.Recoiling > 0) model.Recoil(1 - model.Recoiling / WolfModel.RecoilSeconds, dt, threatening);
            else if (threatening && !wolf.Feeding) model.Threaten(Elapsed + wolf.Id % 7, dt);
            else if (wolf.Leap > 0 && !striding) {
                model.Leap(drive, dt, jawsUp: Knockdown.Throat(Vector3.Zero, Vector2.Up, 0).Y);
                rise = Movement.Rise(drive * flight, flight);
            } else if (wolf.Feeding) {
                if (wolf.Pinning) {
                    if (model.Pinned == 0) model.Toward = -Vector2.FromAngle(wolf.Heading);
                    ActorRig? held;
                    if (wolf.Mode == WolfMode.Geologist && World.GeologicalSurveys.Visit is { Geologist: Worker visitor, Escape: { PinYaw: not null } escape }) {
                        model.Pinned = escape.DownedFor;
                        model.Toward = escape.Toward;
                        held = crew.GetValueOrDefault(visitor.Id).Rig;
                    } else {
                        model.Pinned += dt;
                        held = RigOf(wolf.Target);
                    }
                    PinAt(model, hunted, FeedingSpots.PawsOnChest(model, held), Elapsed + wolf.Id % 7, dt);
                } else model.Feed(Elapsed + wolf.Id % 7, dt, false);
            } else if (wolf.Recover > 0 && !landed) {
                // A miss: one bound on past where it bit, then it staggers where it stands.
                float bound = 1 - (wolf.Recover - WolfSnap.MissStagger) / WolfSnap.MissBound;
                model.Miss(bound, 1 - wolf.Recover / WolfSnap.MissStagger, Elapsed + wolf.Id % 7, dt);
                if (WolfSnap.Bounding(wolf)) rise = Movement.Rise(bound * WolfSnap.MissBound, WolfSnap.MissBound);
            } else if (skidding && !landed) {
                model.Brake(moved.Length(), dt);
            } else if (WolfSnap.InAir(wolf) || landed) {
                float settle = wolf.Recover > 0 ? model.LandedFor / WolfModel.SettleSeconds : 0;
                model.Snap(1, drive, settle, dt);
            } else if (stepsRound) model.Move(Math.Abs(turned) * WolfModel.TurnStep, dt, false, wary);
            else if (wolf.Howl > 0) model.Howl(1 - wolf.Howl / wolf.HowlLength, dt);
            else if (braking) model.Brake(moved.Length(), dt);
            // A wolf that picked its bite from where it stood gathers on its hind legs; one on the run takes a last stride.
            else if (striding && !running) model.Snap(1 - (left - flight) / WolfSnap.Windup, 0, 0, dt);
            else if (running) model.Move(backing ? -walked : walked, dt, striding || (wolf.Jump?.RunUp == WolfRunUp.Running || wolf.Aggressive || wolf.Galloping
                || wolf.Follow == FollowStage.Routed) && !backing, wary, striding);
            else if (wolf.Follow == FollowStage.Braced) model.Brace(Elapsed + wolf.Id % 7, dt);
            else model.Stand(Elapsed + wolf.Id % 7, dt, wary);
            var stands = wolf.Pos;
            var place = To3(stands, World.WalkingHeight(stands) + rise);
            if (!wolf.Pinning) model.Toward = Vector2.Zero;
            model.Root.Position = place;
            // Only a wolf in sight has its paws set on the ground; one coming into sight stands where its pose has it.
            if (model.Root.Visible) model.Plant();
        }
        foreach (var (wolf, model) in wolves)
            if (!World.Wolves.Contains(wolf)) { model.Root.QueueFree(); wolves.Remove(wolf); }
    }

    /// <summary>Shows a wolf thrown onto its side by falling branches, and getting back to its feet.</summary>
    private void ShowWolfToppled(Wolf wolf, WolfModel model) {
        float since = Shove.KnockdownSeconds - wolf.Stagger;
        if (wolf.Stagger > model.Stagger) {
            model.FallFrom(model);
            FurAndEmbers(To3(wolf.Pos, .6f));
        }
        model.StandPlaced(wolf.Stagger);
        model.Root.Visible = DrawsAt(wolf.Pos);
        model.Root.Position = To3(wolf.Pos, World.WalkingHeight(wolf.Pos));
        model.Yaw = ActorAnimation.Yaw(Vector2.FromAngle(wolf.Facing), model.Yaw);
        model.Turning.Hold(model.Yaw); model.Glance = 0;
        model.Root.Rotation = new Vector3(0, model.Yaw, 0);
        if (since < Shove.GetUp) model.Fall(since / WolfModel.FallSeconds);
        else model.GetUp((since - Shove.GetUp) / (Shove.KnockdownSeconds - Shove.GetUp), Elapsed + wolf.Id % 7);
    }

    /// <summary>Shows a wolf jumping a ledge at the world's own time into the jump, where the game has it.</summary>
    private void ShowWolfJump(Wolf wolf, WolfModel model, WolfJump jump, float dt) {
        float t = jump.Progress;
        model.Recoiling = 0;
        model.Root.Visible = DrawsAt(wolf.Pos);
        model.Root.Position = To3(wolf.Pos, World.Footing.Of(wolf));
        model.Yaw = ActorAnimation.Yaw(jump.Forward, model.Yaw);
        model.Turning.Hold(model.Yaw); model.Glance = 0;
        model.Root.Rotation = new Vector3(0, model.Yaw, 0);
        WolfJumpPoses.Show(model, jump, t, dt);
    }

    /// <summary>Shows the two hops and puts the dust at the paws that touch or slide.</summary>
    private void ShowWolfCounter(Wolf wolf, WolfModel model, Vector2 hunted, Vector2 moved, float dt) {
        var (stage, progress) = WolfCounter.Pose(wolf);
        if (model.CounterStage == WolfCounterStage.None && stage == WolfCounterStage.Wince)
            model.CounterHitIn = SwingLands(wolf.Pos).In;
        bool changed = model.CounterStage != stage;
        int previousDust = (int)(model.CounterProgress * 4);
        model.CounterStage = stage; model.CounterProgress = progress;
        model.Recoiling = model.Recover = 0; model.WasAttacking = false; model.Stagger = wolf.Stagger;
        model.Root.Visible = DrawsAt(wolf.Pos);
        model.Root.Position = To3(wolf.Pos, World.WalkingHeight(wolf.Pos) + WolfCounter.Height(wolf));
        model.Yaw = ActorAnimation.Yaw(Vector2.FromAngle(wolf.Heading), model.Yaw);
        model.Turning.Hold(model.Yaw); model.Glance = 0;
        model.Root.Rotation = new Vector3(0, model.Yaw, 0);

        // A snapshot can reach a guest before the blow in the swing they are drawing lands.
        model.CounterHitIn = Math.Max(0, model.CounterHitIn - dt);
        if (model.CounterHitIn > 0 && stage == WolfCounterStage.Wince) {
            model.Stand(Elapsed + wolf.Id % 7, dt, true);
            if (model.Root.Visible) model.Plant();
            return;
        }
        if (stage == WolfCounterStage.Run) model.Move(moved.Length(), dt, true, false);
        else if (stage == WolfCounterStage.Face) model.Threaten(Elapsed + wolf.Id % 7, dt);
        else WolfCounterPoses.Show(model, wolf, hunted, stage, progress, dt);
        if (!model.Root.Visible) return;
        model.Plant();
        if (changed && stage is WolfCounterStage.Slide or WolfCounterStage.Pivot)
            Sounds?.Play(Footsteps.Sound(World, wolf.Pos), wolf.Pos, pitch: .76f);
        if (stage == WolfCounterStage.Slide && (changed || (int)(progress * 4) > previousDust))
            CounterDust(model, 0, 1);
        else if (stage == WolfCounterStage.Pivot) {
            if (changed) CounterDust(model, 0, 1);
            else if (progress > .36f && (int)(progress * 4) > previousDust) CounterDust(model, 2, 3);
        }
    }

    private void CounterDust(WolfModel model, int left, int right) {
        Burst((model.Root.Transform * model.SolePoint(left, 4)) with { Y = .05f }, FallDust, 2, .65f, .65f, -.25f,
            .095f, 1.4f);
        Burst((model.Root.Transform * model.SolePoint(right, 4)) with { Y = .05f }, FallDust, 2, .65f, .65f, -.25f,
            .095f, 1.4f);
    }

    /// <summary>Seconds into its door check at a cabin a wolf is drawn at, or as the world has it for one not drawn at the door yet.</summary>
    private float DoorCheckClock(Wolf wolf) => wolves.TryGetValue(wolf, out var model) && model.Motion == WolfMotion.Door ? model.DoorCheckClock : DoorCheckPath.Clock(wolf.DoorCheck, wolf.DoorCheckTime);

    /// <summary>Seconds a player left inside a cabin goes on seeing the one a wolf takes out of it.</summary>
    private const float TakenOutSeconds = .9f;

    /// <summary>
    /// Shows the player inside a cabin what a wolf forcing its door looks like from in there: the wolves at the door, and
    /// for a moment the player the wolf takes out.
    /// </summary>
    private void SyncInsideDoorPOV() {
        InsideDoorPOV.Clear();
        if (World.Sheltered != 0 && World.DoorCheck.AtDoor(World.Sheltered) is { DoorCheck: >= DoorCheckStage.Prying } caller && props.TryGetValue(World.Sheltered, out var prop) && prop is HutProp hut) {
            var taken = caller.DoorCheck == DoorCheckStage.TakingOut ? World.PlayerById(caller.Target) : null;
            if (caller.DoorCheck != DoorCheckStage.TakingOut || taken is { Door: Doorway.Tugged, DoorTime: < TakenOutSeconds }) {
                InsideDoorPOV.Show(hut);
                if (wolves.TryGetValue(caller, out var lead)) InsideDoorPOV.Add(lead);
                foreach (var wolf in World.Wolves)
                    if (wolf != caller && (wolf.DoorCheckCabin == World.Sheltered || taken != null && wolf.Target == taken.Id) && wolves.TryGetValue(wolf, out var model)) InsideDoorPOV.Add(model);
                if (taken != null && RigOf(taken.Id) is ActorRig rig) InsideDoorPOV.Add(rig, ShirtOf(taken));
            }
        }
        InsideDoorPOV.Finish();
    }

    /// <summary>
    /// Poses a wolf pinning the player it hunts, <see cref="WolfModel.Pinned"/> seconds after its jaws reached their throat: reared
    /// up to hold it as they go down, then leaning to keep its jaws on it where they lie, with its forepaws at <paramref name="chest"/>.
    /// </summary>
    private static void PinAt(WolfModel model, Vector2 hunted, (Vector3 Left, Vector3 Right)? chest, float time, float dt) {
        var throat = Knockdown.Throat(model.StandsAt(hunted), model.Toward, model.Pinned);
        bool lying = model.Pinned > ActorAnimation.FallBackSeconds;
        model.Feed(time, dt, true, model.Pinned / ActorAnimation.FallBackSeconds, chest: chest, jawsUp: lying ? null : throat.Y - model.StandsAt(new Vector2(model.Root.Position.X, model.Root.Position.Z)).Y, jaws: lying ? model.Root.Transform.AffineInverse() * throat : null);
    }

    /// <summary>The wolf a downed player pushes at: the one knocking them down or pinning them, as drawn, or null.</summary>
    private WolfModel? HoldingOff(int player) {
        foreach (var w in World.Wolves)
            if (w.Target == player && w.Pinning && wolves.TryGetValue(w, out var model)) return model;
        return null;
    }

    /// <summary>The model a wolf is drawn with, or null for one not drawn yet.</summary>
    internal WolfModel? ModelOf(Wolf wolf) => wolves.GetValueOrDefault(wolf);
    /// <summary>The rig of a player as drawn, or null.</summary>
    internal ActorRig? RigOf(int id) => id == World.Me.Id ? playerRig : others.TryGetValue(id, out var other) ? other.Rig : null;
    /// <summary>How a player is drawn, or null for one not drawn yet.</summary>
    private ActorState? StateOf(int id) => id == World.Me.Id ? player : others.TryGetValue(id, out var other) ? other.State : null;

    /// <summary>Tufts of fur knocked loose by a hit, and embers off a burning torch.</summary>
    private void FurAndEmbers(Vector3 at) {
        Burst(at, Mat("6f746c"), 5, 1.8f, .5f, 6, .045f);
        if (World.TorchFlare > 0) Burst(at, Embers, 9, 2.8f, .35f, 3, .03f);
    }

    private readonly Dictionary<Node, float> fades = new();
    /// <summary>Rounds a fade to tenths and records it for the node, returning false when the node already shows that step.</summary>
    private bool FadeStep(Node node, float transparency, out float step) {
        step = MathF.Round(transparency * 10) / 10;
        if (fades.GetValueOrDefault(node) == step) return false;
        fades[node] = step; return true;
    }

    /// <summary>Fades a model through its gathered parts, which walks no nodes.</summary>
    private void Fade((MeshInstance3D Mesh, Material Material)[] parts, Node node, float transparency) {
        if (FadeStep(node, transparency, out float step)) SetFade(parts, step);
    }

    /// <summary>Water thrown up where someone lands in it, with the sound of it.</summary>
    private void SplashAt(Vector2 at) {
        Burst(StandsAt(at) with { Y = CoastView.LevelAtTide(World.Beach.Tide) + .05f }, Splash, 9, 2.2f, .5f, 7, .05f);
        Sounds?.Play("footsteps_water", at);
    }

    private void NetSplash(Vector3 at) => Burst(at, Splash, 4, 1.65f, .29f, 8.5f, .039f, floor: at.Y - .022f);

    private void SyncCarts(float dt) {
        // Carts whose trip ended go back to the pool first, so an order starting the same frame finds one.
        foreach (var (order, cart) in carts)
            if (!World.Orders.Contains(order)) { cart.Root.Visible = false; cart.StandCourier(); carts.Remove(order); idleCarts.Push(cart); }
        foreach (var order in World.Orders) {
            if (!carts.TryGetValue(order, out var cart)) {
                // An order beyond Town's carts, such as an edited save's, gets a new one.
                cart = idleCarts.Count > 0 ? idleCarts.Pop() : NewCart();
                cart.Distance = 0; cart.Last = order.Pos; cart.Wading = 0;
                cart.Yaw = ActorAnimation.Yaw(Terrain.Seaward, 0);
                carts[order] = cart;
            }
            var deck = ferries.Stand(World, order, out _);
            var step = order.Pos - cart.Last;
            float moved = order.Passage == Passage.Aboard ? 0 : step.Length();
            cart.Last = order.Pos;
            // The courier pulls the cart the way it moves; aboard, it stands along the deck, turned round in Town for the way home.
            if (order.Passage == Passage.Aboard && World.Ferries.Find(order.Ferry) is FerryState ridden) {
                var bow = World.Ferries.PoseOf(ridden).Bow;
                cart.Yaw = ActorAnimation.Yaw(order.Back ? bow : -bow, 0);
            } else if (moved > .0005f) cart.Yaw = Mathf.LerpAngle(cart.Yaw, ActorAnimation.Yaw(step, cart.Yaw), 1 - MathF.Exp(-10 * dt));
            cart.Distance += moved;
            cart.Root.Position = deck ?? To3(order.Pos, World.WalkingHeight(order.Pos));
            cart.Root.Rotation = new Vector3(0, cart.Yaw, 0);
            cart.Root.Visible = DrawsAt(order.Pos) && !World.Ferries.Hides(order);
            cart.Roll(cart.Distance);
            // The courier walks with arms trailing back to the cart handle, and wades where the water is deep.
            cart.Wading = Mathf.MoveToward(cart.Wading, deck == null ? Wading.Share(World.WaterDepth(order.Pos)) : 0, dt * 2.5f);
            ShowCourierFall(order, cart, dt);
            var walk = moved > .0005f ? ActorAnimation.PoseAt(ActorAction.Walk, ActorAnimation.Advance(ActorAction.Walk, 0, cart.Distance), true)
                : ActorAnimation.PoseAt(ActorAction.Idle, 0, false);
            var stride = ActorAnimation.Waded(walk, ActorAction.Carry, cart.Wading) with { RaiseL = -22, RaiseR = -22, OutL = 12, OutR = 12, ElbowL = 8, ElbowR = 8, Lean = 10 };
            if (cart.FellAt == null) cart.Courier.Show(stride, null, false);
            // A sale leaves with its crates and returns with the payment; a purchase leaves with the payment and returns with the goods.
            cart.Load(order.Buying == order.Back ? order.Crates : 0, order.Buying && order.Back, order.Buying != order.Back);
        }
    }

    /// <summary>Knocks a cart's courier down and brings them back to its handle as they get up.</summary>
    private void ShowCourierFall(TradeOrder order, WorldModels.CartModel cart, float dt) {
        var courier = cart.Courier.Root;
        if (order.Shove is not { } shove) {
            cart.StandCourier();
            return;
        }
        if (cart.FellAt is not Vector3 stood) {
            cart.FellAt = stood = cart.Root.Transform * WorldModels.CartModel.Handle;
            cart.Fall.Yaw = cart.Yaw;
            // The fall is placed in the world, clear of the cart it was part of.
            courier.TopLevel = true;
        }
        (cart.Fall.Shove ??= new()).Show(cart.Courier, cart.Fall, World, shove with { X = stood.X, Y = stood.Z }, lit: false, dt);
    }

    private WorldModels.CartModel NewCart() {
        var cart = new WorldModels.CartModel();
        cart.Root.Visible = false; scene.AddChild(cart.Root);
        return cart;
    }

    private void UpdateMarkers() {
        if (EnvironmentReview || HideMarkers) {
            playerRing.Visible = placeTile.Visible = tunnelOutline.Visible = false;
            return;
        }
        playerRing.Visible = !World.Dead && !World.Me.IceFall.HasValue && Layer == Layer.Surface && !FirstPerson && !CoveredView && World.Me.BoatId == 0 && World.Me.PierShed == 0;
        playerRing.Position = To3(World.Player, (player.Surface.Ready ? player.Surface.Height : World.WalkingHeight(World.Player)) + .015f);
        bool showTunnel = Placing == ThingKind.Tunnel && Layer == Layer.Surface && !belowShown && World.Tunnel.Stage == TunnelStage.Unmarked;
        if (tunnelOutline.Visible != showTunnel) tunnelOutline.Visible = showTunnel;
        if (showTunnel) {
            var tint = World.Construction.PlacementBlock(ThingKind.Tunnel, TunnelProject.Marker) == null
                ? TunnelOutlineValid : TunnelOutlineBlocked;
            if (tunnelOutline.MaterialOverride != tint) tunnelOutline.MaterialOverride = tint;
        }
        float floor = belowShown ? World.Caves.Floor : 0;
        removalMark.Update(World, Removal);
        var ground = DiggingAt.GetValueOrDefault();
        var kind = Placing.GetValueOrDefault();
        bool digging = kind == ThingKind.Hole;
        bool canPoint = Placing != null && Layer == Layer.Surface
            && (DiggingAt.HasValue || TryGroundPoint(Mouse, out ground, raisedSand: digging || kind == ThingKind.GravelPath, tunnelPlan: kind == ThingKind.Tunnel, mountainStairPlan: kind == ThingKind.MountainStairs));
        bool supportPlan = MineSupports.IsPlan(kind);
        var support = canPoint && supportPlan ? World.Mines.SupportAt(ground) : null;
        if (supportPlan) canPoint = World.Me.TimberFitting == null && support is MineSupports.Site site &&
            (kind == ThingKind.TimberSupport ? !MineSupports.HasTimber(site.Mine, site.Depth) : site.Depth >= MineSupports.TimberLimit && !MineSupports.HasSteel(site.Mine, site.Depth));
        var at = canPoint ? support?.Position ?? World.Construction.Snap(kind, kind == ThingKind.MountainStairs ? ground : ground.Round()) : Vector2.Zero;
        bool sand = canPoint && digging && Beach.IsSand(at);
        placeTile.Visible = canPoint && !supportPlan && (!digging || sand);
        var shown = !canPoint || sand ? null : kind == ThingKind.Mine ? mineGhosts[Cliff.Nearest(at).Ore] : ghosts[kind];
        if (shown != ghost) {
            if (ghost != null) ghost.Root.Visible = false;
            if (shown != null) shown.Root.Visible = true;
            ghost = shown;
        }
        if (!canPoint) return;
        float rotation = kind == ThingKind.Pier ? PierSite.RotationAt(at) : PlacingRotation;
        var checkedAt = kind == ThingKind.Pier ? ground.Round() : at;
        bool valid = digging ? World.Holes.Block(at) == null : World.Construction.PlacementBlock(kind, checkedAt, rotation: rotation) == null;
        if (kind == ThingKind.MountainStairs && shown != null) {
            var segment = World.MountainStairs.PlanAt(at, rotation);
            floor = segment.BaseHeight;
            if (Math.Abs(segment.Bend) > MountainStairSegment.MaxBend) segment = segment with { Bend = 0 };
            if (stairGhostSegment != segment) {
                if (stairGhostSteps != null) {
                    shown.Body.RemoveChild(stairGhostSteps);
                    stairGhostSteps.QueueFree();
                }
                stairGhostSteps = MountainStairProp.BuildSteps(shown.Body, segment);
                MountainStairProp.SetPreview(stairGhostSteps, true);
                stairGhostSegment = segment;
                shown.Tint = null;
            }
        } else if (PickingCraterFloor && VolcanoCrater.FloorAt(at).HasValue) floor = World.WalkingHeight(at);
        var surface = kind == ThingKind.GravelPath && sandIsland.Visible
            ? SandIslandView.TileSurface(at) : new Transform3D(Basis.Identity, To3(at, floor));
        if (placeTile.Visible) {
            placeTile.Transform = surface.Translated(Vector3.Up * (sand && SandIsland.Dry(at) ? SandIsland.Height(at) + .04f : sand ? .023f : .02f));
            float size = sand ? 1 : kind == ThingKind.Tent ? Tent.Size : PlacementSize;
            placeTile.Scale = new Vector3(size / PlacementSize, 1, size / PlacementSize);
            placeTile.MaterialOverride = valid ? GhostValid : GhostBlocked;
        }
        if (shown == null) return;
        if (shown.Tint != valid) { SetOverride(shown.Root, valid ? GhostValid : GhostBlocked); shown.Tint = valid; }
        shown.Root.Transform = kind == ThingKind.Mine ? surface : surface.RotatedLocal(Vector3.Up, -rotation);
        if (kind == ThingKind.Mine) shown.Body.Rotation = MineModel.Yaw(Cliff.Nearest(at).Face);
        if (support is MineSupports.Site timber) shown.Body.Rotation = MineModel.Yaw(timber.Passage.Cliff.Face);
    }

    /// <summary>Builds a hidden, faded ghost of every building and placeable item, so picking one in build mode compiles nothing mid-game.</summary>
    private void BuildGhosts() {
        Prop Ghost(ThingKind kind, Vector2 at) {
            var built = kind is ThingKind.Hole or ThingKind.MountainStairs ? new Prop() : WorldModels.Build(new Thing { Kind = kind, Pos = at });
            if (kind == ThingKind.Hole) TreePlantingShape.Outline(built.Body);
            if (built is MineProp mine) mine.Passage.Visible = mine.Supplies.Visible = mine.SupplyTimber.Visible = mine.Fire.Visible = false;
            if (built is WorkshopProp workshop) workshop.ShowCheckoutOutline();
            SetFade(built.Root, .35f);
            NoShadows(built.Root);
            built.Root.Visible = false;
            marks.AddChild(built.Root);
            return built;
        }
        foreach (var kind in World.Data.Buildings.Keys) if (kind != ThingKind.Mine) ghosts[kind] = Ghost(kind, Vector2.Zero);
        ghosts[ThingKind.Crate] = Ghost(ThingKind.Crate, Vector2.Zero);
        ghosts[ThingKind.Barrel] = Ghost(ThingKind.Barrel, Vector2.Zero);
        ghosts[ThingKind.Lantern] = Ghost(ThingKind.Lantern, Vector2.Zero);
        ghosts[ThingKind.ExplosiveCharge] = Ghost(ThingKind.ExplosiveCharge, Vector2.Zero);
        ghosts[ThingKind.Hole] = Ghost(ThingKind.Hole, Vector2.Zero);
        foreach (var ore in Cliff.Ores) mineGhosts[ore] = Ghost(ThingKind.Mine, Cliff.Of(ore).MineSpot);
    }

    /// <summary>What the remove selector has turned red: the building or gravel path tile it points at, while that is in reach.</summary>
    public Removal RemovalShown => removalMark.Shown;
    /// <summary>The visible placement preview's model, while a plan or container is being placed.</summary>
    internal Node3D? PlacementGhost => ghost?.Root;
    /// <summary>The sand square highlighted by the selected shovel.</summary>
    internal Vector2I? SandTarget => placeTile.Visible && Placing == ThingKind.Hole && ghost == null
        ? Terrain.TileAt(new Vector2(placeTile.Position.X, placeTile.Position.Z)) : null;

    // Strong sun against weak ambient light keeps shaded sides and shadows dark enough to show shapes.
    private const float DaySun = 1, DayAmbientEnergy = .22f;
    private static readonly Color NoonLight = new("ffeccc"), LowSunLight = new("ffb070"), MoonLight = new("8296d6");
    private static readonly Color DayAmbient = new("c7d3dc"), LowSunAmbient = new("d9c3ad"), NightAmbient = new("33447a");
    private static readonly Color NightGround = new("1b2733");
    /// <summary>Full moonlight is faint, so night stays dark with barely a shadow.</summary>
    private const float MoonEnergy = .05f;
    /// <summary>Night's ambient light without a moon: dark enough that fires and torches matter.</summary>
    private const float NewMoonAmbient = .1f;

    /// <summary>The sky light last written.</summary>
    private (Color Ambient, Color Ground) skyLightColors;

    /// <summary>
    /// A review scene's own time on the world's clock to light the world for, so wolves, which are out only from dusk, can be
    /// looked at in daylight.
    /// </summary>
    public float? LitAt;

    /// <summary>Lights the world for <paramref name="time"/> on the world's clock.</summary>
    private void UpdateLighting(float time) {
        // The sun rises at dawn and sets halfway through dusk, then the moon takes the same path until dawn.
        // Each fades out near the horizon, so the hand-over at sunset moves no visible shadow.
        float dayPhase = World.DayPhaseAt(time), dusk = World.Data.DuskStarts, sunset = World.Data.Sunset;
        // Dusk deepens into full night soon after sunset and dawn fades out, so neither boundary jumps in brightness.
        night = dayPhase >= dusk ? Mathf.SmoothStep(dusk, sunset + .02f, dayPhase) : dayPhase < .05f ? 1 - dayPhase / .05f : 0;
        var (direction, height, moon) = SkyLight.At(dayPhase, sunset);
        var lightDirection = Basis.LookingAt(-direction, Vector3.Up);
        sun.Basis = lightDirection;
        // The moon waxes and wanes over the month: a full moon lights the night sky, a new moon leaves only firelight to see by.
        float moonlight = World.MoonlightAt(time);
        sun.LightEnergy = (moon ? MoonEnergy * moonlight : Mathf.Lerp(DaySun, .08f, night)) * Mathf.SmoothStep(0, .25f, height);
        // A low sun gives warm light at sunrise and sunset.
        float low = moon ? 0 : 1 - Mathf.SmoothStep(.1f, .45f, height);
        var lightColor = NoonLight.Lerp(LowSunLight, low).Lerp(MoonLight, night);
        sun.LightColor = lightColor;
        var ambient = DayAmbient.Lerp(LowSunAmbient, low * .6f).Lerp(NightAmbient, night);
        // Sky light from above, and below it that light bounced off the grass; each write rebuilds the sky's light, so a steady sky gets none.
        if ((ambient, seasonGround) != skyLightColors) {
            skyLightColors = (ambient, seasonGround);
            var bounce = ambient * seasonGround;
            skylight.SkyTopColor = ambient; skylight.SkyHorizonColor = ambient;
            skylight.GroundHorizonColor = bounce; skylight.GroundBottomColor = bounce;
        }
        if (previewSky != null && SurfaceFirstPerson)
            previewSky.Update(lightDirection, ambient * seasonGround, lightColor, night, low, height, moon, moonlight);
        environment.AmbientLightEnergy = Mathf.Lerp(DayAmbientEnergy, Mathf.Lerp(NewMoonAmbient, .3f, moonlight), night);
        environment.BackgroundColor = seasonGround.Lerp(NightGround, night);
        // The cave mouths supply their own daylight. Deeper passages have no ambient sky light.
        if (CoveredView) {
            night = 1;
            environment.AmbientLightEnergy = belowShown && CaveReviewLight ? .55f : 0;
            environment.BackgroundColor = Colors.Black;
        }
        tunnelLight.Update(World, tunnelShown, lightColor, tunnelView.VisibleFloor);
        if (mineShown.HasValue || mineLight.Lit)
            mineLight.Show(mineShown.HasValue ? CaveDaylight.Sunlight(World.DayPhase, World.Data.Sunset) : 0,
                1, 1, lightColor, mineShown.HasValue);
    }

    /// <summary>Hides the valley and its daylight from a player in the caves, and shows them the rock round them.</summary>
    private void ShowCaves(float dt) {
        bool below = World.Caves.Underground;
        // A torch that burns the player hisses, and they groan.
        float burned = World.Me.CaveBurnAge;
        if (below && burned < burnAge - .35f) Sounds?.PlayCaveTorchBurn();
        burnAge = burned;
        // The view goes dark for a moment between the valley and the caves, and changes while it is dark.
        bool changing = below != belowShown && !worldReplaced && shade.Color.A < 1;
        shade.Color = new Color(0, 0, 0, Mathf.MoveToward(shade.Color.A, changing ? 1 : 0, dt / (changing ? ShadeIn : ShadeOut)));
        shade.Visible = shade.Color.A > 0;
        caves.Show(belowShown, To3(player.Position, player.Ground + 1), FirstPerson);
        var hunter = belowShown ? World.CaveDens.HunterOf(World.Me) : null;
        denView.Show(hunter, hunter == null ? null : ModelOf(hunter), To3(player.Position, player.Ground));
        // The camera follows the floor's rise and fall slowly, so its small steps do not shake the view.
        float floor = World.Caves.Floor;
        caveCameraFloor = belowShown && Math.Abs(floor - caveCameraFloor) < 1 ? Mathf.Lerp(caveCameraFloor, floor, 1 - MathF.Exp(-4 * dt)) : floor;
        if (below == belowShown || changing) { SyncRegion(dt); return; }
        belowShown = below;
        scene.Visible = !below;
        SyncPassageView();
        SetCoveredLighting();
        SyncRegion(dt);
    }

    private void SetCoveredLighting() {
        bool covered = CoveredView;
        if (FirstPerson) SetFirstPersonBackground(!covered);
        sun.Visible = !covered;
        environment.AmbientLightSource = !covered ? Godot.Environment.AmbientSource.Sky
            : belowShown && CaveReviewLight ? Godot.Environment.AmbientSource.Color : Godot.Environment.AmbientSource.Disabled;
        environment.AmbientLightColor = Colors.White;
        environment.ReflectedLightSource = covered ? Godot.Environment.ReflectionSource.Disabled : Godot.Environment.ReflectionSource.Sky;
        // Eyes used to the dark make more of the same torchlight.
        environment.TonemapExposure = covered ? CaveExposure : SurfaceExposure;
    }

    /// <summary>A passage switches the view at its mouth, without the fade used for the cave descent.</summary>
    private void SyncPassageView() {
        bool inTunnel = !belowShown && TunnelView.Inside(World);
        var mine = !belowShown && !World.Caves.Underground && !inTunnel ? World.Mines.PassageAt(World.Player) : null;
        if (mine is MinePassage passage && passage.Depth(World.Player) < 0) mine = null;
        bool changed = tunnelShown != inTunnel || mineShown?.Cliff != mine?.Cliff;
        tunnelShown = inTunnel;
        mineShown = mine;
        if (!changed) return;
        if (mine is MinePassage entered) {
            mineLight.Position = To3(entered.Mouth);
            mineLight.Rotation = MineModel.Yaw(entered.Cliff.Face);
        }
        caves.Visible = !PassageShown;
        SetCoveredLighting();
    }

    private void SyncMineEntrances() {
        foreach (var (cliff, plug) in minePlugs) {
            bool marked = false;
            foreach (var mine in World.ThingsOf(ThingKind.Mine)) {
                if (mine.Pos != cliff.MineSpot) continue;
                marked = true;
                break;
            }
            if (plug.Visible == marked) plug.Visible = !marked;
        }
    }

    /// <summary>Shows the ground of the side the player is on.</summary>
    private void SyncRegion(float dt) {
        var project = World.Tunnel;
        bool tunnelCut = tunnelShown && !FirstPerson;
        var cameraBack = camera.GlobalBasis.Z;
        tunnelView.Update(World, World.Player, cameraBack, tunnelCut, belowShown || mineShown.HasValue);
        terrainView.TunnelOpening(tunnelView.MountainOpening(project, false));
        if (!CoveredView) SyncMineEntrances();
        terrainView.MountainCuts(World.ThingsOf(ThingKind.MountainStairs), World.SulfurQuarry.Center);
        badlands.TunnelOpening(tunnelView.MountainOpening(project, true));
        bool steppe = !belowShown && (tunnelShown ? TunnelTerrain.Along(World.Player) > TunnelTerrain.Length * .5f : BadlandsTerrain.Contains(World.Player));
        if (steppe != badlandsShown) {
            badlandsShown = steppe;
            if (!steppe) badlands.Watch(default, default, false);
        }
        badlands.Visible = steppe && !PassageShown;
        valleyGround.Visible = !steppe && !PassageShown;
        valleyDeer.Update(World, dt, !belowShown && valleyGround.Visible, FirstPerson);
        if (steppe && !PassageShown) {
            badlands.Watch(To3(World.Player, World.WalkingHeight(World.Player)), camera.GlobalBasis.Z, true);
            badlandsWildlife.Update(World, dt, FirstPerson);
        }
        bool farInView = belowShown && MouthLightInView(BadlandsTerrain.Mouth, BadlandsTerrain.Inward);
        bool blockedInView = belowShown && MouthLightInView(ValleyCaves.Ground(ValleyCaves.FarSide), ValleyCaves.FarSideBack);
        bool entranceInView = belowShown && MouthLightInView(ValleyCaves.Entrance, ValleyCaves.Inward);
        float entranceReach = CaveView.EntranceLightViewReach;
        bool nearEntrance = !PassageShown && (!belowShown || entranceInView) && World.Player.DistanceSquaredTo(ValleyCaves.Entrance) < entranceReach * entranceReach;
        bool daylight = false;
        if (farInView || blockedInView || nearEntrance) {
            int remaining = 0;
            float age = CaveBlockage.CollapseSeconds;
            if (farInView || blockedInView)
                foreach (var stone in World.ThingsOf(ThingKind.Stone))
                    if (CaveBlockage.Is(stone)) { remaining = stone.Remaining; age = World.Time - stone.Progress; break; }
            daylight = caves.Daylight(belowShown, World.Player, CaveDaylight.Sunlight(World.DayPhase, World.Data.Sunset),
                sun.LightColor, remaining, age, farInView, blockedInView);
        } else if (caveDaylightShown) caves.Daylight(false, World.Player, 0, default, CaveDaylight.OpeningThreshold, 0, false);
        caveDaylightShown = daylight;
        bool fog = Warming || entranceInView && caves.EntranceDaylight;
        if (fog != caveFogShown) {
            caveFogShown = fog;
            environment.VolumetricFogEnabled = fog;
        }
    }

    /// <summary>Whether any of a mouth's lit passage remains on screen, including a margin at the viewport edge.</summary>
    private bool MouthLightInView(Vector2 mouth, Vector2 inward) {
        if (World.Player.DistanceSquaredTo(mouth) > CaveView.EntranceLightViewReach * CaveView.EntranceLightViewReach) return false;
        var side = inward.Orthogonal();
        Vector2 low = Vector2.Inf, high = -Vector2.Inf;
        for (int i = 0; i < 8; i++) {
            var ground = mouth + inward * ((i & 1) == 0 ? -2 : 12) + side * ((i & 2) == 0 ? -3 : 3);
            var screen = camera.UnprojectPosition(To3(ground, (i & 4) == 0 ? 0 : 3));
            low = low.Min(screen); high = high.Max(screen);
        }
        return new Rect2(low, high - low).Intersects(GetViewport().GetVisibleRect().Grow(80));
    }

    // ---------- 2D overlay: names, progress and forge heat ----------

    private readonly StyleBoxFlat tagBox = new() { BgColor = new Color(.12f, .18f, .15f, .86f), CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5 };
    private void Tag(Vector2 at, string text) {
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 14);
        overlay.DrawStyleBox(tagBox, new Rect2(at - new Vector2(size.X / 2 + 6, 18), size + new Vector2(12, 6)));
        overlay.DrawString(font, at - new Vector2(size.X / 2, 0), text, HorizontalAlignment.Left, -1, 14, TagText);
    }

    private bool BehindCamera(Vector2 at, float height = 0) => FirstPerson && camera.IsPositionBehind(To3(at, height));

    private void PaintMapReview() {
        ReadScreenAxes();
        caveMap.Draw(overlay, GetViewport().GetVisibleRect(), screenOrigin, screenX, screenZ);
        Tag(OnScreen(ValleyCaves.Ground(ValleyCaves.Campfire)) + new Vector2(-91, 35), "X3 · Campfire room");
        Tag(OnScreen(ValleyCaves.Ground(ValleyCaves.Diary)) + new Vector2(-34, -12), "X2 · Skeleton and diary");
        Tag(OnScreen(ValleyCaves.Ground(ValleyCaves.FarSide)) + new Vector2(62, 10), "Blocked far-side exit");
        for (int i = 0; i < WolfPatrols.Dens.Length; i++)
            Tag(OnScreen(WolfPatrols.Dens[i].Mouth) + new Vector2(0, -16), $"Den {i + 1}");
        Tag(OnScreen(ValleyCaves.Entrance) + new Vector2(25, -16), "X1 · Cave entrance");
        Tag(OnScreen(Terrain.Spawn) + new Vector2(0, -16), "Starting clearing");
    }

    private void PaintOverlay() {
        if (EnvironmentReview) { if (MapReview) PaintMapReview(); return; }
        if (World == null) return;
        if (FirstPerson && MouseLook) {
            var center = GetViewport().GetVisibleRect().GetCenter();
            overlay.DrawCircle(center, 4, new Color(.12f, .18f, .15f, .9f), antialiased: true);
            overlay.DrawCircle(center, 2, TagText, antialiased: true);
        }
        if (!HideMarkers && !CoveredView) PaintBurstPipes();
        if (Layer == Layer.Underground) {
            caveMap.Draw(overlay, GetViewport().GetVisibleRect(), screenOrigin, screenX, screenZ);
            var roosts = ValleyCaves.BatRoosts;
            var frame = GetViewport().GetVisibleRect();
            for (int i = 0; i < roosts.Length; i++) {
                var point = OnScreen(ValleyCaves.Ground(ValleyCaves.Map.Places[roosts[i].Chamber]));
                if (frame.HasPoint(point)) Tag(point - new Vector2(0, 9), bats.Label(World, i));
            }
            // Outline each inlet tile even before the buildings are fitted out.
            foreach (var tileCenter in pipeLayer.InletTiles) {
                var center = OnScreen(tileCenter, PipeGround.FloorY);
                float top = pipeLayer.RiserTop(tileCenter) ?? PipeGround.FloorY;
                if (top < 0)
                    overlay.DrawDashedLine(OnScreen(tileCenter), OnScreen(tileCenter, top), new Color("75b5ffb0"), 1.5f, 4, true);
                var a = (screenX + screenZ) * .42f;
                var b = (screenX - screenZ) * .42f;
                var inlet = new Color("78b6ff");
                overlay.DrawLine(center + a, center + b, inlet, 1.5f, true);
                overlay.DrawLine(center + b, center - a, inlet, 1.5f, true);
                overlay.DrawLine(center - a, center - b, inlet, 1.5f, true);
                overlay.DrawLine(center - b, center + a, inlet, 1.5f, true);
            }
            if (PointedPipe is Vector2I tile) Tag(Screen(tile, PipeGround.FloorY + .28f), "Steel pipe");
            return;
        }
        if (AnimationReview) { PaintReview(); return; }
        foreach (var kind in World.StationKinds)
            foreach (var t in World.ThingsOf(kind)) {
                if (!t.Processing || !InSight(t) || BehindCamera(t.Pos, t.CaveFloor ?? 0) || !World.Data.Recipes.TryGetValue(t.Recipe, out var r)) continue;
                var p = Screen(t.Pos, t.CaveFloor ?? 0);
                overlay.DrawRect(new Rect2(p + new Vector2(-28, 10), new Vector2(56, 5)), BarTrack);
                overlay.DrawRect(new Rect2(p + new Vector2(-28, 10), new Vector2(56 * Math.Min(1, t.Progress / r.Seconds), 5)), BarFill);
            }
        // Forge heat under each reinforced furnace, with ticks marking what the selected recipe needs.
        foreach (var t in World.ThingsOf(ThingKind.Reinforced)) {
            if (!InSight(t) || BehindCamera(t.Pos, t.CaveFloor ?? 0)) continue;
            var p = Screen(t.Pos, t.CaveFloor ?? 0) + new Vector2(-28, 18);
            bool glass = GlassBlowing.IsRecipe(t);
            float min = glass ? GlassBlowing.MinHeat : World.SteelHeat;
            var fill = t.Heat < min ? HeatLow : glass && t.Heat > GlassBlowing.MaxHeat ? HeatHigh : HeatReady;
            overlay.DrawRect(new Rect2(p, new Vector2(56, 5)), BarTrack);
            overlay.DrawRect(new Rect2(p, new Vector2(56 * Math.Clamp(t.Heat / 100, 0, 1), 5)), fill);
            HeatMark(p, min);
            if (glass) HeatMark(p, GlassBlowing.MaxHeat);
        }

        void HeatMark(Vector2 start, float limit) {
            float mark = 56 * limit / 100;
            overlay.DrawLine(start + new Vector2(mark, -2), start + new Vector2(mark, 7), HeatTick, 2);
        }
        if (Placing != null) return;
        // Only the hovered object is named; the side panel already names the selection.
        var hovered = World.Find(Hover);
        if (hovered != null) {
            float top = 0;
            foreach (var hit in HitsOf(hovered)) top = Math.Max(top, hit.Top);
            var iceAt = hovered.Kind == ThingKind.Water && World.LakeIce.Frozen ? ToWorld(Mouse, LakeIce.Level) : (Vector2?)null;
            int iceSite = iceAt is Vector2 point ? LakeIce.SiteAt(point) : -1;
            bool openHole = iceAt is Vector2 atPointer && World.LakeIce.IsOpenHole(atPointer);
            bool iceTarget = openHole || World.LakeIce.CanBreak(iceSite);
            var at = hovered.Kind == ThingKind.Water ? iceTarget ? LakeIce.Center(iceSite) : Terrain.WaterPoint(ToWorld(Mouse))
                : hovered is { Kind: ThingKind.Pier, PierStage: PierStage.Open } ? PierSite.ToWorld(hovered, PierSite.Shed)
                : PointerAnchor(hovered);
            if (hovered is { Kind: ThingKind.Pier, PierStage: not PierStage.Open }) top = .3f;
            string title = hovered.Kind switch {
                ThingKind.Pile when InSight(hovered) => World.PileTitle(hovered),
                ThingKind.Water when openHole && RodInHand => "Ice hole",
                ThingKind.Water when iceTarget && !openHole && !RodInHand => "Break ice",
                ThingKind.Water when iceAt is Vector2 pointOnIce && World.LakeIce.Thin(pointOnIce) => "Thin ice",
                ThingKind.Water when iceAt is Vector2 frozen && World.LakeIce.Covered(frozen) => "Lake ice",
                ThingKind.Water when World.LakeIce.Frozen && !openHole => "Freezing water",
                _ => WorldModels.Label(World.Data, hovered),
            };
            float ground = hovered.Kind is ThingKind.SulfurDeposit or ThingKind.SulfurQuarry ? RestsAt(hovered).Y : hovered.CaveFloor ?? 0;
            Tag(Screen(at, ground + top + .2f) - new Vector2(0, 8), title);
        }
        foreach (var w in World.Workers) {
            if (!World.Sees(w) || PassageShown && !InShownPassage(w.Pos) || w.Id != HoverWorker && w.Id != Selection.Worker) continue;
            var feet = WorkerFeet(w);
            var at = new Vector2(feet.X, feet.Z);
            if (!BehindCamera(at, feet.Y + 2.05f)) Tag(Screen(at, feet.Y + 2.05f), w.Name);
        }
    }

    private void PaintBurstPipes() {
        bool underground = Layer == Layer.Underground;
        var frame = GetViewport().GetVisibleRect();
        foreach (int index in World.SteelPipes.Bursts) {
            var tile = SteelPipes.Tile(index);
            if (underground ? !World.Explored(tile) : !World.Sees(tile)) continue;
            float height = underground ? PipeGround.FloorY + .30f : World.WalkingHeight(tile) + .16f;
            if (BehindCamera(tile, height)) continue;
            var tip = Screen(tile, height);
            var at = tip + Vector2.Up * 15;
            if (!frame.HasPoint(at)) continue;
            overlay.DrawLine(at, tip, BurstLine, 2, true);
            overlay.DrawCircle(at, 10, BurstLine, antialiased: true);
            overlay.DrawCircle(at, 8, BurstFill, antialiased: true);
            overlay.DrawLine(at + new Vector2(4, -4), at + new Vector2(1, -1), BurstLine, 3.4f, true);
            overlay.DrawLine(at + new Vector2(-1, 1), at + new Vector2(-4, 4), BurstLine, 3.4f, true);
        }
    }

    private static readonly Color BurstFill = new("ffb053"), BurstLine = new("4e271d");
}

/// <summary>Draws the 2D overlay by overriding <c>_Draw</c>: a C# handler on the Draw signal allocates on every emission.</summary>
public partial class Overlay : Node2D {
    public Action Paint = () => { };
    public override void _Draw() => Paint();
}
