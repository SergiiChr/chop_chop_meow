shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://assets/environment/lake/waves.gdshaderinc"
#include "res://assets/environment/lake/fish_schools.gdshaderinc"

uniform sampler2D open_holes : filter_nearest, repeat_disable;
uniform vec2 mask_offset;
uniform float hole_radius;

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

void fragment() {
	float rim = 0.0;
	vec2 mask_at = lake_at + mask_offset;
	vec2 site = floor(mask_at + 0.5);
	if (texelFetch(open_holes, ivec2(site), 0).r > 0.5) {
		float distance_to_hole = length(mask_at - site);
		if (distance_to_hole < hole_radius) {
			discard;
		}
		rim = 1.0 - smoothstep(hole_radius, hole_radius * 1.18, distance_to_hole);
	}
	vec2 streak_at = vec2(lake_at.x + lake_at.y * 0.6, lake_at.y - lake_at.x * 0.6);
	float drift = drift_noise(streak_at * vec2(0.11, 0.26)) * 0.66 + drift_noise(streak_at * 0.63) * 0.25;
	float grain = hash_point(floor(lake_at * 38.0)).x;
	float frost = max(smoothstep(0.35, 0.73, drift + grain * 0.09) * 0.65, smoothstep(0.83, 1.0, UV.y) * (0.54 + drift * 0.42));
	float seam = 1.0 - smoothstep(0.007, 0.030, seams(lake_at * 0.48));
	vec3 ice = mix(vec3(0.27, 0.45, 0.53), vec3(0.69, 0.78, 0.81), frost);
	vec3 color = mix(ice + grain * 0.037, vec3(0.67, 0.81, 0.85), seam * 0.53 + rim * 0.43);
	ALBEDO = color * (1.0 - fish_school_shadow(world_at, now()) * mix(0.78, 0.32, frost));
	ROUGHNESS = mix(0.25, 0.68, max(frost, rim));
	SPECULAR = 0.34;
}
