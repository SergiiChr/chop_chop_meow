using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

/// <summary>Tree3D 1.1.0 meshes baked offline by tools/tree3d.py, shared across the forest.</summary>
internal static class Tree3DShape {
    private static readonly Mesh?[,] trunks = new Mesh?[4, 3], leaves = new Mesh?[4, 3];
    private static readonly StandardMaterial3D?[] bark = new StandardMaterial3D?[4];
    private static readonly ShaderMaterial?[] foliage = new ShaderMaterial?[4];
    private static readonly Dictionary<(ShaderMaterial Source, Color Tint), ShaderMaterial> seasonalFoliage = new();
    private static readonly string[] species = { "oak", "spruce", "birch", "bush" };
    public const int Spruce = 1, Birch = 2;
    /// <summary>The berry bush among the species: its twigs start above the ground behind its leaves and get no stem.</summary>
    public const int Bush = 3;
    private const string Folder = "res://assets/models/tree3d/";
    public static readonly StringName Opacity = "opacity";
    private static readonly StringName SeasonTint = "season_tint";

    /// <summary>
    /// Leaf cards that sway in the wind, more toward the crown, and lie flat on the ground where a felled tree's crown meets it.
    /// Cut out like the alpha-scissor material they replace; the fading twin blends instead, so a canopy in front of the player keeps swaying while it fades.
    /// The solid variant draws whole cards and is only used for shadows.
    /// </summary>
    private static string FoliageCode(string alpha, string mode = "") => $$"""
        shader_type spatial;
        render_mode cull_disabled{{mode}};
        uniform sampler2D albedo_texture : source_color, filter_linear_mipmap;
        uniform vec4 albedo : source_color = vec4(1.0);
        uniform float opacity = 1.0;
        uniform vec4 season_tint : source_color = vec4(0.0);
        {{Wind.ShaderCode}}
        void vertex() {
            vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            float bend = clamp(VERTEX.y / 4.9, 0.0, 1.0);
            vec3 offset = wind_offset(world, bend * bend, 0.3);
            // A felled crown squashes flat where it meets the ground rather than passing into it.
            offset.y += max(0.0, 0.02 - world.y - offset.y);
            VERTEX += to_local(MODEL_MATRIX, offset);
        }
        void fragment() {
            vec4 color = texture(albedo_texture, UV) * albedo;
            float brightness = max(max(color.r, color.g), color.b);
            ALBEDO = mix(color.rgb, season_tint.rgb * (0.42 + brightness * 1.6), season_tint.a);
            ROUGHNESS = 0.95;
            {{alpha}}
        }
        """;
    public static readonly Shader Foliage = new() { Code = FoliageCode(FormattableString.Invariant($"ALPHA = color.a; ALPHA_SCISSOR_THRESHOLD = {LeafCutoff};")) },
        FadingFoliage = new() { Code = FoliageCode("ALPHA = color.a * opacity;", ", depth_draw_never") },
        SolidFoliage = new() { Code = FoliageCode("") };
    private static ShaderMaterial? core;
    /// <summary>How far toward the canopy's middle the solid shadow core is drawn, so leafy edges stay cut out.</summary>
    private const float CoreScale = .75f;
    internal const float LeafCutoff = .45f;

    /// <summary>Shares one tinted material and its faded copies across every canopy of the same look.</summary>
    public static ShaderMaterial ForSeason(ShaderMaterial source, Color tint) {
        if (tint.A == 0) return source;
        var key = (source, tint);
        if (seasonalFoliage.TryGetValue(key, out var cached)) return cached;
        var material = (ShaderMaterial)source.Duplicate();
        material.SetShaderParameter(SeasonTint, tint);
        ModelKit.WarmFades(material);
        return seasonalFoliage[key] = material;
    }

    private static Mesh Trunk(int kind, int variant) => trunks[kind, variant] ??= GD.Load<Mesh>($"{Folder}{species[kind]}{variant}_trunk.res");
    private static Mesh Leaves(int kind, int variant) => leaves[kind, variant] ??= GD.Load<Mesh>($"{Folder}{species[kind]}{variant}_leaves.res");

    private static readonly (Vector2 Center, float Radius, float Height, float Foot)?[,] starts = new (Vector2, float, float, float)?[4, 3];
    /// <summary>How much thicker a trunk is at the ground for every metre its model starts above it.</summary>
    private const float Flare = .25f;
    /// <summary>
    /// Where a trunk's model starts: the middle and radius of the ring of points at its lower end, how far above the ground that ring is, and the trunk's radius at the ground.
    /// A trunk's mesh starts with that ring.
    /// The bake stands a tree's lowest point on the ground, which on some trees is a hanging branch, so their trunks start higher.
    /// </summary>
    private static (Vector2 Center, float Radius, float Height, float Foot) Start(int kind, int variant) {
        if (starts[kind, variant] is { } known) return known;
        var points = Trunk(kind, variant).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector2 low = Vector2.Inf, high = -Vector2.Inf;
        for (int i = 0; i < points.Length && Math.Abs(points[i].Y - points[0].Y) < .01f; i++) {
            var flat = new Vector2(points[i].X, points[i].Z);
            low = low.Min(flat); high = high.Max(flat);
        }
        float radius = Math.Max(high.X - low.X, high.Y - low.Y) / 2, height = points[0].Y;
        var start = ((low + high) / 2, radius, height, radius * (1 + height * Flare));
        starts[kind, variant] = start;
        return start;
    }

    /// <summary>Where a trunk stands in its model and how thick it is at the ground.</summary>
    public static (Vector2 Center, float Radius) Foot(int kind, int variant) {
        var start = Start(kind, variant);
        return (start.Center, start.Foot);
    }

    private static readonly (Vector3[] Wood, float Top)?[,] outlines = new (Vector3[], float)?[4, 3];
    /// <summary>
    /// The corners of a tree's trunk and branches in its model, which bear a felled tree's weight where it comes to rest,
    /// and the height of its top; read once, when a tree of that look first falls.
    /// </summary>
    public static (Vector3[] Wood, float Top) Outline(int kind, int variant) {
        if (outlines[kind, variant] is { } known) return known;
        var trunk = Trunk(kind, variant);
        var wood = new List<Vector3>();
        for (int surface = 0; surface < trunk.GetSurfaceCount(); surface++) wood.AddRange(trunk.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
        float top = Math.Max(Trunk(kind, variant).GetAabb().End.Y, Leaves(kind, variant).GetAabb().End.Y);
        var outline = (wood.ToArray(), top);
        outlines[kind, variant] = outline;
        return outline;
    }

    private static readonly StandardMaterial3D?[] stemBark = new StandardMaterial3D?[4];
    /// <summary>How far a stem reaches up into the trunk it carries down, so no gap shows between them.</summary>
    private const float StemOverlap = .05f;

    /// <summary>The lowest <paramref name="length"/> of a tree's trunk as it lies cut, in its model's size.</summary>
    internal static Task<TrunkShape> Trunk(int kind, int variant, float length) => TrunkShape.Cut(Trunk(kind, variant), Foot(kind, variant), 0, Start(kind, variant).Height, length);

    /// <summary>Adds a cut trunk in the bark it stood in.</summary>
    internal static void AddTrunk(Node3D parent, int kind, int variant, TrunkShape shape) {
        AddStem(parent, kind, variant);
        ModelKit.Add(parent, shape.Bark, Bark(kind), Vector3.Zero);
    }

    private static StandardMaterial3D Bark(int kind) => bark[kind] ??= new StandardMaterial3D {
        AlbedoTexture = GD.Load<Texture2D>(Folder + (kind == Birch ? "birch_bark.svg" : "bark.svg")),
        CullMode = BaseMaterial3D.CullModeEnum.Front,
        Roughness = .95f
    };

    public static MeshInstance3D Add(Node3D parent, int kind, int variant, Node3D? canopy = null) {
        if (foliage[kind] == null) {
            var material = new ShaderMaterial { Shader = Foliage };
            material.SetShaderParameter("albedo_texture", GD.Load<Texture2D>(Folder + (kind == Spruce ? "needles.svg" : "broadleaf.svg")));
            material.SetShaderParameter("albedo", kind == Birch ? new Color("c5d690") : Colors.White);
            foliage[kind] = material;
        }
        AddStem(parent, kind, variant);
        ModelKit.Add(parent, Trunk(kind, variant), Bark(kind), Vector3.Zero);
        return ModelKit.Add(canopy ?? parent, Leaves(kind, variant), foliage[kind]!, Vector3.Zero);
    }

    /// <summary>A tree's trunk whose model starts above the ground is carried down to it by a stem that widens toward its foot.</summary>
    private static void AddStem(Node3D parent, int kind, int variant) {
        var (center, radius, height, foot) = Start(kind, variant);
        if (kind != Bush && height > .03f) {
            // The baked trunks are wound inside out and drawn by their back faces; a built cylinder is not.
            stemBark[kind] ??= new StandardMaterial3D { AlbedoTexture = Bark(kind).AlbedoTexture, Roughness = .95f };
            ModelKit.Post(parent, foot, radius, height + StemOverlap, new Vector3(center.X, 0, center.Y), stemBark[kind]!, 6);
        }
    }

    /// <summary>
    /// A shadow-only copy of the leaf cards drawn whole and shrunk toward the canopy's middle.
    /// It fills the gaps between cut-out leaves, so a tree's shadow is solid inside and leafy only at its edge.
    /// </summary>
    public static void AddShadowCore(Node3D parent, Mesh leafMesh) {
        core ??= new ShaderMaterial { Shader = SolidFoliage };
        var middle = leafMesh.GetAabb().GetCenter();
        ModelKit.Add(parent, leafMesh, core, middle * (1 - CoreScale), null, Vector3.One * CoreScale).CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
    }
}
