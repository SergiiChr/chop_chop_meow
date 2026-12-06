// In the overhead view the near wall opens to the pavement and the far wall follows the vault to its crown.
bool cut_lining(float across_toward_camera, float height) {
    return across_toward_camera > 0.0 && height > 0.09;
}
