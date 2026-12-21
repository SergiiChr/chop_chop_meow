using Godot;

namespace ChopChopMeow;

/// <summary>Dark patches spread as the soil water reserve fills. Standing water collects in shallow pools.</summary>
internal sealed class FarmSoil {
    private static readonly StringName WaterFraction = "water_fraction", PuddleExtent = "puddle_extent";
    private const string GroundNoise = """
        float ground_sample(vec2 cell) {
            vec3 p = fract(vec3(cell.xyx) * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        float ground_noise(vec2 point) {
            vec2 cell = floor(point);
            vec2 f = fract(point);
            f = f * f * (3.0 - 2.0 * f);
            float a = mix(ground_sample(cell), ground_sample(cell + vec2(1.0, 0.0)), f.x);
            float b = mix(ground_sample(cell + vec2(0.0, 1.0)), ground_sample(cell + vec2(1.0)), f.x);
            return mix(a, b, f.y);
        }

        float ground_height(vec2 at) {
            return 0.73 * ground_noise(at * 0.60)
                + 0.21 * ground_noise(at * 1.67 + vec2(17.0, -9.0))
                + 0.06 * ground_noise(at * 4.80 - vec2(3.0, 6.0));
        }
        """;
    private static readonly Shader WetEarth = new() { Code = """
        shader_type spatial;
        render_mode blend_mul, unshaded, fog_disabled, depth_draw_never, shadows_disabled;
        uniform float water_fraction : hint_range(0.0, 1.0);
        varying vec2 ground;

        """ + GroundNoise + """

        void vertex() {
            ground = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
        }

        void fragment() {
            float height = ground_height(ground);
            float damp = 1.0 - smoothstep(water_fraction * 0.73 - 0.16, water_fraction * 0.73 + 0.16, height);
            ALBEDO = mix(vec3(1.0), vec3(0.52, 0.48, 0.42), damp * 0.9);
            ALPHA = 1.0;
        }
        """ };
    private static readonly Shader StandingWater = new() { Code = """
        shader_type spatial;
        render_mode blend_mix, cull_disabled, shadows_disabled;
        instance uniform float puddle_extent : hint_range(0.0, 1.0);
        varying vec2 ground;
        varying vec2 basin_center;

        """ + GroundNoise + """

        void vertex() {
            ground = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
            // Each plot has a low spot where a little water can collect as soon as the soil is soaked.
            vec2 plot = floor(MODEL_MATRIX[3].xz);
            basin_center = vec2(0.24) + 0.52 * vec2(ground_sample(plot), ground_sample(plot + vec2(13.0, 37.0)));
        }

        void fragment() {
            float plot_edge = min(min(UV.x, UV.y), 1.0 - max(UV.x, UV.y));
            float bank = 0.16 * (1.0 - smoothstep(0.0, 0.13, plot_edge));
            float basin = 0.22 + 1.6 * length((UV - basin_center) * vec2(1.0, 1.35)) + 0.06 * ground_noise(ground * 3.2);
            // The first pool stays small. The surrounding depressions join it as the reserve fills.
            float unfilled = 1.0 - puddle_extent;
            float wider_ground = ground_height(ground) + 0.34 * unfilled * unfilled * unfilled;
            float depth = mix(0.31, 0.53, puddle_extent) - min(wider_ground, basin) - bank;
            // Wet mud extends a little beyond the waterline, where the pool thins into the soil.
            float wet_margin = smoothstep(-0.030, 0.014, depth);
            float waterline = smoothstep(-0.004, 0.013, depth);
            float still_water = smoothstep(0.006, 0.10, depth);
            vec2 wave = vec2(sin(dot(ground, vec2(9.0, 6.0)) + TIME * 2.1),
                             cos(dot(ground, vec2(-5.0, 11.0)) - TIME * 1.7));
            NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(wave.x, 0.0, wave.y, 0.0)).xyz * 0.025);
            float reflection = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.1);
            vec3 pool_color = mix(vec3(0.14, 0.115, 0.088), vec3(0.25, 0.34, 0.36), 0.35 + 0.27 * still_water + 0.24 * reflection);
            ALBEDO = mix(vec3(0.059, 0.039, 0.025), pool_color, waterline);
            ROUGHNESS = mix(0.62, 0.17, waterline);
            SPECULAR = mix(0.15, 0.46, waterline);
            ALPHA = max(wet_margin * 0.26, waterline * mix(0.34, 0.61, still_water)) * smoothstep(0.0, 0.018, plot_edge);
        }
        """ };
    private static readonly ShaderMaterial PuddleMaterial = new() { Shader = StandingWater };
    private static readonly PlaneMesh PuddleMesh = new() { Size = Vector2.One * (Farms.HalfSize * 2 - .5f) };
    private readonly ShaderMaterial water = new() { Shader = WetEarth, RenderPriority = -1 };
    private readonly MeshInstance3D pad, rows, puddles;
    private readonly StandardMaterial3D dampPad, dampRows;
    private int percent, puddlePercent;
    private bool tilled, soaked;

    public FarmSoil(Node3D body, MeshInstance3D pad, MeshInstance3D rows) {
        this.pad = pad;
        this.rows = rows;
        dampPad = (StandardMaterial3D)PileShape.Ground.Duplicate();
        dampRows = (StandardMaterial3D)FarmShape.Earth.Duplicate();
        dampPad.NextPass = dampRows.NextPass = water;
        puddles = new MeshInstance3D {
            Name = "FarmPuddles",
            Mesh = PuddleMesh,
            MaterialOverride = PuddleMaterial,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // The deepest pools can span several shallow furrows.
            Position = Vector3.Up * .087f
        };
        body.AddChild(puddles);
    }

    public void Show(double liters, bool hasRows) {
        bool standing = liters > Farms.HealthyFull;
        int nextPuddles = Mathf.Clamp(Mathf.RoundToInt((float)(liters - Farms.HealthyFull) / (Farms.WaterCapacity - Farms.HealthyFull) * 100), 0, 100);
        if (standing && (!soaked || nextPuddles != puddlePercent)) puddles.SetInstanceShaderParameter(PuddleExtent, nextPuddles / 100f);
        if (standing != soaked) puddles.Visible = soaked = standing;
        puddlePercent = nextPuddles;
        int next = Mathf.Clamp(Mathf.RoundToInt((float)liters / Farms.HealthyFull * 100), 0, 100);
        if (next == percent && hasRows == tilled) return;
        if (next > 0 && next != percent) water.SetShaderParameter(WaterFraction, next / 100f);
        if ((next > 0) != (percent > 0) || hasRows != tilled) {
            pad.MaterialOverride = next > 0 && !hasRows ? dampPad : PileShape.Ground;
            rows.MaterialOverride = next > 0 && hasRows ? dampRows : FarmShape.Earth;
        }
        (percent, tilled) = (next, hasRows);
    }
}
