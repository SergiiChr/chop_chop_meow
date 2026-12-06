uniform float portal_inset;

// Distance into the cliff, offset across the passage, height above its floor.
// The masons cut the bank back behind each new course of the retaining face.
bool tunnel_opening(vec3 local, vec2 opening) {
    if (opening.x <= 0.0 || local.x < -2.8 || local.x > 8.0 || local.z <= 0.025) return false;
    if (opening.y > 0.0 && local.z <= opening.y) {
        // The ground laps across the ends of the masonry courses on either side of the doorway.
        float shoulder = smoothstep(opening.x + 0.36, opening.x + 1.28, abs(local.y));
        float bank = sin(local.y * 4.7 + local.z * 3.1) * 0.12;
        if (abs(local.y) < opening.x + 1.28 && local.x < portal_inset + 0.18 - shoulder * (portal_inset + 2.2 + bank)) return true;
    }
    bool wide = opening.x > 1.5;
    float spring = wide ? 1.47 : 1.17;
    float crown = wide ? 3.45 : 2.32;
    float arc = max(0.0, (local.z - spring) / (crown - spring));
    return abs(local.y) < opening.x * sqrt(max(0.0, 1.0 - arc * arc));
}

// Work the excavated soil into the surrounding ground as the opening widens.
float tunnel_approach(vec3 local, vec2 opening) {
    if (opening.x <= 0.0 || local.z > .75 || local.x < -4.5 || local.x > 3.0) return 0.0;
    float footing = opening.y > 0.0 ? 1.28 : 0.0;
    float border = max(abs(local.y) - opening.x - footing, max(-2.8 - local.x, local.x - portal_inset));
    return (1.0 - smoothstep(0.0, 1.15, border)) * (1.0 - smoothstep(.12, .75, local.z));
}
