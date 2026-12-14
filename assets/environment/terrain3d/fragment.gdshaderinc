
    // Keep a low rim at the foot of the mountain and leave its shadows intact.
    // Take out higher rock only where the ray through it reaches the valley floor or people standing on it.
    vec3 cutaway_back = INV_VIEW_MATRIX[2].xyz;
    if (overhead_mountain_cutaway && !IN_SHADOW_PASS && v_vertex.y > 1.4 && cutaway_back.y > 0.05) {
        vec2 back_per_metre = cutaway_back.xz / cutaway_back.y;
        vec2 floor_uv = (v_vertex.xz - back_per_metre * v_vertex.y - map_corner) / map_span;
        vec2 head_uv = floor_uv + back_per_metre * (1.7 / map_span);
        float valley = max(texture(woods_distance, floor_uv).r, texture(woods_distance, head_uv).r) * woods_reach;
        float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
        if (valley > 0.2 + 0.45 * grain) discard;
    }

    // From inside the crater, keep the floor and distant rim, opening rock in front of the player and deposits.
    if (volcano_crater_cutaway && !IN_SHADOW_PASS && v_vertex.y > volcano_crater.y + 0.85 && cutaway_back.y > 0.05) {
        vec2 back_per_metre = cutaway_back.xz / cutaway_back.y;
        vec2 floor_at = v_vertex.xz - back_per_metre * (v_vertex.y - volcano_crater.y);
        vec2 head_at = floor_at + back_per_metre * 1.55;
        float reach = min(length(floor_at - volcano_crater.xz), length(head_at - volcano_crater.xz));
        float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
        if (reach < 5.4 + 0.7 * grain) discard;
    }

    // The camera sees the carved route and a walking person's head. The low rock beside the steps and its shadows stay.
    if (stair_cutaway_count > 0 && !IN_SHADOW_PASS) {
        vec3 right = INV_VIEW_MATRIX[0].xyz;
        vec3 up = INV_VIEW_MATRIX[1].xyz;
        float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
        for (int i = 0; i < stair_cutaway_count; i++) {
            vec4 stair = stair_cutaways[i];
            vec3 start = vec3(stair.x, stair.z + 0.65, stair.y);
            vec3 span = vec3(cos(stair.w) * stair_cutaway_shape.x, stair_cutaway_shape.y, sin(stair.w) * stair_cutaway_shape.x);
            vec3 offset = v_vertex - start;
            vec2 projected = vec2(dot(offset, right), dot(offset, up));
            vec2 segment = vec2(dot(span, right), dot(span, up));
            float along = clamp(dot(projected, segment) / max(dot(segment, segment), 0.01), 0.0, 1.0);
            vec2 aside = projected - along * segment;
            vec3 relative = offset - along * span;
            if (dot(aside, aside) < 4.2 + grain * 1.3 && dot(relative, cutaway_back) > 0.3 && relative.y > -0.15) discard;
        }
    }

    // Leave the mountain open where the cave's first metres run under it: an arch a little larger than the passage,
    // with a broken edge, as rock breaks.
    if (v_vertex.y > 0.01 && v_vertex.y < 2.2) {
        vec2 offset = v_vertex.xz - cave_mouth.xy;
        float depth = dot(offset, cave_mouth.zw);
        float across = dot(offset, vec2(cave_mouth.w, -cave_mouth.z));
        float broken = 0.09 * sin(v_vertex.y * 9.0 + across * 4.0) + 0.06 * sin(v_vertex.y * 23.0 - across * 11.0 + 1.3);
        float top = 1.95 + 0.14 * sin(across * 7.0 + 0.6) + 0.07 * sin(across * 17.0);
        float span = (1.05 + broken) * sqrt(max(0.0, 1.0 - v_vertex.y * v_vertex.y / (top * top)));
        // It starts just behind the mountain's face all along it, where the cave's own floor, rock and dark stand behind.
        float behind = dot(offset, cave_face);
        float front = 0.12 + 0.05 * sin(across * 6.0 + v_vertex.y * 5.0);
        if (behind > front && depth < 6.5 && abs(across) < span) discard;
    }

    vec2 tunnel_offset = v_vertex.xz - tunnel_axis.xy;
    float tunnel_depth = dot(tunnel_offset, tunnel_axis.zw);
    float tunnel_across = dot(tunnel_offset, vec2(-tunnel_axis.w, tunnel_axis.z));
    if (tunnel_opening(vec3(tunnel_depth, tunnel_across, v_vertex.y), tunnel_size)) discard;

    // Open the mountain above the passage under the overhead camera, while keeping its shadows.
    if (mine_cut_length > 0.0 && !IN_SHADOW_PASS && cutaway_back.y > 0.05) {
        vec2 offset = v_vertex.xz - mine_cut.xy;
        vec2 projected = offset - cutaway_back.xz * (max(0.0, v_vertex.y - 0.25) / cutaway_back.y);
        vec2 delta = offset - projected;
        vec2 inward = mine_cut.zw;
        vec2 side = vec2(inward.y, -inward.x);
        float along = dot(projected, inward);
        float across = dot(projected, side);
        // Track both feet and heads so a camera looking across the passage can still see the crew.
        float at_head = clamp(1.8 / max(v_vertex.y - 0.25, 1.8), 0.0, 1.0);
        float head_along = along + dot(delta, inward) * at_head;
        float head_across = across + dot(delta, side) * at_head;
        float edge = max(max(-1.6 - max(along, head_along), min(along, head_along) - mine_cut_length - 0.75),
            max(min(across, head_across), -max(across, head_across)) - 1.83);
        float broken = 0.12 * sin(dot(offset, vec2(6.5, 9.1))) + 0.07 * sin(v_vertex.y * 22.0 + along * 5.0);
        if (v_vertex.y > 0.015 && edge < broken) discard;
    }

    // Let first-person views see through the mountain skin into the rock shell at each mine mouth.
    for (int mine = 0; mine < 5; mine++) {
        vec2 offset = v_vertex.xz - mines[mine].xy;
        vec2 face = mines[mine].zw;
        float depth = dot(offset, face);
        float throat = clamp((-depth - 2.28) / 1.25, 0.0, 1.0);
        if (v_vertex.y < mix(1.78, 2.25, throat) && abs(dot(offset, vec2(face.y, -face.x))) < mix(0.74, 1.43, throat)
            && depth > -7.0 && depth < -2.22) discard;
    }
    // The ground photoscans below lie flat in world x and z, with their height along world up.
    vec3 view = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xzy);
    // Ground under the drawn water is a bed, with the meadow's work skipped where the water covers it whole.
    vec3 bed = texture(beds, (v_vertex.xz - map_corner) / map_span).rgb;
    if (coastal_tide >= 0.0) {
        float wet_at = bed.b * 1.5 - 0.25;
        bed.g = max(bed.g, 1.0 - smoothstep(coastal_tide - 0.04, coastal_tide + 0.04, wet_at));
    }
    float submerged = max(bed.r, bed.g);
    if (submerged < 1.0) {
        // Terrain3D supplies height, clipmap LOD, terrain normals and the grass and rock photoscans blended by slope.
        // The project supplies the colours; the photoscans add only their grain, as brightness around their mean, and
        // their bump.
        const float DETAIL = 0.4;
        // tools/pack_textures.gd scales every photoscan to this mean linear brightness, so any blend of them has it
        // too.
        const float MEAN = 0.14;
        const vec3 LUMA = vec3(0.3, 0.59, 0.11);
        vec3 meadow = texture(grass, v_vertex.xz / 9.0 + vec2(0.5)).rgb;
        // Soft patches of lusher and drier grass; the same noise read transposed keeps the two independent.
        float lush = smoothstep(0.4, 0.65, texture(patches, v_vertex.xz / 216.0).r);
        float dry = smoothstep(0.58, 0.75, texture(patches, v_vertex.zx / 216.0).r);
        meadow = mix(meadow * 1.08, meadow * vec3(0.72, 0.84, 0.68), lush);
        meadow = mix(meadow, vec3(0.32, 0.27, 0.1), dry * 0.45);
        float grain = sin(v_vertex.x * 0.57 + sin(v_vertex.z * 0.31)) * sin(v_vertex.z * 0.63) * 0.5 + 0.5;
        vec3 stone = mix(vec3(0.075, 0.08, 0.065), vec3(0.15, 0.15, 0.13), grain);
        float bare = max(smoothstep(18.0, 35.0, v_vertex.y), 1.0 - smoothstep(0.45, 0.82, w_normal.y));
        vec3 palette = mix(meadow, stone, bare);
        palette = mix(palette, vec3(0.24, 0.25, 0.23), smoothstep(38.0, 53.0, v_vertex.y) * 0.55);
        vec2 crater_offset = v_vertex.xz - volcano_crater.xz;
        vec2 crater = vec2(dot(crater_offset, volcano_crater_out), dot(crater_offset, vec2(volcano_crater_out.y, -volcano_crater_out.x)));
        float scoria = (1.0 - smoothstep(12.0, 20.0, length(crater * vec2(1.0, 0.86)))) * (1.0 - smoothstep(10.0, 17.0, crater.x));
        if (scoria > 0.0) {
            float bands = sin(v_vertex.y * 2.4 + crater.x * 0.4 + crater.y * 0.26 + grain * 2.6) * 0.5 + 0.5;
            float iron = smoothstep(0.47, 0.8, grain) * (0.3 + 0.7 * bands);
            vec3 scoria_color = mix(vec3(0.068, 0.059, 0.064), vec3(0.25, 0.18, 0.112), iron);
            palette = mix(palette, scoria_color * (0.85 + bands * 0.3), scoria);
            bare = max(bare, scoria);
        }
        float detail = dot(ALBEDO, LUMA) / MEAN;
        ALBEDO = palette * mix(1.0, detail, DETAIL);
        // Sparse broad patches of the meadow take the moss photoscan as it is: the patch noise read at a larger scale
        // and an offset, independent of the lusher and drier patches, with edges reaching further out at the
        // photoscan's moss.
        float mossy = texture(patches, v_vertex.xz / 300.0 + vec2(0.13, 0.21)).r;
        // The edge below can lower the patch value by at most 0.04, so below 0.56 the moss weighs nothing.
        if (mossy > 0.56 && bare < 1.0) {
            vec2 moss_uv = scan_parallax(moss_height, v_vertex.xz / moss_tile, view, scan_relief / moss_tile);
            float edge = mossy + (texture(moss_height, moss_uv).r - 0.5) * 0.08;
            float moss = smoothstep(0.6, 0.68, edge) * (1.0 - bare);
            ALBEDO = mix(ALBEDO, texture(moss_albedo, moss_uv).rgb, moss);
            NORMAL_MAP = mix(NORMAL_MAP, texture(moss_normal, moss_uv).rgb, moss);
        }
        // The woods along the mountains take the forest floor photoscan as it is, its edge wandering in broad patches
        // and reaching further out at its litter.
        float woods = texture(woods_distance, (v_vertex.xz - map_corner) / map_span).r * woods_reach;
        if (woods < woods_reach && bare < 1.0) {
            vec2 forest_uv = scan_parallax(forest_height, v_vertex.xz / forest_tile, view, scan_relief / forest_tile);
            float wander = sin(v_vertex.x * 0.31 + v_vertex.z * 0.17) * sin(v_vertex.z * 0.27 - v_vertex.x * 0.13);
            float edge = woods + (0.5 - texture(forest_height, forest_uv).r) * 3.0 + wander * 2.0;
            float litter = (1.0 - smoothstep(woods_band - 2.0, woods_band + 2.0, edge)) * (1.0 - bare);
            ALBEDO = mix(ALBEDO, texture(forest_albedo, forest_uv).rgb, litter);
            NORMAL_MAP = mix(NORMAL_MAP, texture(forest_normal, forest_uv).rgb, litter);
        }
        // Worn building footprints and footpaths worn by walking show the footpath photoscan through the grass.
        float wear = texture(disturbance, v_vertex.xz / 216.0).r;
        wear = max(wear, smoothstep(0.05, 0.6, texture(traffic, v_vertex.xz / 216.0).r)) * (1.0 - bare);
        if (wear > 0.0) {
            vec2 path_uv = scan_parallax(path_height, v_vertex.xz / path_tile, view, scan_relief / path_tile);
            // The path shows first where it stands higher than the grass, so the edge follows the texture.
            float worn = clamp(wear + (texture(path_height, path_uv).r - mat.albedo_height.a) * wear, 0.0, 1.0);
            ALBEDO = mix(ALBEDO, texture(path_albedo, path_uv).rgb, worn);
            NORMAL_MAP = mix(NORMAL_MAP, texture(path_normal, path_uv).rgb, worn);
        }
        wear = max(wear, draw_gravel(v_vertex.xz, view, ALBEDO, NORMAL_MAP));
        // Scenery shrinks away on worn ground, and its shade with it.
        float scenery = texture(shade, v_vertex.xz / 216.0).r;
        vec2 objectShade = texture(contact, v_vertex.xz / 216.0).rg;
        ALBEDO = mix(ALBEDO, vec3(0.2, 0.17, 0.11), objectShade.g * 0.6 * (1.0 - bare));
        ALBEDO *= 1.0 - min(scenery * (1.0 - wear) * 0.6 + objectShade.r * 0.6, 0.65) * (1.0 - bare);
    }
    float approach = tunnel_approach(vec3(tunnel_depth, tunnel_across, v_vertex.y), tunnel_size);
    if (approach > 0.0) {
        ALBEDO = mix(ALBEDO, texture(path_albedo, v_vertex.xz * .5).rgb, approach);
        AO = mix(AO, 1.0, approach);
        NORMAL_MAP = mix(NORMAL_MAP, vec3(.5, .5, 1.0), approach);
        NORMAL = normalize(mix(NORMAL, mat3(VIEW_MATRIX) * vec3(0.0, 1.0, 0.0), approach));
    }
    // The bed takes the shore photoscan as it is, as dark as the shore at its wet waterline: mossy stones in the lake,
    // sand under the sea.
    if (submerged > 0.0) {
        vec3 bed_normal, bed_albedo;
        if (bed.r > bed.g)
            bed_albedo = bed_scan(rocks_albedo, rocks_normal, rocks_height, rocks_tile, rocks_wet, v_vertex.xz, view,
                bed_normal);
        else
            bed_albedo = bed_scan(sand_albedo, sand_normal, sand_height, sand_tile, sand_wet, v_vertex.xz, view,
                bed_normal);
        ALBEDO = mix(ALBEDO, bed_albedo, submerged);
        NORMAL_MAP = mix(NORMAL_MAP, bed_normal, submerged);
    }
    // Matte ground: a low sun turns the photoscans' roughness into a sheen that washes out the meadow.
    ROUGHNESS = 1.0;
    SPECULAR = 0.12;
    NORMAL_MAP_DEPTH = 0.5;
