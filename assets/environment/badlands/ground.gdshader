shader_type spatial;

#include "res://assets/environment/badlands/foreground.gdshaderinc"
#include "res://assets/environment/tunnel/mountain_opening.gdshaderinc"

uniform sampler2D grain : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grass_ground : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D soil_ground : source_color, repeat_enable, filter_linear_mipmap_anisotropic;

uniform vec3 viewer;
uniform vec3 camera_back;
uniform bool clear_foreground = false;
uniform vec4 tunnel_axis;
uniform vec2 tunnel_size;

varying vec3 at;
varying vec3 facing;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	// Cut foreground rock round the player's body, but leave the ground under their feet.
	if (clear_foreground && COLOR.r > 0.25 && in_front_of_walker(at, viewer, camera_back, FRAGCOORD.xy)) discard;

	vec2 offset = at.xz - tunnel_axis.xy;
	float depth = -dot(offset, tunnel_axis.zw);
	float across = dot(offset, vec2(-tunnel_axis.w, tunnel_axis.z));
	if (tunnel_opening(vec3(depth, across, at.y), tunnel_size)) discard;
	vec3 along = abs(normalize(facing));
	along *= along;
	along /= max(dot(along, vec3(1.0)), 0.001);
	vec3 rock = along.x * texture(grain, at.zy / 3.8).rgb
		+ along.y * texture(grain, at.xz / 3.8).rgb
		+ along.z * texture(grain, at.xy / 3.8).rgb;
	float grains = dot(rock, vec3(0.3333));
	float cover = smoothstep(0.20, 0.75, COLOR.b + (grains - 0.45) * 0.30);
	vec3 soil = texture(soil_ground, at.xz / 2.0).rgb;
	float soil_light = dot(soil, vec3(0.299, 0.587, 0.114));
	vec3 dirt = mix(soil, vec3(soil_light) * vec3(1.08, 1.05, 0.86), 0.82);
	vec3 grass = texture(grass_ground, at.xz / 2.5).rgb * vec3(0.94, 0.97, 0.82);
	vec3 earth = mix(dirt, grass, cover);
	// The water keeps its banks damp and dark, and the bed under it darker still.
	earth = mix(earth, dirt * vec3(0.62, 0.60, 0.55), COLOR.g * 0.85);
	float drift = sin(at.x * 0.073 + at.z * 0.049) * 0.8 + (grains - 0.5) * 1.3;
	float strata = sin(at.y * 0.85 + drift) * 0.035;
	vec3 stratum = rock * (0.95 + strata) * vec3(0.97, 0.98, 0.92);
	float cliff = max(COLOR.r, (1.0 - along.y) * 0.78);
	ALBEDO = mix(earth, stratum, clamp(cliff, 0.0, 1.0));
	float approach = tunnel_approach(vec3(depth, across, at.y), tunnel_size);
	if (approach > 0.0) {
		ALBEDO = mix(ALBEDO, soil, approach);
		NORMAL = normalize(mix(NORMAL, mat3(VIEW_MATRIX) * vec3(0.0, 1.0, 0.0), approach));
	}
	ROUGHNESS = mix(0.95, 0.76, cliff);
	SPECULAR = 0.17;
}
