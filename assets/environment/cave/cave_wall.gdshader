shader_type spatial;

uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_height : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float scan_tile;
uniform float scan_relief;
uniform vec3 cutaway_profile;
uniform vec2 overhead_angles;

void vertex() {
    // CUSTOM0 holds the horizontal inward normal, full wall height and this point's height above the floor.
    vec3 camera_back = MAIN_CAM_INV_VIEW_MATRIX[2].xyz;
    vec2 camera_side = camera_back.xz / max(length(camera_back.xz), 0.001);
    float back_wall = smoothstep(cutaway_profile.x, cutaway_profile.y, dot(CUSTOM0.xy, camera_side));
    // Leave the lower, perspective view of the wolf inside the full rock shell.
    float overhead = smoothstep(overhead_angles.x, overhead_angles.y, camera_back.y);
    float lip = min(cutaway_profile.z / CUSTOM0.z, 1.0);
    float stretch = mix(1.0, mix(lip, 1.0, back_wall), overhead);
    VERTEX.y -= CUSTOM0.w * (1.0 - stretch);
    // The lip uses its world position on the scan, so a miter cannot squeeze the texture.
    UV.y -= CUSTOM0.w * (1.0 - stretch) * (1.0 - UV2.x);
    NORMAL = normalize(vec3(NORMAL.x, NORMAL.y / stretch, NORMAL.z));
    TANGENT = normalize(vec3(TANGENT.x, TANGENT.y * stretch, TANGENT.z));
    BINORMAL = normalize(vec3(BINORMAL.x, BINORMAL.y * stretch, BINORMAL.z));
    if (!OUTPUT_IS_SRGB) {
        COLOR.rgb = mix(COLOR.rgb / 12.92, pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)),
                        step(vec3(0.04045), COLOR.rgb));
    }
}

vec2 rock_uv(vec2 origin, vec3 eye) {
    // Trace from the top of the height map down to the first rock surface along the view ray.
    float slices = mix(64.0, 16.0, abs(eye.z));
    vec2 ray = eye.xy * (scan_relief / scan_tile);
    float upper = 0.0;
    float lower = 0.0;
    for (int i = 0; i < 64; i++) {
        lower = min(1.0, float(i + 1) / slices);
        if (lower >= 1.0 - texture(rock_height, origin - ray * lower).r) break;
        upper = lower;
    }
    for (int i = 0; i < 3; i++) {
        float middle = (upper + lower) * 0.5;
        if (middle >= 1.0 - texture(rock_height, origin - ray * middle).r) lower = middle;
        else upper = middle;
    }
    return origin - ray * (upper + lower) * 0.5;
}

void fragment() {
    vec3 eye = normalize(vec3(dot(VIEW, TANGENT), -dot(VIEW, BINORMAL), dot(VIEW, NORMAL)));
    vec2 coords = rock_uv(UV / scan_tile, eye);
    ALBEDO = texture(rock_albedo, coords).rgb * COLOR.rgb;
    NORMAL_MAP = texture(rock_normal, coords).rgb;
    ROUGHNESS = 0.94;
}
