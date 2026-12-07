shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled;
stencil_mode write, 1;

// Mark the inside of a floating hull for the water pass while leaving its floor and occupants visible.
void fragment() {
	ALPHA = 0.0;
}
