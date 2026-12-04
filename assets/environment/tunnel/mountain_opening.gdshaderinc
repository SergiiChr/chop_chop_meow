// Distance into the cliff, offset across the passage, height above its floor.
// The masons cut the bank back behind each new course of the retaining face.
bool tunnel_opening(vec3 local, vec2 opening) {
    if (opening.x <= 0.0 || local.x < -2.8 || local.x > 8.0 || local.z <= 0.025) return false;
    if (opening.y > 0.0 && local.z <= opening.y && local.x <= 0.25 && abs(local.y) < opening.x + 1.28) return true;
    bool wide = opening.x > 1.5;
    float spring = wide ? 1.47 : 1.17;
    float crown = wide ? 3.45 : 2.32;
    float arc = max(0.0, (local.z - spring) / (crown - spring));
    return abs(local.y) < opening.x * sqrt(max(0.0, 1.0 - arc * arc));
}
