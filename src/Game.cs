using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The runner: creates the world and the interface's parts, holds them, routes input between them and runs the frame.
/// Each part owns its feature; what several share is in <see cref="UiKit"/>.
/// </summary>
public partial class Game : Node, IGameFlow {
    private static readonly bool smokeTest = Launch.Has("--smoke-test");
    private static readonly string? screenshotPath = Launch.Value("--screenshot");
    private static readonly float shotDelay = Launch.Number("--shot-delay", 2);
    /// <summary>Where <c>--render-intro</c> saves the intro film's frames; the film is drawn in place of a game.</summary>
    private static readonly string? introFolder = Launch.Value("--render-intro");
    private World world = null!;
    /// <summary>The performance run this window plays behind --performance-run, while it runs.</summary>
    private PerformanceRun? performanceRun;
    private WorldView view = null!;
    private Sounds sounds = null!;
    private Control ui = null!;
    private CanvasLayer layer = null!;
    private Corner corner = null!;
    private CaveMiniMap caveMiniMap = null!;
    private MessageStack messages = null!;
    private Label heatCollapseMessage = null!;
    private GoalPopup goalPopup = null!;
    private NeedsPlate needsPlate = null!;
    private FoodEffectRow foodEffectRow = null!;
    private Button layerButton = null!;
    private DamageEdges damageEdges = null!;
    private ModeLabel modeLabel = null!;
    private FishingHud fishingHud = null!;
    private ResourceList resourceList = null!;
    private DeathLabel deathLabel = null!;
    private UiKit kit = null!;
    private SidePanel panel = null!;
    private BackpackDrawer bag = null!;
    private Hotbar hotbar = null!;
    private EndingScreen ending = null!;
    private RecipeMap recipeMap = null!;
    private LandOwnershipMap landOwnership = null!;
    private BlackHole blackHole = null!;
    private ItemMoves moves = null!;
    private RecoveryPrompt recovery = null!;
    private FindPrompt findPrompt = null!;
    private ReadingSheet sheet = null!;
    /// <summary>The intro film while it plays; it frees itself when it ends.</summary>
    private IntroMovie? intro;
    private PlayerControl player = null!;
    private HeldCursor cursor = null!;
    private AimDot aimDot = null!;
    private float uiClock;
    private Net net = null!;
    private GameData data = null!;
    /// <summary>The server running inside this process for the checks, which they set the world up through; real games run theirs in a process of its own.</summary>
    private Server? hosted;
    /// <summary>The server process this window last started; 0 for none.</summary>
    private int serverProcess;
    private Session session = new Session.None();
    /// <summary>How long a window waits for the server it started: the engine has to start and read the save first.</summary>
    private const ulong ServerStartMsec = 60000;
    /// <summary>A server process's own log, or each server start would rotate this window's log out of the folder.</summary>
    private const string ServerLog = "user://logs/server.log";
    /// <summary>The update the screen last refreshed for, so it refreshes once for each while an answer is due.</summary>
    private int refreshedUpdate;
    /// <summary>Whether the player had a menu open last frame, as the server was last told.</summary>
    private bool holding;
    private Saves saves = null!;
    private StartMenu startMenu = null!;
    private PauseMenu menu = null!;
    private PaintFilter paintFilter = null!;
    /// <summary>Health as last shown, so a guest flashes the damage its updates bring.</summary>
    private float shownHealth;
    private float runTime;
    /// <summary>Frames left before a recording ends the game, from <c>--frames</c>; zero runs on.</summary>
    private int framesLeft;
    private bool capturing;
    private bool quitting;
    /// <summary>The window fills the screen; review runs and checks start in a window whatever the player chose.</summary>
    private bool fullscreen;
    public override void _Ready() {
        try {
            GD.Print(OS.IsDebugBuild() ? "Build: debug, from the project folder" : "Build: optimized release export");
            string? surveyReview = Launch.Has("--showcase") ? Launch.Value("--geological-survey") : null;
            data = GeologicalSurveyReview.IsVisit(surveyReview)
                ? GameData.Create(GeologicalSurveyReview.SampleSurcharge, GeologicalSurveyReview.VisitDaySeconds)
                : GameData.Create();
            if (Launch.Has("--server")) { Server.Run(this, data); return; }
            // A check run that stopped half way leaves its settings and saves behind; they go before anything here reads them.
            if (Launch.Args.Any(a => a is "--ui-test" or "--net-check" or "--server-check")) RemoveCheckFiles();
            // A driven playtest starts from every option at its default, in a window at the design size, whatever the last one changed.
            if (Launch.Has("--drive")) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Settings.Path));
            world = new World(data);
            if (Launch.Has("--self-test")) { SimulationChecks.Run(data); GetTree().Quit(); return; }
            if (Launch.Value("--render-icons") is string icons) { AddChild(new IconRender { Data = data, Folder = icons }); return; }
            world.Notify = Notify;
            sounds = new Sounds { World = world, MusicVolume = Settings.MusicVolume }; AddChild(sounds);
            // Closing the window goes through Quit, which lets playing sounds stop first.
            GetTree().AutoAcceptQuit = false;
            view = new WorldView {
                World = world,
                Sounds = sounds,
                EnvironmentReview = Launch.Has("--environment-review") || Launch.Has("--showcase") && Launch.Value("--volcano-crater") == "built",
                HideMarkers = Launch.Has("--showcase") && Launch.Has("--hide-ui"),
            };
            AddChild(view);
            paintFilter = new PaintFilter { Visible = Settings.PaintFilter }; AddChild(paintFilter);
            kit = new UiKit(world, sounds, Notify, RefreshLive, item => recipeMap.OpenAt(item));
            net = new Net { Name = "Net", World = world, Key = Settings.MachineKey }; AddChild(net);
            saves = new Saves(kit, net, this);
            world.Sound = PlayWorldSound;
            ConnectNet();
            layer = new CanvasLayer(); AddChild(layer);
            ui = new Control { Name = "Interface", MouseFilter = Control.MouseFilterEnum.Ignore }; layer.AddChild(ui);
            ui.Theme = Style.Interface();
            blackHole = new BlackHole(kit, view, ui.Theme, this, saves, () => panel.Close()); AddChild(blackHole);
            // Play renders at the player's pick; a review run or check at the design size, unless --resolution asks for one such as "2560x1440".
            bool review = introFolder != null || Launch.Args.Any(a => a is "--showcase" or "--ui-test" or "--net-check" or "--server-check" or "--animation-review" or "--performance-run");
            fullscreen = !review && Settings.Fullscreen;
            ApplyResolution(Launch.Size("--resolution") ?? (introFolder != null ? WorldView.IntroSize : review ? Settings.DesignSize : Settings.Resolution));
            if (!review) Engine.MaxFps = Settings.FrameLimit;
            BuildHud();
            Settings.ApplyAntiAliasing(GetViewport(), Settings.AntiAliasing);
            if (Launch.Has("--showcase")) {
                new Showcase(world, view, panel, ui, blackHole, menu, kit, goalPopup).Run();
                if (Launch.Has("--cave-map")) player.ToggleLayer();
            } else if (!Launch.Has("--animation-review") && introFolder == null) startMenu.ShowStart();
            if (Launch.Value("--drive") is string drive) AddChild(new ReviewDrive { Folder = drive, World = world });
            // The game opens on the intro film, over the start menu; review runs, checks and a screenshot of the menu open without it.
            if (!review && screenshotPath == null) PlayIntro();
            if (Launch.Has("--performance-run")) StartGame(-1);
            if (Launch.Has("--ui-test")) {
                // Headless Godot sleeps each frame it cannot draw; the UI checks count frames, so they run without that pause.
                OS.LowProcessorUsageModeSleepUsec = 0;
                RunUIChecks();
            }
            if (Launch.Has("--net-check")) RunNetCheck(Launch.Value("--net-check") == "host");
            if (Launch.Has("--server-check")) RunServerCheck();
            if (introFolder != null) {
                // --intro-stills saves only the frames at those seconds, such as 1.5,9.2, for a look at single moments.
                // --intro-dance draws only the solo of the catgirl on the hero's screen, for working on that dance.
                var stills = Launch.Value("--intro-stills")?.Split(',').Select(at => float.Parse(at, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                panel.Close(); ui.Visible = false; AudioServer.SetBusMute(0, true);
                bool danceOnly = Launch.Has("--intro-dance");
                // The dance alone draws no world, so it has nothing to paint over.
                paintFilter.Width = WorldView.IntroPaintWidth; paintFilter.Visible &= !danceOnly;
                view.RenderIntro(introFolder, stills, danceOnly);
            }
            if (Launch.Has("--animation-review")) { panel.Close(); ui.Visible = false; view.AnimationReview = true; }
            // A recording slows game time for a closer look, and ends after so many frames.
            float slow = Launch.Number("--slow", 1);
            if (!(slow > 0 && float.IsFinite(slow))) throw new ArgumentException($"--slow must be a positive number: {slow}");
            Engine.TimeScale = 1 / slow;
            if (Launch.Value("--frames") != null) {
                framesLeft = (int)Launch.Number("--frames", 0);
                if (framesLeft <= 0) throw new ArgumentException($"--frames must be a positive whole number: {Launch.Value("--frames")}");
            }
        } catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
    private void PlayWorldSound(string name, Vector2 at) {
        if (name == "wolf_hit") view.WolfCounterHit(at);
        else sounds.Play(name, at);
    }

    private void ShowWorkerSafetyIncident(WorkerSafetyIncident incident) {
        Notify(incident.Message);
        if (incident.Sound.Length > 0) sounds.Play(incident.Sound, incident.At);
        view.ShowWorkerSafetyIncident(incident);
    }

    private void BuildHud() {
        cursor = new HeldCursor(world);
        aimDot = new AimDot();
        moves = new ItemMoves(kit, blackHole, cursor);
        panel = new SidePanel(kit, view, moves, ui, cursor); bag = panel.Bag;
        hotbar = new Hotbar(kit, panel, cursor, () => landOwnership.Open()); panel.Hotbar = hotbar;
        player = new PlayerControl(kit, view, panel, hotbar, cursor, moves); panel.Player = player;
        net.CombatImpacted += player.Struck; world.CombatImpacted += player.Struck;
        net.Acted += player.Swung; world.PlayerActed += (action, aim) => player.Swung(world.S.Actor.Id, action, aim);
        net.WindupRequested += player.SwingAsked; net.WindupRejected += player.SwingRefused;
        // Under everything else of the interface, so panels and plates stay on top of it.
        ui.AddChild(view.InsideDoorPOV);
        ui.AddChild(view.CaveDenWindow);
        caveMiniMap = new CaveMiniMap(world, view); ui.AddChild(caveMiniMap);
        corner = new Corner(world); ui.AddChild(corner);
        modeLabel = new ModeLabel(kit, player); ui.AddChild(modeLabel);
        fishingHud = new FishingHud(world, player, bag); ui.AddChild(fishingHud);
        ui.AddChild(hotbar);
        // _Process keeps it centred on the screen and clear of the needs and bank plate on the left, whose width it mirrors on the right.
        messages = new MessageStack(() => Style.Outlined(Style.Wrapped("", 17))) { Name = "messages", AnchorRight = 1, OffsetTop = 56 }; ui.AddChild(messages);
        heatCollapseMessage = Style.Outlined(Style.Wrapped("Collapsed from heat", 17));
        heatCollapseMessage.HorizontalAlignment = HorizontalAlignment.Center;
        heatCollapseMessage.MouseFilter = Control.MouseFilterEnum.Ignore;
        heatCollapseMessage.Hide();
        messages.AddChild(heatCollapseMessage);
        // The menus and pages added after it cover it.
        goalPopup = new GoalPopup(world, sounds, OpenGoalFromPopup, () => findPrompt.Visible || sheet.Visible); ui.AddChild(goalPopup);
        ui.AddChild(panel.ToolsWindow); ui.AddChild(panel); ui.AddChild(bag); ui.AddChild(panel.Workers); ui.AddChild(panel.Details);
        resourceList = new ResourceList(kit, player, panel); ui.AddChild(resourceList);
        deathLabel = new DeathLabel(world); ui.AddChild(deathLabel);
        damageEdges = new DamageEdges(); damageEdges.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layerButton = kit.HeaderButton("layers", "Layer · Switch between the surface and underground", player.ToggleLayer, Style.TabRound, "layer");
        layerButton.CustomMinimumSize = new Vector2(48, 48);
        layerButton.AddThemeConstantOverride("icon_max_width", 24);
        layerButton.ToggleMode = true;
        Style.Skin(layerButton, Style.TabRound.Normal, Style.TabRound.Hover, Style.SlateTab.Normal);
        needsPlate = new NeedsPlate(kit, moves, damageEdges, cursor);
        foodEffectRow = new FoodEffectRow(world);
        var layerAndEffects = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        layerAndEffects.AddThemeConstantOverride("separation", 8);
        layerAndEffects.AddChild(layerButton);
        layerAndEffects.AddChild(foodEffectRow);
        needsPlate.ItemRectChanged += PlaceBelowNeeds;
        ui.AddChild(needsPlate); ui.AddChild(layerAndEffects); ui.AddChild(damageEdges);
        PlaceBelowNeeds();

        void PlaceBelowNeeds() {
            var status = needsPlate.GetRect();
            layerAndEffects.Position = new Vector2(status.Position.X + 12, status.End.Y + 8);
        }
        recipeMap = new RecipeMap(kit, panel); panel.Map = recipeMap;
        landOwnership = new LandOwnershipMap(kit);
        sheet = new ReadingSheet(kit); panel.ReadingSheet = sheet;
        // A find taken opens the day it holds large, the first of them when it holds several, and leaves the diary itself closed.
        findPrompt = new FindPrompt(kit, find => {
            hotbar.StampDiaryOnFirstFind();
            sheet.Open(DiaryFindDef.Of(find).Days[0], quiet: true);
        });
        startMenu = new StartMenu(kit, saves, net, panel, () => menu.Close(), this);
        var tunnelGps = new TunnelGps(world, view);
        ui.AddChild(tunnelGps);
        menu = new PauseMenu(kit, net, startMenu, this, recipeMap, () => panel.Open(Page.Diary), tunnelGps.PointToSite, landOwnership.Open, panel.ShowSchematics);
        // Over the side panel's diary, and under the menus, which cover a find's pop-up while they are open.
        ui.AddChild(sheet); ui.AddChild(findPrompt);
        // Under the pause menu, which a goal popup's click opens over it.
        ending = new EndingScreen(kit, panel.Close, this); ui.AddChild(ending);
        ui.AddChild(menu); ui.AddChild(menu.GoalDetails); ui.AddChild(recipeMap); ui.AddChild(landOwnership);
        ui.AddChild(startMenu);
        recovery = new RecoveryPrompt(kit); ui.AddChild(recovery);
        ui.AddChild(cursor);
        ui.AddChild(aimDot);
        RefreshLive();
    }
    /// <summary>A click on a goal popup puts back a held stack and ends any click mode or walk to a cabin, then opens the goal over whatever is open.</summary>
    private void OpenGoalFromPopup(Goal goal) {
        if (!cursor.Empty) cursor.Release();
        player.TryCancelMode(); player.CancelEntry();
        if (goal.Id == GoalId.Lantern) recipeMap.OpenAt(Lanterns.Item);
        else menu.OpenGoal(goal);
    }
    private void PlayIntro() { intro = new IntroMovie(sounds) { Name = "intro" }; ui.AddChild(intro); }
    private void Notify(string message) {
        messages?.Post(message);
        GD.Print(message);
    }
    private void RefreshLive() {
        if (recovery == null) return;
        corner.Refresh(); deathLabel.Refresh(); modeLabel.Refresh(); recovery.Refresh(); findPrompt.Refresh();
        heatCollapseMessage.Visible = world.Temperature.Collapse == TemperatureCollapseCause.Heat;
        fishingHud.Refresh();
        float messagesTop = Math.Max(56, modeLabel.OffsetTop + modeLabel.GetCombinedMinimumSize().Y + 10);
        if (messages.OffsetTop != messagesTop) messages.OffsetTop = messagesTop;
        menu.RefreshGoalLog(); goalPopup.Refresh(); landOwnership.Refresh();
        panel.Refresh();
        hotbar.Refresh(); needsPlate.Refresh(); foodEffectRow.Refresh(); bag.Refresh();
        bool below = player.Layer == Layer.Underground;
        if (layerButton.ButtonPressed != below) layerButton.SetPressedNoSignal(below);
    }
    private void ConnectNet() {
        world.WorkerSafety.Incident += ShowWorkerSafetyIncident;
        net.WorkerSafetyIncidentSeen += ShowWorkerSafetyIncident;
        net.Said += Notify;
        net.Heard += PlayWorldSound;
        net.Acted += view.Acted;
        net.CombatImpacted += view.ShowCombatImpact;
        net.ShotSeen += view.ShowShot;
        net.WindupRequested += view.RequestWindup;
        net.WindupConfirmed += view.ConfirmWindup;
        net.WindupRejected += view.RejectWindup;
        net.Joined += OnJoined;
        net.Disconnected += ShowReconnecting;
        net.Reconnecting += left => startMenu.ShowRetry(left);
        net.Left += reason => { if (ReturnAfterFailedJoin(reason)) return; startMenu.LeftReason = reason; ShowStart(); };
        net.Failed += JoinFailed;
        net.Made += id => panel.SelectWhenHere(id);
    }
    /// <summary>Shown while a dropped guest tries to get back in, in place of the host's world, which it can no longer act on.</summary>
    private void ShowReconnecting() { world.NewGame(); startMenu.ShowReconnecting(); }
    public bool Owns => net.Owning;

    public void StepAway() { session = new Session.Away(net.Port); net.Leave(comingBack: true); }

    public bool ReturnAfterFailedJoin(string reason) {
        if (session is not Session.Away away) return false;
        startMenu.ShowStarting();
        JoinOwnServer(new Session.Returning(reason), away.Port);
        return true;
    }

    private void JoinFailed(string reason) {
        if (session is Session.Starting or Session.Returning) GameFailedToStart(reason);
        else if (!ReturnAfterFailedJoin(reason)) startMenu.ShowJoinFailure(reason);
    }

    private void GameFailedToStart(string reason) {
        Net.Log($"Could not start the game: {reason}");
        startMenu.LeftReason = $"Could not start the game. {reason}"; ShowStart();
    }

    private void OnJoined(bool back) {
        ending.Joined(back);
        // The world the window joined is complete only now, after the server's first update.
        goalPopup.SkipKnownGoals();
        hotbar.RestoreLandOwnershipBadge();
        shownHealth = world.Health;
        if (session is Session.Starting starting) Begin(starting.Slot);
        else if (session is Session.Returning returning) Notify($"{returning.Note} You are back in your game.");
        else if (net.Owning) Notify("You are back in your game.");
        else {
            Settings.Store("net", "address", net.Address);
            saves.Slot = 0;
            Notify(back ? "Reconnected to the host's settlement." : "Joined the host's settlement. The host's saves keep your belongings.");
        }
        session = net.Owning ? new Session.Playing() : new Session.None();
        if (Launch.Has("--performance-run")) StartPerformanceRun();
    }

    /// <summary>Starts the performance run behind --performance-run, once this window has joined the server playing the fixture.</summary>
    private void StartPerformanceRun() {
        startMenu.Close(); panel.Close();
        ApplyResolution(new Vector2I(2560, 1440));
        performanceRun = new PerformanceRun(world, GetViewport(), Launch.Value("--performance-run") ?? "build/performance");
        EndPerformanceRun(performanceRun.Start());
    }

    /// <summary>Once the performance run is over, quits: with its final screenshot when it finished, with a failure when it did not.</summary>
    private void EndPerformanceRun(PerformanceRun.State state) {
        if (state == PerformanceRun.State.Running || performanceRun is not { } run) return;
        performanceRun = null;
        if (state == PerformanceRun.State.Finished) Capture(run.Screenshot); else Quit(1);
    }

    public void ApplyResolution(Vector2I size) { Settings.ApplyResolution(GetWindow(), size, fullscreen); FitInterface(); }
    public void ApplyFullscreen(bool on) { fullscreen = on; ApplyResolution(GetWindow().ContentScaleSize); }
    public void ShowFrameRate(bool on) => corner.FrameRate.Visible = on;
    public void ApplyPaintFilter(bool on) => paintFilter.Visible = on;
    public bool FirstPersonPreview { get => view.FirstPersonPreview; set => view.FirstPersonPreview = value; }
    public bool CaveMiniMap { get => caveMiniMap.On; set => caveMiniMap.On = value; }

    /// <summary>How large the interface is drawn against the size it is laid out for.</summary>
    public const float InterfaceScale = .8f;

    /// <summary>
    /// The interface is laid out for the design size and drawn at <see cref="InterfaceScale"/> of it, larger at a taller render size, keeping its share of the screen.
    /// </summary>
    private void FitInterface() {
        var size = (Vector2)GetWindow().ContentScaleSize;
        float scale = size.Y / Settings.DesignSize.Y * InterfaceScale;
        layer.Scale = Vector2.One * scale; ui.Size = size / scale;
        // Letters are rasterised at the size they show rather than drawn at the laid-out size and stretched.
        GetViewport().OversamplingOverride = scale;
        blackHole.Fit(layer.Scale, ui.Size);
    }

    /// <summary>Remembers the save slot and opens the backpack when a settlement loads from a save.</summary>
    private void Begin(int slot) {
        saves.Slot = Math.Max(slot, 0);
        if (slot < 0) return;
        panel.Open(Page.Backpack); Notify("Settlement loaded.");
    }

    public void ShowStart() { LeaveServer(); session = new Session.None(); world.NewGame(); startMenu.ShowStart(); }
    void IGameFlow.Quit() => Quit();
    public void Restart() => StartGame(-1);

    /// <summary>Starts the game in a save slot; a slot that cannot load says why and leaves the game as it was.</summary>
    public void LoadSlot(int slot) {
        if (Saves.Read(data, slot).Error is string error) { Notify(error); return; }
        StartGame(slot);
    }

    /// <summary>Starts a server for a new game, or the one in <paramref name="slot"/>, and joins it as its owner once it is up.</summary>
    private void StartGame(int slot) {
        LeaveServer();
        startMenu.ShowStarting();
        // The checks that set the world up directly run the server inside this window, under a branch with its own network.
        if (Launch.Has("--net-check") || Launch.Has("--ui-test")) {
            var branch = new Node { Name = "Hosted" }; GetTree().Root.AddChild(branch);
            GetTree().SetMultiplayer(new SceneMultiplayer(), branch.GetPath());
            var main = new Node { Name = Name }; branch.AddChild(main);
            hosted = Server.Start(main, Server.Load(data, slot), net.Key);
            hosted.World.QuietNights = true; hosted.World.Diary.Quiet = true;
            hosted.Ended += StopHosted;
            JoinOwnServer(new Session.Starting(slot), hosted.Port);
            return;
        }
        session = new Session.Launching(slot, Time.GetTicksMsec() + ServerStartMsec);
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(PortFile));
        serverProcess = RunServer(slot, net.Key, PortFile);
        if (serverProcess < 0) GameFailedToStart("The server process would not run.");
    }

    /// <summary>Starts a server process and returns its id, or a negative number when it would not run.</summary>
    private static int RunServer(int slot, string owner, string portFile) {
        var arguments = new System.Collections.Generic.List<string> { "--headless", "--log-file", ServerLog };
        // Outside an exported game the engine needs to be told where the project is.
        if (!OS.HasFeature("template")) arguments.AddRange(["--path", ProjectSettings.GlobalizePath("res://")]);
        arguments.Add("--"); arguments.AddRange(Server.Arguments(slot, owner, portFile));
        int id = OS.CreateProcess(OS.GetExecutablePath(), arguments.ToArray());
        if (id >= 0) Net.Log($"Started the server process {id}, which logs to {ProjectSettings.GlobalizePath(ServerLog)}.");
        return id;
    }

    /// <summary>Where the server process this window started says which port it took; the process id keeps two windows' apart.</summary>
    private static string PortFile => $"user://{Launch.FilePrefix}port-{OS.GetProcessId()}";

    private void JoinOwnServer(Session next, int port) {
        session = next;
        var error = net.Join("127.0.0.1", port);
        if (error != Error.Ok) GameFailedToStart(error.ToString());
    }

    /// <summary>Joins the server process this window started once it says which port it took.</summary>
    private void AwaitServer(Session.Launching launching) {
        if (Time.GetTicksMsec() >= launching.Deadline) { GameFailedToStart($"The server didn't start within {ServerStartMsec / 1000} seconds."); return; }
        if (!Godot.FileAccess.FileExists(PortFile) || !int.TryParse(Godot.FileAccess.GetFileAsString(PortFile), out int port)) return;
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(PortFile));
        Net.Log($"The server process took port {port}.");
        JoinOwnServer(new Session.Starting(launching.Slot), port);
    }

    /// <summary>A server that dies says no goodbye, and the line would take most of a minute to notice.</summary>
    private void ServerDied() {
        Net.Log("The server process this window started has stopped.");
        net.Abandon();
        if (session is Session.Playing) { startMenu.LeftReason = Net.ServerStopped; ShowStart(); } else GameFailedToStart(Net.ServerStopped);
    }

    /// <summary>Leaves the game; a server inside this window goes first, since it could not answer a window waiting for it on the same thread.</summary>
    private void LeaveServer() { StopHosted(); net.Leave(); }

    /// <summary>Ends the server running inside this window, if any.</summary>
    private void StopHosted() {
        if (hosted is not Server server) return;
        hosted = null;
        // Its line closes now, so its port is free for the next game at once.
        server.End();
        var branch = server.GetParent().GetParent();
        GetTree().SetMultiplayer(null, branch.GetPath());
        branch.QueueFree();
    }
    private bool OverInterface => !view.MouseLook && GetViewport().GuiGetHoveredControl() != null;
    private bool EditingText => GetViewport().GuiGetFocusOwner() is LineEdit editor && editor.IsEditing();
    private bool Looking => view.FirstPerson && !kit.Paused && !panel.Visible && !bag.Visible && !recipeMap.Visible;

    public override void _Input(InputEvent ev) {
        if (view == null) return;
        if (ev is InputEventKey { PhysicalKeycode: Key.Space, Echo: false } key && world != null
            && (!key.Pressed || !kit.Paused && !EditingText && !menu.Visible && !startMenu.Visible && !recipeMap.Visible
                && !landOwnership.Visible && !sheet.Visible && !blackHole.Showing && !ending.Visible)
            && player.HoldTap(key.Pressed)) { GetViewport().SetInputAsHandled(); return; }
        if (ev is InputEventMouseButton press && player.WalkIntoClickedCabin(press)) { GetViewport().SetInputAsHandled(); return; }
        if (!view.MouseLook || !Looking) return;
        // Captured input belongs to the world even if a HUD control lies under the centre point.
        if (ev is InputEventMouseMotion motion) view.Look(motion.Relative);
        else if (ev is InputEventMouseButton mouse) player.Click(mouse, GetViewport().GetVisibleRect().GetCenter(), false);
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent ev) {
        if (view?.EnvironmentReview == true) return;
        // The ending takes no input of its own, apart from the pause menu a goal popup opens over it.
        if (world == null || view == null || ending.Visible && !menu.Visible) return;
        if (blackHole.Showing) { if (blackHole.Asking && ev is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) blackHole.Cancel(); return; }
        if (startMenu.Visible) { if (ev is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) startMenu.Back(); return; }
        if (landOwnership.Visible) { if (ev is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) landOwnership.Close(); return; }
        if (recipeMap.Visible) { if (ev is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) recipeMap.Close(); return; }
        if (menu.Visible) { if (ev is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) menu.Back(); return; }
        if (sheet.Visible && ev is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) { sheet.Close(); return; }
        if (ev is InputEventKey key && key.Pressed && !key.Echo) {
            if (EditingText && key.PhysicalKeycode != Key.Escape) return;
            switch (key.PhysicalKeycode) {
                case Key.Escape:
                    if (!cursor.Empty) cursor.Release(); else if (panel.Details.Visible) panel.Details.Close(); else if (!player.TryCancelMode() && !player.CancelEntry() && !panel.CloseCrewWorker()) { if (panel.Visible || bag.Visible) panel.Close(); else menu.Open(); }
                    RefreshLive(); break;
                case Key.Bracketleft: view.TurnOverheadCamera(-1); break;
                case Key.Bracketright: view.TurnOverheadCamera(1); break;
                case Key.B: panel.Open(Page.Build); break;
                case Key.H: panel.Toggle(Page.Crew); break;
                case Key.C:
                    if (!player.RotatePlacement(-1, OverInterface)) panel.Toggle(Page.Craft);
                    break;
                case Key.R when player.PlacingPipe:
                case Key.V: player.RotatePlacement(1, OverInterface); break;
                case Key.R: player.Reload(); break;
                case Key.T: player.CyclePipeShape(OverInterface); break;
                case Key.Tab: panel.ToggleBackpack(); break;
                case Key.F5: saves.QuickSave(startMenu); break;
                case Key.F9: saves.QuickLoad(startMenu); break;
                case >= Key.Key1 and <= Key.Key9: hotbar.Select((int)(key.PhysicalKeycode - Key.Key1)); break;
                case Key.W or Key.A or Key.S or Key.D when world.Sleep.OnStrawBed: world.Sleep.Wake(); break;
                case Key.Space: player.Swing(); break;
            }
        }
        if (ev is InputEventMouseButton mouse) player.Click(mouse, mouse.Position, OverInterface);
    }
    public override void _Process(double delta) {
        // Drawing the intro film takes no input and runs no game under it.
        if (world == null || view == null || introFolder != null) return;
        // A recording ends on its last frame, with no sound left playing to hold its stream at exit.
        if (framesLeft > 0 && --framesLeft == 0) { LeaveServer(); sounds.StopAll(); GetTree().Quit(); }
        float dt = Math.Min((float)delta, .1f); runTime += dt;
        if (!kit.Paused) view.OverheadCamera.Advance(dt);
        bool looking = Looking;
        if (looking != view.MouseLook) {
            view.MouseLook = looking;
            Input.MouseMode = looking ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        }
        bool overInterface = OverInterface;
        player.Update(dt, overInterface, EditingText); panel.ShowAwaited();
        aimDot.Point(player.ArmedWith != null && !overInterface && !kit.Paused && !world.Occupied, looking);
        sounds.CaveMusic = world.Caves.Music;
        if (session is Session.Launching launching) AwaitServer(launching);
        // The server holds the world still while every player has a menu open, which in a game alone is whenever this one does.
        if (kit.Paused != holding) { holding = kit.Paused; net.Hold(holding); }
        bool running = !holding || world.Remote && world.Players.Count > 1;
        if (running) {
            float health = world.Remote ? shownHealth : world.Health;
            // A world not on a server is one of the review fixtures', which runs here.
            if (!world.Remote) world.Tick(dt);
            ending.ShowOnce();
            // Vitamins wearing off clears excess health without flashing the damage edges.
            needsPlate.DamageFlash(Math.Min(health, world.FoodEffects.HealthLimit) - world.Health, runTime);
            shownHealth = world.Health;
        }
        view.Paused = !running; view.SelectedTool = hotbar.ActiveItem(); view.Selection = panel.Selection;
        if (sounds != null) sounds.CampfirePaused = !running;
        view.Placing = overInterface && player.Mode is ClickMode.Dig ? null : player.Mode.Placing;
        view.PlacingRotation = player.Mode.Rotation;
        view.DiggingAt = player.DiggingAt;
        view.Layer = player.Layer;
        if (player.Mode is ClickMode.Build { Kind: ThingKind.SteelPiping or ThingKind.InsulatedPipe } pipe) view.PlacingPipeShape = pipe.Shape;
        view.Mouse = looking ? GetViewport().GetVisibleRect().GetCenter() : GetViewport().GetMousePosition();
        // A recording leaves the pointer out: wherever it sits on the desktop, nothing in the world shows as hovered.
        bool recording = Engine.GetWriteMoviePath() != "";
        bool pointing = !recording && (!view.FirstPerson || looking || !overInterface && !kit.Paused);
        float thingDistance = float.MaxValue;
        var hover = pointing && view.Layer == Layer.Surface ? view.Pick(view.Mouse, out thingDistance) : null;
        var worker = pointing && view.Layer == Layer.Surface ? view.PickWorker(view.Mouse, thingDistance) : null;
        view.PointedPipe = pointing && !overInterface && view.Layer == Layer.Underground && player.Mode is ClickMode.Normal ? view.PickPipe(view.Mouse) : null;
        view.Hover = worker != null && view.FirstPerson ? 0 : hover?.Id ?? 0;
        view.HoverWorker = worker?.Id ?? 0;
        view.RodInHand = hover?.Kind == ThingKind.Water && world.LakeIce.Frozen && player.RodInHand != null;
        modeLabel.HoveringPatient = pointing && !overInterface && !kit.Paused && view.Layer == Layer.Surface &&
            player.Mode is ClickMode.Normal && cursor.Empty && view.PickCollapsedPlayer(view.Mouse, thingDistance) != null;
        view.Removal = overInterface ? Removal.None : player.RemovalAt(hover, view.Mouse);
        view.PipePreviewTile = SteelPipes.IsPlan(view.Placing) && !overInterface
            ? Terrain.TileAt(view.ToWorld(view.Mouse, PipeGround.FloorY)) : null;
        uiClock += dt;
        if (uiClock > .2f || net.AwaitingAnswer && net.ShownUpdate != refreshedUpdate) {
            uiClock = 0; refreshedUpdate = net.ShownUpdate; RefreshLive();
            if (serverProcess > 0 && session is not (Session.None or Session.Away) && !OS.IsProcessRunning(serverProcess)) ServerDied();
        }
        // Every frame, so a page that just opened takes its size once its wrapped text has a width.
        panel.Fit();
        resourceList.Refresh();
        // The messages keep clear of the needs plate, which grows with the bank count, and stay centred on the screen, as the
        // view does when a side panel opens.
        float messagesLeft = needsPlate.GetRect().End.X + 24, messagesRight = -messagesLeft;
        if (messages.OffsetLeft != messagesLeft || messages.OffsetRight != messagesRight) { messages.OffsetLeft = messagesLeft; messages.OffsetRight = messagesRight; }
        // The goal popup sits under the messages, across the same strip, and glides rather than jumps when a line comes or goes above it.
        float popupTop = messages.GetRect().End.Y + 8;
        if (goalPopup.Visible) popupTop = Mathf.MoveToward(goalPopup.OffsetTop, popupTop, 240 * dt);
        if (goalPopup.OffsetTop != popupTop || goalPopup.OffsetLeft != messagesLeft || goalPopup.OffsetRight != messagesRight) {
            goalPopup.OffsetLeft = messagesLeft; goalPopup.OffsetRight = messagesRight;
            goalPopup.OffsetTop = popupTop; goalPopup.OffsetBottom = popupTop + GoalPopup.Height;
        }
        if (smokeTest && runTime > .5f && !quitting) { GD.Print("SMOKE-TEST PASS"); Quit(); }
        if (screenshotPath != null && runTime > shotDelay && !capturing) { capturing = true; Capture(screenshotPath); }
        if (performanceRun != null) EndPerformanceRun(performanceRun.Sample());
    }
    private async void Capture(string path) {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Screenshot: {path} ({error})"); Quit(error == Error.Ok ? 0 : 1);
    }
    public override void _Notification(int what) {
        if (what == NotificationApplicationFocusOut) player?.HoldTap(false);
        if (what == NotificationWMCloseRequest && !GetTree().AutoAcceptQuit) Quit();
    }
    private async void Quit(int code = 0) {
        if (quitting) return;
        quitting = true; LeaveServer(); sounds.StopAll(); await Seconds(.2);
        // Godot objects left to the finalizer must be released before the engine shuts down, or a late finalizer aborts the exit.
        GC.Collect(); GC.WaitForPendingFinalizers(); GetTree().Quit(code);
    }
}
