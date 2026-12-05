shader_type spatial;
// Both sides of a face are drawn: which parts of the rock show is decided below, by the way the whole wall faces.
render_mode cull_disabled;

#include "res://assets/environment/cave/rock_surface.gdshaderinc"

// The player's chest. Rock between it and the camera is left out so the player stays in sight.
uniform vec3 viewer;
instance uniform bool ceiling = false;
uniform vec2 far_opening;
uniform bool show_far_opening = false;
uniform float viewer_clear = 1.5;
// Metres of a wall seen from behind that are kept at its foot, so the floor's edge shows where the wall stands.
uniform float kerb = 0.3;
// Rock of a passage whose floor is this far over the player's is on a level above them, and left out within a
// distance of them so it does not cover the passage they are in.
uniform float level_above = 1.2;
uniform float level_clear = 7.0;

varying vec3 rock_at;
// The way the smooth rock faces here, before it was cut into faces.
varying vec3 rock_facing;
// Metres over the walls' broken top edge and over the passage's floor.
varying vec2 over;
// The height of the passage's floor and its ceiling height, or 0 outside the cave.
varying vec2 level;

void vertex() {
    if (ceiling) VERTEX.y = 2.0 * UV2.x + UV2.y - VERTEX.y;
    rock_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    rock_facing = NORMAL;
    over = UV;
    level = UV2;
}

float dither(vec2 pixel) {
    return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
}

void fragment() {
    vec3 eye = mat3(INV_VIEW_MATRIX) * VIEW;
    float grain = dither(FRAGCOORD.xy);
    // One normal for the whole triangle, on the open side of the rock: the side a triangle shows its front to.
    vec3 face = normalize(cross(dFdx(rock_at), dFdy(rock_at)));
    if ((dot(face, eye) < 0.0) == (FRONT_FACING != ceiling)) face = -face;

    bool inside = level.y > 0.5;
    if (ceiling) {
        if (!inside || FRONT_FACING || over.y > level.y * 0.5 + 0.1) discard;
    } else if (PROJECTION_MATRIX[3][3] == 0.0) {
        if (!FRONT_FACING) discard;
    } else {
        // The walls end at their broken top edge.
        if (over.x > 0.0) discard;
        // A wall seen from behind is left out down to its foot, by the way the whole rock faces and not face by face, so
        // none of its faces is left hanging in the air. Outside the cave the rock shows its front as any model does.
        vec3 facing = inside ? normalize(rock_facing) : eye;
        bool behind = inside ? dot(facing, eye) < -0.06 : !FRONT_FACING;
        if (behind && (!inside || over.y > kerb)) discard;
        // Cut the near wall away across the far arch as well, so its isolated facets do not hang in the opening.
        vec2 from_exit = rock_at.xz - far_opening;
        if (show_far_opening && eye.z > 0.1 && from_exit.y > 0.0 && from_exit.y < 3.5 && abs(from_exit.x) < 4.0 && over.y > kerb) {
            vec2 through = vec2(from_exit.x, rock_at.y) - eye.xy * (from_exit.y / eye.z);
            vec2 aperture = (through - vec2(0.0, 1.25)) / vec2(1.05, 1.16);
            if (dot(aperture, aperture) < 1.0) discard;
        }
        // A passage on a level above the player is left out round them.
        if (inside && viewer.y > -500.0 && level.x > viewer.y - 1.0 + level_above
                && distance(rock_at.xz, viewer.xz) < level_clear * (0.8 + 0.2 * grain)) discard;

        // Leave out walls in front of the player and floors that pass over their head; the floor they stand on always stays.
        vec3 seen = (VIEW_MATRIX * vec4(viewer, 1.0)).xyz;
        if ((face.y < 0.7 || rock_at.y > viewer.y + 0.3) && VERTEX.z > seen.z + 0.3) {
            float away = distance(VERTEX.xy, seen.xy);
            if (away < viewer_clear * (0.85 + 0.15 * grain)) discard;
        }
    }

    // A passage floor catches the lantern across its broad surface. Its worn rock is smoother and paler
    // than the broken faces at the foot of the walls.
    float floor_finish = inside && !ceiling ? COLOR.r * (1.0 - smoothstep(0.04, 0.2, over.y)) * smoothstep(0.55, 0.9, face.y) : 0.0;
    vec3 lit_normal;
    sample_rock(rock_at, face, eye, floor_finish, ALBEDO, lit_normal);
    NORMAL = mat3(VIEW_MATRIX) * lit_normal;
    ROUGHNESS = 0.93;
    SPECULAR = 0.25;
}
