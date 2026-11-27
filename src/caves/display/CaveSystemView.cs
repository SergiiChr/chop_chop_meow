using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The overhead cutaway follows the player through the connected passages of the valley.</summary>
internal sealed partial class CaveSystemView(World world, Sounds sounds) : CanvasLayer {
    private const float VisibleDistance = 6.75f;
    private static readonly Vector3 CameraOffset = new(4f, 8f, 4f);
    private static readonly CaveLayout Layout = ValleyCaves.Layout;
    private static readonly (CaveLocation First, CaveLocation Second)[] Crossings = FindCrossings();
    private readonly ActorRig actor = new(ActorSkin.Player);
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
    private float clock, stride, yaw, bend, crawl, lastBurnAge = float.PositiveInfinity;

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
                TonemapAgxContrast = 1.25f,
                TonemapExposure = 1.2f,
            }
        });
        Cutaway.Build(root, passages, junctions);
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
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 4.2f, Near = .1f, Far = 25 };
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
        if (shown is not { } here || here.Passage != location.Passage || Math.Abs(here.Metres - location.Metres) > .18f)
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
            stride = 0;
            yaw = facing;
            bend = height == CaveHeight.FullHeight ? 0 : 1;
            crawl = height == CaveHeight.Crawling ? 1 : 0;
        } else {
            var next = visualPosition.DistanceSquaredTo(position) > 1
                ? position : visualPosition.Lerp(position, 1 - Mathf.Exp(-26 * dt));
            stride += Math.Min(.6f, next.DistanceTo(visualPosition));
            visualPosition = next;
            yaw = Mathf.RotateToward(yaw, facing, 9 * dt);
            bend = Mathf.MoveToward(bend, height == CaveHeight.FullHeight ? 0 : 1, 6 * dt);
            crawl = Mathf.MoveToward(crawl, height == CaveHeight.Crawling ? 1 : 0, 6 * dt);
        }
        float burnAge = world.CaveBurnAge;
        if (!entering && burnAge + .35f < lastBurnAge && burnAge < .35f) sounds.PlayCaveTorchBurn();
        lastBurnAge = burnAge;
        float recoil = 1 - Mathf.SmoothStep(.035f, .29f, burnAge);
        float turn = Mathf.AngleDifference(yaw, facing);
        float tuck = crawl * Mathf.SmoothStep(.025f, .69f, Math.Abs(Mathf.Sin(turn)));
        if (dragging) ShowDragged(pull, pursuit!.PullDistance, kick, pursuit.Stage == CaveDenStage.Feeding);
        else if (act && crawl < .5f) ShowAction();
        else {
            actor.Root.Basis = new Basis(Vector3.Up, yaw);
            CaveReviewMotion.Show(actor, stride, bend, crawl, world.TorchLit, recoil, kick, tuck);
            actor.Root.Position = visualPosition + actor.Root.Position - Vector3.Back * stride;
        }
        if (actionTime < actionLength) actionTime += dt;
        actor.LightTorch(world.TorchLit, clock, world.TorchFlare, darkness: 1);
        if (actor.Lanterns is { } wear) {
            var player = world.Me;
            string? equipped = Lanterns.InHand(player);
            holdingLantern = equipped != null && !world.TorchLit && crawl < .5f && !dragging && !act;
            var ground = ValleyCaves.Ground(visualPosition);
            lanternGait.Update(ground, ground.DistanceSquaredTo(lanternGait.Position) > .000001f ? ActorAction.Walk : ActorAction.Idle,
                ground + world.CaveHeading, dt);
            wear.Sync(world, player, equipped, holdingLantern ? actor.Fist(left: true) : null, ActorRig.TorchLightEnergy(1), lanternGait);
        }
        if (showWolf) DrawWolves(location, pursuit!, pull, dt);
        else HideWolves();
        var ahead = showWolf ? pull : actor.Root.Basis.Z;
        var target = visualPosition + Vector3.Up * Mathf.Lerp(.57f, .39f, crawl) + ahead * .46f;
        camera.Position = target + CameraOffset;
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
            distance[i] = Layout.Distance(location, i);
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

    private static class Cutaway {
        private const float RowLength = .35f, NearLip = .095f;
        private static readonly StandardMaterial3D Rock = Scanned(Scan.CaveRock, .94f);
        private static readonly Color FloorColor = new("f2eee6"), WallColor = new("e9e5de"), LipColor = new("f5f2ed");
        private static readonly Vector3 CameraSide = (CameraOffset with { Y = 0 }).Normalized();
        private readonly record struct Arm(int Passage, bool Starts, Vector3 Direction, float Angle, float Length);
        private readonly record struct Opening(Vector3 Left, Vector3 Right, float Height) {
            public Vector3 Across => (Right - Left).Normalized();
        }
        private readonly record struct Point(Vector3 At, Vector2 Uv);

        public static void Build(Node3D root, Node3D[] passages, Node3D[] junctions) {
            Rock.GetRid();
            var arms = new List<Arm>[junctions.Length];
            for (int i = 0; i < arms.Length; i++) arms[i] = new List<Arm>(3);
            for (int i = 0; i < passages.Length; i++) {
                var passage = Layout.Passages[i];
                var vector = Layout.Nodes[passage.End] - Layout.Nodes[passage.Start];
                float length = vector.Length();
                var direction = (vector with { Y = 0 }).Normalized();
                arms[passage.Start].Add(new(i, true, direction, Mathf.Atan2(direction.Z, direction.X), length));
                arms[passage.End].Add(new(i, false, -direction, Mathf.Atan2(-direction.Z, -direction.X), length));
            }
            var starts = new Opening[passages.Length];
            var ends = new Opening[passages.Length];
            for (int i = 0; i < junctions.Length; i++) junctions[i] = Junction(root, i, arms[i], starts, ends);
            for (int i = 0; i < passages.Length; i++) passages[i] = Passage(root, i, starts[i], ends[i]);
        }

        private static Node3D Junction(Node3D root, int node, List<Arm> arms, Opening[] starts, Opening[] ends) {
            var surface = new Node3D { Visible = false };
            root.AddChild(surface);
            var center = Layout.Nodes[node];
            arms.Sort(static (a, b) => a.Angle.CompareTo(b.Angle));
            bool chamber = node == ValleyCaves.Campfire || node == ValleyCaves.Diary || node == ValleyCaves.FarSide;
            foreach (var den in ValleyCaves.DenMouths) chamber |= node == den.Inside;
            float radius = chamber ? 1.62f : .71f;
            foreach (var arm in arms) radius = Math.Min(radius, arm.Length * .36f);
            var openings = new Opening[arms.Count];
            using var mesh = Begin();
            for (int i = 0; i < arms.Count; i++) {
                var arm = arms[i];
                var height = Layout.Passages[arm.Passage].Height;
                float left = chamber ? 1.32f : Width(height), right = left;
                if (arms.Count > 1) {
                    float before = Gap(arms[(i + arms.Count - 1) % arms.Count].Angle, arm.Angle);
                    float after = Gap(arm.Angle, arms[(i + 1) % arms.Count].Angle);
                    // Give each close pair room on the other side of the opening.
                    left = Math.Min(left, radius * Mathf.Tan(Math.Min(1f, before * .47f)));
                    right = Math.Min(right, radius * Mathf.Tan(Math.Min(1f, after * .47f)));
                }
                var across = Vector3.Down.Cross(arm.Direction);
                var at = center + radius * arm.Direction;
                var opening = new Opening(at - across * left, at + across * right, Height(height));
                openings[i] = opening;
                if (arm.Starts) starts[arm.Passage] = opening;
                else ends[arm.Passage] = new(opening.Right, opening.Left, opening.Height);
                for (int column = 0; column < 4; column++)
                    Triangle(mesh, Ground(center), Ground(opening.Left.Lerp(opening.Right, column * .25f)),
                        Ground(opening.Left.Lerp(opening.Right, (column + 1) * .25f)), Vector3.Up, FloorColor);
            }
            for (int i = 0; i < openings.Length; i++) {
                var opening = openings[i];
                var next = openings[(i + 1) % openings.Length];
                var a = opening.Right - center;
                var b = next.Left - center;
                float from = Mathf.Atan2(a.Z, a.X);
                float arc = Gap(from, Mathf.Atan2(b.Z, b.X));
                int rows = Math.Max(1, Mathf.CeilToInt(arc * Math.Max(a.Length(), b.Length()) / RowLength));
                float u = center.X + center.Z;
                var last = opening.Right;
                var previousInward = -opening.Across;
                for (int row = 1; row <= rows; row++) {
                    float t = row / (float)rows;
                    float angle = from + arc * t;
                    float width = Mathf.Lerp(a.Length(), b.Length(), t) + .063f * Mathf.Sin(t * Mathf.Pi) * Mathf.Sin(angle * 8.7f);
                    var point = row == rows ? next.Left : center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * width;
                    Triangle(mesh, Ground(center), Ground(last), Ground(point), Vector3.Up, FloorColor);
                    float v = u + last.DistanceTo(point);
                    var inward = row == rows ? next.Across : (center - point).Normalized();
                    if (node != Layout.Passages[ValleyCaves.EntryPassage].Start || arms.Count > 1)
                        Wall(mesh, last, point, previousInward, inward, u, v,
                            Mathf.Lerp(opening.Height, next.Height, (row - 1f) / rows), Mathf.Lerp(opening.Height, next.Height, t));
                    last = point;
                    previousInward = inward;
                    u = v;
                }
            }
            Commit(surface, mesh);
            return surface;
        }

        private static Node3D Passage(Node3D root, int index, Opening start, Opening end) {
            var surface = new Node3D { Visible = false };
            root.AddChild(surface);
            var passage = Layout.Passages[index];
            var direction = (Layout.Nodes[passage.End] - Layout.Nodes[passage.Start]).Normalized();
            var across = Vector3.Down.Cross(direction).Normalized();
            float length = ((end.Left + end.Right) * .5f - (start.Left + start.Right) * .5f).Length();
            int count = Math.Max(1, Mathf.CeilToInt(length / RowLength));
            float anchor = start.Left.Dot(direction);
            using var mesh = Begin();
            var previous = Section(0);
            for (int row = 1; row <= count; row++) {
                float t = row / (float)count;
                var line = Section(t);
                for (int column = 0; column < 4; column++) {
                    float a = column * .25f, b = a + .25f;
                    Quad(mesh, Ground(previous.Left.Lerp(previous.Right, a)), Ground(previous.Left.Lerp(previous.Right, b)),
                        Ground(line.Left.Lerp(line.Right, b)), Ground(line.Left.Lerp(line.Right, a)), Vector3.Up, FloorColor);
                }
                float u = anchor + (row - 1f) * length / count, v = anchor + t * length;
                Wall(mesh, previous.Left, line.Left, across, across, u, v, previous.Height, line.Height);
                Wall(mesh, previous.Right, line.Right, -across, -across, u, v, previous.Height, line.Height);
                previous = line;
            }
            Commit(surface, mesh);
            for (int i = 0; i < Mathf.RoundToInt(length * 2.2f); i++) {
                int key = index * 37 + i;
                var line = Section(Thing.Variation(key, 27));
                var at = line.Left.Lerp(line.Right, i % 2 == 0 ? .12f : .88f);
                float size = Mathf.Lerp(.21f, .45f, Thing.Variation(key, 29));
                var stone = Add(surface, NatureShape.Lumps(key % NatureShape.Variants, detail: 0), Rock, Ground(at).At,
                    scale: new Vector3(size, .34f * size, size));
                stone.Rotation = new Vector3(0, Mathf.Tau * Thing.Variation(key, 30), 0);
            }
            return surface;

            Opening Section(float t) {
                var left = start.Left.Lerp(end.Left, t);
                var right = start.Right.Lerp(end.Right, t);
                var center = (left + right) * .5f;
                float weight = Mathf.SmoothStep(0, .36f, t) * (1 - Mathf.SmoothStep(.64f, 1, t));
                float width = Width(passage.Height) + .065f * Mathf.Sin((anchor + t * length) * 4.82f);
                var wobble = across * (.053f * Mathf.Sin((anchor + t * length) * 5.48f));
                return new(left.Lerp(center - across * width + wobble, weight),
                    right.Lerp(center + across * width + wobble, weight), Mathf.Lerp(start.Height, end.Height, t));
            }
        }

        private static float Width(CaveHeight height) => height switch { CaveHeight.Crawling => .44f, CaveHeight.BentOver => .82f, _ => .98f };
        private static float Height(CaveHeight height) => height switch { CaveHeight.Crawling => .77f, CaveHeight.BentOver => 1.23f, _ => 2.12f };
        private static float Gap(float from, float to) => Mathf.PosMod(to - from, Mathf.Tau);
        private static Point Ground(Vector3 at) => new(at + Vector3.Up * (.014f * Mathf.Sin(at.X * 19 + at.Z * 16)),
            new(at.X, at.Z));

        private static SurfaceTool Begin() {
            var mesh = new SurfaceTool();
            mesh.Begin(Mesh.PrimitiveType.Triangles);
            mesh.SetMaterial(Rock);
            return mesh;
        }

        private static void Commit(Node3D node, SurfaceTool mesh) {
            mesh.GenerateTangents();
            node.AddChild(new MeshInstance3D { Mesh = mesh.Commit() });
        }

        private static void Wall(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 inA, Vector3 inB,
            float u, float v, float hA, float hB) {
            // The face nearest the camera is cut down to the floor. The far face curves into the remaining roof lip.
            float revealA = Mathf.SmoothStep(-.065f, .34f, inA.Dot(CameraSide));
            float revealB = Mathf.SmoothStep(-.065f, .34f, inB.Dot(CameraSide));
            float heightA = Mathf.Lerp(NearLip, hA, revealA), heightB = Mathf.Lerp(NearLip, hB, revealB);
            var face = (inA + inB).Normalized();
            for (int row = 0; row < 4; row++) {
                float lo = row * .25f, hi = lo + .25f;
                Quad(mesh, A(lo), A(hi), B(hi), B(lo), face, WallColor);
            }
            var lipA = A(1);
            var lipB = B(1);
            Quad(mesh, lipA, Over(lipA, inA, revealA), Over(lipB, inB, revealB), lipB, Vector3.Up, LipColor);

            Point A(float t) => At(a, u, inA, heightA * t, t, revealA);
            Point B(float t) => At(b, v, inB, heightB * t, t, revealB);

            static Point Over(Point p, Vector3 inward, float reveal) {
                float depth = Mathf.Lerp(.07f, .27f, reveal);
                return new(p.At + inward * depth - Vector3.Up * .052f, p.Uv + new Vector2(0, depth));
            }

            static Point At(Vector3 p, float along, Vector3 inward, float y, float t, float reveal) {
                float rough = (.025f * Mathf.Sin(p.X * 12 + p.Z * 9 + y * 15) + .018f * Mathf.Cos(p.Z * 7 - y * 6))
                    * Mathf.Sin(t * Mathf.Pi);
                return new(p + Vector3.Up * (y - .031f) + inward * (rough + .12f * t * t * reveal), new(along, y));
            }
        }

        private static void Quad(SurfaceTool mesh, Point a, Point b, Point c, Point d, Vector3 normal, Color color) {
            Triangle(mesh, a, b, c, normal, color);
            Triangle(mesh, a, c, d, normal, color);
        }

        private static void Triangle(SurfaceTool mesh, Point a, Point b, Point c, Vector3 outward, Color color) {
            var normal = (c.At - a.At).Cross(b.At - a.At).Normalized();
            if (normal.Dot(outward) < 0) { (b, c) = (c, b); normal = -normal; }
            mesh.SetNormal(normal);
            Add(a); Add(b); Add(c);

            void Add(Point point) {
                var at = point.At;
                float grain = .039f * Mathf.Sin(at.X * 21 + at.Z * 12 + at.Y * 14) + .03f * Mathf.Cos(at.X * 11 - at.Z * 19);
                mesh.SetColor(grain < 0 ? color.Darkened(-grain) : color.Lightened(grain));
                mesh.SetUV(point.Uv);
                mesh.AddVertex(at);
            }
        }
    }
}
