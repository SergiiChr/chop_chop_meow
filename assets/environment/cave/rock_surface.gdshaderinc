// Cave rock: the mesh's flat faces, each with the rock scan laid on it along the axis it faces most.
uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_height : filter_linear_mipmap_anisotropic, repeat_enable;
// Metres one copy of the scan covers, and metres its deepest crack sinks below its highest point.
uniform float scan_tile = 2.4;
uniform float scan_relief = 0.09;
uniform float bump_strength = 1.0;
uniform vec3 tint : source_color = vec3(1.0);

// How deep the scan is under a point of the face, from 0 at its highest to 1, where the view ray meets it.
float rock_depth(vec2 origin, vec2 ray) {
    float upper = 0.0;
    float lower = 0.0;
    for (int i = 0; i < 14; i++) {
        lower = float(i + 1) / 14.0;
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

void sample_rock(vec3 rock_at, vec3 face, vec3 eye, float floor_finish, out vec3 albedo, out vec3 lit_normal) {
    vec3 weight = abs(face);
    vec3 at = rock_at / scan_tile;
    vec3 ray = (eye - face * dot(face, eye)) * (scan_relief / scan_tile);
    // The axis the face looks along most picks which two world axes the scan is laid over.
    vec2 flat_at;
    vec2 flat_ray;
    if (weight.x >= max(weight.y, weight.z)) { flat_at = at.zy; flat_ray = ray.zy; }
    else if (weight.y >= weight.z) { flat_at = at.xz; flat_ray = ray.xz; }
    else { flat_at = at.xy; flat_ray = ray.xy; }
    vec2 uv = flat_at - flat_ray * rock_depth(flat_at, flat_ray);
    // A second, larger and turned copy of the scan, mixed in patches, keeps the eye from finding the first one's repeats.
    mat2 turned = mat2(vec2(0.62, 0.78), vec2(-0.78, 0.62));
    vec2 wide_uv = turned * uv * 0.37 + vec2(0.31, 0.17);
    float patches = smoothstep(0.35, 0.65, texture(rock_height, uv * 0.093 + vec2(0.4, 0.7)).r);
    vec2 slope = mix(texture(rock_normal, uv).rg * 2.0 - 1.0,
        (texture(rock_normal, wide_uv).rg * 2.0 - 1.0) * turned, patches);
    vec3 bump;
    if (weight.x >= max(weight.y, weight.z)) bump = vec3(0.0, -slope.y, slope.x);
    else if (weight.y >= weight.z) bump = vec3(slope.x, 0.0, -slope.y);
    else bump = vec3(slope.x, -slope.y, 0.0);
    float height = mix(texture(rock_height, uv).r, texture(rock_height, wide_uv).r, patches);
    vec3 color = mix(texture(rock_albedo, uv).rgb, texture(rock_albedo, wide_uv).rgb, patches);
    // Cracks are a little darker, as light does not reach into them.
    albedo = color * tint * mix(0.62, 1.0, smoothstep(0.1, 0.6, height));
    vec3 worn = color * vec3(1.6, 1.45, 1.3) + vec3(0.18, 0.15, 0.1) * (0.5 + height);
    albedo = mix(albedo, worn * tint, floor_finish);
    lit_normal = normalize(face + bump * bump_strength * mix(1.0, 0.2, floor_finish));
}
