/*
Realistic Water Shader for Godot 3.4
Modified to work with Godot 3.4 with thanks to jmarceno.
Copyright (c) 2019 UnionBytes, Achim Menzel (alias AiYori)
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
-- UnionBytes
-- YouTube: www.youtube.com/user/UnionBytes
*/

// Ported to Godot 4 for the lake and the sea. Changes from the original:
// - The depth and the ground's position under the water come from the inverse projection, which works for the game's
//   orthographic camera and the intro film's perspective one, with Godot 4's reversed depth.
// - The refraction bends by how far the ripples tilt the surface, on screen: the original's bend by the normal's own
//   x and y, in the mesh's space where y is up, shifted all of it up the screen and drew the shore into the water.
// - The refraction shrinks with the view's distance, or in orthographic view with half its height.
// - Refraction does not pick up things standing in front of the water.
// - The caustics lie in world x and z, at the original's 300 tiles per 1024 units.
// - The foam drops a test that always passed.
// - The coast's waterline wanders and cuts the mesh along it.
// - The sampler scale is the demo material's; LakeAppearance gives each body of water its colours, waves and how much
//   foam it has.
// - The waves live in waves.gdshaderinc, which the lily pads share, and review_time can hold them at one moment.
// - The water moves by the game's own clock rather than TIME, so it stands still while the game is paused.
// - The caustic pictures blend one into the next instead of snapping.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx, blend_mix;
// Each finished boat marks the opening inside its gunwales before the water draws.
stencil_mode read, compare_not_equal, 1;

#include "res://assets/environment/lake/waves.gdshaderinc"
#include "res://assets/environment/lake/fish_schools.gdshaderinc"

uniform vec2 sampler_scale = vec2(0.2, 0.2); // Scale for the sampler
// Direction and speed for the sampler offset; whole tiles every WaterLoop seconds, so the water clock comes round unseen.
uniform vec2 sampler_direction = vec2(0.05, 0.04);

uniform sampler2D uv_sampler : filter_linear_mipmap_anisotropic, repeat_enable; // UV motion sampler for shifting the normalmap
uniform vec2 uv_sampler_scale = vec2(0.25, 0.25); // UV sampler scale
uniform float uv_sampler_strength = 0.04; // UV shifting strength

uniform sampler2D normalmap_a_sampler : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable; // Normalmap sampler A
uniform sampler2D normalmap_b_sampler : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable; // Normalmap sampler B

uniform sampler2D foam_sampler : hint_default_black, filter_linear_mipmap, repeat_enable; // Foam sampler
// How much of the foam lies over the shallow water, from none at zero to all of it at one.
uniform float foam = 1.0;

uniform float refraction = 0.075; // Refraction of the water

uniform vec4 color_deep : source_color; // Color for deep places in the water, medium to dark blue
uniform vec4 color_shallow : source_color; // Color for lower places in the water, bright blue - green
uniform float beers_law = 2.0; // Beers law value, regulates the blending size to the deep water level
uniform float depth_offset = -0.75; // Offset for the blending

uniform sampler2DArray caustic_sampler : hint_default_black, filter_linear_mipmap, repeat_enable; // Caustic sampler, (Texture array with 16 Textures for the animation)

uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;

// Units over which the coast's waterline wanders in broad lobes and small bites; the water is cut away inland of it,
// showing the sand, along its UV.y, the distance out from its line, which starts half of this inland.
// Zero for the lake, which keeps its whole surface.
uniform float shore_wander;
// The coast mesh carries its high-tide waterline in UV.x, in world units inland from its original line.
uniform float coastal_tide;
uniform float low_tide_shift;
// The three values are the start of the swell, where it reaches full height, and its highest multiplier.
uniform vec2 seaward;
uniform vec3 offshore_swell;
// Direction in xy, height in z and length in w, for the two swells and the shorter chop across them.
uniform vec4 swell_wave;
uniform vec4 cross_swell_wave;
uniform vec4 chop_wave;
uniform float crest_sharpness;
global uniform vec3 offshore_wave_phases;

// The cast rim's contact segments, each with two world positions and their ages in seconds.
uniform vec4 net_ripples[24];
uniform vec2 net_ripple_ages[24];
uniform int net_ripple_count;
uniform vec4 net_ripple_bounds;

varying vec2 surface_uv; // Where the surface's maps are read, from its world position
varying vec2 rest_position; // World x and z of the surface where the waves leave it, which the coast's cut follows
varying float offshore_crest;

// Surface slopes in xy, the height of the wave in z, and the sine of its phase in w.
vec4 offshore_wave(vec2 at, vec4 parameter, float phase, float sharpness) {
	float k = TAU / parameter.w;
	vec2 direction = normalize(parameter.xy);
	float turn = review_time >= 0.0 ? sqrt(9.8 * k) * wave_speed * review_time : phase;
	float angle = k * dot(direction, at) - turn;
	float crest = sin(angle);
	float height = (crest + sharpness * (crest * crest - 0.5)) * parameter.z;
	float slope = k * cos(angle) * (1.0 + 2.0 * sharpness * crest) * parameter.z;
	return vec4(direction * slope, height, crest);
}

// Where the ground seen at a screen point is, in view space.
vec3 ground_at(vec2 screen, mat4 inverse_projection) {
	vec4 ground = inverse_projection * vec4(screen * 2.0 - 1.0, texture(depth_texture, screen).r, 1.0);
	return ground.xyz / ground.w;
}

// The disturbance spreads from the strands of the weighted rim as they slap down.
vec3 net_entry(vec2 at, float pattern) {
	if (net_ripple_count == 0 || any(lessThan(at, net_ripple_bounds.xy)) || any(greaterThan(at, net_ripple_bounds.zw))) return vec3(0.0);
	vec3 response = vec3(0.0);
	float churn = pattern + 0.19 * sin(dot(at, vec2(28.3, 33.8))) + 0.13 * sin(dot(at, vec2(-46.2, 25.4)));
	for (int i = 0; i < net_ripple_count; i++) {
		vec4 path = net_ripples[i];
		vec2 along = path.zw - path.xy;
		float share = clamp(dot(at - path.xy, along) / max(dot(along, along), 0.001), 0.0, 1.0);
		vec2 offset = at - (path.xy + along * share);
		vec2 ages = net_ripple_ages[i];
		float age = mix(ages.x, ages.y, share);
		float reach = 0.025 + age * (0.7 + 0.12 * pattern);
		float distance_sq = dot(offset, offset);
		if (distance_sq > (reach + 0.10) * (reach + 0.10)) continue;
		float distance_to_rim = sqrt(distance_sq);
		float crest = distance_to_rim - reach + 0.047 * (churn - 0.5);
		float edge = 1.0 - smoothstep(0.015, 0.068, abs(crest));
		float life = 1.0 - smoothstep(0.09, 0.72, age);
		float bubbles = 1.0 - smoothstep(0.024, 0.13, distance_to_rim);
		bubbles *= 1.0 - smoothstep(0.025, 0.35, age);
		float fragments = smoothstep(0.33, 0.82, churn);
		response.xy += (offset / max(distance_to_rim, 0.02)) * sin(40.0 * crest) * edge * life * 0.18;
		response.z = max(response.z, life * fragments * max(0.56 * bubbles, 0.36 * edge));
	}
	return response;
}

void vertex() {
	vec4 vertex = vec4(VERTEX, 1.0);
	rest_position = (MODEL_MATRIX * vertex).xz;

	vec3 tang = vec3(0.0, 0.0, 0.0);
	vec3 bin = vec3(0.0, 0.0, 0.0);
	vec4 shift = waves(rest_position, tang, bin);
	offshore_crest = 0.0;
	if (offshore_swell.z > 1.0) {
		float swell = smoothstep(offshore_swell.x, offshore_swell.y, dot(rest_position, seaward));
		float height_scale = mix(1.0, offshore_swell.z, swell);
		shift.y *= height_scale;
		tang.y *= height_scale;
		bin.y *= height_scale;
		if (swell > 0.0) {
			vec4 ridge = offshore_wave(rest_position, swell_wave, offshore_wave_phases.x, crest_sharpness);
			vec4 crossing = offshore_wave(rest_position, cross_swell_wave, offshore_wave_phases.y, crest_sharpness * 0.5);
			vec4 chop = offshore_wave(rest_position, chop_wave, offshore_wave_phases.z, 0.0);
			vec3 surface = ridge.xyz + crossing.xyz + chop.xyz;
			shift.y += surface.z * swell;
			tang.y += surface.x * tang.x * swell;
			bin.y += surface.y * bin.z * swell;
			// The crests foam in patches where the other waves steepen them.
			float ridge_break = smoothstep(0.92, 0.985, ridge.w) * smoothstep(0.06, 0.65, crossing.w + chop.w * 0.3);
			float crossing_break = smoothstep(0.90, 0.99, crossing.w) * smoothstep(0.18, 0.85, ridge.w + chop.w * 0.3);
			offshore_crest = swell * max(ridge_break, crossing_break * 0.7);
		}
	}
	vertex += shift;

	TANGENT = tang;
	BINORMAL = bin;
	NORMAL = normalize(cross(bin, tang));

	surface_uv = (MODEL_MATRIX * vertex).xz * sampler_scale;

	VERTEX = vertex.xyz;
}

void fragment() {
	vec2 at = rest_position;
	float lobes = sin(at.x * 0.83 + at.y * 0.37) * sin(at.y * 0.61 - at.x * 0.29);
	float bites = sin(at.x * 2.7 + at.y * 1.9) * sin(at.y * 3.1 - at.x * 2.3);
	float shore = mix(low_tide_shift, UV.x, coastal_tide);
	if (UV.y + shore < (lobes * 0.7 + bites * 0.3) * shore_wander * 0.5) discard;
	float time = now();

	// Calculation of the UV with the UV motion sampler
	vec2 uv_offset = sampler_direction * time;
	vec2 uv_sampler_uv = surface_uv * uv_sampler_scale + uv_offset;
	vec2 uv_sampler_uv_offset = uv_sampler_strength * texture(uv_sampler, uv_sampler_uv).rg * 2.0 - 1.0;
	vec2 uv = surface_uv + uv_sampler_uv_offset;

	// Normalmap:
	vec3 normalmap = texture(normalmap_a_sampler, uv - uv_offset * 2.0).rgb * 0.75; // 75 % sampler A
	normalmap += texture(normalmap_b_sampler, uv + uv_offset).rgb * 0.25; // 25 % sampler B
	float foam_pattern = texture(foam_sampler, (uv * 4.0) - uv_offset).r;
	vec3 rim_contact = net_entry(surface_uv / sampler_scale, foam_pattern);

	// Refraction UV:
	bool orthogonal = PROJECTION_MATRIX[3][3] == 1.0;
	float view_span = orthogonal ? 1.0 / PROJECTION_MATRIX[1][1] : -VERTEX.z;
	vec3 ref_normalmap = normalmap * 2.0 - 1.0;
	ref_normalmap = normalize(TANGENT * ref_normalmap.x + BINORMAL * ref_normalmap.y + NORMAL * ref_normalmap.z);
	ref_normalmap += (VIEW_MATRIX * vec4(rim_contact.x, 0.0, rim_contact.y, 0.0)).xyz;
	vec2 ref_uv = SCREEN_UV + ((ref_normalmap - NORMAL).xy * refraction) / view_span;

	// Where the ground under the water is; a bent read landing on something in front of the water reads straight
	// through instead.
	vec3 ground = ground_at(ref_uv, INV_PROJECTION_MATRIX);
	if (ground.z > VERTEX.z) {
		ref_uv = SCREEN_UV;
		ground = ground_at(ref_uv, INV_PROJECTION_MATRIX);
	}
	// How much water the view passes through to reach the ground.
	float thickness = VERTEX.z - ground.z;

	float depth_blend = exp((thickness + depth_offset) * -beers_law);
	depth_blend = clamp(1.0 - depth_blend, 0.0, 1.0);
	float depth_blend_pow = clamp(pow(depth_blend, 2.5), 0.0, 1.0);

	// Ground color:
	vec3 screen_color = textureLod(screen_texture, ref_uv, depth_blend_pow * 2.5).rgb;

	vec3 dye_color = mix(color_shallow.rgb, color_deep.rgb, depth_blend_pow);
	vec3 color = mix(screen_color * dye_color, dye_color * 0.25, depth_blend_pow * 0.5);

	// Caustic projection onto the ground under the water
	vec2 ground_world = (INV_VIEW_MATRIX * vec4(ground, 1.0)).xz;
	// The 16 caustic pictures follow one another 14 times a second, each blending into the next.
	float caustic_frame = mod(time * 14.0, 16.0);
	vec2 caustic_uv = ground_world * 300.0 / 1024.0;
	vec4 caustic_color = mix(texture(caustic_sampler, vec3(caustic_uv, floor(caustic_frame))),
		texture(caustic_sampler, vec3(caustic_uv, mod(floor(caustic_frame) + 1.0, 16.0))), fract(caustic_frame));

	color *= 1.0 + pow(caustic_color.r, 1.50) * (1.0 - depth_blend) * 6.0;

	color *= 1.0 - fish_school_shadow(at, time);

	// Foam:
	float foam_noise = clamp(pow(foam_pattern, 10.0) * 40.0, 0.0, 0.2);
	float foam_mix = clamp(pow((1.0 - thickness + foam_noise), 8.0) * foam_noise * 0.4, 0.0, 1.0) * foam;
	foam_mix = max(foam_mix, offshore_crest * smoothstep(0.38, 0.70, foam_pattern) * 0.32);
	color = mix(color, vec3(1.0), max(foam_mix, rim_contact.z));

	ALBEDO = color;
	METALLIC = 0.1;
	ROUGHNESS = 0.2;
	SPECULAR = 0.2 + depth_blend_pow * 0.4;
	NORMAL_MAP = normalmap;
	NORMAL_MAP_DEPTH = 1.25;
}
