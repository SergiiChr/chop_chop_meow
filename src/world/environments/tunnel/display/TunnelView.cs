using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the rock as it opens, the rubble left at its sides, and masonry laid in from the valley end.</summary>
internal sealed partial class TunnelView : Node3D {
    private static readonly StringName Span = "span", BuildHeight = "build_height", Interior = "interior", InteriorLight = "interior_light",
        Cutaway = "cutaway", Viewer = "viewer", CameraSide = "camera_side", Cuttable = "cuttable";
    private static readonly Lazy<ShaderMaterial> Stone = new(Material);
    private const int Sections = 24, RocksPerSection = 9, MouthCourses = 13;
    private const float MouthWork = 2.2f;
    private readonly MeshInstance3D[] narrow = new MeshInstance3D[Sections], wide = new MeshInstance3D[Sections],
        lined = new MeshInstance3D[Sections], narrowFloor = new MeshInstance3D[Sections], wideFloor = new MeshInstance3D[Sections];
    private readonly Node3D[] rubble = new Node3D[Sections];
    private readonly MeshInstance3D[] valley = new MeshInstance3D[3], badlands = new MeshInstance3D[3];
    private MeshInstance3D face = null!, cutRock = null!, valleyApron = null!, badlandsApron = null!;
    private MeshInstance3D? fuse;
    private float lastOpen = -1, lastWide = -1, lastCleared = -1, lastLined = -1;
    private bool lastActive;
    private bool lastCutaway;
    private int valleyCourse = -1, badlandsCourse = -1;

    public override void _Ready() {
        for (int i = 0; i < Sections; i++) {
            float from = Boundary(i), to = Boundary(i + 1);
            narrowFloor[i] = Add(TunnelShape.Bed(from, to, TunnelTerrain.NarrowHalfWidth), true);
            wideFloor[i] = Add(TunnelShape.Bed(from, to, TunnelTerrain.WideHalfWidth), true);
            narrow[i] = Add(TunnelShape.Shell(from, to, false, false), true);
            wide[i] = Add(TunnelShape.Shell(from, to, true, false), true);
            lined[i] = Add(TunnelShape.Shell(from, to, true, true), true);
            rubble[i] = Rubble(from, to, i);
        }
        for (int i = 0; i < valley.Length; i++) {
            valley[i] = Add(TunnelShape.Portal(0, true, i != 0, i == 2), cuttable: true);
            badlands[i] = Add(TunnelShape.Portal(TunnelTerrain.Length, false, i != 0, i == 2), cuttable: true);
        }
        cutRock = Add(TunnelShape.CutRock());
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

    internal static bool Inside(World world) {
        if (world.Caves.Underground || !world.Tunnel.Stands(world.Player)) return false;
        float along = TunnelTerrain.Along(world.Player);
        return along > 0 && along < TunnelTerrain.Length;
    }

    /// <summary>The overhead opening ends just behind the work face, never down the unexcavated tunnel.</summary>
    internal static Vector2 CutSpan(World world) {
        float along = TunnelTerrain.Along(world.Player);
        return new Vector2(Math.Max(-.48f, along - 17), Math.Min(world.Tunnel.OpenLength + .74f, along + 17));
    }

    internal void Update(World world, Vector2 viewAt, Vector3 cameraBack, Vector2 cutSpan, bool below) {
        var project = world.Tunnel;
        bool active = !below && project.Stage != TunnelStage.Unmarked;
        if (Visible != active) Visible = active;
        if (!active) return;
        bool cutaway = cutSpan != Vector2.Zero;
        if (cutaway != lastCutaway) {
            Stone.Value.SetShaderParameter(Cutaway, cutaway);
            cutRock.Visible = cutaway;
            lastCutaway = cutaway;
        }
        if (cutaway) {
            Stone.Value.SetShaderParameter(Viewer, viewAt);
            // The rock's skirt is below the floor the cut projects onto, so it needs overlap beneath both ends.
            cutRock.SetInstanceShaderParameter(Span, cutSpan + new Vector2(-.65f, .65f));
            Stone.Value.SetShaderParameter(CameraSide, new Vector2(cameraBack.X, cameraBack.Z));
        }

        bool fuseRun = project.Stage is TunnelStage.RigExplosives or TunnelStage.Blasting && world.ThingsOf(ThingKind.TunnelFuse).Count > 0;
        if (fuseRun) {
            fuse ??= Add(TunnelShape.Fuse(project.FuseEnd, project.Spot(0), project.Spot(project.SpotCount - 1)), true);
            if (!fuse.Visible) fuse.Visible = true;
        } else if (fuse is { Visible: true }) fuse.Visible = false;

        float open = project.OpenLength;
        float wideLength = project.Stage >= TunnelStage.ClearRubble ? TunnelTerrain.Length
            : project.BlastedSpots * TunnelTerrain.Length / project.SpotCount;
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
            rubble[i].Visible = wideLength > from && clear < to;
        }
        bool through = open >= TunnelTerrain.Length;
        bool valleyWide = wideLength > 0, badlandsWide = wideLength >= TunnelTerrain.Length;
        Portal(valley, true, valleyWide, line / MouthWork, ref valleyCourse);
        Portal(badlands, through, badlandsWide, (line - (TunnelTerrain.Length - MouthWork)) / MouthWork, ref badlandsCourse);
        valleyApron.Visible = true;
        badlandsApron.Visible = through;
        face.Visible = open < TunnelTerrain.Length;
        if (face.Visible) face.Position = WorldView.To3(TunnelTerrain.At(open));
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

    private Node3D Rubble(float from, float to, int section) {
        var random = new Random(3719 + section);
        var shape = NatureShape.Rocks(section % NatureShape.Variants);
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = shape, InstanceCount = RocksPerSection };
        for (int i = 0; i < RocksPerSection; i++) {
            float x = (i % 2 == 0 ? -1 : 1) * (1.08f + .69f * random.NextSingle());
            float z = Mathf.Lerp(from, to, random.NextSingle()), s = .19f + .32f * random.NextSingle();
            var basis = new Basis(Vector3.Up, random.NextSingle() * Mathf.Tau).Scaled(new Vector3(s, s * .75f, s * .84f));
            multi.SetInstanceTransform(i, new Transform3D(basis, WorldView.To3(TunnelTerrain.At(z, x), .04f)));
        }
        var rocks = new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = NatureShape.PlainRock, Visible = false };
        AddChild(rocks);
        return rocks;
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
