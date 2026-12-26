using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The sea surface, wet sand and bare soil left behind by a shovel.</summary>
internal sealed class CoastView {
    private static readonly StringName Tide = "coastal_tide", LowShift = "low_tide_shift";
    private static readonly StringName NetRipples = "net_ripples", NetRippleAges = "net_ripple_ages",
        NetRippleCount = "net_ripple_count", NetRippleBounds = "net_ripple_bounds";
    // The first corner is at (-0.5, -0.5), half a tile before the first tile centre.
    private const int CornerMapSize = Terrain.Size + 1;
    private readonly ShaderMaterial bank, waves;
    private readonly Node3D water;
    private readonly byte[] corners = new byte[CornerMapSize * CornerMapSize];
    private readonly Image cornerImage;
    private readonly ImageTexture cornerTexture;
    private readonly MultiMesh soil;
    private readonly ShaderMaterial cut;
    private MeshInstance3D? islandSoil;
    private readonly HashSet<int> stripped = [];
    private int gravelRevision = -1;
    private int shownNetRipples;
    private float lastTide = -1;
    internal FishSchoolView Fish { get; }

    internal CoastView(Node3D parent, Node3D warm, Node3D water, ShaderMaterial bank, ShaderMaterial waves) {
        this.water = water;
        this.bank = bank;
        this.waves = waves;
        Fish = new FishSchoolView(waves, FishingWater.Sea);

        cornerImage = Image.CreateFromData(CornerMapSize, CornerMapSize, false, Image.Format.R8, corners);
        cornerTexture = ImageTexture.CreateFromImage(cornerImage);
        cut = SandCut(cornerTexture);
        var tile = new PlaneMesh { Size = Vector2.One, Material = cut };
        int count = 0;
        for (int z = 1; z < Terrain.Size - 1; z++)
            for (int x = 1; x < Terrain.Size - 1; x++)
                if (Beach.IsSand(new Vector2(x, z))) count++;
        soil = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = tile, InstanceCount = count, VisibleInstanceCount = 0 };
        parent.AddChild(new MultiMeshInstance3D { Multimesh = soil, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        warm.AddChild(new MultiMeshInstance3D {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = tile, InstanceCount = 1 },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// <summary>Draws the same cut on the island's own sloped mesh so the opening follows its surface.</summary>
    internal void TrackIsland(MeshInstance3D island) {
        islandSoil = new MeshInstance3D {
            Mesh = island.Mesh,
            MaterialOverride = cut,
            Position = Vector3.Up * .012f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        island.AddChild(islandSoil);
    }

    private static ShaderMaterial SandCut(ImageTexture cornerTexture) {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/lake/sand_cut.gdshader") };
        material.SetShaderParameter("cut_corners", cornerTexture);
        material.SetShaderParameter("sand_albedo", ShorelineAppearance.Map(ShoreLook.Sand, "albedo"));
        material.SetShaderParameter("sand_tile", ShoreLook.Sand.Tile);
        material.SetShaderParameter("soil_albedo", ModelKit.ScanMap(Scan.Soil, "albedo"));
        material.SetShaderParameter("soil_normal", ModelKit.ScanMap(Scan.Soil, "bump"));
        material.SetShaderParameter("soil_tile", ModelKit.ScanTile);
        return material;
    }

    internal static float LevelAtTide(float tide) => Beach.LevelAtTide(tide);

    /// <summary>Passes momentary rim contacts to the sea shader, where they bend and foam with the water.</summary>
    internal void ShowNetRipples(Vector4[] ripples, Vector2[] ages, int count) {
        if (count != shownNetRipples) waves.SetShaderParameter(NetRippleCount, count);
        shownNetRipples = count;
        if (count == 0) return;
        var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < count; i++) {
            var start = new Vector2(ripples[i].X, ripples[i].Y);
            var end = new Vector2(ripples[i].Z, ripples[i].W);
            min = min.Min(start).Min(end);
            max = max.Max(start).Max(end);
        }
        const float reach = .83f;
        waves.SetShaderParameter(NetRipples, ripples);
        waves.SetShaderParameter(NetRippleAges, ages);
        waves.SetShaderParameter(NetRippleBounds, new Vector4(min.X - reach, min.Y - reach, max.X + reach, max.Y + reach));
    }

    internal void Update(Beach beach, GravelPaths paths, TerrainView terrain) {
        float tide = beach.Tide;
        if (lastTide < 0) {
            bank.SetShaderParameter(LowShift, Terrain.LowTideShift);
            waves.SetShaderParameter(LowShift, Terrain.LowTideShift);
        }
        if (lastTide != tide) {
            lastTide = tide;
            bank.SetShaderParameter(Tide, tide);
            waves.SetShaderParameter(Tide, tide);
            terrain.SetCoastalTide(tide);
            water.Position = Vector3.Up * LevelAtTide(tide);
        }
        var squares = beach.StrippedSquares;
        int currentGravel = paths.Revision;
        if (gravelRevision == currentGravel && stripped.SetEquals(squares)) return;
        gravelRevision = currentGravel;
        stripped.Clear(); stripped.UnionWith(squares);
        Array.Clear(corners);
        int slot = 0;
        bool islandCut = false;
        foreach (int index in squares) {
            int x = index % Terrain.Size, z = index / Terrain.Size;
            if (paths.Laid(x, z)) continue;
            int corner = z * CornerMapSize + x;
            // At each corner the four tile bits go across x, then down z.
            corners[corner] |= 8;
            corners[corner + 1] |= 4;
            corners[corner + CornerMapSize] |= 2;
            corners[corner + CornerMapSize + 1] |= 1;
            if (SandIsland.NearShore(new Vector2(x, z))) islandCut = true;
            else soil.SetInstanceTransform(slot++, new Transform3D(Basis.Identity, new Vector3(x, .016f, z)));
        }
        cornerImage.SetData(CornerMapSize, CornerMapSize, false, Image.Format.R8, corners);
        cornerTexture.Update(cornerImage);
        soil.VisibleInstanceCount = slot;
        if (islandSoil != null) islandSoil.Visible = islandCut;
    }
}
