shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://assets/environment/terrain3d/ground_scans.gdshaderinc"

uniform sampler2D sand_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D sand_normal : hint_normal, filter_linear_mipmap, repeat_enable;

varying vec2 world_at;

void vertex() {
    world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
    ALBEDO = texture(sand_albedo, UV).rgb * COLOR.rgb;
    NORMAL_MAP = texture(sand_normal, UV).rgb;
    vec3 view = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xzy);
    draw_gravel(world_at, view, ALBEDO, NORMAL_MAP);
    ROUGHNESS = 1.0;
    SPECULAR = 0.12;
}
