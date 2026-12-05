using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the rock as it opens, the rubble that fills the blasted passage, and masonry laid in from the valley end.</summary>
internal sealed partial class TunnelView(TunnelProject project) : Node3D {
    private static readonly StringName Span = "span", BuildHeight = "build_height", Interior = "interior", InteriorLight = "interior_light",
        Cutaway = "cutaway", Viewer = "viewer", CameraBack = "camera_back", Cuttable = "cuttable", Covered = "covered", Sockets = "sockets";
    private static readonly StringName RawRock = "raw_rock", WorkFace = "work_face", Rockfall = "rockfall";
    private static readonly StringName SteppeViewerHeight = "steppe_viewer_height";
    private float steppeViewerHeight = -1000;
    private static readonly Lazy<ShaderMaterial> Stone = new(Material);
    private const int Sections = 24, MouthCourses = 13;
    private const float MouthWork = 2.2f;
    private const int PileLevels = 9;
    private static readonly Lazy<Mesh[][]> PileMeshes = new(() => [
        PileMeshesFor(1), PileMeshesFor(2),
    ]);
    private readonly MeshInstance3D[] narrow = new MeshInstance3D[Sections], wide = new MeshInstance3D[Sections],
        lined = new MeshInstance3D[Sections], narrowFloor = new MeshInstance3D[Sections], wideFloor = new MeshInstance3D[Sections];
    private static readonly Lazy<Mesh[,]> RockfallSlopes = new(BuildRockfallSlopes);
    private readonly MeshInstance3D[] loosePiles = new MeshInstance3D[project.PileLimit + 2];
    private int shownPiles;
    private MeshInstance3D rubbleFace = null!, farRubbleFace = null!;
    private readonly MeshInstance3D[] valley = new MeshInstance3D[3], badlands = new MeshInstance3D[3];
    private MeshInstance3D face = null!, valleyApron = null!, badlandsApron = null!;
    private readonly Node3D portals = new();
    private readonly PickSurface[,] entranceRock = new PickSurface[2, 3];
    private PickSurface faceRock;
    private readonly TunnelFuseView fuse = new(project) { Visible = false };
    private float lastOpen = -1, lastWide = -1, lastCleared = -1, lastLined = -1;
    internal Vector2 VisibleFloor { get; private set; }
    private bool lastActive, lastFarSide;
    private bool lastCutaway, lastCovered, lastSockets;
    private int valleyCourse = -1, badlandsCourse = -1;

    public override void _Ready() {
        for (int i = 0; i < Sections; i++) {
            float from = Boundary(i), to = Boundary(i + 1);
            narrowFloor[i] = Add(TunnelShape.Bed(from, to, TunnelTerrain.NarrowHalfWidth), true, raw: true);
            wideFloor[i] = Add(TunnelShape.Bed(from, to, TunnelTerrain.WideHalfWidth), true, raw: true);
            narrow[i] = Add(TunnelShape.Shell(from, to, false), true, raw: true);
            wide[i] = Add(TunnelShape.Shell(from, to, true), true, raw: true);
            lined[i] = Add(TunnelShape.Lining(from, to), true);
            narrowFloor[i].SetInstanceShaderParameter(Cuttable, false);
            wideFloor[i].SetInstanceShaderParameter(Cuttable, false);
        }
        rubbleFace = Rubble(SlopeMesh(false, TunnelProject.RubbleLayers));
        farRubbleFace = Rubble(SlopeMesh(true, TunnelProject.RubbleLayers));
        for (int i = 0; i < loosePiles.Length; i++) loosePiles[i] = Rubble(PileMeshes.Value[i % 2][0]);
        AddChild(fuse);
        AddChild(portals);
        for (int i = 0; i < valley.Length; i++) {
            valley[i] = Add(TunnelShape.Portal(0, true, i != 0, i == 2), raw: i < 2, parent: portals);
            badlands[i] = Add(TunnelShape.Portal(TunnelTerrain.Length, false, i != 0, i == 2), raw: i < 2, parent: portals);
            entranceRock[0, i] = new PickSurface(valley[i].Mesh);
            entranceRock[1, i] = new PickSurface(badlands[i].Mesh);
        }
        valleyApron = Add(TunnelShape.Apron(0, -1), raw: true, parent: portals);
        badlandsApron = Add(TunnelShape.Apron(TunnelTerrain.Length, 1), raw: true, parent: portals);
        face = Add(TunnelShape.Face(), cuttable: true, raw: true);
        face.SetInstanceShaderParameter(WorkFace, true);
        faceRock = new PickSurface(face.Mesh);
        face.Basis = new Basis(WorldView.To3(TunnelTerrain.Side), Vector3.Up, WorldView.To3(TunnelTerrain.Inward));
    }

    /// <summary>The opening itself and the visible rock or masonry around it select the project from outside.</summary>
    internal bool PickEntrance(Vector3 origin, Vector3 direction, bool far, out float nearest) {
        nearest = float.MaxValue;
        var parts = far ? badlands : valley;
        if (!Visible || !(parts[0].Visible || parts[1].Visible || parts[2].Visible)) return false;
        float courseHeight = TunnelShape.PortalHeight * (far ? badlandsCourse : valleyCourse) / MouthCourses;
        for (int i = 0; i < parts.Length; i++) {
            if (!parts[i].Visible) continue;
            bool partial = parts[1].Visible && parts[2].Visible;
            float low = partial && i == 1 ? courseHeight : float.MinValue;
            float high = partial && i == 2 ? courseHeight : float.MaxValue;
            nearest = entranceRock[far ? 1 : 0, i].Hit(origin, direction, nearest, low, high);
        }
        // Early in digging, the foot of the sloping face sticks out past the mouth.
        if (!far && face.Visible && lastOpen + faceRock.Bounds.Position.Z <= 0) {
            var local = face.Transform.AffineInverse();
            nearest = faceRock.Hit(local * origin, local.Basis * direction, nearest);
        }
        var axis = WorldView.To3(TunnelTerrain.Inward);
        var mouth = WorldView.To3(far ? TunnelTerrain.BadlandsEnd : TunnelTerrain.ValleyEnd);
        float step = direction.Dot(axis);
        if (Math.Abs(step) > .0001f) {
            float depth = (mouth - origin).Dot(axis) / step;
            var point = origin + direction * depth - mouth;
            if (depth > 0 && depth < nearest && TunnelShape.InOpening(point.Dot(WorldView.To3(TunnelTerrain.Side)),
                    point.Y, !parts[0].Visible)) nearest = depth;
        }
        return nearest < float.MaxValue;
    }

    /// <summary>A miner close to the sloping face strikes higher, reaching down as the face moves away.</summary>
    internal Vector3? PickStrike(Vector2 stand) {
        if (!face.Visible) return null;
        var local = face.Transform.AffineInverse() * WorldView.To3(stand);
        local.Y = Mathf.Clamp(2.23f + .73f * local.Z, 1.15f, 1.72f);
        var direction = Vector3.Back;
        float hit = faceRock.Hit(local, direction, float.MaxValue);
        return hit < float.MaxValue ? face.Transform * (local + direction * hit) : null;
    }

    private readonly struct PickSurface(Mesh mesh) {
        internal readonly Aabb Bounds = mesh.GetAabb();
        private readonly Vector3[] faces = mesh.GetFaces();

        internal float Hit(Vector3 origin, Vector3 direction, float nearest, float low = float.MinValue, float high = float.MaxValue) {
            if (!WorldView.RayBox(origin, direction, Bounds, out float box) || box >= nearest) return nearest;
            for (int i = 0; i < faces.Length; i += 3) {
                if (NatureShape.Hit(origin, direction, faces[i], faces[i + 1], faces[i + 2]) is not float hit || hit >= nearest) continue;
                float y = origin.Y + direction.Y * hit;
                if (y >= low && y <= high) nearest = hit;
            }
            return nearest;
        }
    }

    internal void Warm(Node3D stage) {
        fuse.Warm(stage);
        var node = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One * .2f }, MaterialOverride = Stone.Value };
        node.MaterialOverride.GetRid();
        stage.AddChild(node);
    }

    internal static bool Inside(World world) => !world.Caves.Underground && Contains(world, world.Player);

    internal static bool Contains(World world, Vector2 at) {
        float along = TunnelTerrain.Along(at);
        return along > 0 && along < TunnelTerrain.Length && world.Tunnel.Stands(at);
    }

    internal void Update(World world, Vector2 viewAt, Vector3 cameraBack, bool cutaway, bool below) {
        var project = world.Tunnel;
        bool active = !below && project.Stage != TunnelStage.Unmarked;
        if (Visible != active) Visible = active;
        if (!active) return;
        bool covered = Inside(world);
        if (covered != lastCovered) {
            Stone.Value.SetShaderParameter(Covered, covered);
            lastCovered = covered;
        }
        bool sockets = project.Stage is TunnelStage.RigExplosives or TunnelStage.Blasting;
        if (sockets != lastSockets) {
            Stone.Value.SetShaderParameter(Sockets, sockets);
            lastSockets = sockets;
        }
        if (cutaway != lastCutaway) {
            Stone.Value.SetShaderParameter(Cutaway, cutaway);
            portals.Visible = !cutaway;
            lastCutaway = cutaway;
        }
        bool outsideFarMouth = !covered && viewAt.DistanceSquaredTo(TunnelTerrain.BadlandsEnd) < 18 * 18 && BadlandsTerrain.Contains(viewAt);
        float height = outsideFarMouth ? world.WalkingHeight(viewAt) : -1000;
        if (height != steppeViewerHeight) {
            Stone.Value.SetShaderParameter(SteppeViewerHeight, height);
            steppeViewerHeight = height;
        }
        if (cutaway || outsideFarMouth) {
            Stone.Value.SetShaderParameter(Viewer, viewAt);
            Stone.Value.SetShaderParameter(CameraBack, cameraBack);
        }

        float open = project.OpenLength;
        float wideLength = project.WidenedLength;
        float clear = project.ClearedLength;
        float line = project.LiningProgress * TunnelTerrain.Length;
        bool blocked = wideLength > clear;
        bool farSide = blocked && TunnelTerrain.Along(viewAt) > (wideLength + clear) * .5f;
        VisibleFloor = new Vector2(farSide ? wideLength : -TunnelTerrain.ValleyApron,
            blocked && !farSide ? clear : open + TunnelTerrain.BadlandsApron);
        var ends = world.ThingsOf(ThingKind.TunnelFuse);
        if (project.Stage == TunnelStage.Blasting || project.Stage == TunnelStage.RigExplosives && ends.Count > 0) {
            if (!fuse.Visible) fuse.Visible = true;
            fuse.ShowBurn(world, ends.Count > 0 ? ends[0] : null, covered, VisibleFloor);
        } else if (fuse.Visible) fuse.Visible = false;

        ShowLoosePiles(project);
        if (lastActive && open == lastOpen && wideLength == lastWide && clear == lastCleared && line == lastLined
            && farSide == lastFarSide) return;
        lastActive = true; lastFarSide = farSide;
        lastOpen = open; lastWide = wideLength; lastCleared = clear; lastLined = line;

        // Where the last two slopes meet, removing their upper stones exposes the Badlands above the ridge.
        bool finalBank = blocked && project.Stage == TunnelStage.ClearRubble && project.RemainingRubbleLayers < TunnelProject.RubbleLayers;
        float direction = farSide ? -1 : 1;
        float toe = farSide ? wideLength : clear;
        float scale = project.Stage == TunnelStage.Blasting ? Math.Min(1, (wideLength - clear) / (2 * TunnelProject.RockfallRun)) : 1;
        float crest = toe + direction * (TunnelProject.RockfallRun + .4f) * scale;
        float visibleFrom = farSide && !finalBank ? crest : 0;
        float visibleTo = blocked && !farSide && !finalBank ? crest : open;
        Stone.Value.SetShaderParameter(Rockfall, new Vector3(toe, blocked && !finalBank ? direction : 0, scale));
        for (int i = 0; i < Sections; i++) {
            float from = Math.Max(Boundary(i), visibleFrom), to = Math.Min(Boundary(i + 1), visibleTo);
            Show(narrowFloor[i], Math.Max(from, wideLength), to);
            Show(wideFloor[i], Math.Max(from, line), Math.Min(to, wideLength));
            Show(narrow[i], Math.Max(from, wideLength), to);
            Show(wide[i], Math.Max(from, line), Math.Min(to, wideLength));
            Show(lined[i], from, Math.Min(to, line));
        }
        int layers = finalBank ? project.RemainingRubbleLayers : TunnelProject.RubbleLayers;
        float bankLength = 2 * TunnelProject.RockfallRun * layers / TunnelProject.RubbleLayers;
        ShowSlope(rubbleFace, blocked && (!farSide || finalBank), false, finalBank ? wideLength - bankLength : clear, layers, scale);
        ShowSlope(farRubbleFace, blocked && (farSide || finalBank), true, wideLength, layers, scale);
        bool through = open >= TunnelTerrain.Length;
        bool valleyWide = wideLength > 0, badlandsWide = wideLength >= TunnelTerrain.Length;
        Portal(valley, !farSide, valleyWide, line / MouthWork, ref valleyCourse);
        Portal(badlands, through && (!blocked || farSide || finalBank), badlandsWide,
            (line - (TunnelTerrain.Length - MouthWork)) / MouthWork, ref badlandsCourse);
        valleyApron.Visible = !farSide;
        badlandsApron.Visible = through && (!blocked || farSide);
        face.Visible = open < TunnelTerrain.Length;
        if (face.Visible) face.Position = WorldView.To3(TunnelTerrain.At(open));
    }

    private static Mesh[,] BuildRockfallSlopes() {
        var slopes = new Mesh[2, TunnelProject.RubbleLayers];
        for (int layers = 1; layers <= TunnelProject.RubbleLayers; layers++) {
            slopes[0, layers - 1] = TunnelRubbleShape.Collapse(71, layers, advancing: true);
            slopes[1, layers - 1] = TunnelRubbleShape.Collapse(67, layers);
        }
        return slopes;
    }

    private static Mesh SlopeMesh(bool far, int layers) => RockfallSlopes.Value[far ? 1 : 0, layers - 1];

    private void ShowSlope(MeshInstance3D slope, bool visible, bool far, float toe, int layers, float depthScale) {
        slope.Visible = visible;
        if (!visible) return;
        var mesh = SlopeMesh(far, layers);
        if (slope.Mesh != mesh) slope.Mesh = mesh;
        float direction = far ? -1 : 1;
        var basis = new Basis(WorldView.To3(-TunnelTerrain.Side * direction), Vector3.Up,
            WorldView.To3(TunnelTerrain.Inward * direction * depthScale));
        slope.Transform = new Transform3D(basis, WorldView.To3(TunnelTerrain.At(toe)));
    }

    private static Mesh[] PileMeshesFor(int pile) {
        var levels = new Mesh[PileLevels];
        for (int i = 0; i < levels.Length; i++) levels[i] = TunnelRubbleShape.LoosePile(1 + i * 2, pile);
        return levels;
    }

    private void ShowLoosePiles(TunnelProject project) {
        int shown = 0;
        if (project.Site is { TunnelStage: TunnelStage.ClearRubble } site) {
            int count = site.TunnelPiles?.Length ?? 2;
            for (int pile = 1; pile <= count; pile++) {
                int stones = TunnelProject.RubbleInPile(site, pile);
                if (stones > 0) ShowPile(stones, pile, project.RubblePile(site, pile));
            }
            for (int side = 1; side <= 2; side++) {
                int stones = project.GrowingPileCount(site, side);
                if (stones > 0) ShowPile(stones, side, project.GrowingPile(side));
            }
        }
        for (int i = shown; i < shownPiles; i++) loosePiles[i].Visible = false;
        shownPiles = shown;

        void ShowPile(int stones, int pile, Vector2 at) {
            float along = TunnelTerrain.Along(at);
            if (along < VisibleFloor.X || along > VisibleFloor.Y) return;
            var mesh = PileMeshes.Value[(pile - 1) % 2][Math.Min(PileLevels - 1, (stones - 1) / 4)];
            var node = loosePiles[shown++];
            if (node.Mesh != mesh) node.Mesh = mesh;
            var position = WorldView.To3(at);
            if (node.Position != position) node.Position = position;
            if (!node.Visible) node.Visible = true;
        }
    }

    internal Vector2 MountainOpening(TunnelProject project, bool far) {
        bool open = !far && project.Stage != TunnelStage.Unmarked || far && project.OpenLength >= TunnelTerrain.Length;
        if (!open) return Vector2.Zero;
        bool wide = far ? project.WidenedLength >= TunnelTerrain.Length : project.WidenedLength > 0;
        int course = far ? badlandsCourse : valleyCourse;
        return new Vector2(wide ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth,
            TunnelShape.PortalHeight * Math.Max(0, course) / MouthCourses);
    }

    private static void Portal(MeshInstance3D[] parts, bool open, bool wide, float built, ref int lastCourse) {
        int course = Mathf.FloorToInt(Mathf.Clamp(built, 0, 1) * MouthCourses + .0001f);
        parts[0].Visible = open && !wide;
        parts[1].Visible = open && wide && course < MouthCourses;
        parts[2].Visible = open && wide && course > 0;
        if (course == lastCourse) return;
        lastCourse = course;
        float top = TunnelShape.PortalHeight * course / MouthCourses;
        parts[1].SetInstanceShaderParameter(BuildHeight, new Vector2(course == 0 ? -1000 : top, 1000));
        parts[2].SetInstanceShaderParameter(BuildHeight, new Vector2(-1000, course == MouthCourses ? 1000 : top));
    }

    private static void Show(MeshInstance3D part, float from, float to) {
        part.Visible = to > from + .001f;
        if (part.Visible) part.SetInstanceShaderParameter(Span, new Vector2(from - .001f, to + .001f));
    }

    private static float Boundary(int index) => TunnelTerrain.Length * index / Sections;

    private MeshInstance3D Add(Mesh mesh, bool inside = false, bool cuttable = false, bool raw = false, Node3D? parent = null) {
        var node = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = Stone.Value,
            Visible = false,
            CastShadow = inside ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
        };
        node.SetInstanceShaderParameter(Interior, inside);
        node.SetInstanceShaderParameter(RawRock, raw);
        node.SetInstanceShaderParameter(Cuttable, inside || cuttable);
        node.SetInstanceShaderParameter(InteriorLight, inside ? .10f : .035f);
        (parent ?? this).AddChild(node);
        return node;
    }

    private MeshInstance3D Rubble(Mesh mesh) {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = CaveBlockageProp.Rock, Visible = false };
        AddChild(part);
        CaveMouthLight.Receive(part);
        return part;
    }

    private static ShaderMaterial Material() {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/tunnel/tunnel.gdshader") };
        CaveView.ApplyRockScan(material);
        material.SetShaderParameter("valley_soil", GD.Load<Texture2D>("res://assets/environment/terrain3d/path_albedo.jpg"));
        material.SetShaderParameter("badlands_soil", ModelKit.ScanMap(Scan.Soil, "albedo"));
        var start = TunnelTerrain.ValleyEnd; var axis = TunnelTerrain.Inward;
        material.SetShaderParameter("axis", new Vector4(start.X, start.Y, axis.X, axis.Y));
        material.SetShaderParameter("tunnel_length", TunnelTerrain.Length);
        material.SetShaderParameter("portal_inset", TunnelTerrain.PortalInset);
        material.SetShaderParameter("portal_size", new Vector2(TunnelTerrain.WideHalfWidth, TunnelShape.PortalHeight));
        material.SetShaderParameter("grain", ModelKit.ScanMap(Scan.Rock, "albedo"));
        return material;
    }
}
