shader_type spatial;
render_mode cull_disabled;

#include "res://assets/environment/cave/rock_surface.gdshaderinc"

instance uniform float open_length;
instance uniform bool cutaway = false;
instance uniform bool working_face = false;

varying vec3 mine_at;
varying vec3 rock_at;
varying vec3 facing;
varying float rim;
varying float camera_side;

void vertex() {
    mine_at = VERTEX;
    rock_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    facing = MODEL_NORMAL_MATRIX * NORMAL;
    rim = UV2.x;
    camera_side = sign(VERTEX.x) * dot(MODEL_MATRIX[0].xyz, INV_VIEW_MATRIX[2].xyz);
}

void fragment() {
    // Rock stays where it was excavated. The face reveals the mesh in place as it advances.
    if (!working_face && -mine_at.z > open_length) discard;
    if (!IN_SHADOW_PASS && cutaway && !working_face) {
        // Keep the far wall's broken rim and a low edge on the camera side, like a cave passage.
        float near_wall = smoothstep(0.02, 0.32, camera_side);
        float near_rim = mix(0.18, 0.36, smoothstep(0.55, 1.6, rim));
        if (mine_at.y > mix(rim, near_rim, near_wall)) discard;
    } else if (!FRONT_FACING) discard;

    vec3 eye = mat3(INV_VIEW_MATRIX) * VIEW;
    vec3 face = normalize(facing);
    if (!FRONT_FACING) face = -face;
    float wear = working_face ? 0.0 : smoothstep(0.55, 0.9, face.y)
        * (1.0 - smoothstep(0.02, 0.09, mine_at.y)) * (1.0 - smoothstep(0.42, 1.35, abs(mine_at.x)));
    vec3 lit_normal;
    sample_rock(rock_at, face, eye, wear, ALBEDO, lit_normal);
    // Less lamplight reaches the seams between the stones.
    if (working_face) ALBEDO *= mix(0.38, 1.0, smoothstep(-0.24, 0.12, mine_at.z));
    NORMAL = mat3(VIEW_MATRIX) * lit_normal;
    ROUGHNESS = 0.93;
    SPECULAR = 0.25;
    if (working_face && cutaway) EMISSION = ALBEDO * 0.16;
}
