// The vault's UVs measure metres along the bore and around its arch. The floor uses metres across the paving.
float stone_variation(vec2 stone) {
    return fract(sin(dot(stone, vec2(37.31, 91.17))) * 12713.7);
}

void dressed_stone(vec3 face, vec2 along_axis, vec2 uv, vec2 finish, sampler2D scan,
        out vec3 albedo, out vec3 lit_normal) {
    bool arch_ring = finish.x == 1.0;
    bool pavement = finish.x >= 2.0;
    bool edging = finish.x == 3.0;
    // Long, shallow stretchers in running bond. Broad flags lie between two edging courses.
    vec2 size = pavement ? vec2(0.79, 0.5) : vec2(0.47, 0.20);
    if (arch_ring) size = vec2(0.28, 0.35);
    if (edging) size = vec2(0.74, 0.27);
    vec3 grain = texture(scan, uv * 0.82).rgb;
    vec2 position = uv + (grain.rg - 0.32) * 0.011;
    float row = floor(position.y / size.y);
    float stagger = (0.5 * mod(row, 2.0) + 0.15 * (stone_variation(vec2(row, 17.0)) - 0.5));
    if (arch_ring) position.x -= finish.y;
    else position.x += stagger * size.x;
    vec2 cell = floor(position / size);
    float variation = stone_variation(cell + vec2(finish.y * float(arch_ring), finish.x * 15.0));
    vec2 half_stone = size * 0.5;
    vec2 centered = mod(position, size) - half_stone;
    // Four hewn edges and their broken corners meet a recessed mortar bed.
    vec2 depths = half_stone - abs(centered);
    float diagonal = (depths.x + depths.y - mix(0.012, 0.034, variation)) * 0.7071;
    float depth = min(min(depths.x, depths.y), diagonal);
    float pixel = clamp(fwidth(position.x) + fwidth(position.y), 0.001, 0.015) * 0.5;
    float face_weight = smoothstep(0.004 - pixel, 0.011 + pixel, depth);
    vec3 stone = mix(vec3(0.14, 0.145, 0.138), vec3(0.30, 0.28, 0.245), variation);
    if (pavement) stone *= vec3(0.78, 0.77, 0.74);
    if (arch_ring) stone *= 1.13;
    // Each cut block exposes a different part of the parent stone.
    vec2 grain_uv = uv * 1.25 + vec2(variation, variation * 3.17);
    float grit = textureGrad(scan, grain_uv, dFdx(uv) * 1.25, dFdy(uv) * 1.25).r;
    vec3 mortar = vec3(0.094, 0.087, 0.075) * (0.8 + grit * 0.75);
    albedo = mix(mortar, stone * (0.78 + grit * 0.83), face_weight);
    vec2 edge = sign(centered);
    if (diagonal > min(depths.x, depths.y))
        edge *= depths.x < depths.y ? vec2(1.0, 0.0) : vec2(0.0, 1.0);
    vec3 tangent = normalize(vec3(along_axis.x, 0.0, along_axis.y));
    if (abs(dot(face, tangent)) > 0.99) tangent = vec3(-along_axis.y, 0.0, along_axis.x);
    vec3 around = normalize(cross(face, tangent));
    float bevel = face_weight * (1.0 - smoothstep(0.008, 0.021 + pixel, depth));
    lit_normal = normalize(face + (edge.x * tangent + edge.y * around) * bevel * 0.65);
}
