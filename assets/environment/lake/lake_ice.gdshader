shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://assets/environment/lake/waves.gdshaderinc"
#include "res://assets/environment/lake/fish_schools.gdshaderinc"

uniform sampler2D ice_sites : filter_nearest, repeat_disable;
uniform vec2 mask_offset;
uniform float hole_radius;
uniform vec3 freeze_hours;
uniform vec2 ice_clock;
uniform float crack_seconds;
uniform vec3 struggle;

varying vec2 lake_at;
varying vec2 world_at;

vec2 hash_point(vec2 p) {
	return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453);
}

float drift_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	return mix(mix(hash_point(cell).x, hash_point(cell + vec2(1, 0)).x, f.x),
		mix(hash_point(cell + vec2(0, 1)).x, hash_point(cell + vec2(1)).x, f.x), f.y);
}

// Distance to a seam between neighbouring plates of ice.
float seams(vec2 at) {
	vec2 cell = floor(at);
	vec2 local = fract(at);
	float nearest = 100.0;
	float next = 100.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 offset = vec2(float(x), float(y));
			vec2 ray = offset + 0.18 + hash_point(cell + offset) * 0.64 - local;
			float d = dot(ray, ray);
			next = min(next, max(nearest, d));
			nearest = min(nearest, d);
		}
	}
	return next - nearest;
}

void vertex() {
	lake_at = VERTEX.xz;
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

// Join uneven tips with straight edges. The last tip meets the first across the angle seam.
float teeth(float turn, float count, vec2 seed) {
	float point = turn * count;
	vec2 tips = mod(floor(point) + vec2(0.0, 1.0), count);
	return mix(hash_point(seed + tips.x).x, hash_point(seed + tips.y).x, fract(point)) - 0.5;
}

float direction_turn(vec2 offset) {
	return fract(atan(offset.y, offset.x + 0.00001) / TAU + 0.5);
}

// Follow a split and its shorter fork. Each spoke bends and ends at a different distance.
vec2 cracks(vec2 offset, vec2 site, float load) {
	float radius = length(offset);
	float reach = 0.16 + 1.32 * pow(load, 0.7);
	if (radius >= reach) return vec2(0.0);
	float sector = fract(direction_turn(offset) + hash_point(site).x) * 9.0;
	vec2 seed = hash_point(site + floor(sector) * vec2(5.0, 1.0));
	float across = (fract(sector) - 0.5) * (TAU / 9.0) * radius;
	float bend = 0.14 * teeth(radius * 0.5, 11.0, seed) + 0.042 * teeth(radius * 0.5, 32.0, seed.yx);
	float split = across - (seed.x - 0.5) * 0.36 * radius - bend * smoothstep(0.0, 0.45, radius);
	float branch = max(0.0, radius - 0.32 - 0.45 * seed.y);
	float fork = split + sign(seed.x - 0.5) * branch * (0.52 + teeth(radius, 7.0, seed) * 0.55);
	float line = min(abs(split), abs(fork) * 1.85 + max(0.0, branch - 0.28 - seed.y * 0.13));
	float tip = reach * (0.58 + 0.42 * seed.y);
	float growth = 1.0 - smoothstep(tip - 0.12, tip, radius);
	float width = mix(1.0, 0.28, min(radius / tip, 1.0));
	return (1.0 - smoothstep(vec2(0.006, 0.018), vec2(0.017, 0.040), vec2(line / width))) * growth;
}

// The longest splits reach into adjacent tiles. Keep them visible around the hole as the rim breaks.
vec2 fractures(vec2 site, vec2 offset) {
	vec2 result = vec2(0.0);
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 step_at = vec2(float(x), float(y));
			vec4 data = texelFetch(ice_sites, ivec2(site + step_at), 0);
			float time = data.g + (data.b > 0.0 ? ice_clock.y - data.b : 0.0);
			if (data.a > 0.0) time = crack_seconds;
			if (time <= 0.0) continue;
			float fade = data.a > 0.0 ? smoothstep(struggle.y, struggle.z, ice_clock.y - data.a) : 0.0;
			result = max(result, cracks(offset - step_at, site + step_at, min(time / crack_seconds, 1.0)) * (1.0 - fade));
		}
	}
	return result;
}

void fragment() {
	vec2 mask_at = lake_at + mask_offset;
	vec2 site = floor(mask_at + 0.5);
	vec4 patch_data = texelFetch(ice_sites, ivec2(site), 0);
	vec2 offset = mask_at - site;
	float radius = length(offset);
	float age = ice_clock.x - (1.0 - UV.y) * freeze_hours.x;
	if (abs(age) < 1.8) {
		float turn = direction_turn(lake_at);
		float points = teeth(turn, 93.0, vec2(13.0)) + 0.52 * teeth(turn, 237.0, vec2(7.0));
		age += points * smoothstep(0.0, 0.16, UV.y) * smoothstep(0.0, 0.04, 1.0 - UV.y) * (1.0 - smoothstep(0.0, 1.8, abs(age)));
	}
	float opening = 0.0;
	float rim = 0.0;
	float wall = 0.0;
	if (patch_data.r != 0.0) {
		float elapsed = ice_clock.x - patch_data.r;
		float turn = direction_turn(offset);
		float chipped = hole_radius + 0.11 * teeth(turn, 13.0, site) + 0.05 * teeth(turn, 32.0, site + vec2(3.0, 0.0));
		float frozen = patch_data.r < 0.0 ? 0.0 : clamp(elapsed / freeze_hours.y, 0.0, 1.0);
		// New ice grows in uneven points from the broken edge. All of them meet at the center.
		float front = chipped - 0.29 * frozen * teeth(turn, 23.0, site.yx + vec2(0.0, 2.0));
		opening = front * (1.0 - frozen);
		if (radius < chipped && patch_data.r > 0.0) {
			age = (radius - opening) / chipped * freeze_hours.y + max(0.0, elapsed - freeze_hours.y);
		}
		float fall = ice_clock.y - patch_data.a;
		float shard = 0.0;
		if (patch_data.a > 0.0 && fall < struggle.z) {
			// A different set of wedges snaps off at each slip. Loose pieces sink into the water.
			float sector = mod(turn * 14.0 + 0.21 * teeth(turn, 10.0, site), 14.0);
			vec2 piece = hash_point(site + floor(sector));
			float slip = (piece.x < 0.5 ? struggle.x : struggle.y) + piece.y * 0.10;
			float broken = smoothstep(slip, slip + 0.09, fall);
			float gap = (0.07 + 0.11 * piece.y) * (1.0 - 0.48 * abs(fract(sector) - 0.5));
			float width = gap * (1.0 - smoothstep(slip, slip + 0.55, fall));
			float side = abs(fract(sector) - 0.5);
			if (side < 0.44 && abs(opening - gap * 0.64 - radius) < width * (0.47 - 0.52 * side))
				shard = broken * width / gap;
			opening -= gap * (1.0 - broken);
		}
		if (opening > 0.0) {
			rim = 1.0 - smoothstep(0.0, 0.065, abs(radius - opening));
			if (radius < opening) {
				// Intersect the view ray with the inner wall down to the waterline.
				vec3 eye = (INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz;
				float depth = mix(0.018, 0.09, clamp(age / freeze_hours.z, 0.0, 1.0));
				if (length(offset - eye.xz * depth / max(eye.y, 0.1)) < opening) {
					if (shard <= 0.0) discard;
					rim = shard;
				}
				wall = 1.0 - shard;
				age = max(0.0, age);
			}
		}
	}
	if (age < 0.0) discard;
	float thickness = clamp(age / freeze_hours.z, 0.0, 1.0);
	vec2 streak_at = vec2(lake_at.x + lake_at.y * 0.6, lake_at.y - lake_at.x * 0.6);
	float drift = drift_noise(streak_at * vec2(0.11, 0.26)) * 0.66 + drift_noise(streak_at * 0.63) * 0.25;
	float grain = hash_point(floor(lake_at * 38.0)).x;
	float frost = max(smoothstep(0.35, 0.73, drift + grain * 0.09) * 0.65, smoothstep(0.83, 1.0, UV.y) * (0.54 + drift * 0.42));
	frost *= 0.18 + 0.82 * thickness;
	float edge = 1.0 - smoothstep(0.0, 0.45 + drift * 0.33, age);
	float seam = 1.0 - smoothstep(0.007, 0.030, seams(lake_at * 0.48));
	vec3 base = mix(vec3(0.08, 0.32, 0.41), vec3(0.27, 0.45, 0.53), thickness);
	vec3 ice = mix(base, vec3(0.69, 0.78, 0.81), frost);
	vec3 color = mix(ice + grain * 0.037, vec3(0.72, 0.89, 0.94), max(seam * 0.44, max(rim * 0.84, edge * 0.67)));
	color = mix(color, vec3(0.065, 0.25, 0.31) + rim * 0.18, wall);
	float opacity = mix(0.36, 0.88, thickness) + frost * 0.18;
	vec2 fissure = fractures(site, offset);
	color = mix(mix(color, vec3(0.96), fissure.y), vec3(0.012, 0.056, 0.073), fissure.x);
	opacity = max(opacity, fissure.y);
	ALBEDO = color * (1.0 - fish_school_shadow(world_at, now()) * mix(0.78, 0.32, frost));
	ALPHA = min(1.0, max(opacity, max(edge, max(wall, rim))));
	ROUGHNESS = mix(0.25, 0.68, max(frost, rim));
	SPECULAR = 0.34;
}
