using Godot;

namespace ChopChopMeow;

/// <summary>Draws depth-tested rain in the air around the player.</summary>
internal sealed class RainView {
    private const int LightDrops = 600, HeavyDrops = 1800;
    private const int RoofLimit = 196;
    private const float RainHalfWidth = 24;
    private static readonly StringName Seconds = "seconds", Roofs = "tent_roofs", RoofCount = "roof_count", RoofShape = "roof_shape";
    private readonly Vector4[] roofs = new Vector4[RoofLimit];
    private int roofCount;
    private readonly ShaderMaterial material;
    private readonly MultiMeshInstance3D drops;

    public RainView(Node3D scene, Node3D warm) {
        material = new ShaderMaterial { Shader = new Shader { Code = Streaks } };
        material.SetShaderParameter(RoofShape, new Vector3(Tent.HalfSize, Tent.Eave, Tent.Ridge));
        var quad = new QuadMesh { Size = Vector2.One };
        drops = Build(quad, HeavyDrops);
        drops.Name = "RainStreaks";
        drops.Hide();
        scene.AddChild(drops);
        warm.AddChild(Build(quad, 1));
    }

    private MultiMeshInstance3D Build(QuadMesh quad, int count) {
        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = quad, InstanceCount = count };
        for (int i = 0; i < count; i++) mesh.SetInstanceTransform(i, Transform3D.Identity);
        return new MultiMeshInstance3D {
            Multimesh = mesh,
            MaterialOverride = material,
            CustomAabb = new Aabb(new Vector3(-24, -12, -24), new Vector3(48, 28, 48)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public void Update(Precipitation rain, Vector3 position, float elapsed, WorldView view) {
        bool falling = rain != Precipitation.None;
        if (falling != drops.Visible) drops.Visible = falling;
        if (!falling) return;
        int count = rain == Precipitation.Heavy ? HeavyDrops : LightDrops;
        if (drops.Multimesh.VisibleInstanceCount != count) drops.Multimesh.VisibleInstanceCount = count;
        drops.Position = position;
        material.SetShaderParameter(Seconds, elapsed);
        UpdateRoofs(new Vector2(position.X, position.Z), view);
    }

    private void UpdateRoofs(Vector2 at, WorldView view) {
        const float reach = RainHalfWidth + Tent.HalfSize;
        int count = 0;
        bool changed = false;
        foreach (var tent in view.World.ThingsOf(ThingKind.Tent)) {
            var offset = (tent.Pos - at).Abs();
            if (offset.X > reach || offset.Y > reach) continue;
            var roof = new Vector4(tent.X, tent.Y, view.RestsAt(tent).Y, Mathf.RoundToInt(tent.Rotation / (Mathf.Pi / 2)) % 2);
            if (roofs[count] != roof) { roofs[count] = roof; changed = true; }
            if (++count == roofs.Length) break;
        }
        if (changed) material.SetShaderParameter(Roofs, roofs);
        if (count != roofCount) {
            roofCount = count;
            material.SetShaderParameter(RoofCount, count);
        }
    }

    private static readonly string Streaks = $$"""
        shader_type spatial;
        render_mode unshaded, cull_disabled, skip_vertex_transform, shadows_disabled;

        uniform float seconds;
        uniform vec4 tent_roofs[{{RoofLimit}}];
        uniform int roof_count;
        uniform vec3 roof_shape;
        varying float opacity;

        float rain_seed(float seed) {
            return fract(sin(seed) * 43758.5453);
        }

        void vertex() {
            vec3 span = vec3(48.0, 26.0, 48.0);
            vec3 center = MODEL_MATRIX[3].xyz + vec3(0.0, 2.0, 0.0);
            float seed = float(INSTANCE_ID) * 2.341 + 1.0;
            vec3 start = vec3(rain_seed(seed), rain_seed(seed + 43.1), rain_seed(seed + 93.7)) * span;
            vec3 velocity = vec3(1.35, -11.0, 0.55);
            // Drops keep their place as the camera moves. Only a drop outside the visible volume wraps around.
            vec3 offset = mod(start + velocity * seconds - center + span * 0.5, span) - span * 0.5;
            vec3 edge = abs(offset) / (span * 0.5);
            float boundary = max(edge.x, max(edge.y, edge.z));
            vec3 drop = center + offset;
            vec3 at = (VIEW_MATRIX * vec4(drop, 1.0)).xyz;
            vec3 down = normalize((VIEW_MATRIX * vec4(velocity, 0.0)).xyz);
            vec3 across = normalize(vec3(-down.y, down.x, 0.0001));
            float size = rain_seed(seed + 5.0);
            VERTEX = at + down * (-VERTEX.y * mix(0.18, 0.42, size)) + across * (VERTEX.x * 0.032);
            opacity = (1.0 - smoothstep(0.73, 1.0, boundary)) * smoothstep(0.5, 2.0, -at.z) * mix(0.24, 0.62, size);
            for (int i = 0; i < roof_count; i++) {
                vec4 roof = tent_roofs[i];
                vec2 from_ridge = abs(drop.xz - roof.xy);
                if (max(from_ridge.x, from_ridge.y) > roof_shape.x) continue;
                float across_roof = mix(from_ridge.x, from_ridge.y, roof.w);
                float height = roof.z + mix(roof_shape.z, roof_shape.y, across_roof / roof_shape.x);
                if (drop.y < height) { opacity = 0.0; break; }
            }
        }

        void fragment() {
            ALBEDO = vec3(0.67, 0.78, 0.86);
            float across = 1.0 - smoothstep(0.16, 0.5, abs(UV.x - 0.5));
            float along = smoothstep(0.0, 0.25, UV.y) * (1.0 - smoothstep(0.5, 1.0, UV.y));
            ALPHA = opacity * across * along;
        }
        """;
}
