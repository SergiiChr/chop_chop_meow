using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The ground through the Terrain3D plugin: the valley's heights with its mountains and the beds under the water, the
/// meadow, photoscans, woods and beds drawn on it, and the point its finest detail follows.
/// </summary>
internal sealed class TerrainView {
    private static readonly StringName Traffic = "traffic", Gravel = "gravel", CoastalTide = "coastal_tide";
    private static readonly StringName OverheadMountainCutaway = "overhead_mountain_cutaway";
    private static readonly StringName VolcanoCraterCutaway = "volcano_crater_cutaway";
    private static readonly StringName StairCutaways = "stair_cutaways", StairCutawayCount = "stair_cutaway_count";
    private readonly Vector4[] stairCutaways = new Vector4[6];
    private int stairCutawayCount;
    private bool overheadMountainCutaway, volcanoCraterCutaway;
    private readonly Rid materialRid;
    private readonly Node3D target;
    // RenderingServer uniforms take RIDs, so retain the texture resources for their lifetime.
    private readonly List<Texture2D> maps = new();
    /// <summary>The ground photoscans drawn as they are, each with its colour, OpenGL normal and height maps beside the terrain, and the world units one tile spans, about its real size.</summary>
    private static readonly (string Name, float Tile)[] GroundScans = { ("path", 2), ("moss", 15), ("forest", 2) };
    /// <summary>World units out from the foot of the ranges that the woods' floor reaches, where <see cref="World"/> scatters trees at better than even odds.</summary>
    private const float WoodsBand = 10;
    /// <summary>World units out from the foot of the ranges that the woods map measures; the shader's frayed band ends within it.</summary>
    private const float WoodsReach = 16;
    /// <summary>The ground texture sets, in Terrain3D id order, with the world units one tile spans: the auto shader puts grass on flat ground and rock on slopes.</summary>
    private static readonly (string Name, float Tile)[] GroundTextures = { ("grass", 4), ("rock", 6) };
    /// <summary>Soft noise over the whole map, about fifteen tiles a blob, for lusher and drier patches of meadow.</summary>
    private readonly NoiseTexture2D terrainPatches = new() { Width = 256, Height = 256, Noise = new FastNoiseLite { Seed = 913, Frequency = .05f, FractalOctaves = 3 } };

    /// <summary>
    /// Adds Terrain3D's clipmaps for the valley under <paramref name="parent"/>, seen by <paramref name="camera"/> and lit
    /// by <paramref name="sun"/>, with the meadow's <paramref name="grass"/> and the worn ground and shade maps, its finest
    /// detail first under <paramref name="start"/>.
    /// </summary>
    public TerrainView(Node3D parent, Camera3D camera, DirectionalLight3D sun, Texture2D grass, Texture2D disturbance, Texture2D sceneryShade, Texture2D objectShade, Vector2 start) {
        const string extension = "res://addons/terrain_3d/terrain.gdextension";
        if (!FileAccess.FileExists(extension)) throw new InvalidOperationException("Terrain3D is missing. Launch with ./build.py setup to install the pinned runtime.");
        var loaded = GDExtensionManager.LoadExtension(extension);
        if (loaded is not (GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded))
            throw new InvalidOperationException($"Terrain3D extension could not load: {loaded}");
        var terrain = (Node3D)ClassDB.Instantiate("Terrain3D").AsGodotObject()!;
        terrain.Name = "Landscape";
        target = new Node3D { Name = "TerrainDetailTarget", Position = To3(start) };
        parent.AddChild(target);
        terrain.Set("clipmap_target", target);
        terrain.Set("free_editor_textures", false);
        terrain.Set("collision_mode", 0);
        terrain.Call("set_camera", camera);
        parent.AddChild(terrain);
        data = terrain.Get("data").AsGodotObject()!;
        const int regionSize = 256;
        var samples = new float[regionSize * regionSize];
        var bytes = new byte[samples.Length * sizeof(float)];
        // Padding regions cover both ranges beyond the 216-tile map, avoiding a visible terrain boundary.
        for (int rz = -1; rz <= 1; rz++)
            for (int rx = -1; rx <= 1; rx++) {
                // Rows are independent and the noise lookups are read-only, so the heights fill on all cores.
                int originX = rx * regionSize, originZ = rz * regionSize;
                Parallel.For(0, regionSize, z => {
                    for (int x = 0; x < regionSize; x++) {
                        var at = new Vector2(originX + x, originZ + z);
                        samples[z * regionSize + x] = GroundHeight(at);
                    }
                });
                MemoryMarshal.AsBytes(samples.AsSpan()).CopyTo(bytes);
                using var heights = Image.CreateFromData(regionSize, regionSize, false, Image.Format.Rf, bytes);
                var region = data.Call("add_region_blank", new Vector2I(rx, rz), false).AsGodotObject()!;
                region.Call("set_height_map", heights);
                region.Call("calc_height_range");
            }
        data.Call("update_maps");
        float floor = data.Call("get_height", To3(Terrain.Spawn)).AsSingle();
        if (!float.IsFinite(floor) || Math.Abs(floor) > .001f) throw new InvalidOperationException($"Terrain3D playable floor moved to {floor}");
        foreach (var p in new[] { new Vector2(-20, 80), new Vector2(70, 30), new Vector2(260, 150), Terrain.Lake.Round() }) {
            float expected = GroundHeight(p), actual = data.Call("get_height", To3(p)).AsSingle();
            if (!float.IsFinite(actual) || Math.Abs(actual - expected) > .001f)
                throw new InvalidOperationException($"Terrain3D region height mismatch at {p}: {actual} instead of {expected}");
        }

        // The include keeps the meadow's own colours and takes only grain and bump from these photoscans.
        var assets = ClassDB.Instantiate("Terrain3DAssets").AsGodotObject()!;
        terrain.Set("assets", assets);
        for (int id = 0; id < GroundTextures.Length; id++) {
            var (name, tile) = GroundTextures[id];
            var asset = ClassDB.Instantiate("Terrain3DTextureAsset").AsGodotObject()!;
            asset.Set("name", name);
            asset.Set("id", id);
            asset.Set("albedo_texture", GD.Load<Texture2D>($"res://assets/environment/terrain3d/textures/{name}_albedo.png"));
            asset.Set("normal_texture", GD.Load<Texture2D>($"res://assets/environment/terrain3d/textures/{name}_normal.png"));
            asset.Set("uv_scale", 1 / tile);
            asset.Set("detiling_rotation", .25f);
            asset.Set("detiling_shift", .25f);
            assets.Call("set_texture_asset", id, asset);
        }
        var material = terrain.Get("material").AsGodotObject()!;
        material.Set("show_checkered", false);
        // Set before the override is generated, so the generated code blends the base rock into the overlay grass by slope.
        material.Set("auto_shader_enabled", true);
        material.Call("set_shader_param", "auto_base_texture", 1);
        material.Call("set_shader_param", "auto_overlay_texture", 0);
        // Terrain3D damps the ground's specular where it faces away from this light; without it the shader normalises a zero vector.
        terrain.Set("light_target", sun);
        material.Call("set_shader_override_enabled", true);
        var shader = material.Get("shader_override").As<Shader>();
        string code = shader.Code;
        int fragment = code.LastIndexOf("\nvoid fragment()", StringComparison.Ordinal);
        if (fragment < 0) throw new InvalidOperationException("Pinned Terrain3D shader no longer has the expected fragment entry point.");
        code = code.Insert(fragment, GD.Load<ShaderInclude>("res://assets/environment/terrain3d/uniforms.gdshaderinc").Code);
        int end = code.LastIndexOf("\n}", StringComparison.Ordinal);
        if (end < fragment) throw new InvalidOperationException("Pinned Terrain3D shader fragment boundary changed.");
        shader.Code = code.Insert(end, GD.Load<ShaderInclude>("res://assets/environment/terrain3d/fragment.gdshaderinc").Code);
        materialRid = material.Call("get_material_rid").AsRid();
        void Use(string name, Texture2D texture) { maps.Add(texture); RenderingServer.MaterialSetParam(materialRid, name, texture.GetRid()); }
        Use("grass", grass);
        Use("patches", terrainPatches);
        Use("disturbance", disturbance);
        Use("shade", sceneryShade);
        Use("contact", objectShade);
        void Scan(string name, float tile, Func<string, Texture2D> load) {
            RenderingServer.MaterialSetParam(materialRid, $"{name}_tile", tile);
            foreach (var map in new[] { "albedo", "normal", "height" }) Use($"{name}_{map}", load(map));
        }
        foreach (var (scan, tile) in GroundScans) Scan(scan, tile, map => GD.Load<Texture2D>($"res://assets/environment/terrain3d/{scan}_{map}.jpg"));
        // Gravel paths take the scan the models' gravel is drawn with, at the same size.
        Scan("gravel_scan", ModelKit.ScanTile, map => ModelKit.ScanMap(ChopChopMeow.Scan.Gravel, map == "normal" ? "bump" : map));
        foreach (var look in new[] { ShoreLook.Rocks, ShoreLook.Sand }) {
            Scan(look.Name, look.Tile, map => ShorelineAppearance.Map(look, map));
            RenderingServer.MaterialSetParam(materialRid, $"{look.Name}_wet", look.Wet);
        }
        RenderingServer.MaterialSetParam(materialRid, "scan_relief", ModelKit.ScanRelief);
        // One texel a world unit over all nine regions: how far each texel's middle, where filtering reads it, lies from
        // the foot of the nearer range, which is where trees thicken into woods.
        const int span = 3 * regionSize;
        var woods = new byte[span * span];
        Parallel.For(0, span, z => {
            for (int x = 0; x < span; x++) {
                float from = Terrain.FromMountains(new Vector2(x - regionSize + .5f, z - regionSize + .5f));
                woods[z * span + x] = (byte)Math.Round(Math.Clamp(from / WoodsReach, 0, 1) * 255);
            }
        });
        Use("woods_distance", ImageTexture.CreateFromImage(Image.CreateFromData(span, span, false, Image.Format.R8, woods)));
        RenderingServer.MaterialSetParam(materialRid, "map_corner", new Vector2(-regionSize, -regionSize));
        RenderingServer.MaterialSetParam(materialRid, "map_span", (float)span);
        RenderingServer.MaterialSetParam(materialRid, "woods_reach", WoodsReach);
        RenderingServer.MaterialSetParam(materialRid, "woods_band", WoodsBand);
        RenderingServer.MaterialSetParam(materialRid, "volcano_crater", WorldView.To3(VolcanoCrater.Center, VolcanoCrater.CenterHeight));
        RenderingServer.MaterialSetParam(materialRid, "volcano_crater_out", VolcanoCrater.TowardValley);
        Use("beds", BedMap.Bake(new Vector2(-regionSize, -regionSize), span));
        // The shader's tunnel cut-outs hold exactly one entry per cliff.
        if (Cliff.All.Length != 5) throw new InvalidOperationException($"Terrain3D mine cut-outs expect 5 cliffs, not {Cliff.All.Length}.");
        var mines = new Vector4[Cliff.All.Length];
        for (int i = 0; i < mines.Length; i++) {
            var cliff = Cliff.All[i]; var at = cliff.MineSpot;
            mines[i] = new Vector4(at.X, at.Y, cliff.Face.X, cliff.Face.Y);
        }
        RenderingServer.MaterialSetParam(materialRid, "mines", mines);
        RenderingServer.MaterialSetParam(materialRid, "cave_mouth",
            new Vector4(ValleyCaves.Entrance.X, ValleyCaves.Entrance.Y, ValleyCaves.Inward.X, ValleyCaves.Inward.Y));
        // Square into the mountain's face at X1: the way its distance from the valley shrinks fastest.
        var e = ValleyCaves.Entrance;
        var face = -new Vector2(Terrain.FromMountains(e + Vector2.Right * .1f) - Terrain.FromMountains(e - Vector2.Right * .1f),
            Terrain.FromMountains(e + Vector2.Down * .1f) - Terrain.FromMountains(e - Vector2.Down * .1f)).Normalized();
        RenderingServer.MaterialSetParam(materialRid, "cave_face", face);
        RenderingServer.MaterialSetParam(materialRid, "portal_inset", TunnelTerrain.PortalInset);
        var tunnelStart = TunnelTerrain.ValleyEnd; var axis = TunnelTerrain.Inward;
        RenderingServer.MaterialSetParam(materialRid, "tunnel_axis", new Vector4(tunnelStart.X, tunnelStart.Y, axis.X, axis.Y));
        RenderingServer.MaterialSetParam(materialRid, "stair_cutaway_shape",
            new Vector2(MountainStairSegment.LandingAlong, MountainStairSegment.Treads * MountainStairSegment.TreadRise));
        GD.Print($"TERRAIN3D: v1.1.0-rc1, 9 regions, {regionSize}² samples/region; playable floor {floor:0.000}");
    }

    private static readonly StringName TunnelSize = "tunnel_size";
    private Vector2 tunnelSize;

    /// <summary>Leaves the tunnel entrance clear of the mountain's outer face.</summary>
    internal void TunnelOpening(Vector2 size) {
        if (size != tunnelSize) { RenderingServer.MaterialSetParam(materialRid, TunnelSize, size); tunnelSize = size; }
    }

    private static readonly StringName MineCut = "mine_cut", MineCutLength = "mine_cut_length";
    private MinePassage? mineCutaway;

    internal void MineOpening(MinePassage? passage) {
        if (mineCutaway == passage) return;
        mineCutaway = passage;
        RenderingServer.MaterialSetParam(materialRid, MineCutLength, passage?.OpenLength ?? 0);
        if (passage is MinePassage mine)
            RenderingServer.MaterialSetParam(materialRid, MineCut, new Vector4(mine.Mouth.X, mine.Mouth.Y, mine.Inward.X, mine.Inward.Y));
    }

    /// <summary>The ground's height: the mountains, the flat valley floor between them, and the beds under the water.</summary>
    private static float GroundHeight(Vector2 p) => Math.Max(0, MountainShape.Height(p) - .03f) * (1 - ValleyCaves.MouthWay(p)) - Terrain.FloorDepth(p);

    /// <summary>Fits the tunnel rim to the metre-spaced height samples beneath the valley cliff.</summary>
    internal static float CliffHeight(Vector2 at) {
        var corner = at.Floor();
        var offset = at - corner;
        return Mathf.Lerp(Mathf.Lerp(GroundHeight(corner), GroundHeight(corner + Vector2.Right), offset.X),
            Mathf.Lerp(GroundHeight(corner + Vector2.Down), GroundHeight(corner + Vector2.One), offset.X), offset.Y);
    }

    /// <summary>The slope's height where a den's hollow has its middle, how far the hollow reaches from there, and how high its floor is above the valley's.</summary>
    private const float HollowHeight = .5f, HollowFloor = .05f;
    internal const float HollowReach = 2.6f;
    /// <summary>Metres the hollow's floor has risen at its reach: it rises slowly from the middle and steeply near the edge, as a bowl does.</summary>
    private const float HollowRise = 7;

    /// <summary>The middle of the hollow a blast leaves where a den stood: square into the mountain's face from the den's mouth, a little way up the slope.</summary>
    internal static Vector2 HollowMiddle(Den den) {
        // The way the distance from the valley shrinks fastest, which is not quite the way the den looks.
        var mouth = den.Mouth;
        var inward = -new Vector2(Terrain.FromMountains(mouth + Vector2.Right * .1f) - Terrain.FromMountains(mouth - Vector2.Right * .1f),
            Terrain.FromMountains(mouth + Vector2.Down * .1f) - Terrain.FromMountains(mouth - Vector2.Down * .1f)).Normalized();
        var middle = mouth;
        for (int step = 0; step < 80 && GroundHeight(middle) < HollowHeight; step++) middle += inward * .1f;
        return middle;
    }

    /// <summary>
    /// Cuts the bowl a blast leaves where a wolf den stood into the mountain's foot, or with <paramref name="hollow"/>
    /// false puts the slope back as it was.
    /// </summary>
    internal void HollowDen(Den den, bool hollow) {
        var middle = HollowMiddle(den);
        int reach = Mathf.CeilToInt(HollowReach) + 1;
        for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++) {
                var at = middle.Round() + new Vector2(x, z);
                float far = at.DistanceTo(middle) / HollowReach, ground = GroundHeight(at);
                float bowl = HollowFloor + HollowRise * far * far * far * far;
                if (bowl < ground) data.Call("set_height", To3(at), hollow ? bowl : ground);
            }
        data.Call("update_maps", HeightMaps);
    }

    /// <summary>The terrain's name for its height maps, among the kinds of map it keeps.</summary>
    private const int HeightMaps = 0;

    /// <summary>Lets a turned overhead view show the valley floor behind raised terrain.</summary>
    internal void SetOverheadMountainCutaway(bool show) {
        if (show == overheadMountainCutaway) return;
        overheadMountainCutaway = show;
        RenderingServer.MaterialSetParam(materialRid, OverheadMountainCutaway, show);
    }

    /// <summary>Opens only the foreground rock that obscures the crater floor at play distance.</summary>
    internal void SetVolcanoCraterCutaway(bool show) {
        if (show == volcanoCraterCutaway) return;
        volcanoCraterCutaway = show;
        RenderingServer.MaterialSetParam(materialRid, VolcanoCraterCutaway, show);
    }

    /// <summary>Shows nearby carved mountain stairs through only the rock between them and the overhead camera.</summary>
    internal void SetStairCutaway(bool overhead, Vector2 at) {
        Span<Vector4> closest = stackalloc Vector4[stairCutaways.Length];
        Span<float> distances = stackalloc float[stairCutaways.Length];
        int count = 0;
        if (overhead) foreach (var segment in mountainStairCuts) {
            float distance = at.DistanceSquaredTo(segment.Base.Lerp(segment.Landing, .5f));
            if (distance > 256) continue;
            int i = count;
            while (i > 0 && distance < distances[i - 1]) i--;
            if (i == closest.Length) continue;
            int move = Math.Min(count, closest.Length - 1) - i;
            closest.Slice(i, move).CopyTo(closest[(i + 1)..]);
            distances.Slice(i, move).CopyTo(distances[(i + 1)..]);
            closest[i] = new Vector4(segment.Base.X, segment.Base.Y, segment.BaseHeight, segment.Rotation);
            distances[i] = distance;
            count = Math.Min(count + 1, closest.Length);
        }
        if (count == stairCutawayCount && closest[..count].SequenceEqual(stairCutaways.AsSpan(0, count))) return;
        closest[..count].CopyTo(stairCutaways);
        stairCutawayCount = count;
        if (count != 0) RenderingServer.MaterialSetParam(materialRid, StairCutaways, stairCutaways);
        RenderingServer.MaterialSetParam(materialRid, StairCutawayCount, count);
    }

    internal void SetCoastalTide(float tide) => RenderingServer.MaterialSetParam(materialRid, CoastalTide, tide);

    /// <summary>Wears footpaths into the ground where <paramref name="traffic"/>, the map of how much the ground has been walked, says.</summary>
    public void SetTraffic(Texture2D traffic) => RenderingServer.MaterialSetParam(materialRid, Traffic, traffic.GetRid());

    /// <summary>Draws gravel where <paramref name="gravel"/>, the map of how far each spot is inside the gravel paths' edge, says.</summary>
    public void SetGravel(Texture2D gravel) => RenderingServer.MaterialSetParam(materialRid, Gravel, gravel.GetRid());

    /// <summary>Keeps Terrain3D's finest detail under <paramref name="at"/>.</summary>
    public void Follow(Vector2 at) => target.Position = To3(at);

    private readonly List<MountainStairSegment> mountainStairCuts = new();
    private readonly HashSet<Vector2I> changedMountainTiles = new();

    /// <summary>Cuts the rock beneath carved segments, and restores samples from a previous settlement when it is replaced.</summary>
    internal void MountainStairCuts(ListView<Thing> sites) {
        int matches = 0;
        foreach (var site in sites) {
            if (site.MountainStairStage == MountainStairStage.Marked) continue;
            var segment = MountainStairSegment.Of(site);
            if (matches >= mountainStairCuts.Count || mountainStairCuts[matches] != segment) break;
            matches++;
        }
        int cuts = 0;
        foreach (var site in sites) if (site.MountainStairStage != MountainStairStage.Marked) cuts++;
        if (matches == cuts && matches == mountainStairCuts.Count) return;

        changedMountainTiles.Clear();
        for (int i = matches; i < mountainStairCuts.Count; i++) MarkMountainTiles(mountainStairCuts[i]);
        mountainStairCuts.RemoveRange(matches, mountainStairCuts.Count - matches);
        foreach (var site in sites) {
            if (site.MountainStairStage == MountainStairStage.Marked) continue;
            if (matches > 0) { matches--; continue; }
            var segment = MountainStairSegment.Of(site);
            mountainStairCuts.Add(segment);
            MarkMountainTiles(segment);
        }
        foreach (var tile in changedMountainTiles) {
            Vector2 at = tile;
            // The summit already meets the upper landing. Cutting there would hollow out the floor under the walker.
            if (VolcanoCrater.FloorAt(at).HasValue) continue;
            float original = GroundHeight(at), rock = original;
            foreach (var segment in mountainStairCuts)
                if (segment.Base.DistanceSquaredTo(at) < MountainStairSegment.CutReach * MountainStairSegment.CutReach)
                    rock = Math.Min(rock, segment.CutHeight(at, original));
            data.Call("set_height", To3(at), rock);
        }
        data.Call("update_maps", HeightMaps);
    }

    private void MarkMountainTiles(MountainStairSegment segment) {
        int reach = Mathf.CeilToInt(MountainStairSegment.CutReach);
        var middle = (Vector2I)segment.Base.Floor();
        for (int z = -reach; z <= reach + 1; z++)
            for (int x = -reach; x <= reach + 1; x++) {
                var tile = middle + new Vector2I(x, z);
                if (segment.EdgeDistance(tile, out _) <= MountainStairSegment.CutFade) changedMountainTiles.Add(tile);
            }
    }

    private readonly GodotObject data;
    private static Vector3 To3(Vector2 p) => new(p.X, 0, p.Y);
}
