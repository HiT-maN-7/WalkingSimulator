shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx, depth_prepass_alpha, world_vertex_coords;

#include "res://shaders/lib/noise.gdshaderinc"

// 暖簾 / のぼり cloth: noren door curtains, shop banners, festival flags.
// Vertex wind with a pinned top edge, per-panel splits, woven translucency and
// abstract stroke marks matching the sign panels.

uniform vec3 cloth_color : source_color = vec3(0.10, 0.22, 0.36);
uniform vec3 mark_color : source_color = vec3(0.94, 0.93, 0.88);
uniform float slit_count : hint_range(0.0, 6.0) = 3.0;
uniform float slit_start : hint_range(0.0, 1.0) = 0.35; // 0 = top, 1 = bottom
uniform float mark_rows : hint_range(1.0, 8.0) = 3.0;
uniform float mark_weight : hint_range(0.02, 0.35) = 0.12;
uniform float seed : hint_range(0.0, 100.0) = 2.0;
uniform float translucency : hint_range(0.0, 2.0) = 0.8;
uniform float weave_strength : hint_range(0.0, 1.0) = 0.4;
uniform float wind_amount : hint_range(0.0, 1.0) = 0.16;
uniform vec3 wind_dir = vec3(0.86, 0.0, -0.5);
uniform float wind_strength : hint_range(0.0, 3.0) = 0.5;
uniform float hem_darken : hint_range(0.0, 1.0) = 0.3;

varying float hang;

float stroke_mark(vec2 uv, float id) {
	float m = 0.0;
	int n = 2 + int(hash11(id * 2.7) * 3.0);
	for (int i = 0; i < 5; i++) {
		if (i >= n) {
			break;
		}
		float fi = float(i);
		float h = hash11(id * 6.1 + fi * 9.3);
		float h2 = hash11(id * 13.7 + fi * 3.9);
		float h3 = hash11(id * 3.3 + fi * 17.1);
		bool horizontal = h3 > 0.45;
		vec2 c = horizontal ? vec2(0.5 + (h2 - 0.5) * 0.24, 0.2 + h * 0.6)
			: vec2(0.2 + h * 0.6, 0.5 + (h2 - 0.5) * 0.24);
		vec2 hs = horizontal ? vec2(0.16 + h2 * 0.22, mark_weight * 0.5)
			: vec2(mark_weight * 0.5, 0.16 + h2 * 0.22);
		vec2 d = abs(uv - c) - hs;
		m = max(m, 1.0 - smoothstep(0.0, 0.02, max(d.x, d.y)));
	}
	return clamp(m, 0.0, 1.0);
}

void vertex() {
	// UV.y = 0 at the top (pinned), 1 at the hem.
	hang = clamp(UV.y, 0.0, 1.0);
	float amp = hang * hang * wind_amount * wind_strength;
	float t = TIME;
	vec3 wdir = normalize(wind_dir + vec3(1e-5));
	float phase = seed * 7.3 + VERTEX.x * 2.2 + VERTEX.z * 1.7;
	float gust = 0.6 + 0.4 * sin(t * 0.4 + phase * 0.3);
	float wave = sin(t * 2.3 + phase + hang * 4.5);
	VERTEX += wdir * wave * amp * gust;
	// Slight lift and a ripple across the width.
	VERTEX.y += cos(t * 1.9 + phase * 1.3) * amp * 0.35 * gust;
	VERTEX += vec3(wdir.z, 0.0, -wdir.x) * sin(t * 3.1 + UV.x * 9.0 + phase) * amp * 0.35;
}

void fragment() {
	vec2 uv = UV;

	// Slits: vertical gaps between panels, opening from `slit_start` downward.
	// Panels drift apart a little with the wind so the gaps breathe.
	if (slit_count > 0.5 && uv.y > slit_start) {
		float g = uv.x * slit_count;
		float dist_to_gap = abs(fract(g) - 0.5); // 0 at a panel boundary
		float sway = abs(sin(TIME * 2.0 + floor(g) * 2.1 + seed)) * 0.010;
		if (dist_to_gap > 0.482 - sway) {
			discard;
		}
	}

	vec3 col = cloth_color;

	// Woven texture: warp + weft threads.
	float warp = 0.5 + 0.5 * sin(uv.x * 420.0);
	float weft = 0.5 + 0.5 * sin(uv.y * 420.0);
	float weave = mix(warp, weft, 0.5);
	col *= mix(1.0 - weave_strength * 0.25, 1.0 + weave_strength * 0.18, weave);

	// Dye unevenness and sun fading toward the hem.
	col *= mix(0.9, 1.08, fbm(uv * vec2(4.0, 9.0) + seed, 3, 0.5, 2.0));
	col = mix(col, col * 1.22 + 0.02, smoothstep(0.55, 1.0, uv.y) * 0.25);
	col *= mix(1.0, 1.0 - hem_darken, smoothstep(0.94, 1.0, uv.y));

	// Stroke marks stacked down the panel.
	float panel = slit_count > 0.5 ? floor(uv.x * slit_count) : 0.0;
	vec2 muv = vec2(fract(uv.x * max(slit_count, 1.0)), (uv.y - 0.06) / 0.8);
	if (muv.y > 0.0 && muv.y < 1.0) {
		vec2 g = vec2(muv.x, muv.y * mark_rows);
		float row = floor(g.y);
		vec2 cell = vec2(g.x, fract(g.y));
		cell = (cell - 0.5) * 1.2 + 0.5;
		if (cell.x > 0.0 && cell.x < 1.0 && cell.y > 0.0 && cell.y < 1.0) {
			float m = stroke_mark(cell, hash21(vec2(panel, row) + seed) * 71.0 + seed);
			col = mix(col, mark_color, m * 0.92);
		}
	}

	ALBEDO = col;
	ALPHA = 1.0;
	ROUGHNESS = 0.92;
	METALLIC = 0.0;
	SPECULAR = 0.12;
	BACKLIGHT = vec3(translucency * 0.4);
	AO = mix(1.0, 0.85, hang * 0.4);
}
