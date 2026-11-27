shader_type spatial;

uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_height : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float scan_tile;
uniform float scan_relief;
uniform bool level_floor;
uniform vec3 cutaway_profile;
uniform vec2 overhead_angles;

varying vec3 rock_position;

void vertex() {
    if (!level_floor) {
        // CUSTOM0 holds the horizontal inward normal, full wall height and this point's height above the floor.
        vec3 camera_back = MAIN_CAM_INV_VIEW_MATRIX[2].xyz;
        vec2 camera_side = camera_back.xz / max(length(camera_back.xz), 0.001);
        float back_wall = smoothstep(cutaway_profile.x, cutaway_profile.y, dot(CUSTOM0.xy, camera_side));
        // Leave the lower, perspective view of the wolf inside the full rock shell.
        float overhead = smoothstep(overhead_angles.x, overhead_angles.y, camera_back.y);
        float lip = min(cutaway_profile.z / CUSTOM0.z, 1.0);
        float stretch = mix(1.0, mix(lip, 1.0, back_wall), overhead);
        VERTEX.y -= CUSTOM0.w * (1.0 - stretch);
        NORMAL = normalize(vec3(NORMAL.x, NORMAL.y / stretch, NORMAL.z));
    }
    rock_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / scan_tile;
    if (!OUTPUT_IS_SRGB) {
        COLOR.rgb = mix(COLOR.rgb / 12.92, pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)),
                        step(vec3(0.04045), COLOR.rgb));
    }
}

float rock_depth(vec2 origin, vec2 ray, float front) {
    // Trace from the top of the height map down to the first rock surface along the view ray.
    float slices = mix(32.0, 12.0, front);
    float upper = 0.0;
    float lower = 0.0;
    for (int i = 0; i < 32; i++) {
        lower = min(1.0, float(i + 1) / slices);
        if (lower >= 1.0 - texture(rock_height, origin - ray * lower).r) break;
        upper = lower;
    }
    for (int i = 0; i < 3; i++) {
        float middle = (upper + lower) * 0.5;
        if (middle >= 1.0 - texture(rock_height, origin - ray * middle).r) lower = middle;
        else upper = middle;
    }
    return (upper + lower) * 0.5;
}

void fragment() {
    // Use the deformed surface, so the scan follows the rock even where the cutaway lowers a wall.
    vec3 geom = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
    if (dot(geom, NORMAL) < 0.0) geom = -geom;
    vec3 normal = mat3(INV_VIEW_MATRIX) * normalize(mix(NORMAL, geom, 0.27));
    vec3 mask = abs(normal);
    vec3 blend = pow(mask, vec3(4.0));
    blend /= blend.x + blend.y + blend.z;
    vec3 eye = mat3(INV_VIEW_MATRIX) * VIEW;
    vec3 ray = (eye - normal * dot(normal, eye)) * (scan_relief / scan_tile);
    float front = abs(dot(geom, VIEW));
    // Trace one height map, then use that displacement on all three projections.
    float depth;
    if (mask.x >= max(mask.y, mask.z)) depth = rock_depth(rock_position.zy, ray.zy, front);
    else if (mask.y >= mask.z) depth = rock_depth(rock_position.xz, ray.xz, front);
    else depth = rock_depth(rock_position.xy, ray.xy, front);
    vec3 at = rock_position - ray * depth;
    vec3 color = vec3(0.0);
    vec3 bump = vec3(0.0);
    if (blend.x > 0.001) {
        color += texture(rock_albedo, at.zy).rgb * blend.x;
        vec2 tangent = texture(rock_normal, at.zy).rg * 2.0 - 1.0;
        bump += vec3(0.0, -tangent.y, tangent.x) * blend.x;
    }
    if (blend.y > 0.001) {
        color += texture(rock_albedo, at.xz).rgb * blend.y;
        vec2 tangent = texture(rock_normal, at.xz).rg * 2.0 - 1.0;
        bump += vec3(tangent.x, 0.0, -tangent.y) * blend.y;
    }
    if (blend.z > 0.001) {
        color += texture(rock_albedo, at.xy).rgb * blend.z;
        vec2 tangent = texture(rock_normal, at.xy).rg * 2.0 - 1.0;
        bump += vec3(tangent.x, -tangent.y, 0.0) * blend.z;
    }
    // Keep the lit floor visually continuous across the bends while preserving the stone grain.
    if (level_floor) {
        color = mix(color, vec3(0.42, 0.35, 0.28), 0.40);
        bump *= 0.38;
    }
    ALBEDO = color * COLOR.rgb;
    NORMAL = normalize(mat3(VIEW_MATRIX) * (normal + bump - normal * dot(bump, normal)));
    ROUGHNESS = 0.94;
}
