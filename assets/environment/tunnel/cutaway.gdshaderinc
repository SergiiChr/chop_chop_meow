// Project the mountain face down the overhead view's ray to the tunnel floor.
bool tunnel_roof_cut(vec3 point, vec4 axis, vec2 span, vec3 view_back) {
    if (span.y <= span.x || view_back.y <= 0.05 || point.y <= 0.16) return false;
    vec2 on_floor = point.xz - axis.xy - view_back.xz * (point.y / view_back.y);
    float along = dot(on_floor, axis.zw);
    return along > span.x && along < span.y && abs(dot(on_floor, vec2(-axis.w, axis.z))) < 2.8;
}
