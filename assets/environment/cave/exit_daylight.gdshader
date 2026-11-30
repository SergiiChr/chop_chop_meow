shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

// The steppe seen through the bright threshold by eyes adjusted to the dark.
uniform vec3 radiance = vec3(0.0);

void fragment() {
    float height = UV.y;
    float distant_ridge = 0.8 + 0.075 * sin(UV.x * 2.7) + 0.034 * sin(UV.x * 7.0 - 1.3);
    float nearer_ridge = 0.48 - 0.14 * UV.x + 0.05 * sin(UV.x * 3.8);
    vec3 ground = mix(vec3(0.12, 0.13, 0.065), vec3(0.66, 0.6, 0.35), smoothstep(-0.18, 0.7, height));
    vec3 hills = mix(ground, vec3(0.95, 1.0, 0.85), smoothstep(nearer_ridge - 0.04, nearer_ridge + 0.09, height));
    vec3 sky = mix(vec3(1.65, 1.6, 1.4), vec3(0.98, 1.3, 1.6), smoothstep(0.8, 2.5, height));
    ALBEDO = mix(hills, sky, smoothstep(distant_ridge - 0.04, distant_ridge + 0.11, height)) * radiance;
    // The sunlit air thins against the broken rock and over the ground at the lip.
    ALPHA = smoothstep(0.0, 0.48, UV2.x) * smoothstep(-0.18, 0.28, height) * min(1.0, max(radiance.r, radiance.b));
}
