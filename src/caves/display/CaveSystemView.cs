using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The overhead cutaway follows the player through the connected passages of the valley.</summary>
internal sealed partial class CaveSystemView(World world, Sounds sounds) : CanvasLayer {
    private const float VisibleDistance = 6.75f, FrameSize = 4.6f;
    private const float CameraHeight = 8, CameraBehind = 5.657f;
    private static readonly CaveLayout Layout = ValleyCaves.Layout;
    private static readonly (CaveLocation First, CaveLocation Second)[] Crossings = FindCrossings();
    private readonly ActorRig actor = new(ActorSkin.Player);
    private readonly CaveLocomotion locomotion = new();
    private CaveCutaway cutaway = null!;
    private CaveLocomotion.WallProbe wallProbe = null!;
    private readonly ActorState lanternGait = new();
    private readonly WolfModel wolf = new(eyeShine: false), leftWolf = new(eyeShine: false), rightWolf = new(eyeShine: false);
    private readonly Node3D[] passages = new Node3D[Layout.Passages.Length], junctions = new Node3D[Layout.Nodes.Length];
    private readonly float[] distance = new float[Layout.Nodes.Length];
    private readonly List<OmniLight3D> roomLights = [];
    private SubViewport tunnel = null!, wolfView = null!;
    private Camera3D camera = null!, wolfCamera = null!;
    private PanelContainer window = null!;
    private CaveLocation? shown;
    private Vector3 visualPosition, wolfPosition;
    private ActorAction action;
    private Vector2 aim;
    private float actionTime, actionLength;
    private bool holdingLantern, wolfWasVisible;
    private float clock, yaw, bend, crawl, lastBurnAge = float.PositiveInfinity;

    public override void _Ready() {
        Layer = 0;
        var screen = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(screen);
        tunnel = new SubViewport { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        screen.AddChild(tunnel);
        var root = new Node3D();
        tunnel.AddChild(root);
        root.AddChild(new WorldEnvironment {
            Environment = new Godot.Environment {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Colors.Black,
                AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                SsaoEnabled = true,
                SsaoIntensity = 3,
                SsaoLightAffect = .4f,
                TonemapMode = Godot.Environment.ToneMapper.Agx,
                TonemapAgxContrast = 1.02f,
                TonemapExposure = 1.28f,
            }
        });
        cutaway = CaveCutaway.Build(Layout, root, passages, junctions);
        wallProbe = cutaway.Probe;
        var entry = new Node3D {
            Position = new Vector3(-ValleyCaves.Inward.X, 0, -ValleyCaves.Inward.Y) * ValleyCaves.Threshold,
            Rotation = Vector3.Up * Mathf.Atan2(ValleyCaves.Inward.X, ValleyCaves.Inward.Y),
        };
        AddProp(Layout.Passages[ValleyCaves.EntryPassage].Start, entry);
        CaveMouthShape.AddTo(entry, cutaway: true);
        root.AddChild(actor.Root);
        root.AddChild(wolf.Root);
        root.AddChild(leftWolf.Root);
        root.AddChild(rightWolf.Root);
        HideWolves();
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = FrameSize, Near = .1f, Far = 25 };
        root.AddChild(camera);
        camera.MakeCurrent();
        MakeWolfView();
        world.PlayerActed += OnPlayerActed;
        Hide();
    }

    public override void _ExitTree() => world.PlayerActed -= OnPlayerActed;

    private void OnPlayerActed(ActorAction move, Vector2 target) => Acted(world.S.Actor.Id, move, target);

    /// <summary>Plays the same action that the surface view plays when a standing player swings or uses an item.</summary>
    public void Acted(int id, ActorAction move, Vector2 target) {
        if (id != world.Me.Id || world.CaveLocation == null) return;
        if (move is not (ActorAction.Kindle or ActorAction.PickUp or ActorAction.Attack or ActorAction.TorchSwing
            or ActorAction.AxeSwing or ActorAction.SteelAxeSwing or ActorAction.AxeSweep or ActorAction.SteelAxeSweep)
            && WeaponSwing.Of(move) == null) return;
        action = move;
        aim = move == ActorAction.PickUp ? target - world.Player : target;
        actionTime = 0;
        actionLength = ActorAnimation.Duration(move);
    }

    private void MakeWolfView() {
        window = new PanelContainer { OffsetLeft = 20, OffsetTop = 168, MouseFilter = Control.MouseFilterEnum.Ignore };
        window.AddThemeStyleboxOverride("panel", Style.Plate);
        AddChild(window);
        var size = new Vector2I(318, 174);
        wolfView = new SubViewport {
            World3D = tunnel.FindWorld3D(),
            Size = size,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        window.AddChild(wolfView);
        wolfCamera = new Camera3D { Fov = 63, Near = .075f, Far = 16 };
        wolfView.AddChild(wolfCamera);
        wolfCamera.MakeCurrent();
        window.AddChild(new TextureRect {
            Texture = wolfView.GetTexture(),
            CustomMinimumSize = size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        window.Hide();
    }

    /// <summary>Place a prop relative to the floor at its survey node.</summary>
    public void AddProp(int node, Node3D model, OmniLight3D? light = null) {
        var holder = new Node3D { Position = Layout.Nodes[node] };
        junctions[node].AddChild(holder);
        holder.AddChild(model);
        if (light != null) roomLights.Add(light);
    }

    public bool IsNodeVisible(int node) => shown != null && junctions[node].Visible;

    /// <summary>Hit a prop in the current cutaway, within reach of an active cave light.</summary>
    public bool CanPick(Vector2 screen, int node, Vector3 offset = default, float radius = .32f) =>
        IsNodeVisible(node) && CanPick(screen, Layout.Nodes[node] + offset, radius);

    internal bool MapOpen { get; set; }
    internal float Zoom { get; set; } = 1;

    public bool CanPick(Vector2 screen, Vector3 point, float radius = .32f) {
        if (shown == null || camera.IsPositionBehind(point)
            || camera.ProjectRayOrigin(screen).DistanceSquaredTo(camera.ProjectRayOrigin(camera.UnprojectPosition(point))) > radius * radius)
            return false;
        if (world.TorchLit && Reaches(actor.TorchLight)) return true;
        if (actor.Lanterns is { } wear) {
            if (holdingLantern && Reaches(wear.Hand.Light)) return true;
            foreach (var worn in wear.Worn)
                if (worn != null && Reaches(worn.Light)) return true;
        }
        foreach (var light in roomLights)
            if (Reaches(light)) return true;
        return false;

        bool Reaches(OmniLight3D light) => light.IsVisibleInTree() && light.LightEnergy > .001f
            && light.GlobalPosition.DistanceSquaredTo(point) < light.OmniRange * light.OmniRange;
    }

    public override void _Process(double delta) {
        if (world.CaveLocation is not { } location || world.CaveDen != null || MapOpen) {
            if (shown == null) return;
            shown = null;
            actionLength = 0;
            lastBurnAge = float.PositiveInfinity;
            tunnel.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            HideWolves();
            Hide();
            return;
        }
        bool entering = shown == null;
        if (entering) {
            Show();
            tunnel.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        }
        if (shown is not { } here || here.Passage != location.Passage || here.Junction != location.Junction
            || Layout.Position(here).DistanceSquaredTo(Layout.Position(location)) > .18f * .18f)
            ShowConnected(location);

        var position = Layout.Position(location);
        float dt = Math.Clamp((float)delta, .001f, .1f);
        clock += dt;
        float facing = Mathf.Atan2(world.CaveHeading.X, world.CaveHeading.Y);
        var height = Layout.Height(location);
        var pursuit = world.CavePursuit;
        bool showWolf = pursuit is { WolfVisible: true };
        bool dragging = pursuit?.Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;
        float kickProgress = pursuit?.KickProgress ?? -1;
        float kick = kickProgress < 0 ? 0 : Mathf.SmoothStep(.02f, .33f, kickProgress)
            * (1 - Mathf.SmoothStep(.37f, .95f, kickProgress));
        var pull = showWolf ? Toward(location, pursuit!.WolfAt) : Vector3.Back;
        bool act = actionTime < actionLength && !dragging && kickProgress < 0
            && (height != CaveHeight.Crawling || action == ActorAction.Kindle);
        if (showWolf && kickProgress >= 0) facing = Yaw(-pull);
        else if (act && action != ActorAction.Kindle) facing = ActorAnimation.Yaw(aim, facing);
        if (entering) {
            visualPosition = position;
            bend = height == CaveHeight.FullHeight ? 0 : 1;
            crawl = height == CaveHeight.Crawling ? 1 : 0;
        } else {
            var next = visualPosition.DistanceSquaredTo(position) > 1
                ? position : visualPosition.Lerp(position, 1 - Mathf.Exp(-26 * dt));
            visualPosition = next;
            bend = Mathf.MoveToward(bend, height == CaveHeight.FullHeight ? 0 : 1, 6 * dt);
            crawl = Mathf.MoveToward(crawl, height == CaveHeight.Crawling ? 1 : 0, 6 * dt);
        }
        yaw = locomotion.Update(visualPosition, facing, dt, entering, bend, crawl);
        var player = world.Me;
        string? equipped = Lanterns.InHand(player);
        holdingLantern = equipped != null && !world.TorchLit && crawl < .5f && !dragging && !act;
        float burnAge = world.CaveBurnAge;
        if (!entering && burnAge + .35f < lastBurnAge && burnAge < .35f) sounds.PlayCaveTorchBurn();
        lastBurnAge = burnAge;
        float recoil = 1 - Mathf.SmoothStep(.035f, .29f, burnAge);
        var ahead = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
        if (dragging) {
            ShowDragged(pull, pursuit!.PullDistance, kick, pursuit.Stage == CaveDenStage.Feeding);
            ahead = (actor.Root.Basis.Z with { Y = 0 }).Normalized();
        }
        var cameraOffset = Vector3.Up * CameraHeight - ahead * CameraBehind;
        cutaway.SetViewDirection(cameraOffset.Normalized());
        if (!dragging) {
            if (act && crawl < .5f) ShowAction();
            else locomotion.Show(actor, world.TorchLit, holdingLantern, recoil, kick, wallProbe);
        }
        if (actionTime < actionLength) actionTime += dt;
        actor.LightTorch(world.TorchLit, clock, world.TorchFlare, darkness: 1);
        if (actor.Lanterns is { } wear) {
            var ground = ValleyCaves.Ground(visualPosition);
            lanternGait.Update(ground, ground.DistanceSquaredTo(lanternGait.Position) > .000001f ? ActorAction.Walk : ActorAction.Idle,
                ground + world.CaveHeading, dt);
            wear.Sync(world, player, equipped, holdingLantern ? actor.Fist(left: true) : null, ActorRig.TorchLightEnergy(1), lanternGait);
        }
        if (showWolf) DrawWolves(location, pursuit!, pull, dt);
        else HideWolves();
        float lookAhead = showWolf ? .46f : Mathf.Lerp(.94f, .46f, crawl);
        var target = visualPosition + Vector3.Up * Mathf.Lerp(.57f, .39f, crawl) + ahead * lookAhead;
        camera.Size = FrameSize / Zoom;
        camera.Position = target + cameraOffset;
        camera.LookAt(target);
    }

    private void ShowAction() {
        actor.Root.Basis = new Basis(Vector3.Up, yaw);
        actor.Root.Position = visualPosition;
        var pose = ActorAnimation.PoseAt(action, actionTime, moving: false);
        if (bend > 0) pose = pose with { Lean = pose.Lean + 32 * bend, Hips = pose.Hips - .14f * bend };
        if (WeaponSwing.Of(action) is WeaponSwing weapon) {
            actor.Show(pose, null, false, lit: world.TorchLit);
            actor.ShowWeapon(weapon, actionTime);
        } else actor.Show(pose, ActorAnimation.Tool(action), false, lit: world.TorchLit || action == ActorAction.Kindle);
    }

    private void ShowDragged(Vector3 pull, float distance, float kick, bool feeding) {
        // Put the den's bracing pose on the surveyed floor and aim the feet down the passage taking the player.
        const float reference = 3.4f;
        CaveDragMotion.Show(actor, reference, distance, kick, feeding, world.TorchLit);
        var origin = CaveDenPath.Bend(Vector3.Back * reference);
        float heading = Mathf.Atan2(CaveDenPath.Center(reference + .15f) - CaveDenPath.Center(reference - 1.15f), 1.30f);
        var basis = new Basis(Vector3.Up, Yaw(pull) - heading);
        actor.Root.Transform = new Transform3D(basis, visualPosition - basis * origin) * actor.Root.Transform;
    }

    private void DrawWolves(CaveLocation player, CavePursuitState pursuit, Vector3 pull, float dt) {
        wolf.Root.Show();
        bool feeding = pursuit.Stage == CaveDenStage.Feeding;
        leftWolf.Root.Visible = rightWolf.Root.Visible = feeding;
        var position = Layout.Position(pursuit.WolfAt);
        var next = !wolfWasVisible || wolfPosition.DistanceSquaredTo(position) > 1
            ? position : wolfPosition.Lerp(position, 1 - Mathf.Exp(-26 * dt));
        float distance = wolfWasVisible ? wolfPosition.DistanceTo(next) : 0;
        var moved = next - wolfPosition;
        wolfPosition = next;
        wolfWasVisible = true;
        var toward = Toward(pursuit.WolfAt, player);
        bool retreating = pursuit.Stage == CaveDenStage.Retreat;
        if (retreating) toward = distance > .001f ? moved.Normalized() : -toward;
        wolf.Root.Position = wolfPosition;
        wolf.Root.Rotation = Vector3.Up * Yaw(toward);
        float height = Layout.Height(pursuit.WolfAt) == CaveHeight.Crawling ? .86f : 1;
        wolf.Root.Scale = new Vector3(1, height, 1);
        if (pursuit.Stagger > 0) wolf.Recoil(1 - pursuit.Stagger / .40f, dt);
        else if (pursuit.Stage is CaveDenStage.Pull or CaveDenStage.DragIn) {
            var boot = actor.Root.ToGlobal(actor.BootSole(true).Heel) + Vector3.Up * .045f + pull * .014f;
            wolf.Tug(Mathf.PosMod(pursuit.StageAge, 2.16f) / 2.16f, clock, dt, Math.Max(.07f, (boot.Y - next.Y) / height));
            var shift = boot - wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
            wolf.Root.GlobalPosition += shift with { Y = Math.Max(-.018f, shift.Y) };
        } else if (feeding) {
            var side = Vector3.Up.Cross(pull);
            Feed(wolf, visualPosition + pull * .56f, visualPosition - pull * .12f + Vector3.Up * .17f, dt, 0);
            Feed(leftWolf, visualPosition - side * .52f - pull * .61f, visualPosition - pull * 1.04f + Vector3.Up * .2f, dt, -1);
            Feed(rightWolf, visualPosition + side * .53f - pull * .25f, visualPosition - pull * .79f + Vector3.Up * .2f, dt, 1);
        } else if (pursuit.Stage == CaveDenStage.Bite) {
            float strike = Mathf.Clamp(pursuit.StageAge / CaveDenEncounter.BiteSeconds, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(.58f, 1, strike), 0, dt);
        } else if (pursuit.Stage == CaveDenStage.Standing && pursuit.BiteTime > .57f) {
            float strike = Mathf.Clamp(1 - (pursuit.BiteTime - .57f) / .40f, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(.52f, 1, strike), 0, dt);
        } else if (distance > .001f) wolf.Move(distance, dt, chasing: !retreating, wary: true);
        else wolf.Stand(clock, dt, wary: true);

        bool inset = pursuit.Stage is CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull or CaveDenStage.DragIn;
        ShowInset(inset);
        if (!inset) return;
        var focus = wolf.Root.ToGlobal(wolf.NeckLine.Jaws) + Vector3.Up * .14f + pull * .16f;
        var sideOfPlayer = Vector3.Up.Cross(pull) * .19f;
        var eye = visualPosition + sideOfPlayer + Vector3.Up * Mathf.Max(.59f, focus.Y - visualPosition.Y + .15f);
        wolfCamera.Position = eye + pull * Math.Min(.22f, (focus - eye).Dot(pull) - .85f);
        wolfCamera.LookAt(focus);
    }

    private void Feed(WolfModel animal, Vector3 at, Vector3 jaws, float dt, float offset) {
        animal.Root.Position = at;
        animal.Root.Rotation = Vector3.Up * Yaw(jaws - at);
        animal.Feed(clock + offset, dt, false, jaws: animal.Root.ToLocal(jaws));
    }

    private void HideWolves() {
        if (!wolfWasVisible && !wolf.Root.Visible) return;
        wolfWasVisible = false;
        wolf.Root.Hide();
        leftWolf.Root.Hide();
        rightWolf.Root.Hide();
        ShowInset(false);
    }

    private void ShowInset(bool inset) {
        if (window == null || window.Visible == inset) return;
        window.Visible = inset;
        wolfView.RenderTargetUpdateMode = inset ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.X, direction.Z);

    private static Vector3 Toward(CaveLocation from, CaveLocation to) {
        var h = Layout.Position(Layout.Towards(from, to, .55f)) - Layout.Position(from);
        if (h.LengthSquared() > .000001f) return h.Normalized();
        var axis = Layout.Direction(from.Passage);
        return new Vector3(axis.X, 0, axis.Y);
    }

    private void ShowConnected(CaveLocation location) {
        shown = location;
        for (int i = 0; i < junctions.Length; i++) {
            // The chamber comes into the torch's reach before its centre does.
            float radius = i == ValleyCaves.Campfire ? CaveCutawayGeometry.CampfireChamberRadius : 0;
            distance[i] = Math.Max(0, Layout.Distance(location, i) - radius);
            junctions[i].Visible = distance[i] <= VisibleDistance;
        }
        for (int i = 0; i < passages.Length; i++) {
            var passage = Layout.Passages[i];
            passages[i].Visible = i == location.Passage || Math.Min(distance[passage.Start], distance[passage.End]) < VisibleDistance;
        }
        // A crossing on the survey is not an opening. If both tunnels are in view, expose only the nearer crossing.
        foreach (var (first, second) in Crossings) {
            if (!passages[first.Passage].Visible || !passages[second.Passage].Visible) continue;
            bool keepFirst = first.Passage == location.Passage || second.Passage != location.Passage
                && Layout.Distance(location, first) <= Layout.Distance(location, second);
            passages[(keepFirst ? second : first).Passage].Hide();
        }
    }

    private static (CaveLocation, CaveLocation)[] FindCrossings() {
        var crossings = new List<(CaveLocation, CaveLocation)>();
        for (int i = 0; i < Layout.Passages.Length; i++) {
            var first = Layout.Passages[i];
            var start = ValleyCaves.Ground(Layout.Nodes[first.Start]);
            var ray = ValleyCaves.Ground(Layout.Nodes[first.End]) - start;
            for (int j = 0; j < i; j++) {
                var second = Layout.Passages[j];
                if (first.Start == second.Start || first.Start == second.End
                    || first.End == second.Start || first.End == second.End) continue;
                var otherStart = ValleyCaves.Ground(Layout.Nodes[second.Start]);
                var otherRay = ValleyCaves.Ground(Layout.Nodes[second.End]) - otherStart;
                float cross = ray.Cross(otherRay);
                if (Math.Abs(cross) < .00001f) continue;
                var between = otherStart - start;
                float a = between.Cross(otherRay) / cross, b = between.Cross(ray) / cross;
                if (a is > 0 and < 1 && b is > 0 and < 1)
                    crossings.Add((new CaveLocation(i, a * Layout.Length(i)), new CaveLocation(j, b * Layout.Length(j))));
            }
        }
        return crossings.ToArray();
    }
}
