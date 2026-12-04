using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the rock as it opens, the rubble that fills the blasted passage, and masonry laid in from the valley end.</summary>
internal sealed partial class TunnelView : Node3D {
    private static readonly StringName Span = "span", BuildHeight = "build_height", Interior = "interior", InteriorLight = "interior_light",
        Cutaway = "cutaway", Viewer = "viewer", CameraBack = "camera_back", Cuttable = "cuttable", Covered = "covered", Sockets = "sockets";
    private static readonly Lazy<ShaderMaterial> Stone = new(Material);
    private const int Sections = 24, MouthCourses = 13;
    private const float MouthWork = 2.2f;
    private const int PileLevels = 9;
    private static readonly Lazy<Mesh[][]> PileMeshes = new(() => [
        PileMeshesFor(1), PileMeshesFor(2),
    ]);
    private readonly MeshInstance3D[] narrow = new MeshInstance3D[Sections], wide = new MeshInstance3D[Sections],
        lined = new MeshInstance3D[Sections], narrowFloor = new MeshInstance3D[Sections], wideFloor = new MeshInstance3D[Sections];
    private readonly MeshInstance3D[] rubble = new MeshInstance3D[Sections];
    private readonly MeshInstance3D[] loosePiles = new MeshInstance3D[2];
    private MeshInstance3D rubbleFace = null!, farRubbleFace = null!;
    private readonly MeshInstance3D[] valley = new MeshInstance3D[3], badlands = new MeshInstance3D[3];
    private MeshInstance3D face = null!, valleyApron = null!, badlandsApron = null!;
    private TunnelFuseView? fuse;
    private float lastOpen = -1, lastWide = -1, lastCleared = -1, lastLined = -1;
    private bool lastActive;
    private bool lastCutaway, lastCovered, lastSockets;
    private int valleyCourse = -1, badlandsCourse = -1;

    public override void _Ready() {
        for (int i = 0; i < Sections; i++) {
            float from = Boundary(i), to = Boundary(i + 1);
            narrowFloor[i] = Add(TunnelShape.Bed(from, to, TunnelTerrain.NarrowHalfWidth), true);
            wideFloor[i] = Add(TunnelShape.Bed(from, to, TunnelTerrain.WideHalfWidth), true);
            narrow[i] = Add(TunnelShape.Shell(from, to, false, false), true);
            wide[i] = Add(TunnelShape.Shell(from, to, true, false), true);
            lined[i] = Add(TunnelShape.Shell(from, to, true, true), true);
            rubble[i] = Rubble(TunnelRubbleShape.Heap(from, to, i));
        }
        rubbleFace = Rubble(TunnelRubbleShape.Heap(.21f, .51f, 71, edge: true));
        farRubbleFace = Rubble(TunnelRubbleShape.Heap(TunnelTerrain.Length - 1.06f, TunnelTerrain.Length - .84f, 67, edge: true));
        for (int i = 0; i < loosePiles.Length; i++) loosePiles[i] = Rubble(PileMeshes.Value[i][0]);
        for (int i = 0; i < valley.Length; i++) {
            valley[i] = Add(TunnelShape.Portal(0, true, i != 0, i == 2), cuttable: true);
            badlands[i] = Add(TunnelShape.Portal(TunnelTerrain.Length, false, i != 0, i == 2), cuttable: true);
        }
        valleyApron = Add(TunnelShape.Apron(0, -3.1f));
        badlandsApron = Add(TunnelShape.Apron(TunnelTerrain.Length, 3.1f));
        face = Add(TunnelShape.Face(), cuttable: true);
        face.Basis = new Basis(WorldView.To3(TunnelTerrain.Side), Vector3.Up, WorldView.To3(TunnelTerrain.Inward));
    }

    internal static void Warm(Node3D stage) {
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
            lastCutaway = cutaway;
        }
        if (cutaway) {
            Stone.Value.SetShaderParameter(Viewer, viewAt);
            Stone.Value.SetShaderParameter(CameraBack, cameraBack);
        }

        var ends = world.ThingsOf(ThingKind.TunnelFuse);
        if (project.Stage == TunnelStage.Blasting || project.Stage == TunnelStage.RigExplosives && ends.Count > 0) {
            if (fuse == null) { fuse = new TunnelFuseView(project); AddChild(fuse); }
            if (!fuse.Visible) fuse.Visible = true;
            fuse.ShowBurn(world, ends.Count > 0 ? ends[0] : null, covered);
        } else if (fuse is { Visible: true }) fuse.Visible = false;

        ShowLoosePiles(project);
        float open = project.OpenLength;
        float wideLength = project.WidenedLength;
        float clear = project.ClearedLength;
        float line = project.LiningProgress * TunnelTerrain.Length;
        if (lastActive && open == lastOpen && wideLength == lastWide && clear == lastCleared && line == lastLined) return;
        lastActive = true;
        lastOpen = open; lastWide = wideLength; lastCleared = clear; lastLined = line;
        for (int i = 0; i < Sections; i++) {
            float from = Boundary(i), to = Boundary(i + 1);
            Show(narrowFloor[i], Math.Max(from, wideLength), Math.Min(to, open));
            Show(wideFloor[i], from, Math.Min(to, wideLength));
            Show(narrow[i], Math.Max(from, wideLength), Math.Min(to, open));
            Show(wide[i], Math.Max(from, line), Math.Min(to, wideLength));
            Show(lined[i], from, Math.Min(to, line));
            Show(rubble[i], to > clear && from < wideLength ? clear : wideLength, wideLength);
        }
        bool blocked = wideLength > clear;
        rubbleFace.Visible = blocked;
        if (blocked) {
            rubbleFace.Position = WorldView.To3(TunnelTerrain.Inward * clear);
            Show(rubbleFace, clear - .06f, wideLength);
        }
        farRubbleFace.Visible = blocked && wideLength >= TunnelTerrain.Length;
        if (farRubbleFace.Visible) Show(farRubbleFace, clear, wideLength + .06f);
        bool through = open >= TunnelTerrain.Length;
        bool valleyWide = wideLength > 0, badlandsWide = wideLength >= TunnelTerrain.Length;
        Portal(valley, true, valleyWide, line / MouthWork, ref valleyCourse);
        Portal(badlands, through, badlandsWide, (line - (TunnelTerrain.Length - MouthWork)) / MouthWork, ref badlandsCourse);
        valleyApron.Visible = true;
        badlandsApron.Visible = through;
        face.Visible = open < TunnelTerrain.Length;
        if (face.Visible) face.Position = WorldView.To3(TunnelTerrain.At(open));
    }

    private static Mesh[] PileMeshesFor(int pile) {
        var levels = new Mesh[PileLevels];
        for (int i = 0; i < levels.Length; i++) levels[i] = TunnelRubbleShape.LoosePile(1 + i * 2, pile);
        return levels;
    }

    private void ShowLoosePiles(TunnelProject project) {
        var site = project.Site;
        for (int i = 0; i < loosePiles.Length; i++) {
            int pile = i + 1;
            var node = loosePiles[i];
            int count = site == null ? 0 : project.RubbleShownInPile(site, pile);
            bool visible = count > 0;
            if (node.Visible != visible) node.Visible = visible;
            if (!visible) continue;
            int level = Math.Min(PileLevels - 1, (count - 1) / 4);
            var mesh = PileMeshes.Value[i][level];
            if (node.Mesh != mesh) node.Mesh = mesh;
            var position = WorldView.To3(project.RubblePile(site!, pile));
            if (node.Position != position) node.Position = position;
        }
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

    private MeshInstance3D Add(Mesh mesh, bool inside = false, bool cuttable = false) {
        var node = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = Stone.Value,
            Visible = false,
            CastShadow = inside ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
        };
        node.SetInstanceShaderParameter(Interior, inside);
        node.SetInstanceShaderParameter(Cuttable, inside || cuttable);
        node.SetInstanceShaderParameter(InteriorLight, inside ? .10f : .035f);
        AddChild(node);
        return node;
    }

    private MeshInstance3D Rubble(Mesh mesh) {
        var part = Add(mesh, inside: true);
        part.SetInstanceShaderParameter(Cuttable, false);
        return part;
    }

    private static ShaderMaterial Material() {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/tunnel/tunnel.gdshader") };
        var start = TunnelTerrain.ValleyEnd; var axis = TunnelTerrain.Inward;
        material.SetShaderParameter("axis", new Vector4(start.X, start.Y, axis.X, axis.Y));
        material.SetShaderParameter("tunnel_length", TunnelTerrain.Length);
        material.SetShaderParameter("grain", ModelKit.ScanMap(Scan.Rock, "albedo"));
        return material;
    }
}
