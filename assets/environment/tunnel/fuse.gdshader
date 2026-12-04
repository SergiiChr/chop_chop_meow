shader_type spatial;
render_mode cull_disabled;

instance uniform float burned_to = -100.0;
instance uniform vec2 sight_span = vec2(-1000.0, 1000.0);

void fragment() {
    if (UV.x < sight_span.x || UV.x > sight_span.y) discard;
    float fresh = smoothstep(burned_to - 0.045, burned_to + 0.045, UV.x);
    float twist = 0.94 + 0.06 * sin(UV.x * 110.0);
    ALBEDO = mix(vec3(0.035, 0.022, 0.016), vec3(0.55, 0.37, 0.18) * twist, fresh);
    ROUGHNESS = 0.96;
}
