using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The Badlands' rocky grassland, weathered walls and plants, ready before a player leaves the cave.</summary>
internal sealed partial class BadlandsView : Node3D {
    private static readonly StringName Viewer = "viewer", CameraBack = "camera_back", ClearForeground = "clear_foreground";
    private static readonly Lazy<BadlandsMesh.Chunk[]> Chunks = new(BadlandsMesh.Build);
    private static readonly Lazy<Mesh> Portal = new(BadlandsPortal.Build);
    private static readonly ShaderMaterial Stone = Material("res://assets/environment/badlands/ground.gdshader");

    public override void _Ready() {
        const string grain = "res://assets/environment/terrain3d/textures/rock_albedo.png";
        Stone.SetShaderParameter("grain", GD.Load<Texture2D>(grain));
        Stone.SetShaderParameter("grass_ground", GD.Load<Texture2D>("res://assets/environment/terrain3d/textures/grass_albedo.png"));
        Stone.SetShaderParameter("soil_ground", ModelKit.ScanMap(Scan.Soil, "albedo"));
        Stone.SetShaderParameter(ClearForeground, false);
        foreach (var chunk in Chunks.Value) {
            var spot = BadlandsTerrain.Point(chunk.Across, chunk.Outwards);
            var origin = new Vector3(spot.X, 0, spot.Y);
            Add(chunk.Ground, Stone, origin);
            Scatter(chunk);
        }
        Add(Apron(), Stone, Vector3.Zero);
        var mouth = BadlandsTerrain.Mouth;
        var portal = new MeshInstance3D { Mesh = Portal.Value, Name = "FarCaveMouth", Position = new Vector3(mouth.X, 0, mouth.Y) };
        portal.SetSurfaceOverrideMaterial(0, Stone);
        AddChild(portal);
        Rock(-2.7f, 2.8f, 1.4f, .4f);
        Rock(3.05f, 3.4f, 1.4f, 1);
        Rock(-5.4f, 5.1f, 1.15f, 2);
        Rock(5.6f, 6.6f, 1.2f, .4f);
        Foliage(-4.8f, 6.25f, Tree3DShape.Bush, .55f, .6f, false);
        Foliage(5.1f, 9.2f, Tree3DShape.Bush, .65f, .1f, true);
        Foliage(13.8f, 35.5f, 2, .72f, 2.1f, false);
        Foliage(18.9f, 37.3f, 2, .58f, .7f, true);
        Foliage(-21, 45, 2, .8f, 1.2f, false);
        for (int i = 0; i < 80; i++) {
            float angle = i * 2.399963f, distance = 2.1f + i % 17 * .24f;
            float u = MathF.Cos(angle) * distance, v = 3.8f + MathF.Sin(angle) * distance;
            if (v < 1.1f || Math.Abs(u) < .7f) continue;
            Tuft(u, v, .8f + i % 5 * .35f, i % 3 == 0 ? new Color("b6a36f") : new Color("70874f"));
        }
    }

    private bool clearing;

    /// <summary>Leaves overhead foreground rock out round the player where they would otherwise be hidden.</summary>
    public void Watch(Vector3 viewer, Vector3 cameraBack, bool clear) {
        if (clear != clearing) {
            Stone.SetShaderParameter(ClearForeground, clear);
            clearing = clear;
        }
        if (!clear) return;
        Stone.SetShaderParameter(Viewer, viewer);
        Stone.SetShaderParameter(CameraBack, cameraBack);
    }

    private static ShaderMaterial Material(string path) => new() { Shader = GD.Load<Shader>(path) };

    private void Add(Mesh mesh, Material material, Vector3 at, bool shadow = true) =>
        AddChild(new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = material,
            Position = at,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        });

    /// <summary>Warms the ground and shared foliage materials before they can be seen.</summary>
    internal static void Warm(Node3D warm) {
        warm.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * .9f }, MaterialOverride = Stone });
        warm.AddChild(BadlandsPlants.Foliage(Tree3DShape.Bush, 0, true));
        var grass = new MultiMesh {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = BadlandsPlants.Grass,
            InstanceCount = 1
        };
        grass.SetInstanceTransform(0, Transform3D.Identity);
        grass.SetInstanceColor(0, Colors.White);
        warm.AddChild(new MultiMeshInstance3D { Multimesh = grass, MaterialOverride = BadlandsPlants.GrassMaterial });
    }

    private void Rock(float u, float v, float size, float yaw) {
        var at = BadlandsTerrain.Point(u, v);
        Add(NatureShape.Rocks(Math.Abs((int)(u * 7)) % NatureShape.Variants), NatureShape.PlainRock,
            new Vector3(at.X, BadlandsTerrain.Height(at), at.Y), size, yaw);
    }

    private void Add(Mesh mesh, Material material, Vector3 at, float size, float yaw) =>
        AddChild(new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = material,
            Position = at,
            Rotation = new Vector3(0, yaw, 0),
            Scale = Vector3.One * size
        });

    private void Foliage(float u, float v, int kind, float size, float yaw, bool dry) {
        var at = BadlandsTerrain.Point(u, v);
        var root = BadlandsPlants.Foliage(kind, Math.Abs((int)(u * 3)) % NatureShape.Variants, dry);
        root.Position = new Vector3(at.X, BadlandsTerrain.Height(at), at.Y);
        root.Scale = Vector3.One * size;
        root.Rotation = new Vector3(0, yaw, 0);
        AddChild(root);
    }

    private static Mesh Apron() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetNormal(Vector3.Up);
        mesh.SetColor(new Color(0, 0, 0, 0));
        Vector2[] corners = [new(-12, -12), new(12, -12), new(12, 3), new(-12, 3)];
        foreach (int index in new[] { 0, 2, 1, 0, 3, 2 }) {
            var at = BadlandsTerrain.Point(corners[index].X, corners[index].Y);
            mesh.AddVertex(new Vector3(at.X, -.035f, at.Y));
        }
        return mesh.Commit();
    }

    private void Tuft(float u, float v, float height, Color color) {
        var at = BadlandsTerrain.Point(u, v);
        var mesh = new MultiMesh {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = BadlandsPlants.Grass,
            InstanceCount = 1
        };
        mesh.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Up, u + v).Scaled(new Vector3(1.6f, height, 1.6f)),
            new Vector3(at.X, BadlandsTerrain.Height(at), at.Y)));
        mesh.SetInstanceColor(0, color);
        AddChild(new MultiMeshInstance3D { Multimesh = mesh, MaterialOverride = BadlandsPlants.GrassMaterial });
    }

    private void Scatter(BadlandsMesh.Chunk chunk) {
        var grass = new List<Transform3D>();
        var random = new Random(8347 + chunk.Across * 6089 + chunk.Outwards * 1741);
        int toX = Math.Min(BadlandsTerrain.HalfWidth, chunk.Across + BadlandsMesh.Side);
        int toZ = Math.Min(BadlandsTerrain.Length, chunk.Outwards + BadlandsMesh.Side);
        for (int z = Math.Max(0, chunk.Outwards); z < toZ; z++)
            for (int x = chunk.Across; x < toX; x++) {
                float u = x + .94f * Next(), v = z + .94f * Next();
                if (Math.Abs(u) < 1.7f && v < 5) continue;
                var p = BadlandsTerrain.Point(u, v);
                var ground = BadlandsTerrain.Sample(x, z);
                if (!BadlandsTerrain.Open(p)) continue;
                float roll = Next(), cover = BadlandsMesh.GrassCover(u, v, ground);
                bool bigger = x % 2 == 0 && z % 2 == 0 && v > 10;
                if (bigger && roll < .025f) Rock(u, v, .7f + Next() * .6f, Next() * Mathf.Tau);
                else if (bigger && roll < .085f && cover > .35f)
                    Foliage(u, v, Tree3DShape.Bush, .3f + Next() * .3f, Next() * Mathf.Tau, x % 3 == 0);
                else if (x % 9 == 0 && z % 9 == 0 && roll < .12f && v > 20)
                    Foliage(u, v, 2, .5f + Next() * .3f, Next() * Mathf.Tau, x % 4 == 0);
                else if (roll < BadlandsTerrain.Transition(.28f, .87f, cover) * .82f) {
                    float scale = .7f + Next() * 1.1f;
                    var basis = new Basis(Vector3.Up, Next() * Mathf.Tau).Scaled(new Vector3(scale, .8f + Next(), scale));
                    grass.Add(new Transform3D(basis, new Vector3(p.X, ground.Height - .02f, p.Y)));
                }
            }
        if (grass.Count == 0) return;
        var multi = new MultiMesh {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = BadlandsPlants.Grass,
            InstanceCount = grass.Count
        };
        for (int i = 0; i < grass.Count; i++) {
            multi.SetInstanceTransform(i, grass[i]);
            multi.SetInstanceColor(i, new Color("658044").Lerp(new Color("b6a36f"), i % 7 / 7f));
        }
        AddChild(new MultiMeshInstance3D {
            Multimesh = multi,
            MaterialOverride = BadlandsPlants.GrassMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        float Next() => (float)random.NextDouble();
    }
}
