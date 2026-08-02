shader_type spatial;
render_mode cull_disabled, unshaded, depth_draw_opaque, fog_disabled;

#include "res://shaders/lib/noise.gdshaderinc"

// Mountain ridge impostor. Draws its own silhouette from a noise-driven skyline
// so a single quad becomes a believable ridge, then applies aerial perspective
// so successive layers separate in depth the way real haze layers them.
// Layer 0 is the nearest (darkest, most detail); higher = paler and flatter.

uniform vec3 ridge_color : source_color = vec3(0.36, 0.42, 0.48);
uniform vec3 haze_color : source_color = vec3(0.86, 0.84, 0.86);
uniform vec3 sun_wash : source_color = vec3(1.0, 0.84, 0.66);
uniform vec3 tree_color : source_color = vec3(0.28, 0.34, 0.32);
uniform float haze_amount : hint_range(0.0, 1.0) = 0.55;
uniform float ridge_height : hint_range(0.05, 1.0) = 0.55;
uniform float ridge_base : hint_range(0.0, 1.0) = 0.12;
uniform float ridge_roughness : hint_range(0.2, 8.0) = 2.4;
uniform float detail : hint_range(0.0, 1.0) = 0.6;
uniform float sun_side : hint_range(-1.0, 1.0) = 0.4; // which flank catches light
uniform float sun_wash_amount : hint_range(0.0, 1.0) = 0.3;
uniform float seed : hint_range(0.0, 100.0) = 0.0;
uniform float snow_line : hint_range(0.0, 1.5) = 1.2;
uniform vec3 snow_color : source_color = vec3(0.95, 0.95, 0.98);
uniform float edge_soften : hint_range(0.0, 0.1) = 0.008;

float skyline(float x) {
	// Sum of a few ridges at different scales: broad massif + peaks + rock detail.
	float h = fbm(vec2(x * 1.1 + seed, seed * 0.7), 4, 0.55, 2.15);
	float peaks = fbm(vec2(x * ridge_roughness + seed * 3.1, 11.0), 5, 0.5, 2.4);
	h = mix(h, peaks, 0.55);
	// Sharpen into peaks rather than rolling blobs.
	h = pow(clamp(h, 0.0, 1.0), 1.35);
	h += (fbm(vec2(x * 14.0 + seed, 3.0), 3, 0.5, 2.3) - 0.5) * 0.06 * detail;
	return ridge_base + h * ridge_height;
}

void fragment() {
	float x = UV.x;
	float y = 1.0 - UV.y; // 0 at the bottom of the quad

	float h = skyline(x);
	float inside = 1.0 - smoothstep(h - edge_soften, h + edge_soften, y);
	if (inside < 0.01) {
		discard;
	}

	// Shade by slope: the flank facing `sun_side` catches warm light.
	float e = 0.004;
	float slope = (skyline(x + e) - skyline(x - e)) / (2.0 * e);
	float facing = clamp(-slope * sun_side * 0.35 + 0.5, 0.0, 1.0);

	// Vertical gradient — valleys sit in haze, ridgelines stay crisp.
	float depth_in = clamp((h - y) / max(h, 1e-3), 0.0, 1.0);

	vec3 col = ridge_color;
	col = mix(col * 0.8, col * 1.25, facing);

	// Forest texture on the lower slopes.
	float forest = fbm(vec2(x * 90.0 + seed, y * 60.0), 3, 0.5, 2.2);
	float forest_mask = smoothstep(0.25, 0.75, depth_in) * detail;
	col = mix(col, tree_color, smoothstep(0.45, 0.8, forest) * forest_mask * 0.45);

	// Late snow on the highest peaks.
	if (snow_line < 1.0) {
		float snow = smoothstep(snow_line, snow_line + 0.12, h) * smoothstep(0.28, 0.05, depth_in);
		col = mix(col, snow_color, clamp(snow, 0.0, 1.0) * 0.85);
	}

	// Aerial perspective: haze fills the valleys and eats contrast overall.
	col = mix(col, haze_color, haze_amount * mix(1.0, 0.55, 1.0 - depth_in));
	col = mix(col, haze_color, smoothstep(0.55, 1.0, depth_in) * haze_amount * 0.5);
	// Warm rim where the sun grazes the ridgeline.
	float rim = smoothstep(0.10, 0.0, depth_in) * facing;
	col += sun_wash * rim * sun_wash_amount;

	ALBEDO = col;
	ALPHA = inside;
}
