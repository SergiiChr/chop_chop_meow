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
        foreach (var chunk in Chunks.Value) {
            var spot = BadlandsTerrain.Point(chunk.Across, chunk.Outwards);
            var origin = new Vector3(spot.X, 0, spot.Y);
            Add(chunk.Ground, GroundMaterial, origin);
            if (chunk.Water != null) Add(chunk.Water, Water, origin, false);
            Scatter(chunk);
        }
        Add(Apron(), GroundMaterial, Vector3.Zero);
        var mouth = BadlandsTerrain.Mouth;
        var portal = new MeshInstance3D { Mesh = Portal.Value, Name = "FarCaveMouth", Position = new Vector3(mouth.X, 0, mouth.Y) };
        portal.SetSurfaceOverrideMaterial(0, GroundMaterial);
        AddChild(portal);
        var axis = TunnelTerrain.Inward;
        var tunnel = TunnelTerrain.BadlandsEnd;
        GroundMaterial.SetShaderParameter(TunnelAxis, new Vector4(tunnel.X, tunnel.Y, axis.X, axis.Y));
        Rock(-2.7f, 2.8f, 1.4f, .4f);
        nearTunnelRock = Rock(3.05f, 3.4f, 1.4f, 1);
        Rock(-5.4f, 5.1f, 1.15f, 2);
        farTunnelRock = Rock(5.6f, 6.6f, 1.2f, .4f);
        Foliage(-4.8f, 6.25f, Tree3DShape.Bush, .55f, .6f, false);
        Foliage(5.1f, 9.2f, Tree3DShape.Bush, .65f, .1f, true);
        Foliage(13.8f, 35.5f, 2, .72f, 2.1f, false);
        Foliage(18.9f, 37.3f, 2, .58f, .7f, true);
        Foliage(-21, 45, 2, .8f, 1.2f, false);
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
    private MeshInstance3D nearTunnelRock = null!, farTunnelRock = null!;
    private static readonly StringName TunnelWidth = "tunnel_width", TunnelAxis = "tunnel_axis", TunnelCutSpan = "tunnel_cut_span";
    private float tunnelWidth;
    private Vector2 tunnelCutSpan;

    internal void TunnelOpening(float width, Vector2 cutSpan) {
        if (cutSpan != tunnelCutSpan) {
            GroundMaterial.SetShaderParameter(TunnelCutSpan, cutSpan);
            tunnelCutSpan = cutSpan;
        }
        if (width == tunnelWidth) return;
        tunnelWidth = width;
        nearTunnelRock.Visible = farTunnelRock.Visible = width == 0;
        GroundMaterial.SetShaderParameter(TunnelWidth, width);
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

    private MeshInstance3D Rock(float u, float v, float size, float yaw) {
        var at = BadlandsTerrain.Point(u, v);
        return Add(NatureShape.Rocks(Math.Abs((int)(u * 7)) % NatureShape.Variants), NatureShape.PlainRock,
            new Vector3(at.X, BadlandsTerrain.Height(at), at.Y), size, yaw);
    }

    private MeshInstance3D Add(Mesh mesh, Material material, Vector3 at, float size, float yaw) {
        var node = new MeshInstance3D {
            Mesh = mesh,
            MaterialOverride = material,
            Position = at,
            Rotation = new Vector3(0, yaw, 0),
            Scale = Vector3.One * size
        };
        AddChild(node);
        return node;
    }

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
        Vector2[] corners = [new(-15, -12), new(12, -12), new(12, 3), new(-15, 3)];
        foreach (int index in new[] { 0, 2, 1, 0, 3, 2 }) {
            var at = BadlandsTerrain.Point(corners[index].X, corners[index].Y);
            mesh.AddVertex(new Vector3(at.X, -.035f, at.Y));
        }
        return mesh.Commit();
    }

    private void Scatter(BadlandsMesh.Chunk chunk) {
        var grass = new List<(Transform3D, Color)>();
        var reeds = new List<(Transform3D, Color)>();
        var random = new Random(8347 + chunk.Across * 6089 + chunk.Outwards * 1741);
        int toX = Math.Min(BadlandsTerrain.HalfWidth, chunk.Across + BadlandsMesh.Side);
        int toZ = Math.Min(BadlandsTerrain.Length, chunk.Outwards + BadlandsMesh.Side);
        for (int z = Math.Max(0, chunk.Outwards); z < toZ; z++)
            for (int x = chunk.Across; x < toX; x++) {
                float u = x + .94f * Next(), v = z + .94f * Next();
                if (v < 5 && (Math.Abs(u) < 1.7f || Math.Abs(u - BadlandsTerrain.CaveAcross) < 1.7f)) continue;
                var p = BadlandsTerrain.Point(u, v);
                var ground = BadlandsTerrain.Sample(x, z);
                if (!BadlandsTerrain.Open(p)) continue;
                float roll = Next(), cover = BadlandsMesh.GrassCover(u, v, ground);
                bool bigger = x % 2 == 0 && z % 2 == 0 && v > 10;
                float height = BadlandsTerrain.Height(p);
                // Reeds stand in the shallows and on the wet edge. Nothing else grows in the water.
                if (ground.Bank > .44f && height < .32f) {
                    if (height > BadlandsTerrain.WaterLevel - .12f && roll < .23f) {
                        float size = .8f + Next() * .5f;
                        reeds.Add((new Transform3D(new Basis(Vector3.Up, Next() * Mathf.Tau).Scaled(Vector3.One * size),
                            WorldView.To3(p, height)), Colors.White));
                    }
                    continue;
                }
                // Birches gather in groves on the green ground the water keeps.
                bool grove = ground.Verge > .45f && MathF.Sin(u * .14f + v * .095f) * MathF.Cos(v * .11f) > -.12f;
                if (grove && x % 3 == 0 && z % 3 == 0 && roll < .21f) Foliage(u, v, 2, .5f + Next() * .35f, Next() * Mathf.Tau, false);
                else if (bigger && roll < .025f) Rock(u, v, .7f + Next() * .6f, Next() * Mathf.Tau);
                else if (bigger && roll < .085f && cover > .35f)
                    Foliage(u, v, Tree3DShape.Bush, .3f + Next() * .3f, Next() * Mathf.Tau, x % 3 == 0);
                else if (x % 9 == 0 && z % 9 == 0 && roll < .12f && v > 20)
                    Foliage(u, v, 2, .5f + Next() * .3f, Next() * Mathf.Tau, x % 4 == 0);
                else if (roll < BadlandsTerrain.Transition(.28f, .87f, cover) * .82f) {
                    float scale = .7f + Next() * 1.1f;
                    var basis = new Basis(Vector3.Up, Next() * Mathf.Tau).Scaled(new Vector3(scale, .8f + Next(), scale));
                    var color = new Color("658044").Lerp(new Color("b6a36f"), grass.Count % 7 / 7f);
                    grass.Add((new Transform3D(basis, WorldView.To3(p, BadlandsTerrain.Height(p) - .02f)), color));
                }
            }
        AddGrass(grass, BadlandsPlants.Grass, GeometryInstance3D.ShadowCastingSetting.Off);
        AddGrass(reeds, BadlandsPlants.Reeds, GeometryInstance3D.ShadowCastingSetting.Off);

        float Next() => (float)random.NextDouble();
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
