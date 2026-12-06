shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

uniform bool lined;

// The bright landscape beyond a cave mouth seen by eyes adjusted to the dark.
uniform vec3 radiance = vec3(0.0);
// World height of the stone remaining across the mouth, or below the floor if it is clear.
uniform float sill = -1.0;

void vertex() {
    // From eye level the walls and rubble frame the landscape. Set it behind the whole rock arch.
    if (PROJECTION_MATRIX[3][3] == 0.0) {
        VERTEX.xy *= 2.8;
        VERTEX.z -= 1.4;
    }
}

void fragment() {
    float height = UV.y;
    bool cutaway = PROJECTION_MATRIX[3][3] != 0.0;

    float distant_ridge = 0.8 + 0.075 * sin(UV.x * 2.7) + 0.034 * sin(UV.x * 7.0 - 1.3);
    float nearer_ridge = 0.48 - 0.14 * UV.x + 0.05 * sin(UV.x * 3.8);
    vec3 ground = mix(vec3(0.12, 0.13, 0.065), vec3(0.66, 0.6, 0.35), smoothstep(-0.18, 0.7, height));
    vec3 hills = mix(ground, vec3(0.95, 1.0, 0.85), smoothstep(nearer_ridge - 0.04, nearer_ridge + 0.09, height));
    vec3 sky = mix(vec3(1.65, 1.6, 1.4), vec3(0.98, 1.3, 1.6), smoothstep(0.8, 2.5, height));
    ALBEDO = mix(hills, sky, smoothstep(distant_ridge - 0.04, distant_ridge + 0.11, height)) * radiance;
    // The sunlit air thins against the broken rock and over the ground at the lip.
    float edge = 1.0;
    if (cutaway) {
        edge = smoothstep(sill, sill + 0.03, height) * smoothstep(0.0, lined ? 0.035 : (sill > 0.0 ? 0.12 : 0.48), UV2.x);
    }
    ALPHA = edge * smoothstep(-0.18, 0.28, height) * min(1.0, max(radiance.r, radiance.b));
}
