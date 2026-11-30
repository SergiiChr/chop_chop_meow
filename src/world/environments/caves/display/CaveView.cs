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
    /// <summary>Strength of the daylight entering the far mouth at noon.</summary>
    private const float FarDaylightEnergy = 5;
    private static readonly StringName Viewer = "viewer";
    private static readonly ShaderMaterial Rock = MakeRock();
    private static readonly StandardMaterial3D Shade = new();
    private readonly ConcurrentQueue<CaveMesher.Piece> built = new();
    private readonly List<(MeshInstance3D Mesh, bool NearMouth)> pieces = new();
    private Task? building;
    private Stopwatch? clock;
    private bool below;
    private int triangles;
    private SpotLight3D farDaylight = null!;

    private static ShaderMaterial MakeRock() {
        var rock = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/cave/cave_rock.gdshader") };
        rock.SetShaderParameter("rock_albedo", ModelKit.ScanMap(Scan.CaveRock, "albedo"));
        rock.SetShaderParameter("rock_normal", ModelKit.ScanMap(Scan.CaveRock, "bump"));
        rock.SetShaderParameter("rock_height", ModelKit.ScanMap(Scan.CaveRock, "height"));
        return rock;
    }

    public override void _Ready() {
        // What is left of those who never got out: at the skeleton's end, the two dead ends and the blocked exit.
        Remains(CaveRemains.CurledSkeleton, ValleyCaves.Diary, ValleyCaves.DiaryBack, .35f, -.3f, .6f);
        Remains(CaveRemains.Bones, ValleyCaves.DeadEnds[0], ValleyCaves.DeadEndBacks[0], .25f, .2f, .4f);
        Remains(CaveRemains.Skull, ValleyCaves.DeadEnds[1], ValleyCaves.DeadEndBacks[1], .2f, -.2f, .15f);
        Remains(CaveRemains.Skeleton, ValleyCaves.FarSide, ValleyCaves.FarSideBack, .9f, .3f, .8f);
        var mouth = BadlandsTerrain.Mouth - BadlandsTerrain.Inward * 1.2f;
        farDaylight = new SpotLight3D {
            Position = new Vector3(mouth.X, 1.65f, mouth.Y),
            Basis = Basis.LookingAt(new Vector3(BadlandsTerrain.Inward.X, -.27f, BadlandsTerrain.Inward.Y), Vector3.Up),
            SpotRange = 7,
            SpotAngle = 42,
            ShadowEnabled = true,
            Visible = false,
        };
        AddChild(farDaylight);
        var map = ValleyCaves.Map;
        var squares = CaveMesher.Squares(map);
        clock = Stopwatch.StartNew();
        // Two processors stay free for the game itself, which is loading or already being played.
        var spare = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2) };
        building = Task.Run(() => {
            // The floor to walk on first: whoever steps on a square before it is cut waits for it.
            map.Ground.CutAll(spare);
            Parallel.ForEach(squares, spare, square => {
                if (CaveMesher.Build(map, square) is { } piece) built.Enqueue(piece);
            });
        });
        // A recording draws frames as fast as it can, so it waits here for the rock rather than film an empty cave.
        if (OS.HasFeature("movie")) {
            building.Wait();
            while (built.TryDequeue(out var piece)) Add(piece);
        }
    }

    /// <summary>Whether every part of the cave has its mesh.</summary>
    public bool Built => building is { IsCompleted: true } && built.IsEmpty;

    public override void _Process(double delta) {
        // A few meshes a frame keeps each frame short while the rest of the game loads.
        for (int i = 0; i < 6 && built.TryDequeue(out var piece); i++) Add(piece);
        if (clock != null && Built) {
            if (building!.IsFaulted) GD.PushError(building.Exception!.ToString());
            GD.Print($"CAVES: {pieces.Count} meshes, {triangles} triangles in {clock.Elapsed.TotalSeconds:0.0}s");
            clock = null;
        }
    }

    private void Remains(CaveRemains remains, Vector3 end, Vector2 back, float along, float aside, float reach) {
        var model = CaveRemainsModel.Build(remains);
        model.Position = ValleyCaves.OnFloor(end, back, along, aside, reach);
        model.Rotation = new Vector3(0, Mathf.Atan2(back.X, back.Y), 0);
        AddChild(model);
    }

    private void Add(CaveMesher.Piece piece) {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = piece.Corners;
        arrays[(int)Mesh.ArrayType.Normal] = piece.Facing;
        arrays[(int)Mesh.ArrayType.TexUV] = piece.Over;
        arrays[(int)Mesh.ArrayType.TexUV2] = piece.Level;
        arrays[(int)Mesh.ArrayType.Index] = piece.Triangles;
        triangles += piece.Triangles.Length / 3;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var middle = (new Vector2(piece.Square.X, piece.Square.Y) + Vector2.One * .5f) * CaveMesher.Square;
        bool nearMouth = middle.DistanceTo(ValleyCaves.Entrance) < SeenFromOutside;
        var shown = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = Rock,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = below || nearMouth,
        };
        // The whole rock casts the shadows, also the walls left out of view, so no light passes through a wall.
        // Only the faces turned toward a light cast them: a lantern held into a wall at arm's length still lights its passage.
        var shade = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = Shade,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
            Visible = shown.Visible,
        };
        AddChild(shown);
        AddChild(shade);
        pieces.Add((shown, nearMouth));
        pieces.Add((shade, nearMouth));
    }

    /// <summary>Daylight spills down the final passage after the stone across it has settled.</summary>
    public void Daylight(bool underground, Vector2 viewer, float amount, Color color) {
        bool nearby = underground && amount > .002f && viewer.DistanceSquaredTo(BadlandsTerrain.Mouth) < 147;
        farDaylight.Visible = nearby;
        if (!nearby) return;
        farDaylight.LightEnergy = amount * FarDaylightEnergy;
        farDaylight.LightColor = color;
    }

    /// <summary>
    /// Shows the whole cave to a player in it, and only its mouth to one outside.
    /// <paramref name="chest"/> is the player's chest, which the rock in front of is left out for.
    /// </summary>
    public void Show(bool underground, Vector3 chest) {
        // From outside nothing stands between the camera and the player.
        Rock.SetShaderParameter(Viewer, underground ? chest : new Vector3(0, -1000, 0));
        if (underground == below) return;
        below = underground;
        foreach (var (mesh, nearMouth) in pieces) mesh.Visible = below || nearMouth;
    }
}
