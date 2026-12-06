using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The Badlands' rocky grassland, weathered walls, water and plants, ready before a player leaves the cave.</summary>
internal sealed partial class BadlandsView : Node3D {
    private static readonly StringName Viewer = "viewer", CameraBack = "camera_back", ClearForeground = "clear_foreground";
    private static readonly Lazy<BadlandsMesh.Chunk[]> Chunks = new(BadlandsMesh.Build);
    private static readonly Lazy<Mesh> Portal = new(BadlandsPortal.Build);
    private static readonly ShaderMaterial GroundMaterial = Material("res://assets/environment/badlands/ground.gdshader");
    private static readonly ShaderMaterial Water = LakeAppearance.CreateMaterial(WaterBody.Lake, false);

    public override void _Ready() {
        const string grain = "res://assets/environment/terrain3d/textures/rock_albedo.png";
        GroundMaterial.SetShaderParameter("grain", GD.Load<Texture2D>(grain));
        GroundMaterial.SetShaderParameter("grass_ground", GD.Load<Texture2D>("res://assets/environment/terrain3d/textures/grass_albedo.png"));
        GroundMaterial.SetShaderParameter("soil_ground", ModelKit.ScanMap(Scan.Soil, "albedo"));
        GroundMaterial.SetShaderParameter(ClearForeground, false);
        var spots = new List<BadlandsGrowth.Spot>();
        foreach (var chunk in Chunks.Value) {
            var spot = BadlandsTerrain.Point(chunk.Across, chunk.Outwards);
            var origin = new Vector3(spot.X, 0, spot.Y);
            Add(chunk.Ground, GroundMaterial, origin);
            if (chunk.Water != null) Add(chunk.Water, Water, origin, false);
            Scatter(chunk, spots);
        }
        Add(Apron(), GroundMaterial, Vector3.Zero);
        var mouth = BadlandsTerrain.Mouth;
        var portal = new MeshInstance3D { Mesh = Portal.Value, Name = "FarCaveMouth", Position = new Vector3(mouth.X, 0, mouth.Y) };
        portal.SetSurfaceOverrideMaterial(0, GroundMaterial);
        AddChild(portal);
        var axis = TunnelTerrain.Inward;
        var tunnel = TunnelTerrain.BadlandsEnd;
        GroundMaterial.SetShaderParameter("portal_inset", TunnelTerrain.PortalInset);
        GroundMaterial.SetShaderParameter(TunnelAxis, new Vector4(tunnel.X, tunnel.Y, axis.X, axis.Y));
        var grass = new List<(Transform3D, Color)>(80);
        for (int i = 0; i < 80; i++) {
            float angle = i * 2.399963f, distance = 2.1f + i % 17 * .24f;
            float u = MathF.Cos(angle) * distance, v = 3.8f + MathF.Sin(angle) * distance;
            if (v < 1.1f || Math.Abs(u) < .7f) continue;
            var at = BadlandsTerrain.Point(u, v);
            var scale = new Vector3(1.6f, .8f + i % 5 * .35f, 1.6f);
            var basis = new Basis(Vector3.Up, u + v).Scaled(scale);
            grass.Add((new Transform3D(basis, WorldView.To3(at, BadlandsTerrain.Height(at))),
                i % 3 == 0 ? new Color("b6a36f") : new Color("70874f")));
        }
        AddGrass(grass, BadlandsPlants.Grass, GeometryInstance3D.ShadowCastingSetting.On);
    }

    private bool clearing;
    private static readonly StringName TunnelSize = "tunnel_size", TunnelAxis = "tunnel_axis";
    private Vector2 tunnelSize;

    internal void TunnelOpening(Vector2 size) {
        if (size == tunnelSize) return;
        tunnelSize = size;
        GroundMaterial.SetShaderParameter(TunnelSize, size);
    }

    /// <summary>Leaves overhead foreground rock out round the player where they would otherwise be hidden.</summary>
    public void Watch(Vector3 viewer, Vector3 cameraBack, bool clear) {
        if (clear != clearing) {
            GroundMaterial.SetShaderParameter(ClearForeground, clear);
            clearing = clear;
        }
        if (!clear) return;
        GroundMaterial.SetShaderParameter(Viewer, viewer);
        GroundMaterial.SetShaderParameter(CameraBack, cameraBack);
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
        warm.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * .9f }, MaterialOverride = GroundMaterial });
        warm.AddChild(new MeshInstance3D { Mesh = BadlandsPlants.Reeds, MaterialOverride = BadlandsPlants.GrassMaterial });
        warm.AddChild(BadlandsPlants.Foliage(Tree3DShape.Bush, 0, true));
        warm.AddChild(BadlandsPlants.Foliage(BadlandsGrowth.Birch, 0, true));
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

    private static Mesh Apron() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetNormal(Vector3.Up);
        mesh.SetColor(new Color(0, 0, 0, 0));
        Vector2[] corners = [new(-15, -12), new(12, -12), new(12, 3), new(-15, 3)];
        foreach (int index in new[] { 0, 2, 1, 0, 3, 2 }) {
            var at = BadlandsTerrain.Point(corners[index].X, corners[index].Y);
            mesh.AddVertex(new Vector3(at.X, -.035f, at.Y));
        }
        return mesh.Commit();
    }

    /// <summary>Draws a square's grass and reeds; its birches, rocks and bushes are the world's own.</summary>
    private void Scatter(BadlandsMesh.Chunk chunk, List<BadlandsGrowth.Spot> spots) {
        var grass = new List<(Transform3D, Color)>();
        var reeds = new List<(Transform3D, Color)>();
        spots.Clear();
        BadlandsGrowth.Scatter(chunk.Across, chunk.Outwards, spots);
        foreach (var spot in spots) {
            float height = BadlandsTerrain.Height(spot.At);
            if (spot.Plant == BadlandsGrowth.Plant.Reeds)
                reeds.Add((new Transform3D(new Basis(Vector3.Up, spot.Turn).Scaled(Vector3.One * spot.Size), WorldView.To3(spot.At, height)), Colors.White));
            else if (spot.Plant == BadlandsGrowth.Plant.Grass) {
                var basis = new Basis(Vector3.Up, spot.Turn).Scaled(new Vector3(spot.Size, spot.Stretch, spot.Size));
                var color = new Color("658044").Lerp(new Color("b6a36f"), grass.Count % 7 / 7f);
                grass.Add((new Transform3D(basis, WorldView.To3(spot.At, height - .02f)), color));
            }
        }
        AddGrass(grass, BadlandsPlants.Grass, GeometryInstance3D.ShadowCastingSetting.Off);
        AddGrass(reeds, BadlandsPlants.Reeds, GeometryInstance3D.ShadowCastingSetting.Off);
    }

    private void AddGrass(List<(Transform3D Pose, Color Color)> grass, Mesh mesh, GeometryInstance3D.ShadowCastingSetting shadows) {
        if (grass.Count == 0) return;
        var multi = new MultiMesh {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = grass.Count
        };
        for (int i = 0; i < grass.Count; i++) {
            multi.SetInstanceTransform(i, grass[i].Pose);
            multi.SetInstanceColor(i, grass[i].Color);
        }
        AddChild(new MultiMeshInstance3D {
            Multimesh = multi,
            MaterialOverride = BadlandsPlants.GrassMaterial,
            CastShadow = shadows
        });
    }
}
