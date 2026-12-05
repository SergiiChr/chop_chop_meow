// Keep the same opening around the player in the bluff and in the rock exposed beneath it.
bool in_front_of_walker(vec3 point, vec3 viewer, vec3 camera_back, vec2 screen) {
    vec3 offset = point - viewer;
    float along = dot(offset, camera_back);
    vec3 aside = offset - along * camera_back;
    float dither = fract(52.9829189 * fract(dot(screen, vec2(0.06711056, 0.00583715))));
    return point.y > viewer.y - 0.25 && along > 0.35 && dot(aside, aside) < 3.6 + 0.3 * dither;
}
