shader_type spatial;
render_mode cull_disabled;

uniform sampler2D grain : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 axis;
uniform float tunnel_length;
uniform bool cutaway;
uniform vec2 viewer;
uniform vec3 camera_back;
uniform bool covered;
instance uniform vec2 span = vec2(-1000.0, 1000.0);
instance uniform vec2 build_height = vec2(-1000.0, 1000.0);
instance uniform bool interior = false;
instance uniform bool cuttable = false;
instance uniform float interior_light = 0.0;
varying vec3 point;
varying vec3 normal;

void vertex() {
    point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    normal = MODEL_NORMAL_MATRIX * NORMAL;
}

void fragment() {
    vec2 offset = point.xz - axis.xy;
    float along = dot(offset, axis.zw);
    if (along < span.x || along > span.y || point.y < build_height.x || point.y > build_height.y) discard;
    // Above the walker's head, and on the camera's side, leave the wall open to the overhead camera.
    // Leave the stone nearest the other wall, including its upper arch, as a rim round the floor.
    if (!IN_SHADOW_PASS && cutaway && (cuttable || interior)) {
        vec2 side = vec2(-axis.w, axis.z);
        float camera_across = dot(camera_back.xz, side);
        float across = dot(offset, side);
        float distance_from_viewer = abs(dot(point.xz - viewer, axis.zw));
        if (cuttable && distance_from_viewer < 17.0 &&
            (point.y > 1.27 || (point.y > 0.27 && across * sign(camera_across) > 0.32))) discard;
        vec3 offset_from_player = point - vec3(viewer.x, 0.88, viewer.y);
        float front = dot(offset_from_player, camera_back);
        vec3 silhouette = offset_from_player - camera_back * front;
        if (point.y > 0.28 && front > 0.06 && dot(silhouette, silhouette) < 0.94) discard;
    }
    vec3 blend = pow(abs(normalize(normal)), vec3(4.0));
    blend /= max(dot(blend, vec3(1.0)), 0.001);
    float texture_grain = dot(blend, vec3(texture(grain, point.yz * 0.57).r,
        texture(grain, point.xz * 0.57).r, texture(grain, point.xy * 0.57).r));
    if (COLOR.a < 0.995) {
        float grain_cut = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
        if (grain_cut > COLOR.a * mix(0.65, 1.4, texture_grain)) discard;
    }
    float depth = min(along, tunnel_length - along);
    float shade = interior && !cutaway ? mix(1.0, 0.28, smoothstep(0.7, 15.0, depth)) : 1.0;
    ALBEDO = COLOR.rgb * mix(0.69, 1.47, texture_grain) * shade;
    ROUGHNESS = 0.94;
    EMISSION = covered ? vec3(0.0) : ALBEDO * interior_light;
}
