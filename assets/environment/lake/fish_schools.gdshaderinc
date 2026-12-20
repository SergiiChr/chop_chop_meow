// Each school comes from the same patch of water used to decide whether a cast can get a bite.
uniform vec4 fish_schools[4]; // Regrouping point in world x and z, radius in metres, seconds spent swimming there
uniform vec4 fish_school_routes[4]; // Departure in xy and the point that pulls the route away from the wader in zw
uniform vec4 fish_school_started_at;
uniform int fish_school_count;
uniform vec4 fish_school_bounds; // Minimum world x and z, then maximum world x and z
uniform float fish_school_time;

float fish_shadow(vec2 at, float tail_beat) {
	float body = length(at / vec2(0.16, 0.061));
	float fold = clamp((-at.x - 0.1) / 0.15, 0.0, 1.0);
	float tail_width = mix(0.014, 0.061, fold);
	float tail = abs(at.y - sin(tail_beat) * fold * 0.031);
	float fin = (1.0 - smoothstep(tail_width * 0.60, tail_width, tail))
		* smoothstep(-0.26, -0.23, at.x) * (1.0 - smoothstep(-0.12, -0.09, at.x));
	return max(1.0 - smoothstep(0.50, 1.0, body), fin * 0.72);
}

float fish_turn(vec2 from, vec2 to) {
	return atan(from.x * to.y - from.y * to.x, dot(from, to));
}

float fish_school_shadow(vec2 at, float seconds) {
	if (fish_school_count == 0 || any(lessThan(at, fish_school_bounds.xy)) || any(greaterThan(at, fish_school_bounds.zw))) return 0.0;

	float shadow = 0.0;
	float orbit_rate = TAU / 10.0;
	for (int i = 0; i < fish_school_count; i++) {
		vec4 school = fish_schools[i];
		vec2 center = school.xy;
		vec2 course = vec2(1.0, 0.0);
		vec2 turn_course = course;
		float turn_seconds = seconds;
		float orbit_offset = 0.0;
		float swimming = 0.0;
		if (school.w > 0.0) {
			float elapsed = clamp((fish_school_time - fish_school_started_at[i]) / school.w, 0.0, 1.0);
			float remaining = 1.0 - elapsed;
			float progress = 1.0 - remaining * remaining * (1.0 + 0.3 * elapsed);
			vec4 route = fish_school_routes[i];
			vec2 approach = mix(route.xy, route.zw, progress);
			vec2 ahead = mix(route.zw, school.xy, progress);
			center = mix(approach, ahead, progress);
			course = normalize(ahead - approach);
			swimming = smoothstep(0.0, 0.075, elapsed) * (1.0 - smoothstep(0.78, 1.0, elapsed));
			// Use the orbit at departure or arrival to keep each fish's turn on the same side through the blend.
			bool departing = elapsed < 0.5;
			turn_course = normalize(departing ? route.zw - route.xy : school.xy - route.zw);
			if (review_time < 0.0) {
				turn_seconds = mod(fish_school_started_at[i] + (departing ? 0.0 : school.w), 10.0);
				orbit_offset = ((departing ? 0.0 : 1.0) - elapsed) * school.w * orbit_rate;
			}
		}
		vec2 point = (at - center) / school.z;
		float distance_squared = dot(point, point);
		if (distance_squared >= 1.0) continue;

		vec2 cross_course = vec2(course.y, -course.x);
		float shade = mix(0.09, 0.025, swimming) * (1.0 - smoothstep(0.30, 1.0, distance_squared));
		for (int j = 0; j < 6; j++) {
			float fish = float(j);
			float phase = fish * TAU / 6.0 + float(i) * 1.8;
			float angle = seconds * orbit_rate + phase;
			vec2 outward = vec2(cos(angle), sin(angle));
			vec2 forward = vec2(-outward.y, outward.x);
			float orbit = 0.27 + 0.34 * fract(fish * 0.618);
			vec2 position = orbit * outward;
			if (swimming > 0.0) {
				// The fish spread into staggered rows as they turn to share the direction of travel.
				float row = floor(fish * 0.5);
				float side = mod(fish, 2.0) * 2.0 - 1.0;
				float sway = sin(seconds * TAU * 1.4 + fish * 2.4);
				vec2 formation = course * (0.48 - 0.39 * row + 0.08 * side)
					+ cross_course * (side * (0.23 + 0.10 * row) + 0.04 * sway);
				position = mix(position, formation, swimming);
				vec2 heading = normalize(course + cross_course * 0.10 * sway);
				float turn_angle = turn_seconds * orbit_rate + phase;
				vec2 orbit_heading = vec2(-sin(turn_angle), cos(turn_angle));
				float turn = (orbit_offset + fish_turn(orbit_heading, turn_course) + fish_turn(turn_course, heading)) * swimming;
				vec2 rotation = vec2(cos(turn), sin(turn));
				forward = vec2(rotation.x * forward.x - rotation.y * forward.y, rotation.y * forward.x + rotation.x * forward.y);
			}
			vec2 flank = vec2(forward.y, -forward.x);
			vec2 relative = point - position;
			if (dot(relative, relative) > 0.095) continue;
			vec2 local = vec2(dot(relative, forward), dot(relative, flank)) / (1.0 - 0.18 * fract(fish * 0.414));
			shade = max(shade, 0.70 * fish_shadow(local, seconds * TAU * 2.0 + fish));
		}
		shadow = max(shadow, shade);
	}
	return shadow;
}
