shader_type spatial;
render_mode cull_disabled;

#include "res://assets/environment/cave/rock_surface.gdshaderinc"
#include "res://assets/environment/tunnel/lining_cutaway.gdshaderinc"
#include "res://assets/environment/tunnel/lining.gdshaderinc"
#include "res://assets/environment/badlands/foreground.gdshaderinc"

uniform sampler2D grain : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D valley_soil : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D badlands_soil : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 axis;
uniform float tunnel_length;
uniform float portal_inset;
uniform vec2 portal_size;
uniform bool cutaway;
uniform vec2 viewer;
uniform vec3 camera_back;
uniform bool covered;
uniform float steppe_viewer_height = -1000.0;
uniform bool sockets;
// Metres to the foot of the rockfall, the direction it rises, and its length as the last rubble is cleared.
uniform vec3 rockfall;
instance uniform vec2 span = vec2(-1000.0, 1000.0);
instance uniform vec2 build_height = vec2(-1000.0, 1000.0);
instance uniform bool interior = false;
instance uniform bool cuttable = false;
instance uniform bool raw_rock = false;
instance uniform bool work_face = false;
instance uniform float interior_light = 0.0;
varying vec3 point;
varying vec3 normal;
varying float broken_edge;

void vertex() {
    point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    normal = MODEL_NORMAL_MATRIX * NORMAL;
    float along = dot(point.xz - axis.xy, axis.zw);
    broken_edge = 0.20 * sin(along * 3.1) + 0.13 * sin(along * 6.8 + point.y * 0.8);
}

void fragment() {
    if (!covered && interior && !work_face && !FRONT_FACING) discard;
    if (steppe_viewer_height > -100.0 && in_front_of_walker(point, vec3(viewer.x, steppe_viewer_height, viewer.y), camera_back, FRAGCOORD.xy)) discard;
    vec2 offset = point.xz - axis.xy;
    float along = dot(offset, axis.zw);
    if (!covered && interior && raw_rock && UV.x > 0.01) discard;
    if (!covered && interior && !raw_rock && min(along, tunnel_length - along) < portal_inset && point.y > 0.10) discard;
    if (along < span.x || along > span.y || point.y < build_height.x || point.y > build_height.y) discard;
    // The tunnel floor and wall end where the solid debris covers them.
    if (raw_rock && interior && (along - rockfall.x) * rockfall.y > (0.52 + max(0.0, point.y) * 1.1) * rockfall.z) discard;
    vec3 surface_normal = normalize(normal);
    // Above the walker's head, and on the camera's side, leave the wall open to the overhead camera.
    // Leave the stone nearest the other wall, including its upper arch, as a rim round the floor.
    if (!IN_SHADOW_PASS && cutaway && cuttable) {
        vec2 side = vec2(-axis.w, axis.z);
        float camera_across = dot(camera_back.xz, side);
        float across = dot(offset, side);
        float distance_from_viewer = abs(dot(point.xz - viewer, axis.zw));
        // Keep a continuous strip of the charge wall under its sockets, even from its camera-side angle.
        bool charge_wall = sockets && across > 0.9;
        float near_wall_top = charge_wall ? 1.08 : -0.25;
        float rim = (work_face ? 1.86 : 1.59) + broken_edge;
        float camera_side = across * sign(camera_across);
        bool cut_rock = point.y > rim || (!work_face && point.y > near_wall_top && camera_side > 0.32);
        // Keep one full course at each doorway to frame the daylight down to both sides of the sill.
        bool entrance_course = min(along, tunnel_length - along) < 0.28;
        if (distance_from_viewer < 17.0 && (raw_rock ? cut_rock : (!entrance_course && cut_lining(camera_side, point.y)))) discard;
        // From this angle the cut face stands in for the lit inner wall.
        if (charge_wall && camera_across > 0.0 && abs(normal.y) < 0.45) {
            vec3 wall_normal = normalize(normal);
            if (dot(wall_normal.xz, side) > 0.0) wall_normal = -wall_normal;
            surface_normal = wall_normal;
            NORMAL = mat3(VIEW_MATRIX) * wall_normal;
        }
        vec3 offset_from_player = point - vec3(viewer.x, 0.88, viewer.y);
        float front = dot(offset_from_player, camera_back);
        vec3 silhouette = offset_from_player - camera_back * front;
        float clear_above = charge_wall ? 0.61 : 0.28;
        if (point.y > clear_above && front > 0.06 && dot(silhouette, silhouette) < 0.94) discard;
    }
    float depth = min(along, tunnel_length - along);
    float shade = 1.0;
    if (interior && !cutaway) {
        float inside = depth - (raw_rock ? 0.0 : portal_inset);
        shade = covered ? mix(1.0, 0.28, smoothstep(0.7, 15.0, depth))
            : mix(1.0, 0.025, smoothstep(0.0, 4.0, inside));
    }
    if (raw_rock) {
        // Even when viewed through the cutaway, lamplight strikes the side of the digging face exposed to the workers.
        if (work_face && dot(surface_normal.xz, axis.zw) > 0.0) surface_normal = -surface_normal;
        // From inside, light falls on the reverse side of the exposed rock lip around the mouth.
        vec3 eye = mat3(INV_VIEW_MATRIX) * VIEW;
        if (covered && !interior && dot(surface_normal, eye) < 0.0) surface_normal = -surface_normal;
        float wear = smoothstep(0.73, 0.96, surface_normal.y) * (1.0 - smoothstep(0.04, 0.18, point.y)) * 0.42;
        vec3 lit_normal;
        sample_rock(point, surface_normal, eye, wear, ALBEDO, lit_normal);
        // At the outdoor threshold, vertex alpha measures how much stone is exposed beneath the surface soil.
        if (COLOR.a < .995) {
            vec2 uv = point.xz * .5;
            vec3 soil = along < tunnel_length * .5 ? texture(valley_soil, uv).rgb : texture(badlands_soil, uv).rgb;
            ALBEDO = mix(soil, ALBEDO, COLOR.a);
            lit_normal = normalize(mix(surface_normal, lit_normal, COLOR.a));
        }
        NORMAL = mat3(VIEW_MATRIX) * lit_normal;
    } else if (interior) {
        vec3 lit_normal;
        dressed_stone(surface_normal, axis.zw, UV, UV2, grain, ALBEDO, lit_normal);
        NORMAL = mat3(VIEW_MATRIX) * lit_normal;
    } else {
        vec3 blend = pow(abs(normalize(normal)), vec3(4.0));
        blend /= max(dot(blend, vec3(1.0)), 0.001);
        float texture_grain = dot(blend, vec3(texture(grain, point.yz * 0.57).r,
            texture(grain, point.xz * 0.57).r, texture(grain, point.xy * 0.57).r));
        ALBEDO = COLOR.rgb * mix(0.69, 1.47, texture_grain);
        // Rock dust gathers where the outer jambs and coping disappear into the mountainside.
        float across = abs(dot(offset, vec2(-axis.w, axis.z)));
        float edge = max(across - portal_size.x - 0.6, point.y - portal_size.y + 0.48);
        float deposit = smoothstep(-0.12, 0.5, edge + (texture_grain - 0.14) * 0.8);
        deposit *= smoothstep(portal_inset - 0.9, portal_inset + 0.05, depth);
        if (deposit > 0.0) {
            vec3 bedrock = blend.x * texture(grain, point.zy / 3.8).rgb
                + blend.y * texture(grain, point.xz / 3.8).rgb + blend.z * texture(grain, point.xy / 3.8).rgb;
            if (along < tunnel_length * 0.5) bedrock *= vec3(0.79, 0.82, 0.68);
            ALBEDO = mix(ALBEDO, bedrock, deposit * 0.9);
        }
    }
    ALBEDO *= shade;
    ROUGHNESS = 0.94;
    EMISSION = covered ? vec3(0.0) : ALBEDO * interior_light * COLOR.a;
}
