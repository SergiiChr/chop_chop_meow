using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Plant clearing texture and materials, refreshed only when the world changes.</summary>
public partial class WorldView {
    private readonly byte[] disturbed = new byte[Terrain.Size * Terrain.Size];
    private Image disturbanceImage = null!;
    private ImageTexture disturbanceTexture = null!;
    private ShaderMaterial dressingMaterial = null!;

    // Baked ground shade: four texels a tile under scenery, two under world objects so restamping them stays cheap.
    // Scenery shade is baked once while loading and fades where worn ground shrinks the plants.
    // Objects come and go, so their map is restamped with the disturbance map: red right under them, green for bare soil around rocks.
    private const int ShadeScale = 4, ShadeSize = Terrain.Size * ShadeScale, ContactScale = 2, ContactSize = Terrain.Size * ContactScale;
    private readonly byte[] sceneryShade = new byte[ShadeSize * ShadeSize], objectShade = new byte[ContactSize * ContactSize * 2];
    private Image sceneryShadeImage = null!, objectShadeImage = null!;
    private ImageTexture sceneryShadeTexture = null!, objectShadeTexture = null!;
    private bool sceneryShadeBaked;

    /// <summary>
    /// Plants shrink away on worn ground and on gravel paths; wear is read at each plant's origin so the whole plant scales evenly.
    /// Plants sway in the wind and part around the players and workers in sight.
    /// </summary>
    private static readonly string DressingCode = $$"""
        shader_type spatial;
        render_mode cull_disabled;
        uniform sampler2D disturbance : filter_linear, repeat_disable;
        // Footpaths worn by walking.
        uniform sampler2D traffic : filter_linear, repeat_disable;
        // Gravel paths: above a half inside the gravel's edge (GravelPathView).
        uniform sampler2D gravel : filter_linear, repeat_disable;
        uniform vec3 season_grass_tint = vec3(1.0);
        uniform bool season_snow = false;
        varying vec3 tint;
        {{Wind.ShaderCode}}
        void vertex() {
            vec2 uv = MODEL_MATRIX[3].xz / {{Terrain.Size}}.0;
            float wear = max(texture(disturbance, uv).r, texture(traffic, uv).r);
            // Nothing grows through gravel: the tiles' own corners lie half a tile before the map tile's.
            wear = max(wear, smoothstep(0.4, 0.5, texture(gravel, (MODEL_MATRIX[3].xz + 0.5) / {{Terrain.Size}}.0).r));
            VERTEX *= 1.0 - smoothstep(0.12, 0.65, wear);
            // Dry grass tips and fern stalks still show through the snow.
            if (season_snow) VERTEX.y *= 0.39;
            vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            float bend = clamp(VERTEX.y / 0.3, 0.0, 1.0);
            VERTEX += to_local(MODEL_MATRIX, wind_offset(world, bend, 0.12) + push_offset(world, bend));
            // The same sRGB to linear conversion StandardMaterial3D applies to sRGB vertex colors.
            tint = COLOR.rgb;
            if (!OUTPUT_IS_SRGB) {
                tint = mix(pow((tint + vec3(0.055)) * (1.0 / 1.055), vec3(2.4)), tint * (1.0 / 12.92), lessThan(tint, vec3(0.04045)));
            }
        }
        void fragment() {
            ALBEDO = tint * season_grass_tint;
            ROUGHNESS = 1.0;
        }
        """;

    private void InitializeDressing() {
        disturbanceImage = Image.CreateFromData(Terrain.Size, Terrain.Size, false, Image.Format.R8, disturbed);
        disturbanceTexture = ImageTexture.CreateFromImage(disturbanceImage);
        dressingMaterial = new ShaderMaterial { Shader = new Shader { Code = DressingCode } };
        dressingMaterial.SetShaderParameter("disturbance", disturbanceTexture);
        sceneryShadeImage = Image.CreateFromData(ShadeSize, ShadeSize, false, Image.Format.R8, sceneryShade);
        sceneryShadeTexture = ImageTexture.CreateFromImage(sceneryShadeImage);
        objectShadeImage = Image.CreateFromData(ContactSize, ContactSize, false, Image.Format.Rg8, objectShade);
        objectShadeTexture = ImageTexture.CreateFromImage(objectShadeImage);
    }

    /// <summary>
    /// A soft footprint in a reusable map of <paramref name="scale"/> texels a tile, written to one of its interleaved channels.
    /// Max blending keeps overlapping work areas continuous; adding lets a clump of plants shade the ground more than one.
    /// </summary>
    private static void Stamp(byte[] map, Vector2 at, float radius, float strength, int scale = 1, int channels = 1, int channel = 0, bool add = false) {
        int size = Terrain.Size * scale;
        at *= scale; radius *= scale;
        int left = Math.Max(0, (int)(at.X - radius)), right = Math.Min(size - 1, (int)(at.X + radius) + 1);
        int top = Math.Max(0, (int)(at.Y - radius)), bottom = Math.Min(size - 1, (int)(at.Y + radius) + 1);
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++) {
                float distance = new Vector2(x + .5f, y + .5f).DistanceTo(at) / radius;
                float edge = Math.Clamp((1 - distance) * 2.4f, 0, 1);
                int value = (int)(edge * edge * (3 - 2 * edge) * strength * 255);
                int index = (y * size + x) * channels + channel;
                map[index] = (byte)(add ? Math.Min(255, map[index] + value) : Math.Max(map[index], value));
            }
    }

    private void ShadeScenery(Vector2 at, float radius, float strength) => Stamp(sceneryShade, at, radius, strength, ShadeScale, add: true);
    private void ShadeObject(Vector2 at, float radius, float strength) => Stamp(objectShade, at, radius, strength, ContactScale, 2, 0);
    private void BareSoil(Vector2 at, float radius) => Stamp(objectShade, at, radius, 1, ContactScale, 2, 1);

    /// <summary>Clears meadow plants across a ground rectangle.</summary>
    private void ClearGround(Rect2 rectangle) {
        const int size = Terrain.Size;
        // Fill the texels on either side of each edge so linear filtering keeps the edge clear too.
        int left = Math.Max(0, Mathf.FloorToInt(rectangle.Position.X - .5f));
        int right = Math.Min(size - 1, Mathf.CeilToInt(rectangle.End.X - .5f));
        int top = Math.Max(0, Mathf.FloorToInt(rectangle.Position.Y - .5f));
        int bottom = Math.Min(size - 1, Mathf.CeilToInt(rectangle.End.Y - .5f));
        if (left > right) return;
        for (int y = top; y <= bottom; y++) Array.Fill(disturbed, byte.MaxValue, y * size + left, right - left + 1);
    }

    /// <summary>Contact shade and bare soil under one world object; a stump keeps the dark ring its tree had at the trunk.</summary>
    private void ShadeThing(Thing t) {
        // What stands in the caves marks no ground in the valley over it.
        if (!t.TakesGround || t.CaveFloor != null) return;
        if (t.IsDeposit) { ShadeObject(t.Pos, .9f, .7f); BareSoil(t.Pos, 1.6f); return; }
        switch (t.Kind) {
            case ThingKind.Stone: ShadeObject(t.Pos, .7f, .7f); BareSoil(t.Pos, 1.3f); break;
            case ThingKind.Tree or ThingKind.Stump: ShadeObject(t.Pos, .55f, .7f); break;
            case ThingKind.Berries or ThingKind.Bush: ShadeObject(t.Pos, .6f, .6f); break;
            case ThingKind.Water or ThingKind.LeafSpot or ThingKind.WolfCorpse or ThingKind.Campfire or ThingKind.Grave or ThingKind.Signpost or ThingKind.Mine: break;
            default:
                if (t.IsLoose) ShadeObject(t.Pos, .3f, .6f);
                else if (!Construction.IsZone(t.Kind)) ShadeObject(t.Pos, World.Footprint(t.Kind) + .25f, .5f);
                break;
        }
    }

    /// <summary>Called only when loading or things are added/removed, never for ordinary frames, jobs or panel refreshes.</summary>
    private void RefreshDressing() {
        if (disturbanceTexture == null) return;
        Array.Clear(disturbed);
        if (World.GeologicalSurveys.Tent is Vector2 camp) Stamp(disturbed, camp, 2.35f, 1);
        foreach (var cliff in Cliff.All) {
            var at = cliff.MineSpot; var outwards = cliff.Face;
            for (float d = -3; d < 2; d += .75f) Stamp(disturbed, at + outwards * d, 2.6f, .95f);
        }
        foreach (var t in World.Things) {
            if (t.IsResource || !t.TakesGround || t.CaveFloor != null || t.Kind is ThingKind.Crate or ThingKind.Grave) continue;
            if (t.Kind == ThingKind.Farm) {
                var half = Vector2.One * Farms.HalfSize;
                ClearGround(new Rect2(t.Pos - half, 2 * half));
                continue;
            }
            if (t.Kind == ThingKind.Workshop) { ClearGround(WorkshopSite.OnMap(t.Pos, t.Rotation, WorkshopSite.Floor)); continue; }
            // A hole sits between four texel centres. Clear all four to keep grass out of the hole after filtering.
            float radius = t.Kind switch { ThingKind.Hut or ThingKind.Pile => 3.4f, ThingKind.Mine => 3, ThingKind.Campfire => 2.3f, ThingKind.Hole => 1.25f, _ => 1.8f };
            Stamp(disturbed, t.Pos, radius, 1);
        }
        // No meadow grows in the hollow a blast left of a den.
        for (int den = 0; den < WolfPatrols.Dens.Length; den++)
            if (World.WolfPatrols.Destroyed(den)) Stamp(disturbed, ValleyGround.HollowMiddle(WolfPatrols.Dens[den]), ValleyGround.HollowReach + .8f, 1);
        disturbanceImage.SetData(Terrain.Size, Terrain.Size, false, Image.Format.R8, disturbed);
        disturbanceTexture.Update(disturbanceImage);
        // Scenery is placed before the first refresh and never changes after it.
        if (!sceneryShadeBaked) {
            sceneryShadeBaked = true;
            sceneryShadeImage.SetData(ShadeSize, ShadeSize, false, Image.Format.R8, sceneryShade);
            sceneryShadeTexture.Update(sceneryShadeImage);
        }
        Array.Clear(objectShade);
        if (World.GeologicalSurveys.Tent is Vector2 tent) ShadeObject(tent, 1.25f, .55f);
        foreach (var t in World.Things) ShadeThing(t);
        // The hollow is scorched earth, darkest in its middle.
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            if (!World.WolfPatrols.Destroyed(den)) continue;
            var middle = ValleyGround.HollowMiddle(WolfPatrols.Dens[den]);
            BareSoil(middle, ValleyGround.HollowReach + .6f);
            ShadeObject(middle, ValleyGround.HollowReach, .8f);
        }
        objectShadeImage.SetData(ContactSize, ContactSize, false, Image.Format.Rg8, objectShade);
        objectShadeTexture.Update(objectShadeImage);
    }
}
