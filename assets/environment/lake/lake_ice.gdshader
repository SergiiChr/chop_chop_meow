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

// Jagged spokes extend across the patch in stages. A pale edge catches the light beside the dark fissure.
vec2 cracks(vec2 offset, float radius, float load) {
	float angle = atan(offset.y, offset.x + 0.00001);
	float bend = (drift_noise(offset * 15.0) - 0.5) * 0.78;
	float spokes = abs(sin(angle * 4.0 + bend + 0.34 * sin(angle * 3.0))) * radius;
	float split = abs(sin(angle * 7.0 - bend)) * radius;
	float line = min(spokes, split + (1.0 - smoothstep(0.4, 0.8, load)) * 0.2);
	float reach = (0.14 + load * 0.35) * (0.91 + 0.09 * sin(angle * 9.0));
	float growth = 1.0 - smoothstep(reach - 0.05, reach, radius);
	return (1.0 - smoothstep(vec2(0.018, 0.043), vec2(0.035, 0.078), vec2(line))) * growth;
}

void fragment() {
	vec2 mask_at = lake_at + mask_offset;
	vec2 site = floor(mask_at + 0.5);
	vec4 patch_data = texelFetch(ice_sites, ivec2(site), 0);
	vec2 offset = mask_at - site;
	float radius = length(offset);
	float age = ice_clock.x - (1.0 - UV.y) * freeze_hours.x;
	float opening = 0.0;
	float rim = 0.0;
	float wall = 0.0;
	if (patch_data.r != 0.0) {
		float elapsed = ice_clock.x - patch_data.r;
		opening = hole_radius * (patch_data.r < 0.0 ? 1.0 : clamp(1.0 - elapsed / freeze_hours.y, 0.0, 1.0));
		if (radius < hole_radius && patch_data.r > 0.0) {
			age = elapsed - (1.0 - radius / hole_radius) * freeze_hours.y;
		}
		// The lip breaks in two more places as the player's weight comes down on their hands.
		float fall = ice_clock.y - patch_data.a;
		if (patch_data.a > 0.0 && fall < struggle.z) {
			float piece = drift_noise(offset * 24.0);
			float first = 1.0 - smoothstep(struggle.x, struggle.x + 0.12, fall);
			float second = 1.0 - smoothstep(struggle.y, struggle.y + 0.12, fall);
			opening -= (0.04 + 0.04 * piece) * (first + second);
		}
		if (opening > 0.0) {
			rim = 1.0 - smoothstep(0.0, 0.065, abs(radius - opening));
			if (radius < opening) {
				// Intersect the view ray with the inner wall down to the waterline.
				vec3 eye = (INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz;
				float depth = mix(0.018, 0.09, clamp(age / freeze_hours.z, 0.0, 1.0));
				if (length(offset - eye.xz * depth / max(eye.y, 0.1)) < opening) discard;
				wall = 1.0;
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
	if (patch_data.g > 0.0 || patch_data.b > 0.0) {
		float time = patch_data.g + (patch_data.b > 0.0 ? ice_clock.y - patch_data.b : 0.0);
		vec2 fissure = cracks(offset, radius, clamp(time / crack_seconds, 0.0, 1.0));
		color = mix(mix(color, vec3(0.96), fissure.y), vec3(0.012, 0.056, 0.073), fissure.x);
		opacity = max(opacity, fissure.y);
	}
	ALBEDO = color * (1.0 - fish_school_shadow(world_at, now()) * mix(0.78, 0.32, frost));
	ALPHA = min(1.0, max(opacity, max(edge, max(wall, rim))));
	ROUGHNESS = mix(0.25, 0.68, max(frost, rim));
	SPECULAR = 0.34;
}
