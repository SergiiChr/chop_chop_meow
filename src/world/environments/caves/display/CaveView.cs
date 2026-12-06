using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The caves' rock, drawn in the game's own world under the mountains.
/// The meshes are worked out on other threads while the game loads and shown as each is ready.
/// </summary>
internal sealed partial class CaveView : Node3D {
    /// <summary>Metres from X1 within which the rock is drawn for someone standing outside.</summary>
    private const float SeenFromOutside = 14;
    internal const float EntranceLightViewReach = 64;
    private static readonly StringName Viewer = "viewer", ShowFarOpening = "show_far_opening";
    private static readonly ShaderMaterial Rock = MakeRock();
    private static readonly StandardMaterial3D Shade = new();
    private readonly Node3D ceilings = new() { Visible = false }, remainsInCave = new() { Visible = false };
    private const uint RockLayer = 1u << 16;
    // A little carried light bounces back onto the floor in the player's shadow. Rock still blocks it.
    private readonly OmniLight3D bounce = new() {
        LightCullMask = RockLayer,
        ShadowCasterMask = RockLayer,
        ShadowEnabled = true,
        LightSpecular = 0,
        OmniAttenuation = .55f,
        ShadowBias = .01f,
        ShadowNormalBias = .03f,
        Visible = false,
    };
    private readonly bool buildRockMeshes = !Launch.HeadlessUICheck;
    private readonly ConcurrentQueue<CaveMesher.Piece> built = new();
    private readonly List<(MeshInstance3D Mesh, bool NearMouth)> pieces = new();
    private Task? building;
    private Stopwatch? clock;
    private bool below, farOpeningShown;
    private int triangles;
    private CaveMouthLight entranceDaylight = null!, farDaylight = null!;

    private static ShaderMaterial MakeRock() {
        var rock = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/cave/cave_rock.gdshader") };
        ApplyRockScan(rock);
        rock.SetShaderParameter("far_opening", BadlandsTerrain.Mouth + Vector2.Down * BadlandsPortal.DaylightDepth);
        return rock;
    }

    internal static void ApplyRockScan(ShaderMaterial rock) {
        rock.SetShaderParameter("rock_albedo", ModelKit.ScanMap(Scan.CaveRock, "albedo"));
        rock.SetShaderParameter("rock_normal", ModelKit.ScanMap(Scan.CaveRock, "bump"));
        rock.SetShaderParameter("rock_height", ModelKit.ScanMap(Scan.CaveRock, "height"));
    }

    public override void _Ready() {
        Rock.SetShaderParameter(ShowFarOpening, false);
        AddChild(bounce);
        AddChild(ceilings);
        AddChild(remainsInCave);
        // What is left of those who never got out: at the skeleton's end, the two dead ends and the blocked exit.
        Remains(CaveRemains.CurledSkeleton, ValleyCaves.Diary, ValleyCaves.DiaryBack, .35f, -.3f, .6f);
        Remains(CaveRemains.Bones, ValleyCaves.DeadEnds[0], ValleyCaves.DeadEndBacks[0], .25f, .2f, .4f);
        Remains(CaveRemains.Skull, ValleyCaves.DeadEnds[1], ValleyCaves.DeadEndBacks[1], .2f, -.2f, .15f);
        Remains(CaveRemains.Skeleton, ValleyCaves.FarSide, ValleyCaves.FarSideBack, CaveBlockage.SkeletonAlong, .3f, .8f);
        entranceDaylight = new CaveMouthLight(ValleyCaves.Entrance, ValleyCaves.Inward, BadlandsPortal.OpeningMesh(0, scale: .63f));
        farDaylight = new CaveMouthLight(BadlandsTerrain.Mouth, BadlandsTerrain.Inward, BadlandsPortal.OpeningMesh(0), far: true);
        AddChild(entranceDaylight); AddChild(farDaylight);
        var map = ValleyCaves.Map;
        var squares = buildRockMeshes ? CaveMesher.Squares(map) : null;
        (Vector3[] forks, float[][] floorWear) = buildRockMeshes ? CaveMesher.TracePassages(map) : ([], []);
        clock = Stopwatch.StartNew();
        // Two processors stay free for the game itself, which is loading or already being played.
        var spare = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2) };
        building = Task.Run(() => {
            // The floor to walk on first: whoever steps on a square before it is cut waits for it.
            map.Ground.CutAll(spare);
            // Headless UI checks still walk on the rock, but do not draw it.
            if (squares == null) return;
            Parallel.ForEach(squares, spare, square => {
                if (CaveMesher.Build(map, square, forks, floorWear) is { } piece) built.Enqueue(piece);
            });
        });
        // A recording draws frames as fast as it can, so it waits here for the rock rather than film an empty cave.
        if (OS.HasFeature("movie")) {
            building.Wait();
            while (built.TryDequeue(out var piece)) Add(piece);
        }
    }

    /// <summary>Whether the background cave build has finished and its meshes are in the scene.</summary>
    private bool Built => building is { IsCompleted: true } && built.IsEmpty;

    public override void _Process(double delta) {
        // A few meshes a frame keeps each frame short while the rest of the game loads.
        for (int i = 0; i < 6 && built.TryDequeue(out var piece); i++) Add(piece);
        if (clock != null && Built) {
            if (building!.IsFaulted) GD.PushError(building.Exception!.ToString());
            if (buildRockMeshes) GD.Print($"CAVES: {pieces.Count} meshes, {triangles} triangles in {clock.Elapsed.TotalSeconds:0.0}s");
            else GD.Print($"CAVES: collision only in {clock.Elapsed.TotalSeconds:0.0}s");
            clock = null;
        }
    }

    private void Remains(CaveRemains remains, Vector3 end, Vector2 back, float along, float aside, float reach) {
        var model = CaveRemainsModel.Build(remains);
        CaveMouthLight.Receive(model);
        model.Position = ValleyCaves.OnFloor(end, back, along, aside, reach);
        model.Rotation = new Vector3(0, Mathf.Atan2(back.X, back.Y), 0);
        remainsInCave.AddChild(model);
    }

    private void Add(CaveMesher.Piece piece) {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = piece.Corners;
        arrays[(int)Mesh.ArrayType.Normal] = piece.Facing;
        arrays[(int)Mesh.ArrayType.TexUV] = piece.Over;
        arrays[(int)Mesh.ArrayType.TexUV2] = piece.Level;
        arrays[(int)Mesh.ArrayType.Color] = piece.FloorWear;
        arrays[(int)Mesh.ArrayType.Index] = piece.Triangles;
        triangles += piece.Triangles.Length / 3;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var middle = (new Vector2(piece.Square.X, piece.Square.Y) + Vector2.One * .5f) * CaveMesher.Square;
        bool nearMouth = middle.DistanceTo(ValleyCaves.Entrance) < SeenFromOutside;
        var shown = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = Rock,
            Layers = 1 | CaveMouthLight.Layer | RockLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = below || nearMouth,
        };
        // The whole rock casts the shadows, also the walls left out of view, so no light passes through a wall.
        // Only the faces turned toward a light cast them: a lantern held into a wall at arm's length still lights its passage.
        var shade = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = Shade,
            Layers = 1 | CaveMouthLight.Layer | RockLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
            Visible = shown.Visible,
        };
        // From eye level the rock closes overhead. Its lower faces mirrored up to the ceiling
        // follow the same forks and rooms as the floor, including where passages join.
        var ceiling = new MeshInstance3D { Mesh = mesh, MaterialOverride = Rock, Layers = shown.Layers, CastShadow = shown.CastShadow };
        ceiling.SetInstanceShaderParameter("ceiling", true);
        ceilings.AddChild(ceiling);
        AddChild(shown);
        AddChild(shade);
        pieces.Add((shown, nearMouth));
        pieces.Add((shade, nearMouth));
    }

    /// <summary>The nearby rock scatters part of the player's strongest carried light into the shadow of their body.</summary>
    public void Bounce(ActorRig rig) {
        var light = below ? rig.Lanterns?.Brightest(rig.TorchLight) ?? rig.TorchLight : null;
        bool lit = light != null && light.LightEnergy > 0 && light.IsVisibleInTree();
        if (bounce.Visible != lit) bounce.Visible = lit;
        if (!lit) return;
        bounce.GlobalPosition = light!.GlobalPosition;
        bounce.LightColor = light.LightColor;
        bounce.OmniRange = light.OmniRange;
        bounce.LightEnergy = light.LightEnergy * .36f;
    }

    internal bool EntranceDaylight => entranceDaylight.Lit;

    /// <summary>Lights only the passage near each mouth, with shafts cut by the actual rock shadows.</summary>
    public bool Daylight(bool underground, Vector2 viewer, float amount, Color color, int remaining, float collapseAge,
        bool farInView, bool blockedInView = false) {
        float entranceDistance = viewer.DistanceTo(ValleyCaves.Entrance);
        bool entrance = entranceDistance < EntranceLightViewReach;
        float entranceFade = Math.Clamp((EntranceLightViewReach - entranceDistance) / 12, 0, 1);
        float farDistance = viewer.DistanceTo(BadlandsTerrain.Mouth);
        bool far = farInView && farDistance < EntranceLightViewReach;
        float farFade = Math.Clamp((EntranceLightViewReach - farDistance) / 12, 0, 1);
        // From the valley, the sunlit cliff frames a shaded recess. Inside, eyes have adjusted to the passage.
        float entranceLight = amount * entranceFade * (underground ? 1 : .012f);
        entranceDaylight.Show(entrance ? entranceLight : 0, 1, 1, color, underground);
        float fill = CaveDaylight.FarFill(remaining, collapseAge, CaveBlockage.CollapseSeconds);
        float opening = CaveDaylight.FarOpening(remaining);
        float blockedDistance = viewer.DistanceTo(ValleyCaves.Ground(ValleyCaves.FarSide));
        float shafts = blockedInView ? amount * Math.Clamp((EntranceLightViewReach - blockedDistance) / 12, 0, 1) : 0;
        farDaylight.Show(far ? amount * farFade : 0, opening, fill, color, underground, shafts);
        bool openingShown = farDaylight.Lit && fill > 0;
        if (farOpeningShown != openingShown) {
            farOpeningShown = openingShown;
            Rock.SetShaderParameter(ShowFarOpening, openingShown);
        }
        return entranceDaylight.Lit || farDaylight.Lit || shafts > .002f && opening > 0 && fill < 1;
    }

    /// <summary>
    /// Shows the whole cave to a player in it, and only its mouth to one outside.
    /// <paramref name="chest"/> is the player's chest, which the rock in front of is left out for.
    /// </summary>
    public void Show(bool underground, Vector3 chest, bool firstPerson) {
        bool enclose = underground && firstPerson;
        if (ceilings.Visible != enclose) ceilings.Visible = enclose;
        // From outside nothing stands between the camera and the player.
        Rock.SetShaderParameter(Viewer, underground ? chest : new Vector3(0, -1000, 0));
        if (underground == below) return;
        below = underground;
        remainsInCave.Visible = underground;
        foreach (var (mesh, nearMouth) in pieces) mesh.Visible = below || nearMouth;
    }
}
