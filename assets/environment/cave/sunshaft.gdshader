shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;

uniform vec3 sunlight : source_color = vec3(1.0);
uniform float strength = 0.0;

void vertex() {
    vec3 ray = normalize(MODEL_MATRIX[2].xyz);
    vec3 across = cross(ray, normalize(INV_VIEW_MATRIX[2].xyz));
    across = length(across) > 0.001 ? normalize(across) : normalize(MODEL_MATRIX[0].xyz);
    vec3 centre = (MODEL_MATRIX * vec4(0.0, 0.0, VERTEX.z, 1.0)).xyz;
    VERTEX = (inverse(MODEL_MATRIX) * vec4(centre + across * VERTEX.x, 1.0)).xyz;
}

void fragment() {
    float across = abs((UV.x - 0.5) * 2.0);
    float edge = pow(max(0.0, 1.0 - across * across), 2.0);
    float ends = smoothstep(0.0, 0.04, UV.y) * (1.0 - smoothstep(0.15, 1.0, UV.y));
    float dust = 0.75 + 0.25 * sin(UV.y * 19.0 + sin(UV.x * 5.0 + UV.y * 7.0));
    ALBEDO = sunlight;
    ALPHA = strength * edge * ends * dust * 0.12;
}
