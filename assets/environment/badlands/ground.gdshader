shader_type spatial;

uniform sampler2D grain : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grass_ground : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D soil_ground : source_color, repeat_enable, filter_linear_mipmap_anisotropic;

uniform vec3 viewer;
uniform vec3 camera_back;
uniform bool clear_foreground = false;
uniform vec4 tunnel_axis;
uniform float tunnel_width;
uniform vec2 tunnel_cut_span;
#include "res://assets/environment/tunnel/cutaway.gdshaderinc"

varying vec3 at;
varying vec3 facing;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	// Cut foreground rock round the player's body, but leave the ground under their feet.
	if (clear_foreground && COLOR.r > 0.25 && at.y > viewer.y - 0.25) {
		vec3 offset = at - viewer;
		float along = dot(offset, camera_back);
		vec3 aside = offset - along * camera_back;
		float dither = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
		if (along > 0.35 && dot(aside, aside) < 3.6 + 0.3 * dither) discard;
	}

	if (tunnel_width > 0.0 && at.y > 0.12 && tunnel_cut_span.y <= tunnel_cut_span.x) {
		vec2 offset = at.xz - tunnel_axis.xy;
		float distance = dot(offset, tunnel_axis.zw);
		float side = dot(offset, vec2(-tunnel_axis.w, tunnel_axis.z));
		bool wide = tunnel_width > 1.5;
		float spring = wide ? 1.46 : 1.16;
		float height = wide ? 3.45 : 2.32;
		float arc = max(0.0, (at.y - spring) / (height - spring));
		float half_open = tunnel_width * sqrt(max(0.0, 1.0 - arc * arc));
		if (distance > -8.0 && distance < 1.8 && abs(side) < half_open) discard;
	}
	if (!IN_SHADOW_PASS && tunnel_roof_cut(at, tunnel_axis, tunnel_cut_span, INV_VIEW_MATRIX[2].xyz)) discard;
	vec3 along = abs(normalize(facing));
	along *= along;
	along /= max(dot(along, vec3(1.0)), 0.001);
	vec3 rock = along.x * texture(grain, at.zy / 3.8).rgb
		+ along.y * texture(grain, at.xz / 3.8).rgb
		+ along.z * texture(grain, at.xy / 3.8).rgb;
	float grains = dot(rock, vec3(0.3333));
	float cover = smoothstep(0.20, 0.75, COLOR.b + (grains - 0.45) * 0.30);
	vec3 dirt = texture(soil_ground, at.xz / 2.0).rgb;
	float soil_light = dot(dirt, vec3(0.299, 0.587, 0.114));
	dirt = mix(dirt, vec3(soil_light) * vec3(1.08, 1.05, 0.86), 0.82);
	vec3 grass = texture(grass_ground, at.xz / 2.5).rgb * vec3(0.94, 0.97, 0.82);
	vec3 earth = mix(dirt, grass, cover);
	// The water keeps its banks damp and dark, and the bed under it darker still.
	earth = mix(earth, dirt * vec3(0.62, 0.60, 0.55), COLOR.g * 0.85);
	float drift = sin(at.x * 0.073 + at.z * 0.049) * 0.8 + (grains - 0.5) * 1.3;
	float strata = sin(at.y * 0.85 + drift) * 0.035;
	vec3 stratum = rock * (0.95 + strata) * vec3(0.97, 0.98, 0.92);
	float cliff = max(COLOR.r, (1.0 - along.y) * 0.78);
	ALBEDO = mix(earth, stratum, clamp(cliff, 0.0, 1.0));
	ROUGHNESS = mix(0.95, 0.76, cliff);
	SPECULAR = 0.17;
}
