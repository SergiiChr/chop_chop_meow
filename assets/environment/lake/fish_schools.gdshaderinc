// Each school comes from the same patch of water used to decide whether a cast can get a bite.
uniform vec4 fish_schools[4]; // World x and z, radius in metres, spare
uniform vec4 fish_school_departures[4]; // Where each school scattered, and when. A negative time means it is settled.
uniform int fish_school_count;
uniform vec4 fish_school_bounds; // Minimum world x and z, then maximum world x and z
uniform float fish_school_time;
uniform float fish_school_scatter_seconds;

float fish_shadow(vec2 at, float tail_beat) {
	float body = length(at / vec2(0.16, 0.061));
	float fold = clamp((-at.x - 0.1) / 0.15, 0.0, 1.0);
	float tail_width = mix(0.014, 0.061, fold);
	float tail = abs(at.y - sin(tail_beat) * fold * 0.031);
	float fin = (1.0 - smoothstep(tail_width * 0.60, tail_width, tail))
		* smoothstep(-0.26, -0.23, at.x) * (1.0 - smoothstep(-0.12, -0.09, at.x));
	return max(1.0 - smoothstep(0.50, 1.0, body), fin * 0.72);
}

float fish_school_shadow(vec2 at, float seconds) {
	if (fish_school_count == 0 || any(lessThan(at, fish_school_bounds.xy)) || any(greaterThan(at, fish_school_bounds.zw))) return 0.0;

	float shadow = 0.0;
	for (int i = 0; i < fish_school_count; i++) {
		vec4 school = fish_schools[i];
		vec3 departure = fish_school_departures[i].xyz;
		vec2 center = school.xy;
		float spread = 0.0;
		bool leaving = false;
		if (departure.z >= 0.0) {
			float progress = clamp((fish_school_time - departure.z) / fish_school_scatter_seconds, 0.0, 1.0);
			leaving = progress < 0.5;
			center = leaving ? departure.xy : school.xy;
			spread = sin(PI * progress);
		}
		// The fish fan out and disappear, then converge from different directions at their new spot.
		float visibility = 1.0 - smoothstep(0.48, 0.92, spread);
		float extent = 1.0 + 0.55 * spread;
		vec2 point = (at - center) / school.z;
		float distance_squared = dot(point, point);
		if (distance_squared >= extent * extent || visibility == 0.0) continue;

		// The shadows turn together, with fish at different distances from the centre and slightly different sizes.
		float shade = 0.09 * (1.0 - spread) * (1.0 - smoothstep(0.30, 1.0, distance_squared));
		for (int j = 0; j < 6; j++) {
			float fish = float(j);
			float angle = TAU * seconds / 10.0 + fish * TAU / 6.0 + float(i) * 1.8;
			vec2 outward = vec2(cos(angle), sin(angle));
			vec2 tangent = vec2(-outward.y, outward.x);
			vec2 radial = leaving ? outward : -outward;
			vec2 forward = normalize(mix(tangent, radial, smoothstep(0.0, 0.32, spread)));
			vec2 flank = vec2(forward.y, -forward.x);
			float orbit = 0.27 + 0.34 * fract(fish * 0.618) + spread * mix(0.29, 0.60, fract(fish * 0.414));
			vec2 relative = point - orbit * outward;
			if (dot(relative, relative) > 0.095) continue;
			vec2 local = vec2(dot(relative, forward), dot(relative, flank)) / (1.0 - 0.18 * fract(fish * 0.414));
			shade = max(shade, 0.70 * fish_shadow(local, seconds * TAU * 2.0 + fish));
		}
		shadow = max(shadow, shade * visibility);
	}
	return shadow;
}
