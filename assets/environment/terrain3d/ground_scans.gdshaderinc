// Gravel paths: how far each spot is inside the gravel's edge, a half at the edge and one unit a metre, with its first
// texel's corner half a unit before the map's (GravelPathView), and the gravel photoscan drawn there in its own colours.
uniform sampler2D gravel : hint_default_black, filter_linear, repeat_disable;
uniform sampler2D gravel_scan_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel_scan_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D gravel_scan_height : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float gravel_scan_tile;
// How far in world units the ground photoscans' lowest points shift from their highest, seen edge on
// (ModelKit.ScanRelief).
uniform float scan_relief;

// Shifts a photoscan at uv, in tiles, along the view given along world x and z and up, by the depth its height map
// gives there, so its lowest point moves shift tiles from its highest, seen edge on: one read in place of stepping down
// to the height map, which in this shader slowed all the ground.
vec2 scan_parallax(sampler2D height, vec2 uv, vec3 view, float shift) {
    return uv - view.xy * shift * (1.0 - texture(height, uv).r);
}

// The valley floor and the raised island share the same gravel outline, stone size and edge.
float draw_gravel(vec2 at, vec3 view, inout vec3 albedo, inout vec3 normal_map) {
    float graveled = texture(gravel, (at + 0.5) / 216.0).r;
    if (graveled <= 0.4) return 0.0;
    vec2 uv = scan_parallax(gravel_scan_height, at / gravel_scan_tile, view, scan_relief / gravel_scan_tile);
    float edge = graveled + (texture(gravel_scan_height, uv).r - 0.5) * 0.06;
    float soft = max(fwidth(graveled), 0.01);
    float laid = smoothstep(0.5 - soft, 0.5 + soft, edge);
    albedo = mix(albedo, texture(gravel_scan_albedo, uv).rgb, laid);
    normal_map = mix(normal_map, texture(gravel_scan_normal, uv).rgb, laid);
    return laid;
}
